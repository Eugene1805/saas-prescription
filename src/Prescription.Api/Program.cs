using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Prescription.Api.Endpoints;
using Prescription.Api.OpenApi;
using Prescription.Infrastructure;
using Prescription.Infrastructure.Persistence;
using Prescription.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

var httpPort = builder.Configuration.GetValue("Ports:Http", 8080);
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(httpPort, listen => listen.Protocols = HttpProtocols.Http1);
});

builder.Services.AddPrescriptionInfrastructure(builder.Configuration);

JwtSecurityTokenHandler.DefaultMapInboundClaims = false;

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtPublicKeyMaterial>((options, publicKeyMaterial) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = publicKeyMaterial.CreateTokenValidationParameters();
    });

builder.Services.AddAuthorization();
builder.Services.AddExceptionHandler<TenantDatabaseExceptionHandler>();
builder.Services.AddProblemDetails();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173", "http://localhost:4173", "http://127.0.0.1:4173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("VitalFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddPrescriptionOpenApi();

var app = builder.Build();

await InitializeDatabaseWithRetryAsync(app.Services, app.Environment.IsProduction(), app.Logger);

app.UseExceptionHandler();
app.UseCors("VitalFrontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapPrescriptionOpenApi();
app.MapHealthEndpoints();
app.MapPrescriptionEndpoints();

await app.RunAsync();

static async Task InitializeDatabaseWithRetryAsync(
    IServiceProvider services,
    bool isProduction,
    ILogger logger)
{
    const int maxAttempts = 10;
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            using var scope = services.CreateScope();
            var initializer = scope.ServiceProvider.GetRequiredService<PrescriptionDbInitializer>();
            await initializer.InitializeConfiguredTenantsAsync(isProduction);
            return;
        }
        catch (Exception ex) when (ex is not OperationCanceledException && attempt < maxAttempts)
        {
            logger.LogWarning(
                ex,
                "Base de datos aun no disponible al inicializar Prescription (intento {Attempt}/{MaxAttempts}).",
                attempt,
                maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}

public partial class Program;
