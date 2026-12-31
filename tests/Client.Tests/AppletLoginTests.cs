using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;
using YPool.Client.Room;

namespace YPool.Client.Tests;

/// <summary>
/// The applet's sign-in, registration and password change: what it asks of the login dialog, what it posts to the
/// account endpoints, and that a successful sign-in really enters the room with the credentials it got back.
/// </summary>
[Collection("windows")]
public sealed class AppletLoginTests : IAsyncLifetime
{
    private const string Web = "http://accounts.test/";
    private const string SignedIn = "OK\ncookie=id=alice\nycookie=ta";

    private readonly FakeAccountServer _accounts = new();
    private readonly FakeLoginView _login = new();
    private LiveRoom _room = null!;

    public async ValueTask InitializeAsync() => _room = await LiveRoom.StartAsync(("alice", "ta"));

    public async ValueTask DisposeAsync() => await _room.DisposeAsync();

    /// <summary>An applet without credentials: it opens the login dialog (whose calls are then cleared).</summary>
    private RoomApplet Prompted(Dictionary<string, string>? parameters = null, string? name = null, string? token = null)
    {
        parameters ??= [];
        parameters.TryAdd("web_base", Web);
        var applet = _room.Start(name, token, _login, _accounts.CreateClient(), parameters);

        if (name is null)
        {
            Assert.True(_login.Open);
            _login.Calls.Clear();
        }

        return applet;
    }

    private void Settle(PumpedContext context) => _room.TickFor(context, 50);

    [Fact]
    public void StartingWithoutCredentialsOpensTheSignIn() => PumpedContext.Run(_ =>
    {
        _room.Start(null, null, _login, _accounts.CreateClient(), new Dictionary<string, string> { ["web_base"] = Web });

        Assert.Equal(["SetBusy False", "SetMessage Please sign in", "SetUsername ", "ShowSignIn", "Open"], _login.Calls);
    });

    [Theory]
    [InlineData("register", "ShowRegister")]
    [InlineData("REGISTER", "ShowRegister")]
    [InlineData("change_password", "ShowChangePassword")]
    [InlineData("other", "ShowSignIn")]
    public void AccountModeChoosesTheFirstPageOnly(string mode, string page) => PumpedContext.Run(context =>
    {
        _room.Start(null, null, _login, _accounts.CreateClient(), new Dictionary<string, string> { ["web_base"] = Web, ["account_mode"] = mode });
        Assert.Equal(["SetBusy False", "SetMessage Please sign in", "SetUsername ", page, "Open"], _login.Calls);

        // The next prompt (a failed sign-in) is the sign-in page again.
        _login.Calls.Clear();
        _login.Submit(LoginMode.SignIn, "alice", "nope");
        Settle(context);
        Assert.Contains("ShowSignIn", _login.Calls);
        Assert.DoesNotContain(page == "ShowSignIn" ? "ShowRegister" : page, _login.Calls);
    });

    [Fact]
    public void SigningInPostsTheTrimmedNameAndEntersTheRoomWithTheReturnedCredentials() => PumpedContext.Run(context =>
    {
        var applet = Prompted();
        _accounts.Reply = _ => Task.FromResult(SignedIn);

        _login.Submit(LoginMode.SignIn, "  alice ", "pw");
        _room.TickUntil(context, () => applet.MyId == "alice", "alice in the room");

        var (url, form) = Assert.Single(_accounts.Requests);
        Assert.Equal($"{Web}applet/login", url);
        Assert.Equal(new Dictionary<string, string> { ["username"] = "alice", ["password"] = "pw", ["recovery"] = "1" }, form);
        Assert.Equal(["SetBusy True", "SetMessage Signing in...", "SetBusy False", "ClearPasswords", "HideDialog"], _login.Calls);
        Assert.False(_login.Open);
    });

