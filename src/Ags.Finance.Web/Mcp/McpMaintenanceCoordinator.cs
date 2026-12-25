namespace Ags.Finance.Web.Mcp;

/// <summary>Coordena consultas MCP em andamento com o modo de manutenção exclusiva e libera o pool somente leitura.</summary>
internal sealed class McpMaintenanceCoordinator(IMcpReadOnlyScopeFactory readOnlyScopeFactory) : IDisposable
{
    private readonly Lock _gate = new();
    private CancellationTokenSource _suspensionCts = new();
    private int _activeRequests;
    private TaskCompletionSource _drained = CreateCompletedTcs();
    private bool _suspended;

    public bool IsSuspended
    {
        get
        {
            lock (_gate)
            {
                return _suspended;
            }
        }
    }

    public McpRequestLease? TryEnter(CancellationToken requestAborted)
    {
        lock (_gate)
        {
            if (_suspended)
            {
                return null;
            }

            if (_activeRequests == 0)
            {
                _drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            _activeRequests++;
            var linked = CancellationTokenSource.CreateLinkedTokenSource(requestAborted, _suspensionCts.Token);
            return new McpRequestLease(this, linked);
        }
    }

    public async Task SuspendAndDrainAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        CancellationTokenSource toCancel;
        Task drainTask;
        lock (_gate)
        {
            _suspended = true;
            toCancel = _suspensionCts;
            drainTask = _drained.Task;
        }

        await toCancel.CancelAsync();
        if (!drainTask.IsCompleted)
        {
            using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            waitCts.CancelAfter(timeout);
            try
            {
                await drainTask.WaitAsync(waitCts.Token);
            }
            catch (OperationCanceledException)
            {
                // Tempo de espera esgotado; limpa os pools de leitura mesmo assim.
            }
        }

        readOnlyScopeFactory.ClearPools();
    }

    public void Resume()
    {
        lock (_gate)
        {
            if (!_suspended)
            {
                return;
            }

            _suspensionCts.Dispose();
            _suspensionCts = new CancellationTokenSource();
            _suspended = false;
        }
    }

    internal void Exit()
    {
        lock (_gate)
        {
            _activeRequests = Math.Max(0, _activeRequests - 1);
            if (_activeRequests == 0)
            {
                _drained.TrySetResult();
            }
        }
    }

    public void Dispose()
    {
        _suspensionCts.Dispose();
    }

    private static TaskCompletionSource CreateCompletedTcs()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }
}

internal sealed class McpRequestLease(McpMaintenanceCoordinator coordinator, CancellationTokenSource linkedCts) : IDisposable
{
    private int _disposed;

    public CancellationToken Token => linkedCts.Token;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            linkedCts.Dispose();
            coordinator.Exit();
        }
    }
}
