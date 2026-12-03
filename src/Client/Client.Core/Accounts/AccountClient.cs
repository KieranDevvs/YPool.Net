using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using YPool.Client.Core.Room;
using YPool.Common.Protocol;

namespace YPool.Client.Core.Accounts;

/// <summary>
/// The account endpoints the client signs in with (the original applet's <c>login_url</c>, <c>register_url</c> and
/// <c>change_password_url</c> page parameters): form posts answered with <c>OK</c> / <c>cookie=…</c> / <c>ycookie=…</c>
/// lines. Works against the YPool server's account endpoints (<see cref="AccountRoutes"/>) and the original JSP pages.
/// </summary>
public sealed class AccountClient(HttpClient http, Uri loginUrl, Uri registerUrl, Uri changePasswordUrl)
{
    /// <summary>Endpoints under <paramref name="baseUrl"/> (e.g. <c>http://127.0.0.1:5080/</c>).</summary>
    public static AccountClient ForBase(HttpClient http, Uri baseUrl) => new(http,
        new Uri(baseUrl, AccountRoutes.Login), new Uri(baseUrl, AccountRoutes.Register), new Uri(baseUrl, AccountRoutes.ChangePassword));

    public Task<AccountResponse> LoginAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        username = username.Trim();

        if (username.Length == 0 || password.Length == 0)
        {
            return Task.FromResult(new AccountResponse(false, null, "Enter user name and password"));
        }

        return PostAsync(loginUrl, cancellationToken, ("username", username), ("password", password));
    }

    public Task<AccountResponse> RegisterAsync(string username, string password, string confirmPassword, CancellationToken cancellationToken = default)
    {
        username = username.Trim();

        if (username.Length == 0 || password.Length == 0 || confirmPassword.Length == 0)
        {
            return Task.FromResult(new AccountResponse(false, null, "Complete all registration fields"));
        }

        return PostAsync(registerUrl, cancellationToken, ("username", username), ("password", password), ("confirm_password", confirmPassword));
    }

    public Task<AccountResponse> ChangePasswordAsync(string username, string currentPassword, string newPassword,
        string confirmPassword, CancellationToken cancellationToken = default)
    {
        username = username.Trim();

        if (username.Length == 0 || currentPassword.Length == 0 || newPassword.Length == 0 || confirmPassword.Length == 0)
        {
            return Task.FromResult(new AccountResponse(false, null, "Complete all password fields"));
        }

        return PostAsync(changePasswordUrl, cancellationToken, ("username", username), ("current_password", currentPassword),
            ("new_password", newPassword), ("confirm_password", confirmPassword));
    }

    private async Task<AccountResponse> PostAsync(Uri url, CancellationToken cancellationToken, params (string Key, string Value)[] fields)
    {
        string body;

        try
        {
            using var content = new FormUrlEncodedContent(fields.Select(field => KeyValuePair.Create(field.Key, field.Value)));
            using var response = await http.PostAsync(url, content, cancellationToken);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return new AccountResponse(false, null, $"Request failed: {exception.Message}");
        }

        return Parse(body);
    }

    /// <summary>Parses the legacy plain-text reply.</summary>
    public static AccountResponse Parse(string body)
    {
        string? cookie = null;
        string? token = null;
        string? message = null;
        var error = false;

        foreach (var raw in body.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();

            if (line.StartsWith("cookie=", StringComparison.Ordinal))
            {
                cookie = line["cookie=".Length..];
            }
            else if (line.StartsWith("ycookie=", StringComparison.Ordinal))
            {
                token = line["ycookie=".Length..];
            }
            else if (line.StartsWith("message=", StringComparison.Ordinal))
            {
                message = line["message=".Length..];
            }
            else if (line.StartsWith("ERROR", StringComparison.Ordinal))
            {
                error = true;
            }
        }

        if (!error && cookie is not null && token is not null)
        {
            return new AccountResponse(true, new GameCredentials(cookie, token), message);
        }

        return new AccountResponse(false, null, message ?? (error ? "Invalid login" : "Request returned no data"));
    }
}
