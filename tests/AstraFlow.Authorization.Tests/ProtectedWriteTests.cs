using AstraFlow.Mediator;
using AstraFlow.Resilience;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AstraFlow.Authorization.Tests;

public sealed class ProtectedWriteTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetryReauthorizesAndRollsBackBothTheWriteAndTheReceipt(bool allowRetry)
    {
        SQLitePCL.Batteries_V2.Init();
        await using var db = new SqliteConnection("Data Source=:memory:");
        await db.OpenAsync();
        using var command = db.CreateCommand();
        command.CommandText = """
            CREATE TABLE Orders (Id INTEGER PRIMARY KEY);
            CREATE TABLE Receipts (Operation TEXT PRIMARY KEY, OrderId INTEGER NOT NULL);
            """;
        await command.ExecuteNonQueryAsync();

        var store = new OrderStore(db);
        var allowed = true;
        var checks = 0;
        var services = new ServiceCollection().AddAstraFlowMediator()
            .AddSingleton<IIdempotencyStore<PlaceOrder, long>>(store)
            .AddSingleton<IRequestHandler<PlaceOrder, long>>(store)
            .AddAstraFlowAuthorization<PlaceOrder, long>((_, _, _) =>
            {
                checks++;
                return ValueTask.FromResult(allowed);
            })
            .AddAstraFlowTransaction<PlaceOrder, long>((_, _, _) => store.Begin(), id => id > 0)
            .AddAstraFlowIdempotency<PlaceOrder, long>();

        using var provider = services.BuildServiceProvider(true);
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var order = new PlaceOrder("operation");
        var policy = new RequestPolicy
        {
            MaxAttempts = 2,
            ShouldRetry = exception =>
            {
                if (exception is not TimeoutException) return false;
                allowed = allowRetry;
                return true;
            }
        };
        command.CommandText = "SELECT COUNT(*) FROM Orders";
        if (!allowRetry)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sender.SendWithPolicyAsync(order, policy));
            Assert.Equal(2, checks);
            Assert.Equal(1, store.Begins);
            Assert.Equal(0L, await command.ExecuteScalarAsync());
            command.CommandText = "SELECT COUNT(*) FROM Receipts";
            Assert.Equal(0L, await command.ExecuteScalarAsync());
            return;
        }

        var id = await sender.SendWithPolicyAsync(order, policy);
        Assert.Equal(2, checks);
        Assert.Equal(id, await sender.Send(order));
        Assert.Equal(1L, await command.ExecuteScalarAsync());
        Assert.Equal(2, store.Writes);
        allowed = false;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sender.Send(order));
        Assert.Equal(4, checks);
        Assert.Equal(3, store.Begins);
    }

    private sealed record PlaceOrder(string Operation) : IRequest<long>;

    // A single caller and one serialized connection. The receipt joins the transaction around the handler.
    private sealed class OrderStore(SqliteConnection connection)
        : IIdempotencyStore<PlaceOrder, long>, IRequestHandler<PlaceOrder, long>
    {
        private SqliteTransaction transaction = null!;
        public int Begins { get; private set; }
        public int Writes { get; private set; }

        public ValueTask<IRequestTransaction> Begin()
        {
            transaction = connection.BeginTransaction();
            return ValueTask.FromResult<IRequestTransaction>(new UnitOfWork(transaction, ++Begins == 1));
        }

        public async Task<long> ExecuteAsync(PlaceOrder request, RequestHandlerDelegate<long> execute, CancellationToken token)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.Parameters.AddWithValue("$operation", request.Operation);
            command.CommandText = "SELECT OrderId FROM Receipts WHERE Operation = $operation";
            if (await command.ExecuteScalarAsync(token) is long existing) return existing;
            var id = await execute();
            command.CommandText = "INSERT INTO Receipts VALUES ($operation, $id)";
            command.Parameters.AddWithValue("$id", id);
            await command.ExecuteNonQueryAsync(token);
            return id;
        }

        public async Task<long> Handle(PlaceOrder request, CancellationToken token)
        {
            Writes++;
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "INSERT INTO Orders DEFAULT VALUES RETURNING Id";
            return (long)(await command.ExecuteScalarAsync(token))!;
        }

        private sealed class UnitOfWork(SqliteTransaction transaction, bool failBeforeCommit) : IRequestTransaction
        {
            public async ValueTask CommitAsync(CancellationToken cancellationToken)
            {
                if (failBeforeCommit) throw new TimeoutException();
                await transaction.CommitAsync(cancellationToken);
            }

            public ValueTask DisposeAsync() => transaction.DisposeAsync();
        }
    }
}
