using Microsoft.Data.Sqlite;
using Xunit;

namespace AstraFlow.Testing.Tests;

public sealed class DatabaseTestScopeTests
{
    [Theory]
    [InlineData("normal")]
    [InlineData("cancel")]
    [InlineData("exception")]
    public async Task RollbackRestoresRowsAndPreservesOpenConnection(string scenario)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        using var setup = connection.CreateCommand();
        setup.CommandText = "CREATE TABLE items (id INTEGER); INSERT INTO items VALUES (1)";
        await setup.ExecuteNonQueryAsync();
        using var cancellation = new CancellationTokenSource();

        var test = DatabaseTestScope.RunAsync(connection, async (transaction, token) =>
        {
            Assert.Equal(cancellation.Token, token);
            using var insert = connection.CreateCommand();
            insert.Transaction = (SqliteTransaction)transaction;
            insert.CommandText = "INSERT INTO items VALUES (2)";
            Assert.Equal(1, await insert.ExecuteNonQueryAsync(token));
            if (scenario == "cancel") cancellation.Cancel();
            if (scenario == "exception") throw new InvalidOperationException("body");
            token.ThrowIfCancellationRequested();
        }, cancellation.Token);

        if (scenario == "cancel") await Assert.ThrowsAnyAsync<OperationCanceledException>(() => test);
        else if (scenario == "exception")
            Assert.Equal("body", (await Assert.ThrowsAsync<InvalidOperationException>(() => test)).Message);
        else await test;

        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM items";
        Assert.Equal(1L, await check.ExecuteScalarAsync());
    }

    [Fact]
    public async Task RejectsClosedConnectionsBeforeRunningCallback()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DatabaseTestScope.RunAsync(connection, (_, _) => throw new NotSupportedException()));
    }
}
