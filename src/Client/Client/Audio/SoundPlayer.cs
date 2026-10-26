using System;
using System.Collections.Generic;
using System.IO;

namespace YPool.Client.Audio;

/// <summary>
/// Java <c>y.ycontrols.Sound</c>: plays the applet's sounds by their applet path
/// (<c>"yog/resource/pool/cue.au"</c>…), from the clips bundled with the client. Unknown sounds are ignored (two
/// break sounds the applet referred to never shipped).
/// </summary>
public sealed class SoundPlayer(ISoundOutput output)
{
    private readonly Dictionary<string, SoundClip?> _clips = new(StringComparer.Ordinal);

    public void Play(string path)
    {
        if (!_clips.TryGetValue(path, out var clip))
        {
            _clips[path] = clip = Load(path);
        }

        if (clip is not null)
        {
            output.Play(path, clip);
        }
    }

    /// <summary>The bundled clip for an applet path, or null.</summary>
    public static SoundClip? Load(string path)
    {
        var name = path[(path.LastIndexOf('/') + 1)..];
        using var stream = typeof(SoundPlayer).Assembly.GetManifestResourceStream($"YPool.Client.Assets.Sounds.{name}");

        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        return AuDecoder.Decode(buffer.ToArray());
    }
}
