using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using TheatreBeta.Api.Features;
using TheatreBeta.Api.Features.Auth;

namespace TheatreBeta.Api.Tests;

public class AuthenticationTests
{
    private const string Issuer = "beta-tests";
    private const string Audience = "beta-test-client";
    private const string TheatreId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private static readonly byte[] Key = Enumerable.Range(1, 32).Select(x => (byte)x).ToArray();

    private static WebApplicationFactory<Program> CreateFactory(string environment = "Development") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Theatre"] = "Server=localhost;Database=unused;Integrated Security=True;TrustServerCertificate=True",
                ["JwtSettings:Issuer"] = Issuer,
                ["JwtSettings:Audience"] = Audience,
                ["JwtSettings:SigningKey"] = Convert.ToBase64String(Key),
                ["JwtSettings:ExpirationMinutes"] = "30",
                ["ApiClients:0:ClientId"] = "test-client",
                ["ApiClients:0:ClientSecret"] = "test-client-secret"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddTransient<IStartupFilter, TestRemoteAddressFilter>();
                services.RemoveAll<IBookingService>();
                services.AddScoped<IBookingService, FakeBookingService>();
            });
        });

    [Fact]
    public async Task Development_swagger_exposes_routes_and_bearer_authentication()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.True(root.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
        Assert.True(root.GetProperty("paths").TryGetProperty("/auth/token", out _));
        Assert.True(root.GetProperty("paths").GetProperty("/api/screenings").GetProperty("get").TryGetProperty("security", out _));
        Assert.False(root.GetProperty("paths").GetProperty("/auth/token").GetProperty("post").TryGetProperty("security", out _));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }

    [Fact]
    public async Task Valid_client_can_obtain_token_and_call_api()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.PostAsJsonAsync("/auth/token", new TokenRequest("test-client", "test-client-secret"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/screenings?theatreId={TheatreId}")).StatusCode);
    }

    [Fact]
    public async Task Screening_response_includes_movie_and_screen_public_ids()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("/auth/token", new TokenRequest("test-client", "test-client-secret"));
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

        var screenings = await client.GetFromJsonAsync<JsonElement[]>($"/api/screenings?theatreId={TheatreId}");
        var screening = Assert.Single(screenings!);
        Assert.Equal("01ARZ3NDEKTSV4RRFFQ69G5FAW", screening.GetProperty("movieId").GetString());
        Assert.Equal("01ARZ3NDEKTSV4RRFFQ69G5FAX", screening.GetProperty("screenId").GetString());
        Assert.Equal("Film", screening.GetProperty("filmTitle").GetString());
        Assert.False(screening.TryGetProperty("id", out _));
    }

    [Theory]
    [InlineData("&page=0")]
    [InlineData("&pageSize=501")]
    [InlineData("&page=2147483647&pageSize=500")]
    [InlineData("&date=9999-12-31")]
    public async Task Invalid_pagination_is_rejected(string query)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("/auth/token", new TokenRequest("test-client", "test-client-secret"));
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/screenings?theatreId={TheatreId}" + query)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?theatreId=not-a-ulid")]
    public async Task Screening_list_requires_a_valid_theatre_ulid(string query)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("/auth/token", new TokenRequest("test-client", "test-client-secret"));
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/screenings" + query)).StatusCode);
    }

    [Fact]
    public async Task Incorrect_client_credentials_are_rejected()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/auth/token", new TokenRequest("test-client", "wrong"))).StatusCode);
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("expired")]
    public async Task Invalid_tokens_are_rejected(string fault)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var key = fault == "signature" ? Enumerable.Repeat((byte)42, 32).ToArray() : Key;
        var expiration = fault == "expired" ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddMinutes(5);
        var jwt = new JwtSecurityToken(fault == "issuer" ? "wrong" : Issuer, fault == "audience" ? "wrong" : Audience,
            [new Claim("sub", "test-client")], expires: expiration,
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/screenings")).StatusCode);
    }

    [Fact]
    public async Task Issuer_rejects_nonlocal_or_cross_origin_requests()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/token")
        {
            Content = JsonContent.Create(new TokenRequest("test-client", "test-client-secret"))
        };
        request.Headers.Add("Origin", "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
        using var remote = new HttpRequestMessage(HttpMethod.Post, "/auth/token")
        {
            Content = JsonContent.Create(new TokenRequest("test-client", "test-client-secret"))
        };
        remote.Headers.Add("X-Test-Remote", "remote");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(remote)).StatusCode);
    }

    [Fact]
    public async Task Issuer_and_swagger_do_not_exist_in_production()
    {
        await using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/auth/token", new TokenRequest("test-client", "test-client-secret"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/swagger/index.html")).StatusCode);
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

    private sealed class FakeBookingService : IBookingService
    {
        public Task<IReadOnlyList<TheatreResponse>> GetTheatresAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TheatreResponse>>([]);
        public Task<IReadOnlyList<ScreeningResponse>?> GetScreeningsAsync(
            string theatreId, DateOnly? date, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ScreeningResponse>?>([
                new ScreeningResponse(
                    "01ARZ3NDEKTSV4RRFFQ69G5FAY", "Film", 90, "Screen 1", DateTimeOffset.UnixEpoch,
                    "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAX")
            ]);
        public Task<IReadOnlyList<SeatResponse>?> GetAvailabilityAsync(string theatreId, string screeningId, CancellationToken ct) =>
            throw new NotImplementedException();
        public Task<CreateOrderResult> CreateOrderAsync(string theatreId, string screeningId, string[] seatIds, string clientId, CancellationToken ct) =>
            throw new NotImplementedException();
        public Task<OrderResponse?> GetOrderAsync(string theatreId, string id, string clientId, CancellationToken ct) =>
            throw new NotImplementedException();
    }
}
