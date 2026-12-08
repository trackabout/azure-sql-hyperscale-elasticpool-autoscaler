using Microsoft.Extensions.Logging;

namespace Azure.HyperScale.ElasticPool.AutoScaler.Tests;

public class CheckpointFanOutTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (Entries)
            {
                Entries.Add((logLevel, formatter(state, exception), exception));
            }
        }
    }

    private static readonly string[] Databases = ["db1", "db2", "db3", "db4"];

    [Fact]
    public async Task AllSucceed_CheckpointsEveryDatabaseAndLogsNoWarningOrError()
    {
        var logger = new CapturingLogger();
        var checkpointed = new List<string>();

        await CheckpointFanOut.RunAsync("example-pool-1", Databases, concurrency: 2, dbName =>
        {
            lock (checkpointed) checkpointed.Add(dbName);
            return Task.CompletedTask;
        }, logger);

        Assert.Equal(Databases.OrderBy(d => d), checkpointed.OrderBy(d => d));
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    // A saturated pool can make several checkpoints time out at once. Scaling proceeds anyway,
    // so the failures are reported as one warning per pool, not one error per database.
    // Sentry's logger integration only turns Error and above into events.
    [Fact]
    public async Task SomeFail_LogsOneWarningNamingTheFailedDatabasesAndNoErrors()
    {
        var logger = new CapturingLogger();
        var firstFailure = new TimeoutException("simulated timeout on db2");

        await CheckpointFanOut.RunAsync("example-pool-1", Databases, concurrency: 2, dbName => dbName switch
        {
            "db2" => Task.FromException(firstFailure),
            "db4" => Task.FromException(new TimeoutException("simulated timeout on db4")),
            _ => Task.CompletedTask
        }, logger);

        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Error);
        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("example-pool-1", warning.Message);
        Assert.Contains("2 of 4", warning.Message);
        Assert.Contains("db2", warning.Message);
        Assert.Contains("db4", warning.Message);
        Assert.DoesNotContain("db1", warning.Message);
        Assert.NotNull(warning.Exception);
    }

    [Fact]
    public async Task OneFailure_DoesNotStopTheOtherDatabases()
    {
        var logger = new CapturingLogger();
        var checkpointed = new List<string>();

        await CheckpointFanOut.RunAsync("example-pool-1", Databases, concurrency: 1, dbName =>
        {
            if (dbName == "db1") throw new InvalidOperationException("simulated failure");
            lock (checkpointed) checkpointed.Add(dbName);
            return Task.CompletedTask;
        }, logger);

        Assert.Equal(["db2", "db3", "db4"], checkpointed.OrderBy(d => d));
    }

    [Fact]
    public async Task RunsNoMoreThanConcurrencyCheckpointsAtOnce()
    {
        var logger = new CapturingLogger();
        var running = 0;
        var maxRunning = 0;

        await CheckpointFanOut.RunAsync("example-pool-1", Databases, concurrency: 2, async _ =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref maxRunning, now);
            await Task.Delay(20);
            Interlocked.Decrement(ref running);
        }, logger);

        Assert.Equal(2, maxRunning);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        do
        {
            current = target;
            if (value <= current) return;
        } while (Interlocked.CompareExchange(ref target, value, current) != current);
    }
}
