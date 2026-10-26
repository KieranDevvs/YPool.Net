using Xunit;

namespace YPool.Client.Core.Tests;

public class UiMessagesTests
{
    [Fact]
    public void LooksUpLocaleThenEnglishThenTheDefault()
    {
        var romanian = new YPool.Client.Core.Text.UiMessages("RO");
        Assert.Equal("Conectare la joc", romanian.Get("dialog_title", "x"));
        var us = new YPool.Client.Core.Text.UiMessages(null);
        Assert.Equal("fallback", us.Get("no_such_key", "fallback"));
        Assert.Contains("Beginner Lounge", us.Get("welcome_back_enter_room", "Welcome back. Enter {0}.", "Beginner Lounge"));
    }
}
