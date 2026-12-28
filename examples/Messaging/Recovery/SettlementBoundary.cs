using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Recovery;

// Only the crash worker arms the interceptor, after both the broker confirm and inbox commit.
internal sealed class SettlementBoundary(string scenario) : DbCommandInterceptor
{
    public string Scenario { get; } = scenario;
    public bool Confirmed { get; set; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ExitIfSelected(command, "before-delete");
        return ValueTask.FromResult(result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    {
        if (result == 1) ExitIfSelected(command, "after-delete");
        return ValueTask.FromResult(result);
    }

    private void ExitIfSelected(DbCommand command, string phase)
    {
        if (!Confirmed || Scenario != phase ||
            !command.CommandText.TrimStart().StartsWith("DELETE", StringComparison.OrdinalIgnoreCase) ||
            !command.CommandText.Contains("AstraFlowOutbox", StringComparison.OrdinalIgnoreCase)) return;
        Console.WriteLine($"Broker confirmed and inbox committed. Exiting at {phase} before acknowledgement.");
        Environment.Exit(73);
    }
}
