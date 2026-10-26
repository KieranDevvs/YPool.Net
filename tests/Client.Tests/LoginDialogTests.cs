using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Awt;
using YPool.Client.Room;
using YPool.Client.Toolkit;

namespace YPool.Client.Tests;

/// <summary>The sign-in dialog the room shows before connecting: a toolkit dialog over the room, styled like Game Options.</summary>
[Collection("windows")] // RoomTestHost sets YahooFrame.WindowSystem
public sealed class LoginDialogTests : IDisposable
{
    private readonly RoomTestHost _host = new();
    private readonly LoginDialog _dialog;
    private readonly List<(LoginMode Mode, string[] Fields)> _submitted = [];
    private int _cancelled;

    public LoginDialogTests()
    {
        // The real dialog, not the host's fake: the room opens it when it starts without a ticket.
        _host.Applet.LoginViewFactory = null;
        _host.Applet.Start();
        _dialog = _host.Applet.Container.Children.OfType<LoginDialog>().Single();

        // Recorded after the room's own handlers, which would start signing in.
        _dialog.Submitted += (mode, fields) => _submitted.Add((mode, fields));
        _dialog.Cancelled += () => _cancelled++;
    }

    public void Dispose() => _host.Dispose();

    [Fact]
    public void OpensOverTheRoomAsSignIn()
    {
        Assert.True(_dialog.IsShowing);
        Assert.Equal("Login", _dialog.Title);
        Assert.Equal(LoginMode.SignIn, _dialog.CurrentMode);
        Assert.True(_dialog.SignInChoice.IsChecked());
        Assert.Equal([true, true, false, false], _dialog.FieldsShown);
        Assert.Equal(["User Name", "Password"], _dialog.FieldLabels.Take(2));
        Assert.Equal("Enter Room", _dialog.PrimaryCaption);
    }

    [Fact]
    public void ChoicesSwitchTheForm()
    {
        Click(_dialog.RegisterChoice);

        Assert.Equal(LoginMode.Register, _dialog.CurrentMode);
        Assert.Equal([true, true, true, false], _dialog.FieldsShown);
        Assert.Equal("Confirm Password", _dialog.FieldLabels[2]);
        Assert.Equal("Create Account", _dialog.PrimaryCaption);

        Click(_dialog.ChangePasswordChoice);

        Assert.Equal(LoginMode.ChangePassword, _dialog.CurrentMode);
        Assert.Equal([true, true, true, true], _dialog.FieldsShown);
        Assert.Equal(["User Name", "Current Password", "New Password", "Confirm New Password"], _dialog.FieldLabels);
        Assert.Equal("Update Password", _dialog.PrimaryCaption);
        Assert.False(_dialog.SignInChoice.IsChecked());
        Assert.False(_dialog.RegisterChoice.IsChecked());
        Assert.True(_dialog.ChangePasswordChoice.IsChecked());
    }

    [Fact]
    public void PasswordsAreMasked()
    {
        Assert.Equal('\0', _dialog.Fields[0].EchoChar);
        Assert.Equal('*', _dialog.Fields[1].EchoChar);
        Assert.Equal('*', _dialog.Fields[2].EchoChar);
        Assert.Equal('\0', _dialog.Fields[3].EchoChar);

        _dialog.ShowChangePassword();

        Assert.Equal('*', _dialog.Fields[3].EchoChar);

        // Two passwords of the same length draw the same.
        _dialog.Fields[1].SetText("secret");
        var first = Pixels();
        _dialog.Fields[1].SetText("hunter");
        var second = Pixels();

        Assert.Equal(first, second);

        // A different user name doesn't (the check would pass on a blank screen otherwise).
        _dialog.Fields[0].SetText("someone");

        Assert.NotEqual(first, Pixels());
    }

    [Fact]
    public void PrimaryButtonSubmitsTheFields()
    {
        _dialog.Fields[0].SetText("alice");
        _dialog.Fields[1].SetText("secret");

        Click(_dialog.PrimaryButton);

        var (mode, fields) = Assert.Single(_submitted);
        Assert.Equal(LoginMode.SignIn, mode);
        Assert.Equal(["alice", "secret", "", ""], fields);
    }

    [Fact]
    public void EnterInAFieldSubmits()
    {
        _dialog.ShowRegister();
        _dialog.Fields[0].SetText("bob");

        _dialog.Fields[0].ProcessEvent(new JEvent(_dialog.Fields[0], 0, JEvent.KeyPress, 0, 0, JEvent.Enter, 0));

        Assert.Equal(LoginMode.Register, Assert.Single(_submitted).Mode);
    }

    [Fact]
    public void BusyDisablesSubmitting()
    {
        _dialog.SetBusy(true);
        Click(_dialog.PrimaryButton);

        Assert.Empty(_submitted);
        Assert.False(_dialog.PrimaryButton.IsEnabled);

        _dialog.SetBusy(false);
        Click(_dialog.PrimaryButton);

        Assert.Single(_submitted);
    }

    [Fact]
    public void CancelClosesTheDialog()
    {
        Click(_dialog.CancelButton);

        Assert.Equal(1, _cancelled);
        Assert.False(_dialog.IsShowing);
        Assert.DoesNotContain(_dialog, _host.Applet.Container.Children);
    }

    [Fact]
    public void MessageLineShowsTheRoomsMessages()
    {
        _dialog.SetMessage("Wrong password");

        Assert.Equal("Wrong password", _dialog.Message);

        _dialog.SetMessage(null);

        Assert.Equal("Please sign in", _dialog.Message);
    }

    private static void Click(YahooComponent component) => component.DoEvent(new JEvent(component, JEvent.ActionEvent, null));

    private byte[] Pixels()
    {
        using var bitmap = _host.Paint(_host.Applet.Frame);

        return bitmap.Bytes;
    }
}
