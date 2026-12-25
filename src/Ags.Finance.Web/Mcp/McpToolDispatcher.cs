using System.Text.Json;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp;

/// <summary>Executa listagem e chamada de ferramentas MCP com revalidação de autorização e registro técnico separado.</summary>
internal sealed class McpToolDispatcher(
    McpToolCatalog catalog,
    IHttpContextAccessor httpContextAccessor,
    IServiceScopeFactory scopeFactory,
    McpRateLimiter rateLimiter,
    McpMaintenanceCoordinator maintenanceCoordinator,
    McpOptions options,
    TimeProvider clock)
{
    public const string UniformDeniedMessage = "Operação não autorizada ou indisponível para esta conexão.";

    public async ValueTask<ListToolsResult> ListToolsAsync(CancellationToken cancellationToken)
    {
        var connection = await GetValidatedConnectionAsync(cancellationToken);
        if (connection is null)
        {
            return new ListToolsResult { Tools = [] };
        }

        return new ListToolsResult
        {
            Tools = [.. catalog.GetAuthorizedProtocolTools(connection)],
        };
    }

    public async ValueTask<CallToolResult> CallToolAsync(CallToolRequestParams? parameters, CancellationToken cancellationToken)
    {
        var httpContext = httpContextAccessor.HttpContext;
        var connection = await GetValidatedConnectionAsync(cancellationToken);
        if (httpContext is null || connection is null)
        {
            return CreateErrorResult("unauthorized", UniformDeniedMessage);
        }

        var tool = catalog.FindAuthorizedTool(parameters?.Name, connection);
        if (tool is null)
        {
            return CreateErrorResult("access_denied", UniformDeniedMessage);
        }

        if (!rateLimiter.TryAcquire(connection.ExternalId))
        {
            return CreateErrorResult(
                "rate_limit_exceeded",
                $"Limite de {options.RequestsPerMinute} requisições por minuto excedido para esta conexão.",
                "Aguarde alguns segundos antes de continuar a consulta.");
        }

        IReadOnlyDictionary<string, JsonElement>? arguments = parameters?.Arguments is { } rawArgs
            ? new Dictionary<string, JsonElement>(rawArgs, StringComparer.Ordinal)
            : null;

        var executionContext = new McpToolExecutionContext(
            connection,
            arguments,
            httpContext.RequestServices);

        using var lease = maintenanceCoordinator.TryEnter(cancellationToken);
        if (lease is null)
        {
            return CreateErrorResult("service_unavailable", "Serviço temporariamente indisponível para manutenção.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(lease.Token);
        timeoutCts.CancelAfter(options.CallTimeout);

        CallToolResult result;
        try
        {
            result = await tool.ExecuteAsync(executionContext, timeoutCts.Token);
        }
        catch (McpReadOnlyUnavailableException)
        {
            return CreateErrorResult("read_only_unavailable", "A conexão de leitura financeira do MCP está indisponível.");
        }
        catch (OperationCanceledException) when (maintenanceCoordinator.IsSuspended)
        {
            return CreateErrorResult("service_unavailable", "Serviço temporariamente indisponível para manutenção.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CreateErrorResult(
                "timeout",
                $"A consulta excedeu o tempo limite de {(int)options.CallTimeout.TotalSeconds} segundos.",
                "Reduza o intervalo consultado ou o tamanho da página.");
        }

        // Revalida antes de devolver: se a conexão foi revogada ou alterada durante a consulta, descarta a resposta.
        var stillValid = await RevalidateConnectionAsync(connection, cancellationToken);
        if (stillValid is null || !stillValid.Permissions.Contains(tool.PermissionKey))
        {
            return CreateErrorResult("access_denied", UniformDeniedMessage);
        }

        if (result.IsError != true)
        {
            await RecordSuccessfulUseAsync(connection.ExternalId, cancellationToken);
        }

        return result;
    }

    private async Task<McpAuthenticatedConnection?> GetValidatedConnectionAsync(CancellationToken cancellationToken)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext?.Items.TryGetValue(McpAuthentication.ConnectionItemKey, out var value) != true
            || value is not McpAuthenticatedConnection initial)
        {
            return null;
        }

        return await RevalidateConnectionAsync(initial, cancellationToken);
    }

    private async Task<McpAuthenticatedConnection?> RevalidateConnectionAsync(
        McpAuthenticatedConnection connection,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var authenticator = scope.ServiceProvider.GetRequiredService<IMcpConnectionAuthenticator>();
        return await authenticator.RevalidateAsync(connection.ExternalId, connection.Version, cancellationToken);
    }

    private async Task RecordSuccessfulUseAsync(Guid connectionId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var recorder = scope.ServiceProvider.GetRequiredService<IMcpUsageRecorder>();
        await recorder.RecordSuccessfulUseAsync(connectionId, clock.GetUtcNow(), cancellationToken);
    }

    public static CallToolResult CreateErrorResult(string code, string message, string? hint = null)
    {
        var payload = hint is null
            ? JsonSerializer.Serialize(new { error = code, message })
            : JsonSerializer.Serialize(new { error = code, message, hint });

        return new CallToolResult
        {
            IsError = true,
            Content = [new TextContentBlock { Text = payload }],
        };
    }
}
