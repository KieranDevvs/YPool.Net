using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using YPool.Client.Audio;

namespace YPool.Client.Browser;

/// <summary>Sounds through the page's Web Audio (each clip is handed over once, then played by its key).</summary>
internal sealed class WebAudioSoundOutput : ISoundOutput
{
    private readonly HashSet<string> _registered = [];

    public void Play(string key, SoundClip clip)
    {
        if (_registered.Add(key))
        {
            var bytes = new byte[clip.Samples.Length * 2];

            for (var i = 0; i < clip.Samples.Length; i++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), clip.Samples[i]);
            }

            BrowserInterop.RegisterSound(key, bytes, clip.SampleRate);
        }

        BrowserInterop.PlaySound(key);
    }
}
