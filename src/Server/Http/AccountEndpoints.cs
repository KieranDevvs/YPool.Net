using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using YPool.Common.Protocol;
using YPool.Data;

namespace YPool.Server.Http;

/// <summary>
/// The plain-text account endpoints the game client calls to sign in, register and change or reset its password. A
/// successful call returns the session token the client then presents to the game server. Responses are lines:
/// <c>OK</c> / <c>cookie=id=&lt;name&gt;</c> / <c>ycookie=&lt;token&gt;</c> [/ <c>recovery=&lt;code&gt;</c>] [/ <c>message=…</c>], or
/// <c>ERROR</c> / <c>message=…</c>. The paths are <see cref="AccountRoutes"/> (<c>/applet/login</c> and so on); the
/// original applet works against them too when its <c>login_url</c>, <c>register_url</c> and
/// <c>change_password_url</c> parameters point at them.
/// </summary>
public static class AccountEndpoints
{
    /// <summary>More than four names and passwords of the longest take.</summary>
    private const int MostBytes = 8 * 1024;

    private const string Busy = "The server is busy. Try again.";

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost($"/{AccountRoutes.Login}", Login).RequireCors(ServerHosting.CorsPolicy).WithMetadata(new RequestSizeLimitAttribute(MostBytes));
        endpoints.MapPost($"/{AccountRoutes.Register}", Register).RequireCors(ServerHosting.CorsPolicy).WithMetadata(new RequestSizeLimitAttribute(MostBytes));
        endpoints.MapPost($"/{AccountRoutes.ChangePassword}", ChangePassword).RequireCors(ServerHosting.CorsPolicy)
            .WithMetadata(new RequestSizeLimitAttribute(MostBytes));
        endpoints.MapPost($"/{AccountRoutes.ResetPassword}", ResetPassword).RequireCors(ServerHosting.CorsPolicy)
            .WithMetadata(new RequestSizeLimitAttribute(MostBytes));

