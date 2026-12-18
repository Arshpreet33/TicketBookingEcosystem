using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi;
using TheatreAlpha.Api.Data;
using TheatreAlpha.Api.Features;
using Microsoft.EntityFrameworkCore;

var seedRequested = args.Length > 0 && args[0] == "--seed";
if (seedRequested && (args.Length != 2 || !DateOnly.TryParseExact(args[1], "yyyy-MM-dd", out _)))
    throw new ArgumentException("Specify a seed date as --seed yyyy-MM-dd.");

var builder = WebApplication.CreateBuilder(seedRequested ? [] : args);
builder.Services.AddDbContext<TheatreDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Theatre")));

if (!seedRequested)
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Auth0:Authority"];
        options.Audience = builder.Configuration["Auth0:Audience"];
        options.MapInboundClaims = false;
    });
    builder.Services.AddAuthorization();
    builder.Services.AddHttpClient("auth0-token").ConfigurePrimaryHttpMessageHandler(
        () => new HttpClientHandler { AllowAutoRedirect = false });
    builder.Services.AddOpenApi(options =>
    {
        options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" }
            };
            foreach (var (path, item) in document.Paths)
                if (path.StartsWith("/api/", StringComparison.Ordinal) && item.Operations is not null)
                    foreach (var operation in item.Operations.Values)
                        operation.Security = [new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                        }];
            return Task.CompletedTask;
        });
    });
}

var app = builder.Build();

if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("Theatre")))
    throw new InvalidOperationException("Configure ConnectionStrings:Theatre using user secrets or an environment variable.");

if (seedRequested)
{
    await using var scope = app.Services.CreateAsyncScope();
    await SeedData.SeedAsync(scope.ServiceProvider.GetRequiredService<TheatreDbContext>(),
        DateOnly.ParseExact(args[1], "yyyy-MM-dd"));
    return;
}

if (!Uri.TryCreate(builder.Configuration["Auth0:Authority"], UriKind.Absolute, out var authorityUri) ||
    authorityUri.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(builder.Configuration["Auth0:Audience"]))
    throw new InvalidOperationException("Configure an HTTPS Auth0:Authority and Auth0:Audience.");

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUi(options =>
    {
        options.Path = "/swagger";
        options.DocumentPath = "/openapi/v1.json";
    });
    app.MapDevelopmentTokenEndpoint();
}

var api = app.MapGroup("/api").RequireAuthorization();
api.MapTheatreEndpoints();
var theatres = api.MapGroup("/theatres/{theatreId:guid}");
theatres.MapShowtimeEndpoints();
theatres.MapBookingEndpoints();

app.Run();

public partial class Program;
