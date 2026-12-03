using System;
using System.Collections.Generic;
using System.IO;

namespace YPool.Client.Audio;

/// <summary>
/// Plays the client's sounds by name (<c>"cue"</c>, <c>"pocket"</c>…): the WAV files in <c>Assets/Sounds</c>, bundled
/// with the client. Unknown sounds are ignored.
/// </summary>
public sealed class SoundPlayer(ISoundOutput output)
{
    private readonly Dictionary<string, SoundClip?> _clips = new(StringComparer.Ordinal);

    public void Play(string name)
    {
        if (!_clips.TryGetValue(name, out var clip))
        {
            _clips[name] = clip = Load(name);
        }

        if (clip is not null)
        {
            output.Play(name, clip);
        }
    }

    /// <summary>The bundled sound <paramref name="name"/>, or null when there is none.</summary>
    public static SoundClip? Load(string name)
    {
        using var stream = typeof(SoundPlayer).Assembly.GetManifestResourceStream($"YPool.Client.Assets.Sounds.{name}.wav");

        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        return WavDecoder.Decode(buffer.ToArray());
    }
}
