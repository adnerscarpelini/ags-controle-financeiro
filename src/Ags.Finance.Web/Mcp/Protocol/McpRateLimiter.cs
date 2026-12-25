using System.Collections.Concurrent;

namespace Ags.Finance.Web.Mcp.Protocol;

/// <summary>Limita a taxa de requisições por conexão MCP em janela deslizante de 1 minuto.</summary>
internal sealed class McpRateLimiter(McpOptions options, TimeProvider clock)
{
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _windows = new();

    public bool TryAcquire(Guid connectionId)
    {
        var limit = options.RequestsPerMinute;
        var now = clock.GetUtcNow();
        var cutoff = now - TimeSpan.FromMinutes(1);
        var queue = _windows.GetOrAdd(connectionId, _ => new Queue<DateTimeOffset>());

        lock (queue)
        {
            while (queue.Count > 0 && queue.Peek() <= cutoff)
            {
                queue.Dequeue();
            }

            if (queue.Count >= limit)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}
