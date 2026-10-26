using SkiaSharp;
using Xunit;
using YPool.Client.Room;

namespace YPool.Client.Tests;

[Collection("windows")] // YahooFrame.WindowSystem is global
public class RoomAppletTests(ITestOutputHelper output)
{
    [Fact]
    public void StartsWithTheLoginPromptOverTheEmptyRoom()
    {
        using var host = new RoomTestHost();
        host.Applet.Start();
        Assert.True(host.Login.Open);
        Assert.Equal("Please sign in", host.Login.Message);
        Assert.Equal("Yahoo Pool - Room: Beginner Lounge", host.Applet.Frame.Title);
        using var room = host.Paint(host.Applet.Frame);
        Assert.Equal((1024, 768), (room.Width, room.Height));
        output.WriteLine(Rendering.SaveComparison(room, room, "room_start"));
        // The background is the ante colour and the Play Now button is at the top left, as in Java.
        Assert.Equal(new SKColor(0x99, 0x99, 0x66), room.GetPixel(45, 300));
    }

    [Fact]
    public void ClosingTheRoomWindowEndsTheProgram()
    {
        var exits = 0;
        ClientPlatform.Exit = () => exits++;

        try
        {
            using var host = new RoomTestHost();
            host.Applet.Start();
            // The window's close button (Java WINDOW_DESTROY on the applet's frame).
            host.Applet.Frame.OnCloseRequested();
            Assert.Equal(1, exits);
            Assert.True(host.Applet.Closed);
            // The host then closes everything; nothing runs twice.
            host.Applet.Close();
            host.Applet.Frame.OnCloseRequested();
            Assert.Equal(1, exits);
        }
        finally
        {
            ClientPlatform.Exit = null;
        }
    }

    [Fact]
    public void ExitGamesEndsTheProgram()
    {
        var exits = 0;
        ClientPlatform.Exit = () => exits++;

        try
        {
            using var host = new RoomTestHost();
            host.Applet.Start();
            host.Applet.Action(new YPool.Client.Awt.JEvent(host.Applet.ExitButton, YPool.Client.Awt.JEvent.ActionEvent, null), null);
            Assert.Equal(1, exits);
        }
        finally
        {
            ClientPlatform.Exit = null;
        }
    }
}
