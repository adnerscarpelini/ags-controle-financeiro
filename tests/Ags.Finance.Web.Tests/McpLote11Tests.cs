using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Tests.Support;
using Ags.Finance.Web.Backup;
using Ags.Finance.Web.Mcp.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ags.Finance.Web.Tests;

/// <summary>Teste básico de validação do Lote 11 (base MCP, auth, permissões, manutenção e leitura isolada).</summary>
public sealed class McpLote11Tests : IDisposable
{
    private readonly AppFactory _factory = new();

    [Fact]
    public async Task ConnectionLifecyclePermissionsConcurrencyAndRestoreInvalidationWork()
    {
        await _factory.CreateUserAsync();

        await using var scope = _factory.Services.CreateAsyncScope();
        var settings = scope.ServiceProvider.GetRequiredService<IMcpSettings>();
        var management = scope.ServiceProvider.GetRequiredService<IMcpConnectionManagement>();
        var authenticator = scope.ServiceProvider.GetRequiredService<IMcpConnectionAuthenticator>();
        var changePassword = scope.ServiceProvider.GetRequiredService<IChangePassword>();

        // Começa desligado por padrão (#181/#182).
        var initial = await settings.GetAsync();
        Assert.False(initial.IsEnabled);

        var blocked = await management.CreateAsync(new CreateMcpConnectionRequest(
            "Agente A",
            DateTimeOffset.UtcNow.AddDays(30),
            [McpPermissions.ResumoPeriodo]));
        Assert.False(blocked.Succeeded);

        // Ativa e valida rejeições atômicas (#181).
        await settings.SetEnabledAsync(true);

        var unknownPerm = await management.CreateAsync(new CreateMcpConnectionRequest(
            "Agente Inválido",
            DateTimeOffset.UtcNow.AddDays(30),
            ["permissao_inexistente"]));
        Assert.False(unknownPerm.Succeeded);

        var pastExpiry = await management.CreateAsync(new CreateMcpConnectionRequest(
            "Agente Expirado",
            DateTimeOffset.UtcNow.AddMinutes(-5),
            [McpPermissions.ResumoPeriodo]));
        Assert.False(pastExpiry.Succeeded);

        // Duas conexões com mesmo nome e escopos diferentes (#181/#193/#194).
        var conn1 = await management.CreateAsync(new CreateMcpConnectionRequest(
            "Terminal",
            DateTimeOffset.UtcNow.AddDays(90),
            [McpPermissions.ResumoPeriodo]));
        var conn2 = await management.CreateAsync(new CreateMcpConnectionRequest(
            "Terminal",
            DateTimeOffset.UtcNow.AddDays(90),
            [McpPermissions.Lancamentos]));

        Assert.True(conn1.Succeeded);
        Assert.True(conn2.Succeeded);
        Assert.NotEqual(conn1.Connection!.ExternalId, conn2.Connection!.ExternalId);

        var auth1 = await authenticator.AuthenticateAsync(conn1.PlainToken!);
        var auth2 = await authenticator.AuthenticateAsync(conn2.PlainToken!);
        Assert.NotNull(auth1);
        Assert.NotNull(auth2);
        Assert.Contains(McpPermissions.ResumoPeriodo, auth1.Permissions);
        Assert.DoesNotContain(McpPermissions.Lancamentos, auth1.Permissions);
        Assert.Contains(McpPermissions.Lancamentos, auth2.Permissions);

        // Edição e conflito otimista (#195).
        var updated = await management.UpdateAsync(new UpdateMcpConnectionRequest(
            conn1.Connection.ExternalId,
            conn1.Connection.Version,
            DateTimeOffset.UtcNow.AddDays(60),
            [McpPermissions.ResumoPeriodo, McpPermissions.TotaisPorCategoria]));
        Assert.True(updated.Succeeded);
        Assert.Equal(2, updated.Connection!.Version);

        var staleEdit = await management.UpdateAsync(new UpdateMcpConnectionRequest(
            conn1.Connection.ExternalId,
            1,
            DateTimeOffset.UtcNow.AddDays(60),
            [McpPermissions.ResumoPeriodo]));
        Assert.True(staleEdit.Conflict);

        // Revogação individual (#196).
        Assert.True(await management.RevokeAsync(conn1.Connection.ExternalId));
        Assert.Null(await authenticator.AuthenticateAsync(conn1.PlainToken!));
        Assert.NotNull(await authenticator.AuthenticateAsync(conn2.PlainToken!));

        // Troca de senha invalida credenciais anteriores (#181).
        var signIn = scope.ServiceProvider.GetRequiredService<ISignIn>();
        var signed = await signIn.ExecuteAsync(AppFactory.UserName, AppFactory.Password);
        await changePassword.ExecuteAsync(signed.User!.UserId, AppFactory.Password, "nova-senha-segura-456");
        Assert.Null(await authenticator.AuthenticateAsync(conn2.PlainToken!));

        // Nova conexão e invalidação pós-restore (#202).
        var conn3 = await management.CreateAsync(new CreateMcpConnectionRequest(
            "Pós-senha",
            DateTimeOffset.UtcNow.AddDays(30),
            [McpPermissions.ResumoPeriodo]));
        Assert.True(conn3.Succeeded);
        Assert.NotNull(await authenticator.AuthenticateAsync(conn3.PlainToken!));

        await settings.InvalidateAfterRestoreAsync();
        Assert.False((await settings.GetAsync()).IsEnabled);
        Assert.Null(await authenticator.AuthenticateAsync(conn3.PlainToken!));
    }

