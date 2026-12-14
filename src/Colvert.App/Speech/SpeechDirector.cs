using System.Diagnostics;
using Colvert.Core.Dialogue;
using Colvert.Core.Geometry;
using Colvert.Core.Voice;

namespace Colvert.App.Speech;

/// <summary>
/// Décide quand Colvert parle et enchaîne les bulles. Au plus une bulle spontanée toutes les 3 minutes ;
/// les réactions à Flo et les événements passent toujours.
/// </summary>
public sealed class SpeechDirector
{
    public static readonly TimeSpan SpontaneousCooldown = TimeSpan.FromMinutes(3);

    private readonly DialoguePicker _picker;
    private readonly VoicePlayer _voice;
    private VoiceParams _voiceParams = new();
    private readonly Func<(double x, double y, RectI? area)> _anchor;
    private readonly Queue<string> _queue = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private BubbleWindow? _bubble;
    private Action? _onDone;
    private DateTime _lastSpontaneousUtc = DateTime.MinValue;
    private int _generation;

    /// <param name="anchor">Pointe de la bulle (au-dessus de la tête de Colvert) et zone de l'écran, en pixels physiques.</param>
    public SpeechDirector(DialoguePicker picker, VoicePlayer voice, Func<(double x, double y, RectI? area)> anchor)
    {
        _picker = picker;
        _voice = voice;
        _anchor = anchor;
    }

    public DialoguePicker Picker => _picker;

    public double Volume
    {
        get => _voiceParams.Volume;
        set => _voiceParams = _voiceParams with { Volume = Math.Clamp(value, 0, 1) };
    }
    public bool Busy => _bubble is not null || _queue.Count > 0;
    public IReadOnlyCollection<IntPtr> Windows => _bubble is null ? Array.Empty<IntPtr>() : new[] { _bubble.Handle };

    /// <summary>0 à 1 : Colvert est en train de prononcer une syllabe.</summary>
    public double TalkLevel() => _bubble?.TalkLevel(_clock.Elapsed.TotalSeconds) ?? 0;

    public void Say(string category, Action? onDone = null) => SayLines(_picker.Pick(category), onDone);

    /// <summary>Remplace ce qu'il disait par ces bulles (une histoire, par exemple).</summary>
    public void SayLines(IReadOnlyList<string> lines, Action? onDone = null)
    {
        if (lines.Count == 0)
        {
            onDone?.Invoke();
            return;
        }
        Stop();
        foreach (var l in lines) _queue.Enqueue(l);
        _onDone = onDone;
        ShowNext();
    }

    /// <summary>Parle de lui-même, si la dernière bulle spontanée date d'au moins 3 minutes et qu'il ne parle pas déjà.</summary>
    public bool TrySpontaneous(string category)
    {
        var now = DateTime.UtcNow;
        if (Busy || now - _lastSpontaneousUtc < SpontaneousCooldown) return false;
        var lines = _picker.Pick(category);
        if (lines.Count == 0) return false;
        _lastSpontaneousUtc = now;
        SayLines(lines);
        return true;
    }

    public void Stop()
    {
        _generation++;
        _queue.Clear();
        _onDone = null;
        _voice.Stop();
        if (_bubble is not null)
        {
            _bubble.Close();
            _bubble = null;
        }
    }

    /// <summary>À appeler à chaque image : écriture, position, enchaînement.</summary>
    public void Tick()
    {
        if (_bubble is null) return;
        double now = _clock.Elapsed.TotalSeconds;
        _bubble.Update(now);
        var (x, y, area) = _anchor();
        _bubble.PlaceTipAt(x, y, area);

        if (!_bubble.IsFinished) return;
        _bubble.Close();
        _bubble = null;
        if (_queue.Count > 0)
        {
            ShowNext();
        }
        else
        {
            var done = _onDone;
            _onDone = null;
            done?.Invoke();
        }
    }

    private void ShowNext()
    {
        if (_queue.Count == 0) return;
        string text = _queue.Dequeue();
        var plan = Babble.Plan(text, _voiceParams);
        var bubble = new BubbleWindow(text, plan, moreToCome: _queue.Count > 0);
        bubble.SkipRequested += () =>
        {
            _voice.Stop();
            bubble.Skip(_clock.Elapsed.TotalSeconds);
        };
        _bubble = bubble;
        bubble.Show();
        var (x, y, area) = _anchor();
        bubble.UpdateLayout();
        bubble.PlaceTipAt(x, y, area);

        int generation = _generation;
        if (!_voice.Enabled)
        {
            bubble.Start(_clock.Elapsed.TotalSeconds);
            return;
        }
        // La synthèse se fait hors du fil de l'interface, puis la voix et l'écriture démarrent ensemble.
        Task.Run(() => Babble.ToWav(plan, _voiceParams)).ContinueWith(t =>
        {
            if (generation != _generation || !ReferenceEquals(_bubble, bubble)) return;
            if (t.Status == TaskStatus.RanToCompletion) _voice.Play(t.Result);
            else if (t.Exception is { } ex) ErrorLog.Write(ex);
            bubble.Start(_clock.Elapsed.TotalSeconds);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }
}
