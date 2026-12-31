using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace YPool.Data;

/// <summary>
/// What a player who has forgotten their password gets back in with: twenty letters and digits, as many as a hundred random bits need. The database
/// has only its hash, and one quick hash is enough for something nobody can guess.
/// </summary>
public static class RecoveryCode
{
    /// <summary>Without I, L, O and U: nothing that is easily misread.</summary>
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private const int Length = 20;
    private const int GroupLength = 5;

    /// <summary>A new one, such as <c>7K2QF-0XW9D-M4T8R-PB6HE</c>.</summary>
    public static string Create() =>
        string.Join('-', RandomNumberGenerator.GetString(Alphabet, Length).Chunk(GroupLength).Select(group => new string(group)));

    public static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));

    /// <summary>It is the one with that hash, however it was typed.</summary>
    public static bool Verify(string? code, string? hash) =>
        !string.IsNullOrEmpty(code) && hash is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(code)), Encoding.ASCII.GetBytes(hash));

    /// <summary>Capitals or not, with or without the dashes, and an O or an I for what must have been a 0 or a 1.</summary>
    private static string Normalize(string code) =>
        new([.. code.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).Select(letter => letter switch
        {
            'O' => '0',
            'I' or 'L' => '1',
            _ => letter,
        })]);
}
