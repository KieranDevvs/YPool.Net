using System;
using System.Collections.Frozen;
using System.Linq;

namespace YPool.Data;

/// <summary>
/// What a new password has to be. Its length is what makes it hard to guess, so there are no rules about capitals and digits; but it can't be one
/// of those that are tried first. Passwords from before these rules still work.
/// </summary>
public static class PasswordRules
{
    public const int MinLength = 8;

    /// <summary>Room for any pass phrase, and an end to what the server will work on.</summary>
    public const int MaxLength = 128;

    /// <summary>A password made of so few different characters is no better than a short one.</summary>
    private const int FewestDifferent = 4;

    /// <summary>So many digits or signs around a well-known word don't hide it.</summary>
    private const int MostAround = 4;

    /// <summary>Well-known words: as they are, or with a few digits or signs around them, they are among the first that are tried.</summary>
    private static readonly FrozenSet<string> Words = FrozenSet.ToFrozenSet(
    [
        "abcdef", "abcdefg", "abcdefgh", "abcdefghi", "abcdefghij", "access", "admin", "administrator", "amanda", "andrew", "angel", "ashley", "asdf",
        "asdfgh", "asdfghjk", "asdfghjkl", "azerty", "azertyuiop", "babygirl", "bailey", "baseball", "basketball", "batman", "billiards", "blink",
        "buster", "butterfly", "changeme", "charlie", "cheese", "chelsea", "chocolate", "computer", "cookie", "corvette", "cowboy", "daniel",
        "default", "diamond", "dolphin", "dragon", "eightball", "everton", "facebook", "family", "flower", "football", "forever", "freedom",
        "friends", "gfhjkm", "ginger", "google", "guest", "hannah", "harley", "hello", "helloworld", "hockey", "hunter", "iloveyou", "internet",
        "jennifer", "jessica", "jordan", "joshua", "justin", "killer", "letmein", "linkedin", "liverpool", "login", "london", "loveme", "lovely",
        "maggie", "master", "matrix", "matthew", "merlin", "michael", "michelle", "minecraft", "monkey", "monster", "mustang", "naruto", "nicole",
        "nineball", "ninja", "orange", "passw0rd", "passwd", "password", "passwort", "pepper", "player", "pokemon", "poolball", "pretty",
        "princess", "purple", "qazwsx", "qazwsxedc", "qwer", "qwerty", "qwertyui", "qwertyuiop", "qwertz", "rainbow", "ranger", "robert",
        "samantha", "samsung", "secret", "shadow", "silver", "snoopy", "soccer", "spiderman", "starwars", "summer", "sunflower", "sunshine",
        "superman", "superstar", "test", "testing", "thomas", "thunder", "tigger", "trustno", "unknown", "user", "welcome", "whatever", "william",
        "winner", "winter", "yahoo", "yankees", "ypool", "zxcvbn", "zxcvbnm",
    ]);

    /// <summary>Well-known ones that aren't a word with something around it.</summary>
    private static readonly FrozenSet<string> Others = FrozenSet.ToFrozenSet(
    [
        "0123456789", "01234567", "012345678", "0987654321", "09876543", "1029384756", "11223344", "1122334455", "112233445566", "12341234",
        "12344321", "12345678", "123456789", "1234567890", "12345678910", "123454321", "123123123", "123321123", "123412345", "135792468",
        "147258369", "159357456", "1a2b3c4d", "1a2b3c4d5e", "1q2w3e4r", "1q2w3e4r5t", "1q2w3e4r5t6y", "1qaz2wsx", "1qaz2wsx3edc", "20202020",
        "789456123", "87654321", "876543210", "987654321", "9876543210", "a1b2c3d4", "abc12345", "abcd1234", "asdf1234", "ncc1701d", "p@ssw0rd",
        "pa55word", "pa$$w0rd", "q1w2e3r4", "q1w2e3r4t5", "qwer1234", "zaq12wsx", "zaq1xsw2",
    ]);

    /// <summary><see cref="AccountResult.Ok"/>, or what is wrong with it.</summary>
    /// <param name="password">The new password.</param>
    /// <param name="name">Whose it is to be: it can't be the account's name.</param>
    public static AccountResult Check(string? password, string name) =>
        string.IsNullOrEmpty(password) ? AccountResult.InvalidPassword
        : password.Length < MinLength ? AccountResult.PasswordTooShort
        : password.Length > MaxLength ? AccountResult.PasswordTooLong
        : IsEasy(password.ToLowerInvariant(), name.ToLowerInvariant()) ? AccountResult.PasswordTooEasy
        : AccountResult.Ok;

    private static bool IsEasy(string password, string name)
    {
        if (password.Distinct().Count() < FewestDifferent || password == name || Others.Contains(password))
        {
            return true;
        }

        var start = 0;
        var end = password.Length;

        while (start < end && !char.IsLetter(password[start]))
        {
            start++;
        }

        while (end > start && !char.IsLetter(password[end - 1]))
        {
            end--;
        }

        var core = password[start..end];

        return password.Length - core.Length <= MostAround && (Words.Contains(core) || core == name);
    }
}
