namespace YPool.Client.Audio;

/// <summary>Where sounds are played (OpenAL on desktop, Web Audio in a browser, nothing in tests).</summary>
public interface ISoundOutput
{
    /// <summary>Plays <paramref name="clip"/>; playing the same <paramref name="key"/> again restarts it (as the original's audio clips did).</summary>
    void Play(string key, SoundClip clip);
}
