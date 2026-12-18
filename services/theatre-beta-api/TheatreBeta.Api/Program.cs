using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using TheatreBeta.Api.Data;
using TheatreBeta.Api.Features;
using TheatreBeta.Api.Features.Auth;
using TheatreBeta.Api.Middleware;

var seedRequested = args.Length > 0 && args[0] == "--seed";
if (seedRequested && (args.Length != 2 || !DateOnly.TryParseExact(args[1], "yyyy-MM-dd", out _)))
    throw new ArgumentException("Specify a seed date as --seed yyyy-MM-dd.");

var builder = WebApplication.CreateBuilder(seedRequested ? [] : args);
builder.Services.AddDbContext<TheatreDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Theatre")));
builder.Services.AddScoped<IBookingService, BookingService>();

if (!seedRequested)
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    {
        var settings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
            ?? throw new InvalidOperationException("Configure JwtSettings.");
        var key = settings.GetSigningKey();
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidIssuer = settings.Issuer,
            ValidateAudience = true,
            ValidAudience = settings.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero
        };
    });
    builder.Services.AddAuthorization();
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<BadHttpRequestExceptionHandler>();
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

var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
    ?? throw new InvalidOperationException("Configure JwtSettings.");
if (string.IsNullOrWhiteSpace(jwtSettings.Issuer) || string.IsNullOrWhiteSpace(jwtSettings.Audience))
    throw new InvalidOperationException("Configure JwtSettings:Issuer and JwtSettings:Audience.");
CryptographicOperations.ZeroMemory(jwtSettings.GetSigningKey());
if (jwtSettings.ExpirationMinutes is < 1 or > 1440)
    throw new InvalidOperationException("JwtSettings:ExpirationMinutes must be between 1 and 1440.");

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUi(options =>
    {
        options.Path = "/swagger";
        options.DocumentPath = "/openapi/v1.json";
        options.DocExpansion = "list";
    });
    app.MapDevelopmentAuthEndpoints();
}

app.MapGroup("/api").RequireAuthorization().MapBookingEndpoints();
app.Run();

public partial class Program;
