using System;
namespace YPool.Server.Tests;

/// <summary>
/// The XOR keystream applied to every byte after the
/// handshake (<c>key *= 83; b ^= (byte)key</c>). Encrypting and decrypting are the same operation.
/// The keys are 0–255, so this is obfuscation, not security.
/// </summary>
internal sealed class LegacyKeystream
{
    private int _key;

    public LegacyKeystream(int key) => _key = key;

    public void Apply(Span<byte> data)
    {
        var key = _key;

        for (var i = 0; i < data.Length; i++)
        {
            key *= 83;
            data[i] ^= (byte)key;
        }

        _key = key;
    }
}
