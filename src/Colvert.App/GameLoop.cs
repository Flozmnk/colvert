using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Colvert.App.Props;
using Colvert.App.Skins;
using Colvert.App.Win32;
using Colvert.Core.Animation;
using Colvert.Core.Behavior;
using Colvert.Core.Emotion;
using Colvert.Core.Interaction;
using Colvert.Core.Physics;
using Colvert.Core.Save;
using Colvert.Core.Vitals;
using Colvert.Core.World;

namespace Colvert.App;

/// <summary>Le cœur de l'appli : fait vivre Colvert, image après image.</summary>
public sealed class GameLoop
{
    private const double MaxThrowSpeed = 3000;
    private const double WakeEnergy = 80, SleepEnergy = 20;
    private static readonly TimeSpan CareMemory = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ActiveWindow = TimeSpan.FromSeconds(60);

    private readonly SaveStore _store;
    private SaveData _save;
    private readonly Needs _needs;
    private readonly Body _body = new();
    private readonly BehaviorBrain _brain = new(new Random());
    private readonly CursorTracker _cursor = new();
    private readonly PhysicsParams _petPhysics = new();
    private readonly PetWindow _pet;
    private readonly WindowSensor _sensor;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly List<DispatcherTimer> _timers = new();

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

    public GameLoop(SaveStore store, SaveData save, Skin skin)
    {
        _store = store;
        _save = save;
        _needs = save.Needs.ToNeeds();
        _pet = new PetWindow(skin);
        _sensor = new WindowSensor(() => OwnWindows);

        _pet.Grabbed += OnGrabbed;
        _pet.Released += OnReleased;
        _pet.Clicked += OnClicked;
        _pet.RightClicked += () => RightClicked?.Invoke();
    }

    public event Action? RightClicked;
    public event Action? DoNotDisturbChanged;

    public bool DoNotDisturb => _save.DoNotDisturb;
    public Needs Needs => _needs;
    public SaveData Save => _save;

    public IReadOnlyCollection<IntPtr> OwnWindows
    {
        get
        {
            var list = new List<IntPtr> { _pet.Handle };
            if (_food is not null) list.Add(_food.Handle);
            if (_ball is not null) list.Add(_ball.Handle);
            return list;
        }
    }

    public void Start()
    {
        _pet.Show();
        Sense();
        Spawn();

        AddTimer(TimeSpan.FromMilliseconds(33), Frame, DispatcherPriority.Render);
        AddTimer(TimeSpan.FromMilliseconds(100), Sense, DispatcherPriority.Background);
        AddTimer(TimeSpan.FromSeconds(1), SlowTick, DispatcherPriority.Background);
        AddTimer(TimeSpan.FromSeconds(60), Persist, DispatcherPriority.Background);
        SlowTick();
    }

    public void Stop()
    {
        foreach (var t in _timers) t.Stop();
        _timers.Clear();
        Persist();
        RemoveFood();
        RemoveBall();
        _pet.Close();
    }

