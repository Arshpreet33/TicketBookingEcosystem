using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace TheatreBeta.Api.Features.Auth;

public static class AuthEndpoints
{
    public static void MapDevelopmentAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/token", (TokenRequest request, HttpContext context, IConfiguration configuration) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var origin = context.Request.Headers.Origin.ToString();
            if (context.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote) ||
                !context.Request.IsHttps ||
                !string.Equals(context.Request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrEmpty(origin) &&
                 !string.Equals(origin, $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase)))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            var clients = configuration.GetSection("ApiClients").Get<List<ApiClient>>() ?? [];
            if (clients.Count == 0 || clients.Any(c => string.IsNullOrWhiteSpace(c.ClientId) ||
                    c.ClientId.Length > 200 || string.IsNullOrWhiteSpace(c.ClientSecret)) ||
                clients.Select(c => c.ClientId).Distinct(StringComparer.Ordinal).Count() != clients.Count)
                return Results.Problem("Configure valid, unique ApiClients in local User Secrets.", statusCode: 503);
            var client = clients.SingleOrDefault(c => !string.IsNullOrWhiteSpace(c.ClientId) && c.ClientId == request.ClientId);
            if (client is null || string.IsNullOrEmpty(request.ClientSecret) ||
                !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(client.ClientSecret)),
                    SHA256.HashData(Encoding.UTF8.GetBytes(request.ClientSecret))))
                return Results.Unauthorized();

            var settings = configuration.GetSection("JwtSettings").Get<JwtSettings>()!;
            var now = DateTime.UtcNow;
            var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
                [new Claim(JwtRegisteredClaimNames.Sub, client.ClientId)],
                now, now.AddMinutes(settings.ExpirationMinutes),
                new SigningCredentials(new SymmetricSecurityKey(settings.GetSigningKey()), SecurityAlgorithms.HmacSha256));
            return Results.Ok(new TokenResponse(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", settings.ExpirationMinutes * 60));
        })
        .WithSummary("Issue a development-only machine client token")
        .WithDescription("HTTPS localhost only; configure ApiClients and the signing key in User Secrets.")
        .Produces<TokenResponse>()
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }
}

public sealed class ApiClient
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
}

/// <summary>Machine-client credentials for the development-only issuer.</summary>
public sealed record TokenRequest(string ClientId, string ClientSecret);

/// <summary>A short-lived JWT access token.</summary>
public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);
