using System.Text.Json;
using Xunit;

namespace AstraFlow.Messaging.Testing.Tests;

public sealed class ProbeTests
{
    [Fact]
    public void MetadataRoundTripsWithoutRetainingMutations()
    {
        var values = new Dictionary<string, string> { ["region"] = "west" };
        var original = new MessageDelivery<string>(Guid.NewGuid(), "item", new MessageMetadata("batch", values));
        values.Clear();
        var copy = JsonSerializer.Deserialize<MessageDelivery<string>>(JsonSerializer.Serialize(original))!;
        Assert.Equal(original.MessageId, copy.MessageId);
        Assert.Equal("batch", copy.Metadata.CorrelationId);
        Assert.Equal("west", copy.Metadata.Headers["REGION"]);
    }

    [Fact]
    public void MetadataRejectsAmbiguousNamesAndOversizedUtf8WithoutLeakingValues()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MessageMetadata(headers: new Dictionary<string, string> { ["a"] = "secret", ["A"] = "other" }));
        Assert.DoesNotContain("secret", error.Message);
        Assert.Throws<ArgumentException>(() => new MessageMetadata(headers:
            new Dictionary<string, string> { ["a"] = new string('漢', 400) }));
        Assert.Throws<ArgumentException>(() => new MessageMetadata("bad\nvalue"));
        Assert.Throws<ArgumentException>(() => new MessageMetadata(traceParent: "invalid"));
        Assert.Throws<ArgumentException>(() => new MessageMetadata(headers:
            Enumerable.Range(1, 9).ToDictionary(i => i.ToString(), _ => new string('x', 1024))));
    }

    [Fact]
    public async Task FailureAndReplayHaveSeparateCompletions()
    {
        var probe = new DeliveryProbe<string>(fault: i => i == 1 ? new TimeoutException() : null);
        var item = new MessageDelivery<string>(Guid.NewGuid(), "hidden");
        var pending = probe.WaitAsync(item.MessageId, DeliveryOutcome.Completed, TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<TimeoutException>(() => probe.PublishAsync(item));
        Assert.False(pending.IsCompleted);
        await probe.ConsumeAsync(item);
        Assert.Equal(2, (await pending).Attempt);
        Assert.Equal(DeliveryOutcome.Failed, probe.Observations[0].Outcome);
        Assert.DoesNotContain("hidden", JsonSerializer.Serialize(probe.Observations));
    }

    [Fact]
    public async Task ConcurrentHistoryIsBoundedAndWaitersAreIndependent()
    {
        var probe = new DeliveryProbe<string>(capacity: 16);
        var id = Guid.NewGuid();
        var watchers = Enumerable.Range(0, 10).Select(_ =>
            probe.WaitAsync(id, DeliveryOutcome.Completed, TimeSpan.FromSeconds(5))).ToArray();
        await Parallel.ForEachAsync(Enumerable.Range(0, 512), async (_, token) =>
            await probe.PublishAsync(new(Guid.NewGuid(), "value"), token));
        await probe.PublishAsync(new(id, "value"));
        Assert.All(await Task.WhenAll(watchers), item => Assert.Equal(513, item.Attempt));
        Assert.Equal(16, probe.Observations.Distinct().Count());
        using var stop = new CancellationTokenSource();
        var pending = probe.WaitAsync(Guid.NewGuid(), DeliveryOutcome.Completed, TimeSpan.FromSeconds(5), stop.Token);
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await Assert.ThrowsAsync<TimeoutException>(() =>
            probe.WaitAsync(id, DeliveryOutcome.Cancelled, TimeSpan.FromMilliseconds(20)));
    }
}
