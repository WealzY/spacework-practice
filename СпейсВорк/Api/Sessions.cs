using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using SpaceWork.Core;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SpaceWork.Api;

internal sealed record LoginResult(string Token, DateTimeOffset ExpiresAt, User User);

/// <summary>Хранит активные сеансы до выхода, истечения срока или перезапуска сервера.</summary>
internal sealed class SessionTokens(IMemoryCache cache)
{
    public LoginResult Issue(Session session)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expiresAt = DateTimeOffset.UtcNow.AddHours(2);
        cache.Set(token, session, expiresAt);
        return new LoginResult(token, expiresAt, session.User);
    }

    public Session? Find(string token) => cache.Get<Session>(token);

    public void Revoke(string token) => cache.Remove(token);
}

internal sealed class SessionAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    SessionTokens tokens) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var session = tokens.Find(header[7..]);
        if (session is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Сеанс завершён или токен неверен."));
        }

        Context.Features.Set(session);
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.User.Id.ToString()),
            new Claim(ClaimTypes.Role, session.User.IsAdmin ? "admin" : "client")
        ], Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return base.HandleChallengeAsync(properties);
    }
}

/// <summary>Показывает в Swagger замок только для запросов с авторизацией.</summary>
internal sealed class ProtectedOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var auth = context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().ToList();
        if (auth.Count != 0)
        {
            operation.Responses?.TryAdd("401", new OpenApiResponse { Description = "Требуется вход" });
            if (auth.Any(a => a.Policy == "Admin"))
                operation.Responses?.TryAdd("403", new OpenApiResponse { Description = "Нужны права администратора" });
            operation.Security = [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
                }
            ];
        }
    }
}
