using System.IO;
using System.Windows.Media;

namespace BichonDesktopPet.App.Services;

/// <summary>
/// Optional local background audio. The feature remains unavailable until an authorized
/// audio file is added to assets/audio and copied beside the application.
/// </summary>
public sealed class AudioService : IDisposable
{
    private readonly MediaPlayer _player = new();

    private bool _enabled;
    private bool _disposed;
    private bool _voicePlaybackActive;
    private bool _musicWasPlayingBeforeVoice;

    public AudioService()
    {
        _player.Volume = 0.25;
        _player.MediaEnded += OnMediaEnded;
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (!_enabled || _disposed || _voicePlaybackActive) return;
        _player.Position = TimeSpan.Zero;
        _player.Play();
    }

    public bool IsVoicePlaybackActive => _voicePlaybackActive;

    public bool IsAvailable => File.Exists(
        Path.Combine(AppContext.BaseDirectory, "Assets", "audio", "holiday-ambient.mp3"));

    public void SetVoicePlaybackActive(bool active)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_voicePlaybackActive == active) return;
        _voicePlaybackActive = active;
        if (active)
        {
            _musicWasPlayingBeforeVoice = _enabled;
            if (_enabled) _player.Pause();
            return;
        }
        if (_musicWasPlayingBeforeVoice && _enabled)
        {
            if (_player.NaturalDuration.HasTimeSpan && _player.Position >= _player.NaturalDuration.TimeSpan)
                _player.Position = TimeSpan.Zero;
            _player.Play();
        }
        _musicWasPlayingBeforeVoice = false;
    }

    public bool SetEnabled(bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!enabled)
        {
            _enabled = false;
            _musicWasPlayingBeforeVoice = false;
            _player.Stop();
            _player.Close();
            return true;
        }

        var audioPath = Path.Combine(AppContext.BaseDirectory, "Assets", "audio", "holiday-ambient.mp3");
        if (!File.Exists(audioPath))
        {
            return false;
        }

        if (_enabled) return true;
        _player.Open(new Uri(audioPath));
        _enabled = true;
        if (_voicePlaybackActive) _musicWasPlayingBeforeVoice = true;
        else _player.Play();
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _enabled = false;
        _player.MediaEnded -= OnMediaEnded;
        _player.Stop();
        _player.Close();
    }
}
