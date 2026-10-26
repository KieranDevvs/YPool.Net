using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using YPool.Common.Protocol;
using YPool.Data;

namespace YPool.Server.Http;

/// <summary>
/// The plain-text account endpoints the game client calls to sign in, register and change its password. A
/// successful call returns the session token the client then presents to the game server. Responses are lines:
/// <c>OK</c> / <c>cookie=id=&lt;name&gt;</c> / <c>ycookie=&lt;token&gt;</c> [/ <c>message=…</c>], or
/// <c>ERROR</c> / <c>message=…</c>. The paths are <see cref="AccountRoutes"/> (<c>/applet/login</c> and so on); the
/// original Java applet works against them too when its <c>login_url</c>, <c>register_url</c> and
/// <c>change_password_url</c> parameters point at them.
/// </summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods($"/{AccountRoutes.Login}", ["GET", "POST"], Login).RequireCors(ServerHosting.CorsPolicy);
        endpoints.MapMethods($"/{AccountRoutes.Register}", ["GET", "POST"], Register).RequireCors(ServerHosting.CorsPolicy);
        endpoints.MapMethods($"/{AccountRoutes.ChangePassword}", ["GET", "POST"], ChangePassword).RequireCors(ServerHosting.CorsPolicy);

        return endpoints;
    }

    private static async Task<IResult> Login(HttpContext http, AccountService accounts)
    {
        var parameters = await ReadParametersAsync(http);
        var (result, ticket) = await accounts.LoginAsync(parameters.Get("username"), parameters.Get("password") ?? "", RemoteIp(http), http.RequestAborted);

        if (result == AccountResult.Ok)
        {
            return Ok(ticket!);
        }

        return Error(result switch
        {
            AccountResult.InvalidName => "Invalid user name",
            AccountResult.InvalidPassword => "Invalid password format",
            AccountResult.UnknownUser => "User does not exist",
            AccountResult.WrongPassword => "Incorrect password",
            AccountResult.ConfirmationPending => "Email confirmation pending",
            AccountResult.Disabled => "Login disabled",
            _ => "Internal server error",
        });
    }

    private static async Task<IResult> Register(HttpContext http, AccountService accounts)
    {
        var parameters = await ReadParametersAsync(http);
        var password = parameters.Get("password") ?? "";

        if (password != (parameters.Get("confirm_password") ?? ""))
        {
            return Error("Passwords do not match");
        }

        var (result, ticket) = await accounts.RegisterAsync(parameters.Get("username"), password, RemoteIp(http), http.RequestAborted);

        if (result == AccountResult.Ok)
        {
            return Ok(ticket!, "Account created");
        }

        return Error(result switch
        {
            AccountResult.InvalidName => "Invalid user name",
            AccountResult.InvalidPassword => "Invalid password format",
            AccountResult.NameTaken => "User name already taken",
            _ => "Internal server error",
        });
    }

    private static async Task<IResult> ChangePassword(HttpContext http, AccountService accounts)
    {
        var parameters = await ReadParametersAsync(http);
        var newPassword = parameters.Get("new_password") ?? "";

        if (newPassword != (parameters.Get("confirm_password") ?? ""))
        {
            return Error("Passwords do not match");
        }

        var (result, ticket) = await accounts.ChangePasswordAsync(parameters.Get("username"), parameters.Get("current_password") ?? "", newPassword,
            RemoteIp(http), http.RequestAborted);

        if (result == AccountResult.Ok)
        {
            return Ok(ticket!, "Password changed");
        }

        return Error(result switch
        {
            AccountResult.InvalidName => "Invalid user name",
            AccountResult.InvalidPassword => "Invalid password format",
            AccountResult.UnknownUser => "User does not exist",
            AccountResult.WrongPassword => "Current password is incorrect",
            AccountResult.ConfirmationPending => "Email confirmation pending",
            AccountResult.Disabled => "Login disabled",
            _ => "Internal server error",
        });
    }

    private sealed class Parameters(IFormCollection? form, IQueryCollection query)
    {
        public string? Get(string name) =>
            form is not null && form.TryGetValue(name, out var formValues) ? formValues.ToString()
            : query.TryGetValue(name, out var queryValues) ? queryValues.ToString() : null;
    }

    private static async Task<Parameters> ReadParametersAsync(HttpContext http)
    {
        var form = http.Request.HasFormContentType ? await http.Request.ReadFormAsync(http.RequestAborted) : null;
        return new Parameters(form, http.Request.Query);
    }

    private static string RemoteIp(HttpContext http)
    {
        var ip = http.Features.Get<IHttpConnectionFeature>()?.RemoteIpAddress ?? http.Connection.RemoteIpAddress;

        if (ip is null)
        {
            return "0.0.0.0";
        }

        return (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString();
    }

    private static IResult Ok(SessionTicket ticket, string? message = null)
    {
        var response = new StringBuilder("OK\r\n");
        response.Append("cookie=id=").Append(ticket.Name).Append("\r\n");
        response.Append("ycookie=").Append(ticket.SessionToken).Append("\r\n");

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
