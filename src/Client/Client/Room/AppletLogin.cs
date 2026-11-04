using System;
using System.Net.Http;
using System.Threading.Tasks;
using YPool.Client.Core.Accounts;
using YPool.Common.Protocol;

namespace YPool.Client.Room;

/// <summary>
/// The applet's sign-in (Java <c>AbstractYahooGamesApplet</c>'s login): the login dialog, and its sign-in, registration
/// and password change requests to the account endpoints (<c>login_url</c>, <c>register_url</c>,
/// <c>change_password_url</c>, or under <c>web_base</c>). One request at a time; replies are handled on the UI
/// thread. A successful sign-in or registration hands the credentials to the applet, which enters the room.
/// </summary>
internal sealed class AppletLogin(IAppletLoginHost host, HttpClient http)
{
    private ILoginView? _dialog;
    private bool _requestInProgress;
    private string? _errorMessage;

    /// <summary>Creates the login dialog (intl code, room); null for the applet's own (<see cref="IAppletLoginHost.CreateLoginDialog"/>).</summary>
    public Func<string, string?, ILoginView>? ViewFactory { get; set; }

    /// <summary>Which page the first prompt shows (<c>register</c>, <c>change_password</c>; otherwise sign in).</summary>
    public string? AccountMode { get; set; }

    /// <summary>The prompt when the applet starts without credentials.</summary>
    public void PromptAtStart() => Prompt(_errorMessage ?? "Please sign in");

    public void Prompt(string? message)
    {
        _errorMessage = message;

        if (_dialog is null)
        {
            _dialog = ViewFactory?.Invoke(host.InternationalCode, host.GetParameter("room")) ?? host.CreateLoginDialog();
            _dialog.Submitted += OnSubmitted;
            _dialog.Cancelled += () => _requestInProgress = false;
        }

        _dialog.SetBusy(false);
        _dialog.SetMessage(message ?? host.UiText("please_sign_in", "Please sign in"));
        _dialog.SetUsername(host.CookieName);

        if ("register".Equals(AccountMode, StringComparison.OrdinalIgnoreCase))
        {
            _dialog.ShowRegister();
        }
        else if ("change_password".Equals(AccountMode, StringComparison.OrdinalIgnoreCase))
        {
            _dialog.ShowChangePassword();
        }
        else
        {
            _dialog.ShowSignIn();
        }

        AccountMode = null;
        _dialog.Open();
    }

    /// <summary>The game server refused the credentials (Java's <c>AuthenticationFailed</c>): prompt again.</summary>
    public void OnAuthenticationFailed(string message)
    {
        _errorMessage = message;
        _dialog?.SetBusy(false);
        Prompt(message);
    }

    public void Hide() => _dialog?.HideDialog();

    private AccountClient Accounts
    {
        get
        {
            var web = host.GetParameter("web_base") ?? "http://127.0.0.1:5080/";

            Uri Url(string parameterName, string endpoint) =>
                host.GetParameter(parameterName) is { Length: > 0 } url ? new Uri(url) : new Uri(new Uri(web), endpoint);

            return new AccountClient(http, Url("login_url", AccountRoutes.Login), Url("register_url", AccountRoutes.Register),
                Url("change_password_url", AccountRoutes.ChangePassword));
        }
    }

    private void OnSubmitted(LoginMode mode, string[] fields)
    {
        if (_requestInProgress)
        {
            return;
        }

        switch (mode)
        {
            case LoginMode.SignIn:
                SignIn(fields[0], fields[1]);
                break;
            case LoginMode.Register:
                Register(fields[0], fields[1], fields[2]);
                break;
            default:
                ChangePassword(fields[0], fields[1], fields[2], fields[3]);
                break;
        }
    }

    public void SignIn(string username, string password)
    {
        username = username.Trim();

        if (username.Length == 0 || password.Length == 0)
        {
            Prompt(host.UiText("enter_user_name_and_password", "Enter user name and password"));
            return;
        }

        _requestInProgress = true;
        _errorMessage = null;
        _dialog?.SetBusy(true);
        _dialog?.SetMessage(host.UiText("signing_in", "Signing in..."));
        _ = RunRequest(Accounts.LoginAsync(username, password), response =>
        {
            if (response.Success)
            {
                ProcessCredentialResponse(response, connectOnSuccess: true);
            }
            else
            {
                Prompt(response.Message ?? host.UiText("invalid_login", "Invalid login"));
            }
        });
    }

    public void Register(string username, string password, string confirm)
    {
        username = username.Trim();

        if (username.Length == 0 || password.Length == 0 || confirm.Length == 0)
        {
            _dialog?.ShowRegister();
            _dialog?.SetMessage(host.UiText("complete_registration_fields", "Complete all registration fields"));

            return;
        }

        _requestInProgress = true;
        _dialog?.SetBusy(true);
        _dialog?.ShowRegister();
        _dialog?.SetMessage(host.UiText("creating_account", "Creating account..."));
        _ = RunRequest(Accounts.RegisterAsync(username, password, confirm), response => ProcessCredentialResponse(response, true));
    }

    public void ChangePassword(string username, string current, string newPassword, string confirm)
    {
        username = username.Trim();

        if (username.Length == 0 || current.Length == 0 || newPassword.Length == 0 || confirm.Length == 0)
        {
            _dialog?.ShowChangePassword();
            _dialog?.SetMessage(host.UiText("complete_password_fields", "Complete all password fields"));

            return;
        }

        _requestInProgress = true;
        _dialog?.SetBusy(true);
        _dialog?.ShowChangePassword();
        _dialog?.SetMessage(host.UiText("updating_password", "Updating password..."));
        _ = RunRequest(Accounts.ChangePasswordAsync(username, current, newPassword, confirm), response => ProcessCredentialResponse(response, false));
    }

    /// <summary>Runs an account request and handles the reply on the UI thread (Java's UrlProcessQueue → process(5)).</summary>
    private async Task RunRequest(Task<AccountResponse> request, Action<AccountResponse> handle)
    {
        AccountResponse response;

        try
        {
            response = await request;
        }
        catch (Exception exception)
        {
            response = new AccountResponse(false, null, host.UiText("login_request_failed", "Login request failed: {0}", exception.Message));
        }

        _requestInProgress = false;
        handle(response);
    }

    /// <summary>Java <c>processSuccessfulCredentialResponse</c>.</summary>
    private void ProcessCredentialResponse(AccountResponse response, bool connectOnSuccess)
    {
        if (response.Success)
        {
            host.UseCredentials(response.Credentials!);
            _errorMessage = null;
            _dialog?.SetBusy(false);

            if (connectOnSuccess)
            {
                _dialog?.HideDialog();
                host.ConnectToServer();
            }
            else
            {
                _dialog?.ShowSignIn();
                _dialog?.SetMessage(response.Message ?? host.UiText("password_changed_sign_in", "Password changed. Sign in."));
            }

            return;
        }

        _dialog?.SetBusy(false);
        _dialog?.SetMessage(response.Message ?? host.UiText("request_failed", "Request failed"));
    }
}
