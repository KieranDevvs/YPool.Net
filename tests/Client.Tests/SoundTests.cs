using System.Collections.Generic;
using Xunit;
using YPool.Client.Audio;

namespace YPool.Client.Tests;

public class SoundTests
{
    [Theory]
    [InlineData(0xff, 0)]
    [InlineData(0x7f, 0)]
    [InlineData(0x80, 32124)]
    [InlineData(0x00, -32124)]
    [InlineData(0xf0, 120)]
    [InlineData(0x70, -120)]
    public void MuLawMatchesG711(int code, int linear) => Assert.Equal(linear, AuDecoder.MuLawToLinear((byte)code));

    private sealed class Recorder : ISoundOutput
    {
        public List<(string Key, int Samples, int Rate)> Played { get; } = [];

        public void Play(string key, SoundClip clip) => Played.Add((key, clip.Samples.Length, clip.SampleRate));
    }

    [Fact]
    public void EveryShippedSoundDecodes()
    {
        var output = new Recorder();
        var player = new SoundPlayer(output);

        foreach (var soundPath in new[] { "common/beep.au", "pool/cue.au", "pool/ball.au", "pool/ball-soft.au", "pool/pocket.au", "pool/cushion.au", "pool/break-long.au" })
        {
            player.Play($"yog/resource/{soundPath}");
        }

        Assert.Equal(6, output.Played.Count); // break-long never shipped
        Assert.All(output.Played, sound => Assert.Equal(8000, sound.Rate));
        Assert.Equal(992, output.Played[0].Samples); // beep.au: 992 bytes of µ-law
    }
}
