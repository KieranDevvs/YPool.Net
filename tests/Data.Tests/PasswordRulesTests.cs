using Xunit;

namespace YPool.Data.Tests;

/// <summary>What a new password has to be.</summary>
public sealed class PasswordRulesTests
{
    [Theory]
    [InlineData("correct horse battery")]
    [InlineData("cue-tip-1")]
    [InlineData("vbnhgtrw")]
    [InlineData("monkey-93847261")]
    [InlineData("dragonfly boat")]
    [InlineData("\u043f\u0430\u0440\u043e\u043b\u044c-\u0438\u0432\u0430")]
    public void AGoodOneIsTaken(string password) => Assert.Equal(AccountResult.Ok, PasswordRules.Check(password, "alice"));

    [Theory]
    [InlineData(null, AccountResult.InvalidPassword)]
    [InlineData("", AccountResult.InvalidPassword)]
    [InlineData("k7#Qz2!", AccountResult.PasswordTooShort)]
    [InlineData("password", AccountResult.PasswordTooEasy)]
    [InlineData("Password1!", AccountResult.PasswordTooEasy)]
    [InlineData("12345678", AccountResult.PasswordTooEasy)]
    [InlineData("QWERTYUIOP", AccountResult.PasswordTooEasy)]
    [InlineData("football2026", AccountResult.PasswordTooEasy)]
    [InlineData("aaaaaaaaaaaa", AccountResult.PasswordTooEasy)]
    [InlineData("1a2b3c4d", AccountResult.PasswordTooEasy)]
    [InlineData("alicesmith", AccountResult.PasswordTooEasy)]
    [InlineData("AliceSmith99", AccountResult.PasswordTooEasy)]
    public void ABadOneIsNot(string? password, AccountResult why) => Assert.Equal(why, PasswordRules.Check(password, "AliceSmith"));

    [Fact]
    public void ALongOneHasAnEnd()
    {
        var phrase = string.Concat(System.Linq.Enumerable.Repeat("ab cd ef ", 20));
        Assert.Equal(AccountResult.Ok, PasswordRules.Check(phrase[..128], "alice"));
        Assert.Equal(AccountResult.PasswordTooLong, PasswordRules.Check(phrase[..129], "alice"));
    }
}
