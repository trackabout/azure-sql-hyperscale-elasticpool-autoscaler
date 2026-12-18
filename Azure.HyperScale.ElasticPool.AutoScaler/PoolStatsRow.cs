namespace Azure.HyperScale.ElasticPool.AutoScaler;

/// <summary>
/// One row of the short/long window metrics query. Every column is nullable because the query
/// uses only aggregates: when sys.dm_elastic_pool_resource_stats has no rows in the window
/// (for example right after a resize clears the pool's metrics), it still returns one row of NULLs.
/// </summary>
public class PoolStatsRow
{
    public int? ElasticPoolCpuLimit { get; set; }
    public decimal? ShortAvgCpu { get; set; }
    public decimal? LongAvgCpu { get; set; }
    public decimal? ShortWorkers { get; set; }
    public decimal? LongWorkers { get; set; }
    public decimal? ShortInstCpu { get; set; }
    public decimal? LongInstCpu { get; set; }
    public decimal? ShortDataIo { get; set; }
    public decimal? LongDataIo { get; set; }

    /// <summary>
    /// Returns null when any metric is missing, so the pool is skipped this run rather than
    /// evaluated on partial data.
    /// </summary>
    public UsageInfo? ToUsageInfo(string elasticPoolName)
    {
        if (ElasticPoolCpuLimit is not { } cpuLimit
            || ShortAvgCpu is not { } shortAvgCpu || LongAvgCpu is not { } longAvgCpu
            || ShortWorkers is not { } shortWorkers || LongWorkers is not { } longWorkers
            || ShortInstCpu is not { } shortInstCpu || LongInstCpu is not { } longInstCpu
            || ShortDataIo is not { } shortDataIo || LongDataIo is not { } longDataIo)
        {
            return null;
        }

        return new UsageInfo
        {
            ElasticPoolName = elasticPoolName,
            ElasticPoolCpuLimit = cpuLimit,
            ShortAvgCpu = shortAvgCpu,
            LongAvgCpu = longAvgCpu,
            ShortWorkersPercent = shortWorkers,
            LongWorkersPercent = longWorkers,
            ShortInstanceCpu = shortInstCpu,
            LongInstanceCpu = longInstCpu,
            ShortDataIo = shortDataIo,
            LongDataIo = longDataIo
        };
    }
}
