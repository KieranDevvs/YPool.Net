using System;
using System.Collections.Generic;
using Silk.NET.OpenAL;
using YPool.Client.Audio;

namespace YPool.Client.Desktop;

/// <summary>Plays sounds through OpenAL Soft (bundled for Windows, macOS and Linux). Silent if there is no device.</summary>
internal sealed unsafe class OpenAlSoundOutput : ISoundOutput, IDisposable
{
    private readonly ALContext? _alc;
    private readonly AL? _openAL;
    private readonly Device* _device;
    private readonly Context* _context;
    private readonly Dictionary<string, (uint Buffer, uint Source)> _sounds = new(StringComparer.Ordinal);

    public OpenAlSoundOutput()
    {
        try
        {
            _alc = ALContext.GetApi(soft: true);
            _openAL = AL.GetApi(soft: true);
            _device = _alc.OpenDevice("");

            if (_device == null)
            {
                return;
            }

            _context = _alc.CreateContext(_device, null);
            _alc.MakeContextCurrent(_context);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"sound disabled: {exception.Message}");
            _openAL = null;
        }
    }

    public bool Available => _openAL is not null && _device != null && _context != null;

    public void Play(string key, SoundClip clip)
    {
        if (!Available)
        {
            return;
        }

        if (!_sounds.TryGetValue(key, out var sound))
        {
            var buffer = _openAL!.GenBuffer();

            fixed (short* samples = clip.Samples)
            {
                _openAL.BufferData(buffer, BufferFormat.Mono16, samples, clip.Samples.Length * 2, clip.SampleRate);
            }

            var source = _openAL.GenSource();
            _openAL.SetSourceProperty(source, SourceInteger.Buffer, (int)buffer);
            _sounds[key] = sound = (buffer, source);
        }

        // Play from the start, even if it was still playing (as the original did).
        _openAL!.SourceStop(sound.Source);
        _openAL.SourcePlay(sound.Source);
    }

    public void Dispose()
    {
        if (!Available)
        {
            return;
        }

        foreach (var (buffer, source) in _sounds.Values)
        {
            _openAL!.DeleteSource(source);
            _openAL.DeleteBuffer(buffer);
        }

        _alc!.MakeContextCurrent(null);
        _alc.DestroyContext(_context);
        _alc.CloseDevice(_device);
    }
}