    private void AddTimer(TimeSpan interval, Action tick, DispatcherPriority priority)
    {
        var timer = new DispatcherTimer(priority) { Interval = interval };
        timer.Tick += (_, _) => tick();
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

    private double ScaleAt(double x, double y) =>
        PhysicsEngine.FindByX(_world.Monitors, x, y)?.Scale ?? Primary?.Scale ?? 1.0;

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
        var m = PhysicsEngine.FindByX(_world.Monitors, _body.X, _body.Y) ?? Primary;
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

    private void Frame()
    {
        double t = _clock.Elapsed.TotalSeconds;
        double dt = Math.Clamp(t - _lastFrame, 0, 0.1);
        _lastFrame = t;
        if (_hidden) return;

        double scale = ScaleAt(_body.X, _body.Y);
        var (cx, cy) = SystemState.CursorPos();

        if (_body.Held)
        {
            _body.X = cx + _grabOffset.dx;
            _body.Y = cy + _grabOffset.dy;
        }

        var petRect = new RectD(_body.X - 45 * scale, _body.Y - 110 * scale, _body.X + 45 * scale, _body.Y);
        var ev = _cursor.Update(cx, cy, t, petRect, scale);
        if (!_body.Held && !_pet.IsDragging) HandleCursorEvent(ev, scale);

        var mood = CurrentMood();
        var (x1, x2) = SupportBounds();
        double? target = _food is { Landed: true } ? _food.Body.X : _ball?.Body.X;
        var input = new BrainInput(mood, _body.Grounded, _body.Held, target, _ball is not null && _food is null,
            _body.X, x1, x2, _cursor.IsNear, cx, scale);
        var output = _brain.Update(input, dt);

        if (_body.Grounded && !_body.Held) _body.Vx = output.DesiredVx;

        var step = PhysicsEngine.Step(_body, _platforms, _world.Monitors, _petPhysics, dt);
        if (step.Landed) _sinceLanding = 0;

        UpdateFood(dt);
        UpdateBall(dt, scale);

        var pose = PoseResolver.Resolve(_brain.State, mood, _cursor.IsNear, t);
        var anim = ProceduralAnimator.Compute(_brain.State, t, _brain.StateTime, _sinceLanding);
        _sinceLanding += dt;

        _pet.Place(_body.X, _body.Y);
        _pet.Render(pose, anim, output.Facing, t);
    }

    private Mood CurrentMood() =>
        MoodResolver.Resolve(_needs, new MoodFlags(_asleep, _brain.Forced == PetState.Sulking));

    private (double x1, double x2) SupportBounds()
    {
        if (_body.StandingOn is { } owner)
        {
            foreach (var p in _platforms)
                if (p.OwnerId == owner && p.ContainsX(_body.X)) return (p.X1, p.X2);
        }
        var m = PhysicsEngine.FindByX(_world.Monitors, _body.X, _body.Y);
        return m is null ? (_body.X - 1, _body.X + 1) : (m.WorkArea.Left, m.WorkArea.Right);
    }

    private void HandleCursorEvent(CursorEvent ev, double scale)
    {
        switch (ev)
        {
            case CursorEvent.Petting:
                _brain.Trigger(PetState.Petted, 1.5);
                NeedsEngine.Pet(_needs);
                MarkCared();
                break;
            case CursorEvent.Rush when !_asleep:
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
        if (_asleep) _asleep = false;
    }

    private void OnReleased()
    {
        if (!_body.Held) return;
        _body.Held = false;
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
        if (_cursor.RegisterClick(t) == CursorEvent.ClickSpam)
        {
            _brain.Trigger(PetState.Sulking, 120);
            NeedsEngine.ClickSpam(_needs);
            return;
        }
        if (_brain.Forced != PetState.Sulking && !_asleep) _brain.Trigger(PetState.Petted, 0.8);
    }

    private void MarkCared() => _lastCareUtc = DateTime.UtcNow;

    // ---------------------------------------------------------------- chaque seconde

    private void SlowTick()
    {
        var idle = SystemState.IdleTime();
        bool cared = DateTime.UtcNow - _lastCareUtc < CareMemory;

        if (!_asleep && _needs.Energy < SleepEnergy) _asleep = true;
        else if (_asleep && _needs.Energy >= WakeEnergy) _asleep = false;

        NeedsEngine.Tick(_needs, TimeSpan.FromSeconds(1), new NeedsContext(idle < ActiveWindow, cared, _asleep));

        bool hide = VisibilityPolicy.ShouldHide(_save.DoNotDisturb, SystemState.QueryNotificationState(),
            SystemState.ForegroundCoversItsMonitor(OwnWindows));
        SetHidden(hide);
        if (!_hidden) _pet.EnsureTopmost();
    }

    private void SetHidden(bool hide)
    {
        if (hide == _hidden) return;
        _hidden = hide;
        if (hide)
        {
            _body.Held = false;
            _pet.Hide();
            RemoveFood();
            RemoveBall();
        }
        else
        {
            Sense();
            Reappear();
            _pet.Show();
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

    public void Persist()
    {
        _save = _save with { Needs = NeedsDto.From(_needs), LastSeenUtc = DateTime.UtcNow };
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
        if (_hidden || _food is not null) return;
        RemoveBall();
        var m = PhysicsEngine.FindByX(_world.Monitors, _body.X, _body.Y) ?? Primary;
        if (m is null) return;
        double scale = m.Scale;
        double side = Random.Shared.NextDouble() < 0.5 ? -1 : 1;
        double x = _body.X + side * (150 + Random.Shared.NextDouble() * 150) * scale;
        double margin = 60 * scale;
        if (x < m.WorkArea.Left + margin || x > m.WorkArea.Right - margin) x = _body.X - side * 200 * scale;
        x = Math.Clamp(x, m.WorkArea.Left + margin, m.WorkArea.Right - margin);

        _food = new FoodProp(kind);
        _food.Body.X = x;
        _food.Body.Y = m.WorkArea.Top + 40 * scale;
        _food.Show();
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
            MarkCared();
            RemoveFood();
        }
    }

    public void StartBall()
    {
        if (_hidden) return;
        RemoveBall();
        var m = PhysicsEngine.FindByX(_world.Monitors, _body.X, _body.Y) ?? Primary;
        if (m is null) return;
        _ballKicks = 0;
        _ball = new BallProp();
        _ball.Body.X = Math.Clamp(_body.X + 250 * m.Scale, m.WorkArea.Left + 60 * m.Scale, m.WorkArea.Right - 60 * m.Scale);
        _ball.Body.Y = m.WorkArea.Top + 40 * m.Scale;
        _ball.RightClicked += RemoveBall;
        _ball.Show();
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
            _ball.Kick(dir * (400 + Random.Shared.NextDouble() * 400) * scale,
                -(400 + Random.Shared.NextDouble() * 300) * scale);
            if (_ballKicks < 5)
            {
                _ballKicks++;
                NeedsEngine.BallKick(_needs);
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
