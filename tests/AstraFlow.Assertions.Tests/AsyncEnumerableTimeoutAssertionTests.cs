using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace AstraFlow.Assertions.Tests;

[Collection("Thread-pool-sensitive")]
public sealed class AsyncEnumerableTimeoutAssertionTests
{
    [Fact]
    public async Task CompleteWithinAsync_CompletesAndDisposesTheEnumerator()
    {
        var disposed = false;
        var assertions = Sequence(() => disposed = true, completeAfterDelay: true).Should();

        Assert.Same(assertions, await assertions.CompleteWithinAsync(TimeSpan.FromSeconds(1)));
        Assert.True(disposed);
    }

    [Fact]
    public async Task CompleteWithinAsync_SignalsCancellationAndDisposesCooperativeEnumeratorOnTimeout()
    {
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subject = Sequence(() => disposed.TrySetResult(), completeAfterDelay: false);

        var failure = await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => subject.Should().CompleteWithinAsync(TimeSpan.FromMilliseconds(25)));

        Assert.Contains("complete within 25 ms", failure.Message, StringComparison.Ordinal);
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task NotCompleteWithinAsync_SucceedsAndDisposesCooperativeEnumeratorAtTimeout()
    {
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subject = Sequence(() => disposed.TrySetResult(), completeAfterDelay: false);
        var assertions = subject.Should();

        Assert.Same(assertions, await assertions.NotCompleteWithinAsync(TimeSpan.FromMilliseconds(25)));
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task NotCompleteWithinAsync_FailsWhenTheSequenceCompletesOrThrowsEarly()
    {
        var completes = Sequence(static () => { }, completeAfterDelay: true);
        var throws = ThrowsAfterDelay();

        await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => completes.Should().NotCompleteWithinAsync(TimeSpan.FromSeconds(1)));
        var failure = await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => throws.Should().NotCompleteWithinAsync(TimeSpan.FromSeconds(1)));

        Assert.Contains(typeof(InvalidOperationException).FullName!, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private producer detail", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThrowWithinAsync_CapturesExpectedProducerException()
    {
        var captured = await ThrowsAfterDelay()
            .Should()
            .ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1));

