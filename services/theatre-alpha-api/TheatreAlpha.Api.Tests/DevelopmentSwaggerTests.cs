using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TheatreAlpha.Api.Tests;

public class DevelopmentSwaggerTests
{
    private static WebApplicationFactory<Program> CreateFactory(string environment) =>
        new AlphaApiFactory().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth0:ClientId"] = "test-client",
                ["Auth0:ClientSecret"] = "test-secret"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddTransient<IStartupFilter, TestRemoteAddressFilter>();
                services.AddHttpClient("auth0-token").ConfigurePrimaryHttpMessageHandler(() => new TokenHandler());
            });
        });

    [Fact]
    public async Task Development_openapi_defines_bearer_and_documents_token_helper()
    {
        await using var factory = CreateFactory("Development");
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.True(root.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
        Assert.True(root.GetProperty("paths").TryGetProperty("/dev/auth0/token", out _));
        Assert.False(root.GetProperty("paths").GetProperty("/dev/auth0/token").GetProperty("post").TryGetProperty("security", out _));
        Assert.True(root.GetProperty("paths").GetProperty("/api/theatres").GetProperty("get").TryGetProperty("security", out _));
        Assert.True(root.GetProperty("paths").GetProperty("/api/theatres/{theatreId}/showtimes").GetProperty("get")
            .TryGetProperty("security", out _));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }

    [Fact]
    public async Task Token_helper_only_accepts_same_origin_https_localhost()
    {
        await using var factory = CreateFactory("Development");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var badOrigin = new HttpRequestMessage(HttpMethod.Post, "/dev/auth0/token");
        badOrigin.Headers.Add("Origin", "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(badOrigin)).StatusCode);

        using var missingOrigin = new HttpRequestMessage(HttpMethod.Post, "/dev/auth0/token");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(missingOrigin)).StatusCode);

        using var insecure = new HttpRequestMessage(HttpMethod.Post, "http://localhost/dev/auth0/token");
        insecure.Headers.Add("Origin", "http://localhost");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(insecure)).StatusCode);

        using var remote = new HttpRequestMessage(HttpMethod.Post, "/dev/auth0/token");
        remote.Headers.Add("Origin", "https://localhost");
        remote.Headers.Add("X-Test-Remote", "remote");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(remote)).StatusCode);

        using var good = new HttpRequestMessage(HttpMethod.Post, "/dev/auth0/token");
        good.Headers.Add("Origin", "https://localhost");
        using var response = await client.SendAsync(good);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("example-token", body.RootElement.GetProperty("access_token").GetString());
    }

    [Fact]
    public async Task Production_has_no_development_document_or_token_helper()
    {
        await using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/dev/auth0/token", null)).StatusCode);
    }

    private sealed class TokenHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"access_token\":\"example-token\",\"token_type\":\"Bearer\",\"expires_in\":3600}",
                    Encoding.UTF8, "application/json")
            });
    }

    private sealed class TestRemoteAddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.ContainsKey("X-Test-Remote")
                    ? IPAddress.Parse("192.0.2.1") : IPAddress.Loopback;
                await nextMiddleware(context);
            });
            next(app);
        };
    }
}
