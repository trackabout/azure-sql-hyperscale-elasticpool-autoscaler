namespace Azure.HyperScale.ElasticPool.AutoScaler.Tests;

public class PoolStatsRowTests
{
    [Fact]
    public void ToUsageInfo_EmptyMetricsWindow_ReturnsNull()
    {
        // An aggregate-only query over zero DMV rows still returns one row, with every column NULL.
        var row = new PoolStatsRow();

        Assert.Null(row.ToUsageInfo("example-pool-1"));
    }

    [Fact]
    public void ToUsageInfo_MissingAverage_ReturnsNull()
    {
        var row = FullRow();
        row.LongDataIo = null;

        Assert.Null(row.ToUsageInfo("example-pool-1"));
    }

    [Fact]
    public void ToUsageInfo_FullRow_MapsEveryColumn()
    {
        var usage = FullRow().ToUsageInfo("example-pool-1");

        Assert.NotNull(usage);
        Assert.Equal("example-pool-1", usage.ElasticPoolName);
        Assert.Equal(8, usage.ElasticPoolCpuLimit);
        Assert.Equal(10m, usage.ShortAvgCpu);
        Assert.Equal(11m, usage.LongAvgCpu);
        Assert.Equal(12m, usage.ShortWorkersPercent);
        Assert.Equal(13m, usage.LongWorkersPercent);
        Assert.Equal(14m, usage.ShortInstanceCpu);
        Assert.Equal(15m, usage.LongInstanceCpu);
        Assert.Equal(16m, usage.ShortDataIo);
        Assert.Equal(17m, usage.LongDataIo);
    }

    private static PoolStatsRow FullRow() => new()
    {
        ElasticPoolCpuLimit = 8,
        ShortAvgCpu = 10m,
        LongAvgCpu = 11m,
        ShortWorkers = 12m,
        LongWorkers = 13m,
        ShortInstCpu = 14m,
        LongInstCpu = 15m,
        ShortDataIo = 16m,
        LongDataIo = 17m
    };
}
