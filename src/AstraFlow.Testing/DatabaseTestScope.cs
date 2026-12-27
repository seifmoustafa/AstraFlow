#if NET8_0_OR_GREATER
using System.Data;
using System.Data.Common;

namespace AstraFlow.Testing;

/// <summary>Runs a database test inside a fresh transaction on a caller-owned open test connection.</summary>
public static class DatabaseTestScope
{
    /// <summary>Executes the test and attempts rollback even after a failure or cancellation.</summary>
    /// <remarks>Enlist every operation in the supplied transaction. Never commit or dispose the transaction in the
    /// callback. Rollback cannot undo operations on other connections, implicit commits or external side effects.</remarks>
    public static async Task RunAsync(
        DbConnection connection, Func<DbTransaction, CancellationToken, Task> test,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(test);
        cancellationToken.ThrowIfCancellationRequested();
        if (connection.State != ConnectionState.Open)
            throw new InvalidOperationException("Supply an open test connection.");

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        Exception? failure = null;
        try
        {
            await test(transaction, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = error;
            throw;
        }
        finally
        {
            try
            {
                await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception rollbackFailure) when (failure is not null)
            {
                throw new AggregateException("Both the test and its rollback failed.", failure, rollbackFailure);
            }
        }
    }
}
#endif