        return endpoints;
    }

    private static async Task<IResult> Login(HttpContext http, AccountService accounts, AccountGuard guard)
    {
        if (await ReadFormAsync(http) is not { } form)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        var (refusal, ticket) = await WithPasswordAsync(http, guard, form["username"], (name, ip) =>
            accounts.LoginAsync(name, form["password"], ip, WantsCode(form), http.RequestAborted));

        return refusal ?? Ok(ticket!);
    }

    private static async Task<IResult> Register(HttpContext http, AccountService accounts, AccountGuard guard)
    {
        if (await ReadFormAsync(http) is not { } form)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        var address = AddressOf(http);
        WarnIfOpen(http, guard);

        if (form["password"].ToString() != form["confirm_password"].ToString())
        {
            return Error("Passwords do not match");
        }

        if (guard.WaitForNewAccount(address) is var wait && wait > TimeSpan.Zero)
        {
            return Error($"Too many new accounts. {WaitFor(wait)}");
        }

        using var turn = await guard.TakeTurnAsync(http.RequestAborted);

        if (turn is null)
        {
            return Error(Busy);
        }

        var (result, ticket) = await accounts.RegisterAsync(form["username"], form["password"], Text(address), WantsCode(form), http.RequestAborted);

        if (result != AccountResult.Ok)
        {
            return Error(Describe(result));
        }

        guard.CountNewAccount(address);

        return Ok(ticket!, "Account created");
    }

    private static async Task<IResult> ChangePassword(HttpContext http, AccountService accounts, AccountGuard guard, GameServerService game)
    {
        if (await ReadFormAsync(http) is not { } form)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        if (form["new_password"].ToString() != form["confirm_password"].ToString())
        {
            return Error("Passwords do not match");
        }

        var (refusal, ticket) = await WithPasswordAsync(http, guard, form["username"], (name, ip) =>
            accounts.ChangePasswordAsync(name, form["current_password"], form["new_password"], ip, WantsCode(form), http.RequestAborted));

        if (refusal is not null)
        {
            return refusal;
        }

        game.SignOutOthers(ticket!.Name, ticket.SessionToken);

        return Ok(ticket, "Password changed");
    }

    /// <summary>A recovery code is limited as a password is.</summary>
    private static async Task<IResult> ResetPassword(HttpContext http, AccountService accounts, AccountGuard guard, GameServerService game)
    {
        if (await ReadFormAsync(http) is not { } form)
        {
            return Results.StatusCode(StatusCodes.Status400BadRequest);
        }

        if (form["new_password"].ToString() != form["confirm_password"].ToString())
        {
            return Error("Passwords do not match");
        }

        var (refusal, ticket) = await WithPasswordAsync(http, guard, form["username"], (name, ip) =>
            accounts.ResetPasswordAsync(name, form["recovery_code"], form["new_password"], ip, WantsCode(form), http.RequestAborted));

        if (refusal is not null)
        {
            return refusal;
        }

        game.SignOutOthers(ticket!.Name, ticket.SessionToken);

        return Ok(ticket, "Password changed");
    }

    private static bool WantsCode(IFormCollection form) => form[AccountRoutes.WantsRecoveryCode] == "1";

    /// <summary>Does what takes an account's password, if there may be another try at it. Null and the ticket, or what to answer instead.</summary>
    private static async Task<(IResult? Refusal, SessionTicket? Ticket)> WithPasswordAsync(HttpContext http, AccountGuard guard, string? name,
        Func<string, string, Task<(AccountResult Result, SessionTicket? Ticket)>> action)
    {
        var address = AddressOf(http);
        WarnIfOpen(http, guard);
        name = name?.Trim();

        if (!AccountService.IsValidName(name))
        {
            return (Error(Describe(AccountResult.InvalidName)), null);
        }

        var (attempt, wait) = await guard.TryPasswordAsync(name!, address, http.RequestAborted);

        if (attempt is null)
        {
            return (Error($"Too many wrong passwords. {WaitFor(wait)}"), null);
        }

        using var counted = attempt;
        using var turn = await guard.TakeTurnAsync(http.RequestAborted);

        if (turn is null)
        {
            return (Error(Busy), null);
        }

        var (result, ticket) = await action(name!, Text(address));

        if (result == AccountResult.Ok)
        {
            attempt.WasRight();

            return (null, ticket);
        }

        if (result is AccountResult.WrongPassword or AccountResult.UnknownUser or AccountResult.WrongRecoveryCode)
        {
            attempt.WasWrong();
        }

        return (Error(Describe(result)), null);
    }

    /// <summary>What the player is told. Whether it was the name or the password that is wrong isn't said.</summary>
    private static string Describe(AccountResult result) => result switch
    {
        AccountResult.InvalidName => "Invalid user name",
        AccountResult.InvalidPassword => "Invalid password format",
        AccountResult.UnknownUser or AccountResult.WrongPassword => "Incorrect user name or password",
        AccountResult.WrongRecoveryCode => "Incorrect user name or recovery code",
        AccountResult.ConfirmationPending => "Email confirmation pending",
        AccountResult.Disabled => "Login disabled",
        AccountResult.NameTaken => "User name already taken",
        AccountResult.PasswordTooShort => $"The password needs {PasswordRules.MinLength} characters or more",
        AccountResult.PasswordTooLong => $"The password can have {PasswordRules.MaxLength} characters at most",
        AccountResult.PasswordTooEasy => "That password is too easy to guess",
        _ => "Internal server error",
    };

    private static string WaitFor(TimeSpan wait) =>
        Math.Ceiling(wait.TotalMinutes) is var minutes && minutes <= 1 ? "Wait a minute." : $"Wait {minutes} minutes.";

    /// <summary>
    /// The form that was sent, or null if it can't be read or is too long. Only what is in the request's body counts: an address, with a password in
    /// it, is written into logs and histories on its way.
    /// </summary>
    private static async Task<IFormCollection?> ReadFormAsync(HttpContext http)
    {
        if (!http.Request.HasFormContentType || http.Request.ContentLength > MostBytes)
        {
            return null;
        }

        try
        {
            return await http.Request.ReadFormAsync(http.RequestAborted);
        }
        catch (Exception exception) when (exception is BadHttpRequestException or InvalidDataException)
        {
            return null;
        }
    }

    private static void WarnIfOpen(HttpContext http, AccountGuard guard)
    {
        if (!http.Request.IsHttps)
        {
            guard.WarnOfOpenPassword(AddressOf(http));
        }
    }

    private static IPAddress? AddressOf(HttpContext http)
    {
        var address = http.Connection.RemoteIpAddress;

        return address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address;
    }

    private static string Text(IPAddress? address) => address?.ToString() ?? "0.0.0.0";

    private static IResult Ok(SessionTicket ticket, string? message = null)
    {
        var response = new StringBuilder("OK\r\n");
        response.Append("cookie=id=").Append(ticket.Name).Append("\r\n");
        response.Append("ycookie=").Append(ticket.SessionToken).Append("\r\n");

        if (ticket.RecoveryCode is { } code)
        {
            response.Append("recovery=").Append(code).Append("\r\n");
        }

        if (message is not null)
        {
            response.Append("message=").Append(message).Append("\r\n");
        }

        return Text(response.ToString());
    }

    private static IResult Error(string message) => Text($"ERROR\r\nmessage={message}\r\n");

    private static IResult Text(string body) => new NoCacheText(body);

    /// <summary>Plain text with the legacy no-cache headers.</summary>
    private sealed class NoCacheText(string body) : IResult
    {
        public Task ExecuteAsync(HttpContext http)
        {
            http.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            http.Response.Headers.Pragma = "no-cache";
            http.Response.Headers.Expires = "0";
            http.Response.ContentType = "text/plain; charset=utf-8";

            return http.Response.WriteAsync(body, Encoding.UTF8);
        }
    }
}
