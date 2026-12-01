using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class VoiceMusicPlaybackPolicyTests
{
    [TestMethod]
    public void VoicePausesMusicAndRestoresOnlyWhenPreferenceRemainsEnabled()
    {
        var policy = new VoiceMusicPlaybackPolicy();
        Assert.IsFalse(policy.ShouldPlayMusic);
        Assert.IsTrue(policy.SetMusicEnabled(true));
        Assert.IsTrue(policy.ShouldPlayMusic);

        Assert.IsTrue(policy.SetVoicePlaybackActive(true));
        Assert.IsFalse(policy.ShouldPlayMusic);
        Assert.IsFalse(policy.SetVoicePlaybackActive(true));

        Assert.IsTrue(policy.SetVoicePlaybackActive(false));
        Assert.IsTrue(policy.ShouldPlayMusic);
    }

    [TestMethod]
    public void MusicPreferenceChangesDuringVoicePlaybackAreRespected()
    {
        var policy = new VoiceMusicPlaybackPolicy();
        policy.SetVoicePlaybackActive(true);
        Assert.IsFalse(policy.SetMusicEnabled(true));
        Assert.IsFalse(policy.ShouldPlayMusic);
        Assert.IsTrue(policy.SetVoicePlaybackActive(false));
        Assert.IsTrue(policy.ShouldPlayMusic);

        policy.SetVoicePlaybackActive(true);
        Assert.IsFalse(policy.SetMusicEnabled(false));
        Assert.IsFalse(policy.ShouldPlayMusic);
        Assert.IsFalse(policy.SetVoicePlaybackActive(false));
        Assert.IsFalse(policy.ShouldPlayMusic);
    }
}
