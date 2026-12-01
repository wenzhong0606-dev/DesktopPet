using System.IO;
using System.Windows.Media;
using BichonDesktopPet.Core.Services;

namespace BichonDesktopPet.App.Services;

/// <summary>
/// Optional local background audio. The feature remains unavailable until an authorized
/// audio file is added to assets/audio and copied beside the application.
/// </summary>
public sealed class AudioService : IDisposable
{
    private readonly MediaPlayer _player = new();

    private readonly VoiceMusicPlaybackPolicy _playbackPolicy = new();
    private bool _disposed;

    public AudioService()
    {
        _player.Volume = 0.25;
        _player.MediaEnded += OnMediaEnded;
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (!_playbackPolicy.ShouldPlayMusic || _disposed) return;
        _player.Position = TimeSpan.Zero;
        _player.Play();
    }

    public bool IsVoicePlaybackActive => _playbackPolicy.VoicePlaybackActive;

    public bool IsAvailable => File.Exists(
        Path.Combine(AppContext.BaseDirectory, "Assets", "audio", "holiday-ambient.mp3"));

    public void SetVoicePlaybackActive(bool active)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var shouldPlayChanged = _playbackPolicy.SetVoicePlaybackActive(active);
        if (!shouldPlayChanged) return;
        if (!_playbackPolicy.ShouldPlayMusic)
        {
            _player.Pause();
            return;
        }
        if (_player.NaturalDuration.HasTimeSpan && _player.Position >= _player.NaturalDuration.TimeSpan)
            _player.Position = TimeSpan.Zero;
        _player.Play();
    }

    public bool SetEnabled(bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!enabled)
        {
            _playbackPolicy.SetMusicEnabled(false);
            _player.Stop();
            _player.Close();
            return true;
        }

        var audioPath = Path.Combine(AppContext.BaseDirectory, "Assets", "audio", "holiday-ambient.mp3");
        if (!File.Exists(audioPath))
        {
            return false;
        }

        if (_playbackPolicy.MusicEnabled) return true;
        _player.Open(new Uri(audioPath));
        _playbackPolicy.SetMusicEnabled(true);
        if (_playbackPolicy.ShouldPlayMusic) _player.Play();
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _playbackPolicy.SetMusicEnabled(false);
        _playbackPolicy.SetVoicePlaybackActive(false);
        _player.MediaEnded -= OnMediaEnded;
        _player.Stop();
        _player.Close();
    }
}
