using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Prescription.IntegrationTests;

public sealed class HealthEndpointsTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public HealthEndpointsTests()
    {
        using var rsa = RSA.Create(2048);
        var publicPem = rsa.ExportSubjectPublicKeyInfoPem();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Jwt:Issuer", "saas-identity");
            builder.UseSetting("Jwt:Audience", "vital-saas");
            builder.UseSetting("Jwt:PublicKeyPem", publicPem);
            builder.UseSetting("SeedDemoData", "false");
            builder.UseSetting("OpenApi:Enabled", "false");
        });

        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task GetHealthLive_ReturnsOkWithProcessOnlyLivenessPayload()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await _client.GetAsync("/health/live", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;

        Assert.Equal("Healthy", root.GetProperty("status").GetString());
        Assert.Equal("saas-prescription", root.GetProperty("service").GetString());
        Assert.Equal("live", root.GetProperty("probe").GetString());
        Assert.Equal("process-only", root.GetProperty("scope").GetString());
    }

    [Fact]
    public async Task GetHealthReady_WhenNoTenantDatabasesConfigured_Returns503FailClosed()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await _client.GetAsync("/health/ready", ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = document.RootElement;

        Assert.Equal("Unhealthy", root.GetProperty("status").GetString());
        Assert.Equal("ready", root.GetProperty("probe").GetString());
        Assert.Equal("database", root.GetProperty("scope").GetString());
        Assert.Equal("NotConfigured", root.GetProperty("database").GetString());
    }

    [Fact]
    public async Task ProtectedPrescriptionsEndpoint_WithoutToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await _client.GetAsync("/v1/prescriptions", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/health/unknown")]
    [InlineData("/")]
    [InlineData("/weatherforecast")]
    [InlineData("/api/prescriptions")]
    public async Task GetUnmappedRoutes_ReturnNotFound(string path)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await _client.GetAsync(path, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