    [Fact]
    public async Task EndpointRejectsMissingTokenInvalidOriginCookieOnlyAndMaintenance()
    {
        await _factory.CreateUserAsync();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var settings = scope.ServiceProvider.GetRequiredService<IMcpSettings>();
            await settings.SetEnabledAsync(true);
        }

        using var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        // Sem token → 401 sem redirecionamento para login (#183).
        using var noToken = await client.PostAsync(
            "/mcp",
            new StringContent("{}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);

        // Origem inválida → 403 (#183).
        using var badOriginReq = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        badOriginReq.Headers.Add("Origin", "https://evil.example");
        using var badOriginRes = await client.SendAsync(badOriginReq);
        Assert.Equal(HttpStatusCode.Forbidden, badOriginRes.StatusCode);

        // Token MCP válido não acessa páginas do app (#183).
        string token;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var management = scope.ServiceProvider.GetRequiredService<IMcpConnectionManagement>();
            var created = await management.CreateAsync(new CreateMcpConnectionRequest(
                "Cliente HTTP",
                DateTimeOffset.UtcNow.AddDays(30),
                [McpPermissions.ResumoPeriodo]));
            token = created.PlainToken!;
        }

        using var webReq = new HttpRequestMessage(HttpMethod.Get, "/dashboard");
        webReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var webRes = await client.SendAsync(webReq);
        Assert.Equal(HttpStatusCode.Redirect, webRes.StatusCode);

        // Manutenção ativa → 503 JSON sem HTML (#201).
        var maintenance = _factory.Services.GetRequiredService<MaintenanceMode>();
        Assert.True(maintenance.TryEnter());
        try
        {
            using var maintReq = new HttpRequestMessage(HttpMethod.Post, "/mcp")
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json"),
            };
            maintReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var maintRes = await client.SendAsync(maintReq);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, maintRes.StatusCode);
            Assert.Equal("application/json", maintRes.Content.Headers.ContentType?.MediaType);
            var body = await maintRes.Content.ReadAsStringAsync();
            Assert.Contains("service_unavailable", body, StringComparison.Ordinal);
            Assert.DoesNotContain("<html", body, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            maintenance.Exit();
        }
    }

    [Fact]
    public async Task ReadOnlyRoleAllowsFinancialSelectAndBlocksWritesAndIdentity()
    {
        await using var db = await PostgresTestDatabase.CreateAsync();
        await db.ExecuteAsync("CREATE SCHEMA accounts; CREATE TABLE accounts.sample (id int primary key); INSERT INTO accounts.sample VALUES (1);");
        await db.ExecuteAsync("CREATE SCHEMA identity; CREATE TABLE identity.secret (id int primary key); INSERT INTO identity.secret VALUES (1);");

        await using var ro = await McpReadOnlyTestRole.CreateAsync(db.ConnectionString);
        await using var conn = new NpgsqlConnection(ro.ConnectionString);
        await conn.OpenAsync();

        await using (var selectCmd = new NpgsqlCommand("SELECT count(*) FROM accounts.sample", conn))
        {
            Assert.Equal(1L, Convert.ToInt64(await selectCmd.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture));
        }

        await using (var writeCmd = new NpgsqlCommand("INSERT INTO accounts.sample VALUES (2)", conn))
        {
            await Assert.ThrowsAsync<PostgresException>(() => writeCmd.ExecuteNonQueryAsync());
        }

        await using (var identityCmd = new NpgsqlCommand("SELECT count(*) FROM identity.secret", conn))
        {
            await Assert.ThrowsAsync<PostgresException>(() => identityCmd.ExecuteScalarAsync());
        }
    }

    [Fact]
    public void CursorAndInputValidationEnforceContractLimits()
    {
        var codec = new McpCursorCodec();
        var connId = Guid.CreateVersion7();
        var cursor = codec.Encode(connId, 1, "consultar_extrato", "filters-v1", 50);

        Assert.True(codec.TryDecode(cursor, connId, 1, "consultar_extrato", "filters-v1", out var offset));
        Assert.Equal(50, offset);
        Assert.False(codec.TryDecode(cursor, connId, 2, "consultar_extrato", "filters-v1", out _));
        Assert.False(codec.TryDecode(cursor, connId, 1, "consultar_extrato", "filters-v2", out _));

        var extraArgs = new Dictionary<string, JsonElement>
        {
            ["unknownField"] = JsonDocument.Parse("123").RootElement,
        };
        Assert.NotNull(McpInputValidator.RejectUnknownParameters(extraArgs, new HashSet<string> { "from", "to" }));

        var (rangeError, hint) = McpInputValidator.ValidateDateRange(new DateOnly(2025, 1, 1), new DateOnly(2026, 6, 1), 12);
        Assert.NotNull(rangeError);
        Assert.NotNull(hint);
    }

    public void Dispose()
    {
        _factory.Dispose();
    }
}
