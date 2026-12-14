using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Colvert.App.Props;
using Colvert.App.Skins;
using Colvert.App.Speech;
using Colvert.App.Win32;
using Colvert.Core.Animation;
using Colvert.Core.Attention;
using Colvert.Core.Behavior;
using Colvert.Core.Bond;
using Colvert.Core.Dialogue;
using Colvert.Core.Emotion;
using Colvert.Core.Geometry;
using Colvert.Core.Interaction;
using Colvert.Core.Physics;
using Colvert.Core.Save;
using Colvert.Core.Vitals;
using Colvert.Core.World;

namespace Colvert.App;

/// <summary>Le cœur de l'appli : fait vivre Colvert, image après image. (Suite dans GameLoop.Character.cs.)</summary>
public sealed partial class GameLoop
{
    private const double MaxThrowSpeed = 3000;
    private const double WakeEnergy = 80, SleepEnergy = 20;
    private static readonly TimeSpan CareMemory = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ActiveWindow = TimeSpan.FromSeconds(60);

    private readonly SaveStore _store;
    private SaveData _save;
    private readonly Needs _needs;
    private readonly Friendship _friendship;
    private readonly Grudge _grudge;
    private readonly AttentionEngine _attention = new();
    private readonly Dictionary<int, DateTime> _storiesTold;
    private readonly Body _body = new();
    private readonly BehaviorBrain _brain = new(new Random());
    private readonly CursorTracker _cursor = new();
    private readonly PhysicsParams _petPhysics = new();
    private readonly PhysicsParams _jumpPhysics = new(AirDrag: 0);
    private readonly Skin _skin;
    private readonly PetWindow _pet;
    private readonly WindowSensor _sensor;
    private readonly VoicePlayer _voice = new();
    private readonly SpeechDirector _speech;
    private readonly Random _rng = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<DispatcherTimer> _timers = new();
    private readonly bool _firstLaunch;
    private readonly bool _longAbsence;

    private WorldSnapshot _world = WorldSnapshot.Empty;
    private IReadOnlyList<Platform> _platforms = Array.Empty<Platform>();
    private double _lastFrame;
    private double _sinceLanding = 10;
    private bool _asleep;
    private bool _hidden;
    private DateTime _lastCareUtc = DateTime.MinValue;
    private (double dx, double dy) _grabOffset;

    private FoodProp? _food;
    private BallProp? _ball;
    private int _ballKicks;

    public GameLoop(SaveStore store, SaveData save, Skin skin, bool firstLaunch)
    {
        _store = store;
        _save = save;
        _skin = skin;
        _firstLaunch = firstLaunch;
        _longAbsence = !firstLaunch && DateTime.UtcNow - save.LastSeenUtc > TimeSpan.FromDays(1);
        _needs = save.Needs.ToNeeds();
        _friendship = new Friendship(save.FriendshipPoints);
        _grudge = new Grudge(save.Grudge);
        _storiesTold = new Dictionary<int, DateTime>(save.StoriesTold ?? new());
        _pet = new PetWindow(skin);
        _sensor = new WindowSensor(() => OwnWindows);

        _voice.Enabled = save.VoiceOn;
        var picker = new DialoguePicker(DialogueBank.LoadDefault(), _rng, () => _save.Nickname);
        _speech = new SpeechDirector(picker, _voice, BubbleAnchor);

        _pet.Grabbed += OnGrabbed;
        _pet.Released += OnReleased;
        _pet.Clicked += OnClicked;
        _pet.RightClicked += () => RightClicked?.Invoke();
    }

    public event Action? RightClicked;
    public event Action? DoNotDisturbChanged;
    public event Action? VoiceChanged;

    public bool DoNotDisturb => _save.DoNotDisturb;
    public bool VoiceOn => _voice.Enabled;
    public Needs Needs => _needs;
    public Friendship Friendship => _friendship;
    public SaveData Save => _save;
    public Skin Skin => _skin;

