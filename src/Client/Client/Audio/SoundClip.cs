namespace YPool.Client.Audio;

/// <summary>A decoded sound: 16-bit mono samples at <see cref="SampleRate"/>.</summary>
public sealed record SoundClip(short[] Samples, int SampleRate);
