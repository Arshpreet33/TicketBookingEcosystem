using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TheatreAlpha.Api.Features;

public static class DevelopmentTokenEndpoint
{
    public static void MapDevelopmentTokenEndpoint(this WebApplication app)
    {
        app.MapPost("/dev/auth0/token", async (HttpContext context, IConfiguration configuration,
            IHttpClientFactory clients, ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var remote = context.Connection.RemoteIpAddress;
            var origin = context.Request.Headers.Origin.ToString();
            var expectedOrigin = $"{context.Request.Scheme}://{context.Request.Host}";
            if (remote is null || !IPAddress.IsLoopback(remote) || !context.Request.IsHttps ||
                !string.Equals(context.Request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(origin, expectedOrigin, StringComparison.OrdinalIgnoreCase))
                return Results.Forbid();

            var clientId = configuration["Auth0:ClientId"];
            var clientSecret = configuration["Auth0:ClientSecret"];
            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
                return Results.Problem("Configure Auth0:ClientId and Auth0:ClientSecret in local user secrets.", statusCode: 503);

            var authority = configuration["Auth0:Authority"]!;
            var audience = configuration["Auth0:Audience"]!;
            var tokenUrl = new Uri(new Uri(authority.TrimEnd('/') + "/"), "oauth/token");
            try
            {
                using var response = await clients.CreateClient("auth0-token").PostAsJsonAsync(tokenUrl, new
                {
                    client_id = clientId,
                    client_secret = clientSecret,
                    audience,
                    grant_type = "client_credentials"
                }, ct);
                if (!response.IsSuccessStatusCode)
                {
                    loggerFactory.CreateLogger("DevelopmentTokenEndpoint")
                        .LogWarning("Auth0 token request failed with HTTP {StatusCode}", (int)response.StatusCode);
                    return Results.Problem("Auth0 rejected the token request. Check the client credentials and API authorization.", statusCode: 502);
                }
                var token = await response.Content.ReadFromJsonAsync<Auth0TokenResponse>(ct);
                if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
                    return Results.Problem("Auth0 returned an invalid token response.", statusCode: 502);
                return Results.Ok(token);
            }
            catch (HttpRequestException ex)
            {
                loggerFactory.CreateLogger("DevelopmentTokenEndpoint").LogWarning(ex, "Unable to contact Auth0");
                return Results.Problem("Unable to contact Auth0.", statusCode: 502);
            }
            catch (JsonException)
            {
                return Results.Problem("Auth0 returned an invalid token response.", statusCode: 502);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                return Results.Problem("The Auth0 token request timed out.", statusCode: 504);
            }
        })
        .WithSummary("Get an Auth0 access token for local development")
        .WithDescription("Available only in development from HTTPS localhost. Copy access_token into the Authorize dialog.")
        .Produces<Auth0TokenResponse>()
        .Produces(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
        .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    }
}

public sealed record Auth0TokenResponse(
    [property: System.Text.Json.Serialization.JsonPropertyName("access_token")] string AccessToken,
    [property: System.Text.Json.Serialization.JsonPropertyName("token_type")] string TokenType,
    [property: System.Text.Json.Serialization.JsonPropertyName("expires_in")] int ExpiresIn);
