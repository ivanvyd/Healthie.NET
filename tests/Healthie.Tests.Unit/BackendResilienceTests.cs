using Healthie.Abstractions.Enums;
using Healthie.Abstractions.Scheduling;
using Healthie.Alerting;
using Healthie.DependencyInjection;
using Healthie.LeaderElection;
using Healthie.Uptime;
using System.Net;
using System.Threading.Channels;

namespace Healthie.Tests.Unit;

public class BackendResilienceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task ACheckersOwnTimeout_DoesNotCancelItsSchedule()
    {
        await using var scheduler = new TimerPulseScheduler();
        var checker = new FakePulseChecker("local-timeout") { ThrowOnTrigger = new TaskCanceledException() };

        await scheduler.ScheduleAsync(checker, PulseSchedule.Every(TimeSpan.FromMilliseconds(20)), Ct);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        deadline.CancelAfter(Deadline);
        while (checker.TriggerCount < 2)
        {
            await Task.Delay(20, deadline.Token);
        }

        await scheduler.UnscheduleAsync(checker, Ct);
        Assert.True(checker.TriggerCount >= 2);
    }

    [Fact]
    public void CronWait_DoesNotRoundTheLastFractionOfAMillisecondDownToZero()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(1), TimerPulseScheduler.BoundedDelay(TimeSpan.FromTicks(1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedUptimeWrite_RetriesAtTheOriginalBoundaryOnTheNextObservation(bool timeout)
    {
        var checker = new FakePulseChecker("retry");
        var marker = new FakePulseChecker("marker");
        var store = new FailFirstStore(timeout);
        using var recorder = new UptimeRecorder([checker, marker], store);
        await recorder.StartAsync(Ct);

        try
        {
            var boundary = DateTime.UtcNow.AddMinutes(-2);
            checker.RaiseStateChanged(PulseCheckerHealth.Unhealthy, boundary);
            store.Release();
            // A second checker going through the same FIFO proves the first failure was handled.
            marker.RaiseStateChanged(PulseCheckerHealth.Healthy);
            Assert.Equal(marker.Name, (await store.NextAsync()).CheckerName);

            checker.RaiseStateChanged(PulseCheckerHealth.Unhealthy, boundary.AddMinutes(1));
            Assert.Equal(new UptimeSegment(checker.Name, PulseCheckerHealth.Unhealthy, boundary),
                await store.NextAsync());
        }
        finally
        {
            await recorder.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task LateFailure_DoesNotReplaceANewerTransitionBackToTheSameHealth()
    {
        var checker = new FakePulseChecker("superseded");
        var marker = new FakePulseChecker("marker");
        var store = new FailFirstStore(timeout: false);
        using var recorder = new UptimeRecorder([checker, marker], store);
        await recorder.StartAsync(Ct);
        try
        {
            var first = DateTime.UtcNow.AddMinutes(-3);
            checker.RaiseStateChanged(PulseCheckerHealth.Unhealthy, first);
            checker.RaiseStateChanged(PulseCheckerHealth.Healthy, first.AddMinutes(1));
            checker.RaiseStateChanged(PulseCheckerHealth.Unhealthy, first.AddMinutes(2));
            store.Release();

            Assert.Equal(PulseCheckerHealth.Healthy, (await store.NextAsync()).Health);
            Assert.Equal(first.AddMinutes(2), (await store.NextAsync()).StartedAt);
            checker.RaiseStateChanged(PulseCheckerHealth.Unhealthy);
            marker.RaiseStateChanged(PulseCheckerHealth.Healthy);
            Assert.Equal(marker.Name, (await store.NextAsync()).CheckerName);
        }
        finally
        {
            await recorder.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task LeaseProviderTimeout_StandsDownBeforeRetrying()
    {
        await using var timer = new TimerPulseScheduler();
        var scheduler = new LeaderElectedPulseScheduler(timer);
        await scheduler.BecomeLeaderAsync(Ct);
        Assert.True(scheduler.IsLeader);

        var leases = new TimeoutOnceLeaseProvider(scheduler);
        using var service = new LeaderElectionService(leases, scheduler,
            new LeaderElectionOptions { RenewInterval = TimeSpan.FromMilliseconds(25) });
        await service.StartAsync(Ct);
        try
        {
            Assert.False(await leases.LeadingAtRetry.Task.WaitAsync(Deadline, Ct));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void OutOfRangeDeliveryTimeout_DoesNotPartiallyApplyTheDraft()
    {
        var options = new HealthieAlertOptions();
        using var dispatcher = new AlertDispatcher([], [], options);
        var configuration = new AlertConfiguration(options, dispatcher);
        var before = configuration.Current;
        var invalid = before with
        {
            SendRecoveries = !before.SendRecoveries,
            DeliveryTimeout = TimeSpan.FromMilliseconds(uint.MaxValue),
        };

        Assert.Throws<ArgumentException>(() => configuration.Apply(invalid));
        Assert.Equal(before, configuration.Current);
        configuration.Apply(before with { DeliveryTimeout = TimeSpan.FromMilliseconds(uint.MaxValue - 1) });
        Assert.Equal(TimeSpan.FromMilliseconds(uint.MaxValue - 1), configuration.Current.DeliveryTimeout);
    }

    [Fact]
    public async Task NoSink_RecordsTheAlertWithoutClaimingDelivery()
    {
        var history = new AlertHistory(4);
        using var dispatcher = new AlertDispatcher([], [], new HealthieAlertOptions(), history);

        await dispatcher.SendTestAlertAsync(Ct);

        Assert.False(Assert.Single((await history.GetAlertsAsync(0, 4, Ct)).Alerts).Delivered);
    }

    [Fact]
    public async Task FailedDelivery_ReportsStatusWithoutCopyingTheExceptionMessage()
    {
        using var dispatcher = new AlertDispatcher([], [new FailedSink()], new HealthieAlertOptions(), new AlertHistory(4));

        var status = Assert.Single(await dispatcher.SendTestAlertAsync(Ct));

        Assert.Equal(1, status.Failed);
        Assert.Equal("HTTP 401", status.LastError);
    }

    [Fact]
    public async Task SinkIgnoringCancellation_DoesNotBlockOtherSinksOrAccumulateStuckCalls()
    {
        var stuck = new StuckSink();
        var history = new AlertHistory(4);
        using var dispatcher = new AlertDispatcher([], [stuck, new HealthySink()],
            new HealthieAlertOptions { DeliveryTimeout = TimeSpan.FromSeconds(1) }, history);

        try
        {
            await dispatcher.SendTestAlertAsync(Ct).WaitAsync(Deadline, Ct);
            var statuses = await dispatcher.SendTestAlertAsync(Ct).WaitAsync(Deadline, Ct);

            Assert.Equal(1, stuck.Calls);
            Assert.Equal(2, Assert.Single(statuses, s => s.Name == nameof(StuckSink)).Failed);
            Assert.Equal(2, Assert.Single(statuses, s => s.Name == nameof(HealthySink)).Delivered);
            Assert.All((await history.GetAlertsAsync(0, 4, Ct)).Alerts, alert => Assert.False(alert.Delivered));
        }
        finally
        {
            stuck.Release();
        }
    }

    [Fact]
    public async Task AlreadyCancelledTestAlert_DoesNotWriteHistory()
    {
        var history = new AlertHistory(4);
        using var dispatcher = new AlertDispatcher([], [new HealthySink()], new HealthieAlertOptions(), history);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dispatcher.SendTestAlertAsync(cancelled.Token));
        Assert.Empty((await history.GetAlertsAsync(0, 4, Ct)).Alerts);
    }

    private sealed class TimeoutOnceLeaseProvider(LeaderElectedPulseScheduler scheduler) : ILeaseProvider
    {
        private int _calls;
        public TaskCompletionSource<bool> LeadingAtRetry { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> TryAcquireAsync(string leaseName, string holderId, TimeSpan duration,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                throw new TaskCanceledException();
            }

            LeadingAtRetry.TrySetResult(scheduler.IsLeader);
            return Task.FromResult(false);
        }

        public Task ReleaseAsync(string leaseName, string holderId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FailFirstStore(bool timeout) : IUptimeStore
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Channel<UptimeSegment> _written = Channel.CreateUnbounded<UptimeSegment>();
        private int _calls;

        public void Release() => _release.TrySetResult();

        public Task<UptimeSegment> NextAsync() => _written.Reader.ReadAsync(Ct).AsTask().WaitAsync(Deadline, Ct);

        public async Task RecordAsync(string checkerName, PulseCheckerHealth health, DateTime at,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                await _release.Task.WaitAsync(cancellationToken);
                if (timeout)
                {
                    throw new TaskCanceledException();
                }

                throw new InvalidOperationException();
            }

            _written.Writer.TryWrite(new UptimeSegment(checkerName, health, at));
        }

        public Task<IReadOnlyList<UptimeSegment>> GetSegmentsAsync(string checkerName, DateTime from, DateTime to,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FailedSink : IAlertSink
    {
        public Task SendAsync(Alert alert, CancellationToken cancellationToken = default) =>
            throw new HttpRequestException("Private webhook details", null, HttpStatusCode.Unauthorized);
    }

    private sealed class HealthySink : IAlertSink
    {
        public Task SendAsync(Alert alert, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StuckSink : IAlertSink
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _calls;

        public int Calls => Volatile.Read(ref _calls);

        public void Release() => _release.TrySetResult();

        public Task SendAsync(Alert alert, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _calls);
            return _release.Task;
        }
    }
}