    [Theory]
    [InlineData("ERROR\nmessage=Incorrect password", "Incorrect password")]
    [InlineData("ERROR", "Invalid login")]
    [InlineData("OK\ncookie=id=alice", "Request returned no data")]
    public void AFailedSignInPromptsAgainWithTheReason(string reply, string message) => PumpedContext.Run(context =>
    {
        var applet = Prompted();
        _accounts.Reply = _ => Task.FromResult(reply);

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);

        Assert.Equal(["SetBusy True", "SetMessage Signing in...", "SetBusy False", $"SetMessage {message}", "SetUsername ", "ShowSignIn", "Open"],
            _login.Calls);
        Assert.Equal(3, applet.ConnectionState);
        Assert.Null(applet.MyId);
    });

    [Theory]
    [InlineData("", "pw")]
    [InlineData("   ", "pw")]
    [InlineData("alice", "")]
    public void SigningInWithoutANameOrPasswordAsksForThem(string name, string password) => PumpedContext.Run(context =>
    {
        Prompted();

        _login.Submit(LoginMode.SignIn, name, password);
        Settle(context);

        Assert.Empty(_accounts.Requests);
        Assert.Equal(["SetBusy False", "SetMessage Enter user name and password", "SetUsername ", "ShowSignIn", "Open"], _login.Calls);
    });

    [Fact]
    public void AnUnreachableAccountServerIsReported() => PumpedContext.Run(context =>
    {
        Prompted();
        _accounts.Reply = _ => throw new HttpRequestException("no route");

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);

        Assert.Equal("Request failed: no route", _login.Message);
        Assert.True(_login.Open);
    });

    [Fact]
    public void AnUnexpectedRequestErrorIsReported() => PumpedContext.Run(context =>
    {
        Prompted();
        _accounts.Reply = _ => throw new InvalidOperationException("boom");

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);

        Assert.Equal("Login request failed: boom", _login.Message);
        Assert.True(_login.Open);
    });

    [Fact]
    public void SubmittingAgainWhileARequestIsInProgressIsIgnored() => PumpedContext.Run(context =>
    {
        Prompted();
        var pending = new TaskCompletionSource<string>();
        _accounts.Reply = _ => pending.Task;

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        _login.Submit(LoginMode.SignIn, "alice", "pw");
        _login.Submit(LoginMode.Register, "alice", "pw", "pw");
        Settle(context);
        Assert.Single(_accounts.Requests);

        // Once the answer arrives, the dialog accepts a new submission.
        pending.SetResult("ERROR");
        Settle(context);
        _accounts.Reply = _ => Task.FromResult("ERROR");
        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);
        Assert.Equal(2, _accounts.Requests.Count);
    });

    [Fact]
    public void CancellingTheDialogAllowsANewSubmission() => PumpedContext.Run(context =>
    {
        Prompted();
        var pending = new TaskCompletionSource<string>();
        _accounts.Reply = _ => pending.Task;

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        _login.Cancel();
        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);

        Assert.Equal(2, _accounts.Requests.Count);
        pending.SetResult("ERROR");
        Settle(context);
    });

    [Fact]
    public void TheEndpointParametersOverrideTheWebBase() => PumpedContext.Run(context =>
    {
        Prompted(new Dictionary<string, string>
        {
            ["login_url"] = "http://legacy.test/applet_login.jsp",
            ["register_url"] = "http://legacy.test/applet_register.jsp",
            ["change_password_url"] = "http://legacy.test/applet_change.jsp",
        });

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);
        _login.Submit(LoginMode.Register, "alice", "pw", "pw");
        Settle(context);
        _login.Submit(LoginMode.ChangePassword, "alice", "pw", "new", "new");
        Settle(context);

        Assert.Equal(["http://legacy.test/applet_login.jsp", "http://legacy.test/applet_register.jsp", "http://legacy.test/applet_change.jsp"],
            _accounts.Requests.ConvertAll(request => request.Url));
    });

    [Fact]
    public void TheDefaultWebBaseIsTheLocalServer() => PumpedContext.Run(context =>
    {
        _room.Start(null, null, _login, _accounts.CreateClient());

        _login.Submit(LoginMode.SignIn, "alice", "pw");
        Settle(context);

        Assert.Equal("http://127.0.0.1:5080/applet/login", Assert.Single(_accounts.Requests).Url);
    });

    [Fact]
    public void RegisteringPostsTheFormAndEntersTheRoom() => PumpedContext.Run(context =>
    {
        var applet = Prompted();
        _accounts.Reply = _ => Task.FromResult(SignedIn);

        _login.Submit(LoginMode.Register, " alice ", "pw", "pw2");
        _room.TickUntil(context, () => applet.MyId == "alice", "alice in the room");

        var (url, form) = Assert.Single(_accounts.Requests);
        Assert.Equal($"{Web}applet/register", url);
        Assert.Equal(new Dictionary<string, string> { ["username"] = "alice", ["password"] = "pw", ["confirm_password"] = "pw2", ["recovery"] = "1" }, form);
        Assert.Equal(["SetBusy True", "ShowRegister", "SetMessage Creating account...", "SetBusy False", "ClearPasswords", "HideDialog"], _login.Calls);
    });

    [Fact]
    public void AFailedRegistrationStaysOnTheDialogWithTheReason() => PumpedContext.Run(context =>
    {
        var applet = Prompted();
        _accounts.Reply = _ => Task.FromResult("ERROR\nmessage=User name already taken");

        _login.Submit(LoginMode.Register, "alice", "pw", "pw");
        Settle(context);

        Assert.Equal(["SetBusy True", "ShowRegister", "SetMessage Creating account...", "SetBusy False", "SetMessage User name already taken"],
            _login.Calls);
        Assert.True(_login.Open);
        Assert.Equal(3, applet.ConnectionState);
    });

    [Theory]
    [InlineData("", "pw", "pw")]
    [InlineData("alice", "", "pw")]
    [InlineData("alice", "pw", "")]
    public void RegisteringNeedsEveryField(string name, string password, string confirm) => PumpedContext.Run(context =>
    {
        Prompted();

        _login.Submit(LoginMode.Register, name, password, confirm);
        Settle(context);

        Assert.Empty(_accounts.Requests);
        Assert.Equal(["ShowRegister", "SetMessage Complete all registration fields"], _login.Calls);
    });

    [Theory]
    [InlineData("OK\ncookie=id=alice\nycookie=t2", "Password changed. Sign in.")]
    [InlineData("OK\ncookie=id=alice\nycookie=t2\nmessage=Done", "Done")]
    public void AChangedPasswordReturnsToTheSignInWithoutEnteringTheRoom(string reply, string message) => PumpedContext.Run(context =>
    {
        var applet = Prompted();
        _accounts.Reply = _ => Task.FromResult(reply);

        _login.Submit(LoginMode.ChangePassword, " alice ", "old", "new", "new2");
        Settle(context);

        var (url, form) = Assert.Single(_accounts.Requests);
        Assert.Equal($"{Web}applet/change-password", url);
        Assert.Equal(new Dictionary<string, string>
        {
            ["username"] = "alice", ["current_password"] = "old", ["new_password"] = "new", ["confirm_password"] = "new2", ["recovery"] = "1",
        }, form);
        Assert.Equal(["SetBusy True", "ShowChangePassword", "SetMessage Updating password...", "SetBusy False", "ClearPasswords", "ShowSignIn", $"SetMessage {message}"],
            _login.Calls);
        Assert.True(_login.Open);
        Assert.Equal(3, applet.ConnectionState);
    });

    /// <summary>A new recovery code is shown once, and the player goes into the room when they have seen it.</summary>
    [Fact]
    public void AForgottenPasswordIsResetAndTheNewCodeShownBeforeTheRoom() => PumpedContext.Run(context =>
    {
        var applet = Prompted();
        _accounts.Reply = _ => Task.FromResult($"{SignedIn}\nrecovery=NEW-CODE");

        _login.Submit(LoginMode.ResetPassword, " alice ", "OLD-CODE", "new", "new");
        Settle(context);

        var (url, form) = Assert.Single(_accounts.Requests);
        Assert.Equal($"{Web}applet/reset-password", url);
        Assert.Equal(new Dictionary<string, string>
        {
            ["username"] = "alice", ["recovery_code"] = "OLD-CODE", ["new_password"] = "new", ["confirm_password"] = "new", ["recovery"] = "1",
        }, form);
        Assert.Equal(["SetBusy True", "ShowResetPassword", "SetMessage Updating password...", "SetBusy False", "ClearPasswords", "ShowRecoveryCode NEW-CODE",
            "SetMessage Keep this for a forgotten password"], _login.Calls);
        Assert.Null(applet.MyId);

        _login.Submit(LoginMode.RecoveryCode, "NEW-CODE", "", "", "");
        _room.TickUntil(context, () => applet.MyId == "alice", "alice in the room");
        Assert.False(_login.Open);
        Assert.Single(_accounts.Requests);
    });

    [Fact]
    public void AFailedPasswordChangeStaysOnTheDialogWithTheReason() => PumpedContext.Run(context =>
    {
        Prompted();
        _accounts.Reply = _ => Task.FromResult("ERROR\nmessage=Current password is incorrect");

        _login.Submit(LoginMode.ChangePassword, "alice", "old", "new", "new");
        Settle(context);

        Assert.Equal(["SetBusy True", "ShowChangePassword", "SetMessage Updating password...", "SetBusy False", "SetMessage Current password is incorrect"],
            _login.Calls);
    });

    [Theory]
    [InlineData("", "a", "b", "b")]
    [InlineData("alice", "", "b", "b")]
    [InlineData("alice", "a", "", "b")]
    [InlineData("alice", "a", "b", "")]
    public void ChangingThePasswordNeedsEveryField(string name, string current, string newPassword, string confirm) => PumpedContext.Run(context =>
    {
        Prompted();

        _login.Submit(LoginMode.ChangePassword, name, current, newPassword, confirm);
        Settle(context);

        Assert.Empty(_accounts.Requests);
        Assert.Equal(["ShowChangePassword", "SetMessage Complete all password fields"], _login.Calls);
    });

    [Fact]
    public void ARejectedSessionTokenPromptsForASignInThatThenEntersTheRoom() => PumpedContext.Run(context =>
    {
        // Credentials from the page, but the server doesn't accept the token.
        var applet = Prompted(name: "alice", token: "stale");
        _room.TickUntil(context, () => _login.Open, "the sign-in prompt");

        Assert.Equal(3, applet.ConnectionState);
        Assert.Null(applet.MyId);
        Assert.Equal(["SetBusy False", $"SetMessage {_login.Message}", "SetUsername ", "ShowSignIn", "Open"], _login.Calls);
        Assert.False(string.IsNullOrEmpty(_login.Message));

        // Signing in again gets a good token.
        _accounts.Reply = _ => Task.FromResult(SignedIn);
        _login.Submit(LoginMode.SignIn, "alice", "pw");
        _room.TickUntil(context, () => applet.MyId == "alice", "alice in the room");
    });
}