    public IReadOnlyCollection<IntPtr> OwnWindows
    {
        get
        {
            var list = new List<IntPtr> { _pet.Handle };
            if (_food is not null) list.Add(_food.Handle);
            if (_ball is not null) list.Add(_ball.Handle);
            if (_corner is not null) list.Add(_corner.Handle);
            if (_gift is not null) list.Add(_gift.Handle);
            list.AddRange(_speech.Windows);
            return list;
        }
    }

    public void Start()
    {
        ApplySavedSettings();
        _pet.Show();
        Sense();
        Spawn();
        RestoreSulk();

        // Image par image, au rythme de l'écran (60 Hz ou plus) pour des mouvements fluides.
        System.Windows.Media.CompositionTarget.Rendering += OnRendering;
        AddTimer(TimeSpan.FromMilliseconds(100), Sense, DispatcherPriority.Background);
        AddTimer(TimeSpan.FromSeconds(1), SlowTick, DispatcherPriority.Background);
        AddTimer(TimeSpan.FromSeconds(60), Persist, DispatcherPriority.Background);
        SlowTick();
        ScheduleGreeting();
    }

    public void Stop()
    {
        System.Windows.Media.CompositionTarget.Rendering -= OnRendering;
        foreach (var t in _timers) t.Stop();
        _timers.Clear();
        _speech.Stop();
        Persist();
        RemoveFood();
        RemoveBall();
        HideCorner();
        _gift?.Close();
        _letter?.Close();
        _voice.Dispose();
        _pet.Close();
    }

    private void AddTimer(TimeSpan interval, Action tick, DispatcherPriority priority)
    {
        var timer = new DispatcherTimer(priority) { Interval = interval };
        timer.Tick += (_, _) =>
        {
            try { tick(); }
            catch (Exception e) when (e is not OutOfMemoryException) { ErrorLog.Write(e); }
        };
        timer.Start();
        _timers.Add(timer);
    }

    // ---------------------------------------------------------------- monde

    private void Sense()
    {
        _world = _sensor.Capture();
        _platforms = PlatformBuilder.Build(_world);
    }

    private MonitorInfo? Primary => _world.Monitors.Count > 0 ? _world.Monitors[0] : null;

    private MonitorInfo? MonitorOfPet => PhysicsEngine.FindByX(_world.Monitors, _body.X, _body.Y) ?? Primary;

    private double ScaleAt(double x, double y) =>
        PhysicsEngine.FindByX(_world.Monitors, x, y)?.Scale ?? Primary?.Scale ?? 1.0;

    private (double x, double y, RectI? area) BubbleAnchor()
    {
        double scale = ScaleAt(_body.X, _body.Y) * _save.SizeFactor;
        return (_body.X, _body.Y - 118 * scale, MonitorOfPet?.WorkArea);
    }

    /// <summary>Colvert tombe du haut de l'écran principal.</summary>
    private void Spawn()
    {
        var m = Primary;
        if (m is null) return;
        _body.X = (m.WorkArea.Left + m.WorkArea.Right) / 2.0;
        _body.Y = m.WorkArea.Top + _petPhysics.Height * m.Scale;
        _body.Vx = 0;
        _body.Vy = 0;
        _body.Held = false;
        _body.Drop();
    }

    /// <summary>Réapparition après un plein écran ou Ne pas déranger : posé au sol.</summary>
    private void Reappear()
    {
        var m = MonitorOfPet;
        if (m is null) return;
        double margin = _petPhysics.HalfWidth * m.Scale;
        _body.X = Math.Clamp(_body.X, m.WorkArea.Left + margin, m.WorkArea.Right - margin);
        _body.Y = m.WorkArea.Bottom - 1;
        _body.Vx = 0;
        _body.Vy = 0;
        _body.Held = false;
        _body.Drop();
    }

    // ---------------------------------------------------------------- image par image

