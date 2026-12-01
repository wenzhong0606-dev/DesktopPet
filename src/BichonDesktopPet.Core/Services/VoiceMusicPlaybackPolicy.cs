namespace BichonDesktopPet.Core.Services;

/// <summary>Pure policy for background music preference while voice playback is active.</summary>
public sealed class VoiceMusicPlaybackPolicy
{
    public bool MusicEnabled { get; private set; }
    public bool VoicePlaybackActive { get; private set; }
    public bool ShouldPlayMusic => MusicEnabled && !VoicePlaybackActive;

    public bool SetMusicEnabled(bool enabled)
    {
        var previous = ShouldPlayMusic;
        MusicEnabled = enabled;
        return previous != ShouldPlayMusic;
    }

    public bool SetVoicePlaybackActive(bool active)
    {
        var previous = ShouldPlayMusic;
        VoicePlaybackActive = active;
        return previous != ShouldPlayMusic;
    }
}
