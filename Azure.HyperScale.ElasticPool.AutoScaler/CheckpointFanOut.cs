using Microsoft.Extensions.Logging;

namespace Azure.HyperScale.ElasticPool.AutoScaler;

/// <summary>
/// Runs the pre-scale CHECKPOINT across a pool's databases with bounded concurrency.
/// Checkpointing is best-effort: a failure never stops the other databases or the scale-up.
/// </summary>
public static class CheckpointFanOut
{
    public static async Task RunAsync(
        string elasticPoolName,
        IReadOnlyCollection<string> databases,
        int concurrency,
        Func<string, Task> checkpointDatabase,
        ILogger logger)
    {
        var failures = new List<(string Database, Exception Exception)>();

        using var semaphore = new SemaphoreSlim(concurrency);
        var tasks = databases.Select(async dbName =>
        {
            await semaphore.WaitAsync().ConfigureAwait(false);
            try
            {
                await checkpointDatabase(dbName).ConfigureAwait(false);
                logger.LogInformation("Checkpoint completed for database {Database} in pool {Pool}.",
                    dbName, elasticPoolName);
            }
            catch (Exception ex)
            {
                lock (failures)
                {
                    failures.Add((dbName, ex));
                }
            }
            finally
            {
                semaphore.Release();
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);

        if (failures.Count == 0)
        {
            return;
        }

        // A warning, not an error: on a saturated pool several checkpoints can time out together,
        // and scaling proceeds regardless. Sentry turns only Error and above into events, so this
        // stays out of Sentry while still reaching Application Insights.
        var failedNames = string.Join(", ", failures.Select(f => f.Database).Order(StringComparer.Ordinal));
        logger.LogWarning(failures[0].Exception,
            "{Pool}: Checkpoint failed for {FailedCount} of {TotalCount} databases ({Databases}). Scaling will proceed.",
            elasticPoolName, failures.Count, databases.Count, failedNames);
    }
}