    private EmoteKind _emote;
    private double _emoteSince;
    private string? _clipKey;
    private double _clipSince;

    private void OnRendering(object? sender, EventArgs e)
    {
        try { Frame(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { ErrorLog.Write(ex); }
    }

    private void Frame()
    {
        double t = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(t - _lastFrame, 0, 0.1);
        // 60 images/s au plus ; 30 quand il ne fait presque rien (sieste, assis, au coin), pour ménager le processeur.
        bool calm = _brain.State is PetState.Sleeping or PetState.Sitting or PetState.Cornered && !_speech.Busy && !_body.Held;
        if (dt < (calm ? 1.0 / 31 : 1.0 / 61)) return;
        _lastFrame = t;
        if (_hidden) return;

        double scale = ScaleAt(_body.X, _body.Y);
        var (cx, cy) = SystemState.CursorPos();

        if (_body.Held)
        {
            _body.X = cx + _grabOffset.dx;
            _body.Y = cy + _grabOffset.dy;
        }

        double size = scale * _save.SizeFactor;
        var petRect = new RectD(_body.X - 45 * size, _body.Y - 110 * size, _body.X + 45 * size, _body.Y);
        var ev = _cursor.Update(cx, cy, t, petRect, scale);
        if (!_body.Held && !_pet.IsDragging) HandleCursorEvent(ev, scale);

        var mood = CurrentMood();
        var (x1, x2) = SupportBounds();
        double? target = null;
        bool targetIsBall = false, targetIsPester = false;
        if (_food is { Landed: true }) target = _food.Body.X;
        else if (_ball is not null) { target = _ball.Body.X; targetIsBall = true; }
        else if (_pesterTargetX is { } px) { target = px; targetIsPester = true; }

        bool onWindowTop = _body.StandingOn is > 0;
        var input = new BrainInput(mood, _body.Grounded || _glued, _body.Held, target, targetIsBall,
            _body.X, x1, x2, _cursor.IsNear, cx, scale,
            OnWindowTop: onWindowTop, CanSitOnWindows: _friendship.Has(Feature.SitOnWindows), TargetIsPester: targetIsPester);
        var output = _brain.Update(input, dt);

        if (_glued)
        {
            UpdateGlue(dt, cx, cy, scale);
        }
        else
        {
            if (_body.Grounded && !_body.Held) _body.Vx = output.DesiredVx;
            LaunchPendingJump();
            var physics = _brain.State == PetState.Jumping ? _jumpPhysics : _petPhysics;
            var step = PhysicsEngine.Step(_body, PlatformsWithCorner(scale), _world.Monitors, physics, dt);
            if (step.Landed)
            {
                _sinceLanding = 0;
                if (_brain.Forced == PetState.Jumping) _brain.ClearTrigger();
            }
        }

        UpdateFood(dt);
        UpdateBall(dt, scale);
        UpdateGift(dt);
        UpdatePesterArrival(scale);

        var state = _brain.State;
        var pose = PoseResolver.Resolve(state, mood, _cursor.IsNear, t);
        var anim = ProceduralAnimator.Compute(state, t, _brain.StateTime, _sinceLanding);
        _sinceLanding += dt;

        bool mirrored = output.Facing > 0 && pose is Pose.Profile or Pose.ThreeQuarter or Pose.Walk;
        double look = _cursor.IsNear ? Math.Clamp((cx - _body.X) / (300 * scale), -1, 1) * (mirrored ? -1 : 1) : 0;
        var head = HeadAnimator.Compute(state, pose, t, _brain.StateTime, _speech.TalkLevel(), look);
        var limbs = LimbAnimator.Compute(state, pose, t, _brain.StateTime);

        // Il penche dans le sens où il vole ; tenu à la souris, il traîne derrière le mouvement.
        if (_body.Held)
            anim = anim with { RotationDeg = anim.RotationDeg + Math.Clamp(-_cursor.Velocity.vx / (80 * scale), -18, 18) };
        else if (!_body.Grounded && !_glued)
            anim = anim with { RotationDeg = anim.RotationDeg + Math.Clamp(_body.Vx / (60 * scale), -14, 14) };

        var emote = EmoteResolver.Resolve(state, pose);

        // Animation image par image des planches de Flo quand il y en a une pour ce moment ;
        // ses effets (notes, Zz, larmes…) sont dessinés dedans, donc pas d'emote ajoutée par le code.
        ClipFrame? clipFrame = null;
        if (ClipChooser.Choose(state, pose, mood, t, _cursor.IsNear, _friendship.Level) is { } plan && _skin.Clip(plan.Name, plan.Direction) is { } clip)
        {
            if (plan.Key != _clipKey)
            {
                _clipKey = plan.Key;
                _clipSince = t;
            }
            int index = Math.Clamp(ClipTimeline.FrameAt(plan, t - _clipSince), 0, clip.Frames.Count - 1);
            bool clipMirror = output.Facing > 0 && clip.FacesLeft && plan.Direction is ClipDirection.ThreeQuarter or ClipDirection.Profile;
            clipFrame = new ClipFrame(plan.Key, clip.Frames[index], clip.FootY, clip.Scale, clipMirror);
            emote = EmoteKind.None;
        }
        else
        {
            _clipKey = null;
        }

        if (emote != _emote)
        {
            _emote = emote;
            _emoteSince = t;
        }

        _pet.Place(_body.X, _body.Y);
        _pet.Render(new PetFrame(pose, anim, head, limbs, output.Facing, emote, t - _emoteSince, t, clipFrame));
        _speech.Tick();
    }

    private Mood CurrentMood() =>
        MoodResolver.Resolve(_needs, new MoodFlags(_asleep, IsSulking || _punishing));

    private (double x1, double x2) SupportBounds()
    {
        if (_body.StandingOn is { } owner)
        {
            foreach (var p in PlatformsWithCorner(ScaleAt(_body.X, _body.Y)))
                if (p.OwnerId == owner && p.ContainsX(_body.X)) return (p.X1, p.X2);
        }
        var m = PhysicsEngine.FindByX(_world.Monitors, _body.X, _body.Y);
        return m is null ? (_body.X - 1, _body.X + 1) : (m.WorkArea.Left, m.WorkArea.Right);
    }

    private void HandleCursorEvent(CursorEvent ev, double scale)
    {
        switch (ev)
        {
            case CursorEvent.Petting when !_punishing:
                _brain.Trigger(PetState.Petted, 1.5);
                NeedsEngine.Pet(_needs);
                Bond(BondEvent.Pet);
                if (DateTime.UtcNow - _lastPettedLineUtc > TimeSpan.FromSeconds(30))
                {
                    _lastPettedLineUtc = DateTime.UtcNow;
                    _speech.Say("petted");
                }
                MarkCared();
                break;
            case CursorEvent.Rush when !_asleep && !_punishing && !_glued:
                _brain.Trigger(PetState.Surprised, 0.8);
                if (_body.Grounded)
                {
                    _body.Vy = -500 * scale;
                    _body.Vx = 0;
                    _body.Drop();
                }
                break;
        }
    }

    // ---------------------------------------------------------------- souris

    private void OnGrabbed()
    {
        var (cx, cy) = SystemState.CursorPos();
        _grabOffset = (_body.X - cx, _body.Y - cy);
        _body.Held = true;
        _body.Drop();
        _cursor.ResetHover();
        Unglue(drop: false);

        if (_punishing) EndCorner(early: true);
        if (_asleep)
        {
            WakeUp();
        }
        else if (_rng.NextDouble() < 0.3)
        {
            _speech.Say("grabbed");
        }
        if (_attention.Level >= 1) ShowCorner();
    }

    private void OnReleased()
    {
        if (!_body.Held) return;
        _body.Held = false;
        if (TryPunishOnDrop()) return;
        HideCornerUnlessPunishing();

        double scale = ScaleAt(_body.X, _body.Y);
        var (vx, vy) = _cursor.Velocity;
        double speed = Math.Sqrt(vx * vx + vy * vy);
        double max = MaxThrowSpeed * scale;
        if (speed > max) { vx *= max / speed; vy *= max / speed; }
        _body.Vx = vx;
        _body.Vy = vy;
        _body.Drop();
    }

    private void OnClicked()
    {
        double t = _clock.Elapsed.TotalSeconds;
        NeedsEngine.Click(_needs);
        Bond(BondEvent.Click);
        if (_cursor.RegisterClick(t) == CursorEvent.ClickSpam)
        {
            StartSulk(TimeSpan.FromSeconds(120));
            NeedsEngine.ClickSpam(_needs);
            _speech.Say("click_spam");
            return;
        }
        if (_punishing || IsSulking)
        {
            _speech.Say(_punishing ? "corner" : "sulk");
            return;
        }
        if (_glued)
        {
            _speech.Say("pester3");
            return;
        }
        if (_asleep)
        {
            if (IsNightNow) WakeUp();
            return;
        }
        _brain.Trigger(PetState.Petted, 0.8);
        SpeakOnClick();
    }

    private void MarkCared()
    {
        _lastCareUtc = DateTime.UtcNow;
        _grudge.Care();
        _attention.Reset();
        ClearPester();
        Reconcile();
    }

    // ---------------------------------------------------------------- chaque seconde

    private void SlowTick()
    {
        var idle = SystemState.IdleTime();
        bool active = idle < ActiveWindow;
        bool cared = DateTime.UtcNow - _lastCareUtc < CareMemory;

        _idle = idle;
        UpdateSleep();

        NeedsEngine.Tick(_needs, TimeSpan.FromSeconds(1), new NeedsContext(active, cared, _asleep));
        _grudge.Decay(TimeSpan.FromSeconds(1));

        bool hide = VisibilityPolicy.ShouldHide(_save.DoNotDisturb, SystemState.QueryNotificationState(),
            SystemState.ForegroundCoversItsMonitor(OwnWindows));
        SetHidden(hide);
        if (!_hidden) _pet.EnsureTopmost();

        CharacterTick(idle, active);
        LifeTick(idle, active);
    }

    private void SetHidden(bool hide)
    {
        if (hide == _hidden) return;
        _hidden = hide;
        if (hide)
        {
            _body.Held = false;
            _speech.Stop();
            Unglue(drop: false);
            ClearPester();
            _pet.Hide();
            _gift?.Hide();
            RemoveFood();
            RemoveBall();
            if (!_punishing) HideCorner();
            else _corner?.Hide();
        }
        else
        {
            Sense();
            if (_punishing && _corner is not null)
            {
                _corner.Show();
                PlaceInCorner();
            }
            else
            {
                Reappear();
            }
            _pet.Show();
            _gift?.Show();
        }
    }

    public void ToggleDoNotDisturb()
    {
        _save = _save with { DoNotDisturb = !_save.DoNotDisturb };
        Persist();
        SetHidden(VisibilityPolicy.ShouldHide(_save.DoNotDisturb, SystemState.QueryNotificationState(),
            SystemState.ForegroundCoversItsMonitor(OwnWindows)));
        DoNotDisturbChanged?.Invoke();
    }

    public void ToggleVoice()
    {
        _voice.Enabled = !_voice.Enabled;
        if (!_voice.Enabled) _voice.Stop();
        _save = _save with { VoiceOn = _voice.Enabled };
        Persist();
        VoiceChanged?.Invoke();
    }

    public void Persist()
    {
        _save = _save with
        {
            Needs = NeedsDto.From(_needs),
            LastSeenUtc = DateTime.UtcNow,
            FriendshipPoints = _friendship.Points,
            Grudge = _grudge.Value,
            StoriesTold = new Dictionary<int, DateTime>(_storiesTold),
            VoiceOn = _voice.Enabled,
        };
        try
        {
            _store.Save(_save);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e);
        }
    }

    // ---------------------------------------------------------------- nourriture et balle

    public void Feed(FoodKind kind)
    {
        if (_hidden || _food is not null || _punishing) return;
        RemoveBall();
        Unglue(drop: true);
        var m = MonitorOfPet;
        if (m is null) return;
        double scale = m.Scale;
        double side = _rng.NextDouble() < 0.5 ? -1 : 1;
        double x = _body.X + side * (150 + _rng.NextDouble() * 150) * scale;
        double margin = 60 * scale;
        if (x < m.WorkArea.Left + margin || x > m.WorkArea.Right - margin) x = _body.X - side * 200 * scale;
        x = Math.Clamp(x, m.WorkArea.Left + margin, m.WorkArea.Right - margin);

        _food = new FoodProp(kind);
        _food.Body.X = x;
        _food.Body.Y = m.WorkArea.Top + 40 * scale;
        _food.Show();
        ClearPester();
    }

    private void UpdateFood(double dt)
    {
        if (_food is null) return;
        var r = PhysicsEngine.Step(_food.Body, _platforms, _world.Monitors, FoodProp.Physics, dt);
        if (_food.Body.Grounded) _food.Landed = true;
        if (r.Rescued) _food.Landed = false;
        _food.Place();

        double scale = ScaleAt(_body.X, _body.Y);
        bool close = Math.Abs(_food.Body.X - _body.X) <= (BehaviorBrain.ReachDistance + 2) * scale
                     && Math.Abs(_food.Body.Y - _body.Y) <= 30 * scale;
        if (_food.Landed && close && _body.Grounded && _brain.State != PetState.Eating && !_asleep)
        {
            var kind = _food.Kind;
            _brain.Trigger(PetState.Eating, 2);
            NeedsEngine.Feed(_needs, kind);
            Bond(BondEvent.Feed);
            RemoveFood();
            _speech.Say(kind switch
            {
                FoodKind.Cookie => "fed_cookie",
                FoodKind.Cake => "fed_cake",
                _ => "fed_apple",
            });
            MarkCared();
        }
    }

    public void StartBall()
    {
        if (_hidden || _punishing) return;
        RemoveBall();
        Unglue(drop: true);
        var m = MonitorOfPet;
        if (m is null) return;
        _ballKicks = 0;
        _ball = new BallProp();
        _ball.Body.X = Math.Clamp(_body.X + 250 * m.Scale, m.WorkArea.Left + 60 * m.Scale, m.WorkArea.Right - 60 * m.Scale);
        _ball.Body.Y = m.WorkArea.Top + 40 * m.Scale;
        _ball.RightClicked += RemoveBall;
        _ball.Show();
        _speech.Say("ball");
        MarkCared();
    }

    private void UpdateBall(double dt, double scale)
    {
        if (_ball is null) return;
        _ball.Tick(dt, _platforms, _world.Monitors);

        bool close = Math.Abs(_ball.Body.X - _body.X) <= 30 * scale && Math.Abs(_ball.Body.Y - _body.Y) <= 40 * scale;
        if (close && !_ball.Body.Held && _body.Grounded && !_asleep)
        {
            double dir = _ball.Body.X >= _body.X ? 1 : -1;
            _ball.Kick(dir * (400 + _rng.NextDouble() * 400) * scale, -(400 + _rng.NextDouble() * 300) * scale);
            if (_ballKicks < 5)
            {
                _ballKicks++;
                NeedsEngine.BallKick(_needs);
                Bond(BondEvent.BallKick);
            }
            MarkCared();
        }
        if (_ball.IdleSeconds > 60) RemoveBall();
    }

    private void RemoveFood()
    {
        _food?.Close();
        _food = null;
    }

    private void RemoveBall()
    {
        _ball?.Close();
        _ball = null;
    }
}
