using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using YPool.Client.Drawing;
using YPool.Client.Room;
using YPool.Client.Toolkit;
using YPool.Client.Toolkit.Input;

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
        Assert.True(_dialog.SignInChoice.IsChecked);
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
        Assert.False(_dialog.SignInChoice.IsChecked);
        Assert.False(_dialog.RegisterChoice.IsChecked);
        Assert.True(_dialog.ChangePasswordChoice.IsChecked);
    }

    /// <summary>Whoever sits down next must not be able to go in with Enter.</summary>
    [Fact]
    public void PasswordsDontOutliveTheDialog()
    {
        foreach (var field in _dialog.Fields)
        {
            field.SetText("typed");
        }

        _dialog.HideDialog();
        _dialog.Open();
        Assert.Equal(["typed", "", "", ""], _dialog.Fields.Select(field => field.GetText()));
    }

    [Fact]
    public void AForgottenPasswordNeedsTheRecoveryCodeWhichCanBeSeen()
    {
        _dialog.Fields[1].SetText("a password");
        Click(_dialog.ResetPasswordChoice);

        Assert.Equal(LoginMode.ResetPassword, _dialog.CurrentMode);
        Assert.Equal([true, true, true, true], _dialog.FieldsShown);
        Assert.Equal(["User Name", "Recovery Code", "New Password", "Confirm New Password"], _dialog.FieldLabels);
        Assert.Equal(['\0', '\0', '*', '*'], _dialog.Fields.Select(field => field.EchoChar));

        // What was typed where a password goes must not show.
        Assert.Equal("", _dialog.Fields[1].GetText());
        _dialog.Fields[1].SetText("CODE");
        Click(_dialog.SignInChoice);
        Assert.Equal(("", '*'), (_dialog.Fields[1].GetText(), _dialog.Fields[1].EchoChar));
    }

    [Fact]
    public void ANewRecoveryCodeIsShownUntilThePlayerGoesOn()
    {
        _dialog.Fields[0].SetText("alice");
        _dialog.ShowRecoveryCode("7K2QF-0XW9D-M4T8R-PB6HE");

        Assert.Equal([true, false, false, false], _dialog.FieldsShown);
        Assert.Equal(("7K2QF-0XW9D-M4T8R-PB6HE", "Recovery Code", "Continue"), (_dialog.Fields[0].GetText(), _dialog.FieldLabels[0], _dialog.PrimaryCaption));
        Assert.False(_dialog.SignInChoice.IsEnabled);

        Click(_dialog.PrimaryButton);
        Assert.Equal(LoginMode.RecoveryCode, Assert.Single(_submitted).Mode);

        _dialog.ShowSignIn();
        Assert.Equal(("alice", "User Name"), (_dialog.Fields[0].GetText(), _dialog.FieldLabels[0]));
        Assert.True(_dialog.SignInChoice.IsEnabled);
    }

    /// <summary>Its start was cut off: the box was narrower than the code.</summary>
    [Theory]
    [InlineData("7K2QF-0XW9D-M4T8R-PB6HE")]
    [InlineData("WWWWW-WWWWW-WWWWW-WWWWW")]
    public void AllOfARecoveryCodeIsSeen(string code) =>
        Assert.True(FontMetrics.For(YahooComponent.DefaultFont).StringWidth(code) <= _dialog.Fields[0].GetPreferredWidth() - 6);

    /// <summary>The message is one line, as wide as the dialog.</summary>
    [Theory]
    [InlineData("Incorrect user name or password")]
    [InlineData("Too many wrong passwords. Wait 60 minutes.")]
    [InlineData("Too many new accounts. Wait 60 minutes.")]
    [InlineData("The password needs 8 characters or more")]
    [InlineData("The password can have 128 characters at most")]
    [InlineData("The password was changed. Sign in again.")]
    [InlineData("Incorrect user name or recovery code")]
    [InlineData("Keep this for a forgotten password")]
    [InlineData("This isn't the server from last time")]
    public void WhatTheServerSaysFits(string message)
    {
        var metrics = _dialog.GetFontMetrics(new YPool.Client.Drawing.Font(YPool.Client.Drawing.Font.FontList[0], YPool.Client.Drawing.FontStyle.Bold, 12));
        Assert.InRange(metrics.StringWidth(message), 1, 276);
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

        _dialog.Fields[0].ProcessEvent(new KeyEvent(_dialog.Fields[0], 0, KeyEventKind.Press, KeyCode.Enter));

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

    private static void Click(YahooComponent component) => component.DoEvent(new ActionEvent(component));

    private byte[] Pixels()
    {
        using var bitmap = _host.Paint(_host.Applet.Frame);

        return bitmap.Bytes;
    }
}
