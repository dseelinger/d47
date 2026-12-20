using System.Text;
using D47.App.Panel;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Knowledge;

public sealed class TheCommodityIndexIsDownloadedOnlyWhenStaleTests
{
    private const string Folder = @"C:\d47-test\data\commodities";

    private static readonly string Copy = Path.Combine(Folder, CommodityIndexStore.FileName);

    private readonly MemoryFileSystem _files = new();

    private readonly List<int> _fetches = [];

    private DateTimeOffset _now;

    private byte[]? _served = IndexText("freshgood");

    private static byte[] IndexText(string symbol) => Encoding.UTF8.GetBytes(
        "# built 2026-12-20T09:00:00Z\n# dump 2026-12-20T06:00:00Z\n" + CommodityIndex.Header + "\n"
        + symbol + "\t200\t900\t3\t190\t180\t2\n");

    private CommodityIndexStore Store() => new(
        Folder,
        _files,
        () => _now,
        NullLogger.Instance,
        _ =>
        {
            _fetches.Add(_fetches.Count);
            return Task.FromResult(_served);
        });

    /// <summary>Writes the copy on disk and sets the clock <paramref name="age"/> after its write time.</summary>
    private void HeldFor(TimeSpan age)
    {
        _files.WriteBytes(Copy, IndexText("oldgood"));
        _now = new DateTimeOffset(_files.Stat(Copy)!.Value.Written, TimeSpan.Zero) + age;
    }

    private static string Only(CommodityIndex? index) => Assert.Single(Assert.IsType<CommodityIndex>(index).Rows).Symbol;

    [Fact]
    public async Task ACopyUnderTwentyHoursOldIsNotReplaced()
    {
        HeldFor(TimeSpan.FromMinutes(1199));

        var index = await Store().GetAsync(TestContext.Current.CancellationToken);

        Assert.Empty(_fetches);
        Assert.Equal("oldgood", Only(index));
    }

    [Fact]
    public async Task ACopyOverTwentyHoursOldIsReplaced()
    {
        HeldFor(TimeSpan.FromMinutes(1201));

        var index = await Store().GetAsync(TestContext.Current.CancellationToken);

        Assert.Single(_fetches);
        Assert.Equal("freshgood", Only(index));
        Assert.Equal(_served, _files.ReadBytes(Copy));
    }

    [Fact]
    public async Task AFailedDownloadIsNotTriedAgainWithinTheHour()
    {
        HeldFor(TimeSpan.FromHours(21));
        _served = null;
        var store = Store();

        var first = await store.GetAsync(TestContext.Current.CancellationToken);
        _now += TimeSpan.FromMinutes(59);
        await store.GetAsync(TestContext.Current.CancellationToken);

        Assert.Equal("oldgood", Only(first));
        Assert.Single(_fetches);

        _now += TimeSpan.FromMinutes(2);
        await store.GetAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, _fetches.Count);
    }

    [Fact]
    public async Task ADownloadThatDoesNotParseLeavesTheOldCopyInUse()
    {
        HeldFor(TimeSpan.FromHours(21));
        var before = _files.ReadBytes(Copy);
        _served = Encoding.UTF8.GetBytes("<html>Not found</html>");

        var index = await Store().GetAsync(TestContext.Current.CancellationToken);

        Assert.Single(_fetches);
        Assert.Equal("oldgood", Only(index));
        Assert.Equal(before, _files.ReadBytes(Copy));
    }

    [Fact]
    public async Task WithNoCopyAndNoDownloadThereIsNoIndex()
    {
        _now = DateTimeOffset.UnixEpoch;
        _served = null;

        Assert.Null(await Store().GetAsync(TestContext.Current.CancellationToken));
        Assert.Null(_files.Stat(Copy));
    }
}
