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

    public AudioService()
    {
        _player.Volume = 0.25;
        _player.MediaEnded += OnMediaEnded;
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (!_enabled || _disposed) return;
        _player.Position = TimeSpan.Zero;
        _player.Play();
    }

    public bool IsAvailable => File.Exists(
        Path.Combine(AppContext.BaseDirectory, "Assets", "audio", "holiday-ambient.mp3"));

    public bool SetEnabled(bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!enabled)
        {
            _enabled = false;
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
        _player.Play();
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
