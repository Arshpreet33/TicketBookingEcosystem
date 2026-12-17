using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TheatreAlpha.Api.Tests;

public class BookingEndpointTests : IClassFixture<AlphaApiFactory>
{
    private readonly HttpClient client;

    public BookingEndpointTests(AlphaApiFactory factory) => client = factory.CreateClient();

    [Fact]
    public async Task Bookings_require_authentication()
    {
        var response = await client.PostAsJsonAsync("/api/bookings", new { showtimeId = 1, seatIds = new[] { 1 } });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 1, 1 })]
    [InlineData(new[] { 0 })]
    public async Task Invalid_seat_lists_are_rejected(int[] seatIds)
    {
        client.DefaultRequestHeaders.Add("X-Test-Client", "test-client");
        var response = await client.PostAsJsonAsync("/api/bookings", new { showtimeId = 1, seatIds });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Booking_requires_a_client_identity()
    {
        client.DefaultRequestHeaders.Add("X-Test-Client", "without-client-id");
        var response = await client.PostAsJsonAsync("/api/bookings", new { showtimeId = 1, seatIds = new[] { 1 } });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=501")]
    [InlineData("?page=2147483647&pageSize=500")]
    [InlineData("?date=9999-12-31")]
    public async Task Invalid_pagination_is_rejected(string query)
    {
        client.DefaultRequestHeaders.Add("X-Test-Client", "test-client");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/showtimes" + query)).StatusCode);
    }
}

public class AlphaApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Theatre"] = "Host=localhost;Database=unused;Username=unused",
            ["Auth0:Authority"] = "https://example.invalid/",
            ["Auth0:Audience"] = "https://example.invalid/api"
        }));
        builder.ConfigureTestServices(services =>
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "test";
                options.DefaultChallengeScheme = "test";
                options.DefaultForbidScheme = "test";
            }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("test", _ => { }));
    }
}

public class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Client", out var value))
            return Task.FromResult(AuthenticateResult.NoResult());
        var claims = value == "without-client-id" ? Array.Empty<Claim>() : [new Claim("azp", value.ToString())];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, "test")));
    }
}
