using System.IO;
using System.Media;

namespace Colvert.App.Speech;

/// <summary>Joue le babillage de Colvert (un son à la fois).</summary>
public sealed class VoicePlayer : IDisposable
{
    private SoundPlayer? _player;
    private MemoryStream? _stream;

    public bool Enabled { get; set; } = true;

    public void Play(byte[] wav)
    {
        Stop();
        if (!Enabled || wav.Length <= 44) return;
        try
        {
            _stream = new MemoryStream(wav, writable: false);
            _player = new SoundPlayer(_stream);
            _player.Play();
        }
        catch (Exception e) when (e is InvalidOperationException or TimeoutException or IOException)
        {
            ErrorLog.Write(e);
        }
    }

    public void Stop()
    {
        try { _player?.Stop(); }
        catch (InvalidOperationException) { }
        _player?.Dispose();
        _player = null;
        _stream?.Dispose();
        _stream = null;
    }

    public void Dispose() => Stop();
}
