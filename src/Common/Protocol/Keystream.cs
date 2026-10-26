using System;
namespace YPool.Common.Protocol;

/// <summary>
/// Port of <c>common.yutils.Translater</c>: the XOR keystream applied to every byte after the
/// handshake (<c>key *= 83; b ^= (byte)key</c>). Encrypting and decrypting are the same operation.
/// The keys are 0–255, so this is obfuscation, not security.
/// </summary>
public sealed class Keystream
{
    private int _key;

    public Keystream(int key) => _key = key;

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