        Assert.Equal("private producer detail", captured.Which.Message);
    }

    [Fact]
    public async Task ThrowWithinAsync_FailsForWrongExceptionNormalCompletionAndTimeout()
    {
        var wrong = ThrowsArgumentException();
        var completes = Sequence(static () => { }, completeAfterDelay: true);
        var pending = Sequence(static () => { }, completeAfterDelay: false);

        var wrongFailure = await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => wrong.Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1)));
        Assert.Contains(typeof(ArgumentException).FullName!, wrongFailure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private producer detail", wrongFailure.Message, StringComparison.Ordinal);

        await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => completes.Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1)));
        await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => pending.Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromMilliseconds(25)));
    }

    [Fact]
    public async Task NotThrowWithinAsync_HandlesCompletionFailureAndTimeout()
    {
        var completes = Sequence(static () => { }, completeAfterDelay: true);
        var throws = ThrowsAfterDelay();
        var pending = Sequence(static () => { }, completeAfterDelay: false);

        await completes.Should().NotThrowWithinAsync(TimeSpan.FromSeconds(1));
        var failure = await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => throws.Should().NotThrowWithinAsync(TimeSpan.FromSeconds(1)));
        Assert.Contains(typeof(InvalidOperationException).FullName!, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private producer detail", failure.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => pending.Should().NotThrowWithinAsync(TimeSpan.FromMilliseconds(25)));
    }

    [Fact]
    public async Task TimedAssertionsEnumerateTheSubjectExactlyOnce()
    {
        var completeCount = 0;
        await Sequence(static () => { }, completeAfterDelay: true, onStart: () => completeCount++)
            .Should().CompleteWithinAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(1, completeCount);

        var pendingCount = 0;
        await Sequence(static () => { }, completeAfterDelay: false, onStart: () => pendingCount++)
            .Should().NotCompleteWithinAsync(TimeSpan.FromMilliseconds(25));
        Assert.Equal(1, pendingCount);

        var throwingCount = 0;
        await ThrowsAfterDelay(() => throwingCount++)
            .Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1));
        Assert.Equal(1, throwingCount);

        var noThrowCount = 0;
        await Sequence(static () => { }, completeAfterDelay: true, onStart: () => noThrowCount++)
            .Should().NotThrowWithinAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(1, noThrowCount);
    }

    [Fact]
    public async Task TimeoutAndPreCanceledTokenAreValidatedBeforeEnumeration()
    {
        var started = false;
        var subject = StartTrackingSequence(() => started = true);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => subject.Should().CompleteWithinAsync(TimeSpan.FromTicks(-1)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => subject.Should().NotCompleteWithinAsync(Timeout.InfiniteTimeSpan));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => subject.Should().NotThrowWithinAsync(TimeSpan.MaxValue));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => subject.Should().ThrowWithinAsync<InvalidOperationException>(TimeSpan.FromSeconds(1), canceled.Token));

        Assert.False(started);
        await EmptySequence().Should().CompleteWithinAsync(TimeSpan.Zero);
    }

    [Fact]
    public async Task CallerCancellationIsForwardedAndDisposesCooperativeEnumerator()
    {
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        var subject = Sequence(() => disposed.TrySetResult(), completeAfterDelay: false);
        var assertion = subject.Should().CompleteWithinAsync(TimeSpan.FromSeconds(5), cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => assertion);
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CallerCancellationWinsWhenTheProducerTriggersItDuringEnumeration()
    {
        using var cancellation = new CancellationTokenSource();
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subject = CancelCallerDuringEnumeration(cancellation, disposed);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => subject.Should().CompleteWithinAsync(TimeSpan.FromSeconds(1), cancellation.Token));
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CompleteWithinAsync_ObservesLateFaultAndEventuallyDisposesNonCooperativeEnumerator()
    {
        var releaseProducer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subject = IgnoreCancellationThenThrow(releaseProducer.Task, disposed);

        await Assert.ThrowsAsync<AstraFlowAssertionException>(
            () => subject.Should().CompleteWithinAsync(TimeSpan.FromMilliseconds(25)));

        releaseProducer.TrySetResult();
        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task CompleteWithinAsync_DoesNotWaitForBlockingCancellationCallbacks()
    {
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCallback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var assertion = BlockingCancellationCallbackSequence(callbackStarted, releaseCallback, disposed)
            .Should()
            .CompleteWithinAsync(TimeSpan.FromSeconds(1));

        try
        {
            await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var completed = await Task.WhenAny(assertion, Task.Delay(TimeSpan.FromSeconds(10)));

            Assert.Same(assertion, completed);
            var failure = await Assert.ThrowsAsync<AstraFlowAssertionException>(() => assertion);
            Assert.Contains("complete within 1000 ms", failure.Message, StringComparison.Ordinal);
        }
        finally
        {
            releaseCallback.TrySetResult();
            try
            {
                await assertion;
            }
            catch (AstraFlowAssertionException)
            {
                // Also observe the expected timeout if the bounded-wait check fails.
            }
        }

        await disposed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task CompleteWithinAsync_PropagatesProducerExceptionUnchanged()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => ThrowsAfterDelay().Should().CompleteWithinAsync(TimeSpan.FromSeconds(1)));

        Assert.Equal("private producer detail", exception.Message);
    }

    private static async IAsyncEnumerable<int> Sequence(
        Action onDispose,
        bool completeAfterDelay,
        [EnumeratorCancellation] CancellationToken cancellationToken = default,
        Action? onStart = null)
    {
        onStart?.Invoke();
        try
        {
            yield return 1;
            if (completeAfterDelay)
            {
                await Task.Yield();
                yield break;
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            onDispose();
        }
    }

    private static async IAsyncEnumerable<int> ThrowsAfterDelay(Action? onStart = null)
    {
        onStart?.Invoke();
        yield return 1;
        await Task.Yield();
        throw new InvalidOperationException("private producer detail");
    }

    private static async IAsyncEnumerable<int> ThrowsArgumentException()
    {
        yield return 1;
        await Task.Yield();
        throw new ArgumentException("private producer detail");
    }

    private static async IAsyncEnumerable<int> StartTrackingSequence(Action onStart)
    {
        onStart();
        await Task.Yield();
        yield return 1;
    }

    private static async IAsyncEnumerable<int> EmptySequence()
    {
        await Task.CompletedTask;
        yield break;
    }

    private static async IAsyncEnumerable<int> CancelCallerDuringEnumeration(
        CancellationTokenSource cancellation,
        TaskCompletionSource disposed,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            yield return 1;
            cancellation.Cancel();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            disposed.TrySetResult();
        }
    }

    private static async IAsyncEnumerable<int> IgnoreCancellationThenThrow(
        Task releaseProducer,
        TaskCompletionSource disposed)
    {
        try
        {
            yield return 1;
            await releaseProducer.ConfigureAwait(false);
            throw new InvalidOperationException("private late producer detail");
        }
        finally
        {
            disposed.TrySetResult();
        }
    }

    private static async IAsyncEnumerable<int> BlockingCancellationCallbackSequence(
        TaskCompletionSource callbackStarted,
        TaskCompletionSource releaseCallback,
        TaskCompletionSource disposed,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var registration = cancellationToken.Register(() =>
        {
            callbackStarted.TrySetResult();
            releaseCallback.Task.GetAwaiter().GetResult();
        });

        try
        {
            // A cancellable delay can resume and dispose the registration before the callback starts.
            // Keep the iterator alive until the test explicitly releases the blocked callback.
            await releaseCallback.Task;
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            disposed.TrySetResult();
        }

        yield return 1;
    }
}
