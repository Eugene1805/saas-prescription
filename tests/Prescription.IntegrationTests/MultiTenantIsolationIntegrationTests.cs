using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace Prescription.IntegrationTests;

public sealed class MultiTenantIsolationIntegrationTests(MultiPostgresFixture fixture)
    : IClassFixture<MultiPostgresFixture>
{
    [Fact]
    public async Task Prescriptions_ArePhysicallyIsolatedAcrossClinics_AndEnforceLifecycleAndIdempotency()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = fixture.CreateFactory();
        var client = factory.CreateDefaultClient();

        // 1. Sonda de readiness verifica conectividad con las 2 instancias PostgreSQL reales
        var readyResp = await client.GetAsync("/health/ready", ct);
        Assert.Equal(HttpStatusCode.OK, readyResp.StatusCode);
        using (var readyDoc = JsonDocument.Parse(await readyResp.Content.ReadAsStringAsync(ct)))
        {
            Assert.Equal("Connected", readyDoc.RootElement.GetProperty("database").GetString());
            Assert.Equal(2, readyDoc.RootElement.GetProperty("configuredTenants").GetInt32());
            Assert.Equal(2, readyDoc.RootElement.GetProperty("connectedTenants").GetInt32());
        }

        var specA1 = SignJwt(MultiPostgresFixture.SpecA1Id, MultiPostgresFixture.ClinicAId, "ESPECIALISTA", "Dra. Alfa Uno");
        var specA2 = SignJwt(MultiPostgresFixture.SpecA2Id, MultiPostgresFixture.ClinicAId, "ESPECIALISTA", "Dr. Alfa Dos");
        var adminA = SignJwt(MultiPostgresFixture.AdminAId, MultiPostgresFixture.ClinicAId, "ADMIN_CLINICA", "Admin Alfa");
        var auxA = SignJwt(MultiPostgresFixture.AuxAId, MultiPostgresFixture.ClinicAId, "AUXILIAR", "Aux Alfa");
        var superToken = SignJwt(MultiPostgresFixture.SuperAdminId, null, "SUPER_ADMIN", "Operador SaaS");
        var suspendedSpec = SignJwt(MultiPostgresFixture.SpecSuspendedId, MultiPostgresFixture.ClinicSuspendedId, "ESPECIALISTA", "Dr. Suspendido");
        var specB1 = SignJwt(MultiPostgresFixture.SpecB1Id, MultiPostgresFixture.ClinicBId, "ESPECIALISTA", "Dr. Beta Uno");

        // 2. Bloqueos transversales CU-10 y CU-15
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(client, "/v1/prescriptions", adminA, ct));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(client, "/v1/prescriptions", auxA, ct));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(client, "/v1/prescriptions", superToken, ct));
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(client, "/v1/prescriptions", suspendedSpec, ct));

        // 3. Dr. Alfa Dos sin permiso ni cedula crea borrador pero falla al emitir (403); borrador privado ajeno bloqueado
        using var draftA2Doc = await PostJsonAsync(
            client,
            "/v1/prescriptions",
            specA2,
            new
            {
                patientId = MultiPostgresFixture.PatAId,
                recordId = MultiPostgresFixture.RecAId,
                encounterId = MultiPostgresFixture.EncAId,
                items = new[]
                {
                    new { medication = "Ibuprofeno 400 mg", dose = "1 tab", frequency = "Cada 8 h", duration = "5 dias", notes = (string?)null },
                },
                generalInstructions = "Con alimentos.",
            },
            HttpStatusCode.Created,
            ct);
        var draftA2Id = draftA2Doc.RootElement.GetProperty("id").GetString()!;

        var issueDenied = await PostRawAsync(client, $"/v1/prescriptions/{draftA2Id}/issue", specA2, "{}", null, ct);
        Assert.Equal(HttpStatusCode.Forbidden, issueDenied.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await GetStatusAsync(client, $"/v1/prescriptions/{draftA2Id}", specA1, ct));

        // 4. Dra. Alfa Uno crea borrador, lo edita, lo emite y valida inmutabilidad post-emision
        using var draftA1Doc = await PostJsonAsync(
            client,
            "/v1/prescriptions",
            specA1,
            new
            {
                patientId = MultiPostgresFixture.PatAId,
                recordId = MultiPostgresFixture.RecAId,
                encounterId = MultiPostgresFixture.EncAId,
                items = Array.Empty<object>(),
                generalInstructions = string.Empty,
            },
            HttpStatusCode.Created,
            ct);
        var draftA1Id = draftA1Doc.RootElement.GetProperty("id").GetString()!;
        Assert.Equal("RX-2026-0002", draftA1Doc.RootElement.GetProperty("folio").GetString());

        using var updatedA1Doc = await PutJsonAsync(
            client,
            $"/v1/prescriptions/{draftA1Id}",
            specA1,
            new
            {
                items = new[]
                {
                    new { medication = "Enalapril 10 mg", dose = "1 tableta", frequency = "Cada 12 horas", duration = "30 dias", notes = "Control TA" },
                },
                generalInstructions = "Tomar con agua.",
            },
            HttpStatusCode.OK,
            ct);
        Assert.Single(updatedA1Doc.RootElement.GetProperty("items").EnumerateArray());

        using var issuedA1Doc = await PostJsonAsync(
            client,
            $"/v1/prescriptions/{draftA1Id}/issue",
            specA1,
            new { },
            HttpStatusCode.OK,
            ct);
        Assert.Equal("EMITIDA", issuedA1Doc.RootElement.GetProperty("status").GetString());
        Assert.Equal("CED-FICT-A1", issuedA1Doc.RootElement.GetProperty("authorLicenseCode").GetString());

        var editIssuedResp = await PutRawAsync(
            client,
            $"/v1/prescriptions/{draftA1Id}",
            specA1,
            "{\"items\":[{\"medication\":\"X\",\"dose\":\"1\",\"frequency\":\"1\",\"duration\":\"1\"}],\"generalInstructions\":\"No\"}",
            ct);
        Assert.Equal(HttpStatusCode.Conflict, editIssuedResp.StatusCode);

        // 5. Tratante A2 consulta HTML, pero no puede anular receta ajena
        var htmlIssued = await GetRawAsync(client, $"/v1/prescriptions/{draftA1Id}/html", specA2, ct);
        Assert.Equal(HttpStatusCode.OK, htmlIssued.StatusCode);
        Assert.Contains("Enalapril 10 mg", htmlIssued.Body, StringComparison.Ordinal);

        var nonAuthorCancel = await PostRawAsync(client, $"/v1/prescriptions/{draftA1Id}/cancel", specA2, "{\"reason\":\"No autor\"}", null, ct);
        Assert.Equal(HttpStatusCode.Forbidden, nonAuthorCancel.StatusCode);

        // 6. Anular y duplicar con Idempotency-Key + reintento deduplicado en PostgreSQL real
        var cancelDupResp1 = await PostRawAsync(
            client,
            $"/v1/prescriptions/{draftA1Id}/cancel-and-duplicate",
            specA1,
            "{\"reason\":\"Ajuste clinico con <script>seguro</script>\"}",
            "it-idem-key-001",
            ct);
        Assert.Equal(HttpStatusCode.OK, cancelDupResp1.StatusCode);
        using var dupJson1 = JsonDocument.Parse(cancelDupResp1.Body);
        Assert.False(dupJson1.RootElement.GetProperty("idempotentReplay").GetBoolean());
        Assert.Equal("ANULADA", dupJson1.RootElement.GetProperty("cancelledPrescription").GetProperty("status").GetString());
        var duplicatedId = dupJson1.RootElement.GetProperty("duplicatedDraft").GetProperty("id").GetString()!;
        Assert.Equal("BORRADOR", dupJson1.RootElement.GetProperty("duplicatedDraft").GetProperty("status").GetString());

        var cancelDupResp2 = await PostRawAsync(
            client,
            $"/v1/prescriptions/{draftA1Id}/cancel-and-duplicate",
            specA1,
            "{\"reason\":\"Ajuste clinico con <script>seguro</script>\"}",
            "it-idem-key-001",
            ct);
        Assert.Equal(HttpStatusCode.OK, cancelDupResp2.StatusCode);
        using var dupJson2 = JsonDocument.Parse(cancelDupResp2.Body);
        Assert.True(dupJson2.RootElement.GetProperty("idempotentReplay").GetBoolean());
        Assert.Equal(duplicatedId, dupJson2.RootElement.GetProperty("duplicatedDraft").GetProperty("id").GetString());

        var htmlCancelled = await GetRawAsync(client, $"/v1/prescriptions/{draftA1Id}/html", specA1, ct);
        Assert.Equal(HttpStatusCode.OK, htmlCancelled.StatusCode);
        Assert.Contains("RECETA ANULADA", htmlCancelled.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", htmlCancelled.Body, StringComparison.Ordinal);

        // 7. Clinica B permanece totalmente aislada y genera su propia secuencia RX-2026-0001
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync(client, $"/v1/prescriptions/{draftA1Id}", specB1, ct));

        using var createdB = await PostJsonAsync(
            client,
            "/v1/prescriptions",
            specB1,
            new
            {
                patientId = MultiPostgresFixture.PatBId,
                recordId = MultiPostgresFixture.RecBId,
                encounterId = MultiPostgresFixture.EncBId,
                items = new[]
                {
                    new { medication = "Metoprolol 50 mg", dose = "1 tab", frequency = "Cada 12 h", duration = "30 dias", notes = (string?)null },
                },
                generalInstructions = "Control beta.",
            },
            HttpStatusCode.Created,
            ct);
        Assert.Equal("RX-2026-0001", createdB.RootElement.GetProperty("folio").GetString());

        var countInA = await CountSqlAsync(
            fixture.TenantADbConnectionString,
            "SELECT COUNT(*) FROM prescription.prescriptions;");
        var countInB = await CountSqlAsync(
            fixture.TenantBDbConnectionString,
            "SELECT COUNT(*) FROM prescription.prescriptions;");

        Assert.Equal(3, countInA);
        Assert.Equal(1, countInB);
    }

    [Fact]
    public async Task UnconfiguredTenantDatabase_AndInvalidJwt_FailClosedCleanly()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = fixture.CreateFactory();
        var client = factory.CreateDefaultClient();

        var specUnconfigured = SignJwt(
            MultiPostgresFixture.SpecUnconfiguredId,
            MultiPostgresFixture.ClinicUnconfiguredId,
            "ESPECIALISTA",
            "Dr. Sin DB");
        var res = await GetStatusAsync(client, "/v1/prescriptions", specUnconfigured, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res);

        // HS256 legado rechazado (401)
        var hs256 = SignHs256(
            MultiPostgresFixture.SpecA1Id,
            MultiPostgresFixture.ClinicAId,
            "ESPECIALISTA",
            "LegacySymmetricSigningKeyMustBeRejectedByRs256Only!");
        Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(client, "/v1/prescriptions", hs256, ct));

        // Claims incompatibles IDENTITY-SEC-01 (401)
        var superWithTenant = SignJwt(MultiPostgresFixture.SuperAdminId, MultiPostgresFixture.ClinicAId, "SUPER_ADMIN", "Invalid Super");
        Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(client, "/v1/prescriptions", superWithTenant, ct));

        var clinicWithoutTenant = SignJwt(MultiPostgresFixture.SpecA1Id, null, "ESPECIALISTA", "Invalid Spec");
        Assert.Equal(HttpStatusCode.Unauthorized, await GetStatusAsync(client, "/v1/prescriptions", clinicWithoutTenant, ct));
    }

    private static string SignJwt(Guid accountId, Guid? tenantId, string role, string fullName)
    {
        using var rsa = RSA.Create();
        rsa.ImportFromPem(MultiPostgresFixture.JwtPrivateKeyPem);
        var creds = new SigningCredentials(
            new RsaSecurityKey(rsa.ExportParameters(true)),
            SecurityAlgorithms.RsaSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, accountId.ToString()),
            new("role", role),
            new("full_name", fullName),
        };
        if (tenantId is Guid tid)
        {
            claims.Add(new Claim("tenant_id", tid.ToString()));
        }

        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "saas-identity",
            audience: "vital-saas",
            claims: claims,
            notBefore: now.AddSeconds(-5),
            expires: now.AddMinutes(15),
            signingCredentials: creds));
    }

    private static string SignHs256(Guid accountId, Guid? tenantId, string role, string secret)
    {
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            SecurityAlgorithms.HmacSha256);
        var now = DateTime.UtcNow;
        var claims = new List<Claim>
        {
            new("sub", accountId.ToString()),
            new("role", role),
        };
        if (tenantId is Guid tid)
        {
            claims.Add(new Claim("tenant_id", tid.ToString()));
        }

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "saas-identity",
            audience: "vital-saas",
            claims: claims,
            notBefore: now.AddSeconds(-5),
            expires: now.AddMinutes(15),
            signingCredentials: creds));
    }

    private static async Task<JsonDocument> PostJsonAsync(
        HttpClient client,
        string url,
        string bearerToken,
        object body,
        HttpStatusCode expected,
        CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body);
        var result = await PostRawAsync(client, url, bearerToken, json, null, ct);
        Assert.True(result.StatusCode == expected, $"POST {url} returned {(int)result.StatusCode}: {result.Body}");
        return JsonDocument.Parse(result.Body);
    }

    private static async Task<JsonDocument> PutJsonAsync(
        HttpClient client,
        string url,
        string bearerToken,
        object body,
        HttpStatusCode expected,
        CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body);
        var result = await PutRawAsync(client, url, bearerToken, json, ct);
        Assert.True(result.StatusCode == expected, $"PUT {url} returned {(int)result.StatusCode}: {result.Body}");
        return JsonDocument.Parse(result.Body);
    }

    private static async Task<(HttpStatusCode StatusCode, string Body)> PostRawAsync(
        HttpClient client,
        string url,
        string bearerToken,
        string jsonBody,
        string? idempotencyKey,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            req.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        var resp = await client.SendAsync(req, ct);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync(ct));
    }

    private static async Task<(HttpStatusCode StatusCode, string Body)> PutRawAsync(
        HttpClient client,
        string url,
        string bearerToken,
        string jsonBody,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, url)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json"),
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        var resp = await client.SendAsync(req, ct);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync(ct));
    }

    private static async Task<(HttpStatusCode StatusCode, string Body)> GetRawAsync(
        HttpClient client,
        string url,
        string bearerToken,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        var resp = await client.SendAsync(req, ct);
        return (resp.StatusCode, await resp.Content.ReadAsStringAsync(ct));
    }

    private static async Task<HttpStatusCode> GetStatusAsync(
        HttpClient client,
        string url,
        string bearerToken,
        CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        var resp = await client.SendAsync(req, ct);
        return resp.StatusCode;
    }

    private static async Task<long> CountSqlAsync(string connectionString, string sql)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var scalar = await cmd.ExecuteScalarAsync();
        return Convert.ToInt64(scalar, System.Globalization.CultureInfo.InvariantCulture);
    }
}
