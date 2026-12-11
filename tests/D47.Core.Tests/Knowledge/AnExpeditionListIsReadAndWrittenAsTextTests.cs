using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AnExpeditionListIsReadAndWrittenAsTextTests
{
    private static string[] SystemsOf(string text) => [.. ExpeditionList.Parse(text).Stops.Select(stop => stop.System)];

    [Fact]
    public void OneLineIsOneStopAndBlankLinesAndABomAreIgnored()
    {
        var parsed = ExpeditionList.Parse("﻿  Sol  \r\n\r\n   \nMaia\rColonia\n");

        Assert.Equal(["Sol", "Maia", "Colonia"], parsed.Stops.Select(stop => stop.System));
        Assert.All(parsed.Stops, stop => Assert.Null(stop.Note));
        Assert.Null(parsed.Refusal);
    }

    [Fact]
    public void ASystemListedTwiceIsTwoStops() =>
        Assert.Equal(["Sol", "Maia", "Sol"], SystemsOf("Sol\nMaia\nSol"));

    [Fact]
    public void WithoutAHeaderTheFirstCellIsTheSystemAndTheSecondTheNote()
    {
        var parsed = ExpeditionList.Parse("Sol,Start here\nMaia\tBeautiful\nColonia,\n\"Eol Prou, RS-T d3-94\",\"Say \"\"hello\"\"\"");

        Assert.Equal(["Sol", "Maia", "Colonia", "Eol Prou, RS-T d3-94"], parsed.Stops.Select(stop => stop.System));
        Assert.Equal(["Start here", "Beautiful", null, "Say \"hello\""], parsed.Stops.Select(stop => stop.Note));
    }

    [Theory]
    [InlineData("System Name")]
    [InlineData("system")]
    [InlineData("NAME")]
    public void AHeaderCellNamesTheSystemColumnAndIsNotAStop(string heading)
    {
        var parsed = ExpeditionList.Parse($"Note,{heading}\nStart here,Sol\nNext,Maia");

        Assert.Equal(["Sol", "Maia"], parsed.Stops.Select(stop => stop.System));
        Assert.Equal(["Start here", "Next"], parsed.Stops.Select(stop => stop.Note));
    }

    [Theory]
    [InlineData("Notes")]
    [InlineData("note")]
    public void AHeaderCellNamesTheNoteColumn(string heading)
    {
        var parsed = ExpeditionList.Parse($"Id\tSystem\t{heading}\n1\tSol\tStart\n2\tMaia\t");

        Assert.Equal(["Sol", "Maia"], parsed.Stops.Select(stop => stop.System));
        Assert.Equal(["Start", null], parsed.Stops.Select(stop => stop.Note));
    }

    [Fact]
    public void AHeaderWithNoNoteColumnLeavesNotesEmpty()
    {
        var parsed = ExpeditionList.Parse("Name,Id\nSol,1");

        Assert.Equal("Sol", Assert.Single(parsed.Stops).System);
        Assert.Null(parsed.Stops[0].Note);
    }

    [Fact]
    public void AFirstLineWithoutADelimiterIsAStopEvenWhenItReadsName() =>
        Assert.Equal(["Name", "Sol"], SystemsOf("Name\nSol"));

    [Fact]
    public void FiveHundredStopsAreReadAndMoreAreRefusedWhole()
    {
        var most = string.Join('\n', Enumerable.Range(0, ExpeditionList.MostStops).Select(i => $"S{i}"));
        var tooMany = most + "\nOne more";

        Assert.Equal(ExpeditionList.MostStops, ExpeditionList.Parse(most).Stops.Count);

        var refused = ExpeditionList.Parse(tooMany);

        Assert.Empty(refused.Stops);
        Assert.Contains("500", refused.Refusal);
    }

    [Fact]
    public async Task AnExactMatchInAnyCaseTakesTheGalaxysSpellingAddressAndPosition()
    {
        var service = new Names { ["sol"] = new SystemNameMatch("Sol", 10477373803, new StarPosition(0, 0, 0)) };

        var result = await ExpeditionList.ResolveAsync(ExpeditionList.Parse("sol,Start").Stops, service, CancellationToken.None);

        var stop = Assert.Single(result!.Stops);
        Assert.Equal("Sol", stop.System);
        Assert.Equal(10477373803, stop.SystemAddress);
        Assert.Equal(new StarPosition(0, 0, 0), stop.Position);
        Assert.Equal("Start", stop.Note);
        Assert.Empty(result.Unplaced);
    }

    [Fact]
    public async Task ANameWithNoExactMatchIsKeptAsWrittenWithNoPosition()
    {
        var service = new Names { ["sol"] = new SystemNameMatch("Sol", 1, new StarPosition(0, 0, 0)) };

        var result = await ExpeditionList.ResolveAsync(ExpeditionList.Parse("Soll,Typo").Stops, service, CancellationToken.None);

        var stop = Assert.Single(result!.Stops);
        Assert.Equal("Soll", stop.System);
        Assert.Null(stop.Position);
        Assert.Null(stop.SystemAddress);
        Assert.Equal("Typo", stop.Note);
        Assert.Equal(["Soll"], result.Unplaced);
    }

    [Fact]
    public async Task WithNoServiceEveryStopIsKeptAsWritten()
    {
        var result = await ExpeditionList.ResolveAsync(ExpeditionList.Parse("Sol\nMaia").Stops, null, CancellationToken.None);

        Assert.Equal(["Sol", "Maia"], result!.Stops.Select(stop => stop.System));
        Assert.Equal(["Sol", "Maia"], result.Unplaced);
    }

    [Fact]
    public async Task AFailedLookupKeepsThatStopAndTheRestStillResolve()
    {
        var service = new Names { ["maia"] = new SystemNameMatch("Maia", 2, new StarPosition(1, 2, 3)) };
        service.FailOn.Add("sol");

        var result = await ExpeditionList.ResolveAsync(ExpeditionList.Parse("Sol\nMaia").Stops, service, CancellationToken.None);

        Assert.Null(result!.Stops[0].Position);
        Assert.Equal(new StarPosition(1, 2, 3), result.Stops[1].Position);
        Assert.Equal(["Sol"], result.Unplaced);
    }

    [Fact]
    public async Task EachDistinctNameIsLookedUpOnceAndOneAtATime()
    {
        var service = new Names { ["sol"] = new SystemNameMatch("Sol", 1, new StarPosition(0, 0, 0)) };

        var result = await ExpeditionList.ResolveAsync(
            ExpeditionList.Parse("Sol\nSOL\nMaia\nSol").Stops, service, CancellationToken.None);

        Assert.Equal(4, result!.Stops.Count);
        Assert.Equal(["Sol", "Maia"], service.Asked);
        Assert.Equal(1, service.MostAtOnce);
    }

    [Fact]
    public async Task ACancelledResolveReturnsNothing()
    {
        using var source = new CancellationTokenSource();
        var service = new Names { ["sol"] = new SystemNameMatch("Sol", 1, new StarPosition(0, 0, 0)) };
        service.OnAsk = () => source.Cancel();

        var result = await ExpeditionList.ResolveAsync(
            ExpeditionList.Parse("Sol\nMaia\nColonia").Stops, service, source.Token);

        Assert.Null(result);
        Assert.Equal(["Sol"], service.Asked);
    }

    [Fact]
    public async Task ACancelledLookupReturnsNothing()
    {
        var service = new Names { Throw = new OperationCanceledException() };

        var result = await ExpeditionList.ResolveAsync(ExpeditionList.Parse("Sol").Stops, service, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public void AnExpeditionIsWrittenWithAHeaderAndOneLinePerStopInOrder()
    {
        var expedition = new Expedition
        {
            Stops =
            [
                new ExpeditionStop("Sol") { Note = "Start" },
                new ExpeditionStop("Maia"),
                new ExpeditionStop("Sol"),
            ],
        };

        Assert.Equal("System Name,Note\nSol,Start\nMaia,\nSol,", ExpeditionList.Format(expedition));
    }

    [Fact]
    public void ACellHoldingACommaOrAQuoteIsQuoted()
    {
        var expedition = new Expedition
        {
            Stops = [new ExpeditionStop("Eol Prou, RS-T d3-94") { Note = "Say \"hello\"" }],
        };

        Assert.Equal("System Name,Note\n\"Eol Prou, RS-T d3-94\",\"Say \"\"hello\"\"\"", ExpeditionList.Format(expedition));
    }

    [Fact]
    public void ParsingTheWrittenTextGivesTheSameNamesAndNotesBack()
    {
        var expedition = new Expedition
        {
            Stops =
            [
                new ExpeditionStop("Sol") { Note = "Start, then \"go\"" },
                new ExpeditionStop("Name"),
                new ExpeditionStop("Maia") { Note = "Beautiful" },
                new ExpeditionStop("Sol"),
            ],
        };

        var parsed = ExpeditionList.Parse(ExpeditionList.Format(expedition));

        Assert.Equal(expedition.Stops.Select(stop => stop.System), parsed.Stops.Select(stop => stop.System));
        Assert.Equal(expedition.Stops.Select(stop => stop.Note), parsed.Stops.Select(stop => stop.Note));
    }

    private sealed class Names : IStarSystemService
    {
        private readonly Dictionary<string, SystemNameMatch> _known = new(StringComparer.OrdinalIgnoreCase);

        private int _inFlight;

        public SystemNameMatch this[string key]
        {
            set => _known[key] = value;
        }

        public List<string> Asked { get; } = [];

        public HashSet<string> FailOn { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Exception? Throw { get; init; }

        public Action? OnAsk { get; set; }

        public int MostAtOnce { get; private set; }

        public async Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken)
        {
            MostAtOnce = Math.Max(MostAtOnce, Interlocked.Increment(ref _inFlight));

            try
            {
                Asked.Add(typed);
                OnAsk?.Invoke();
                await Task.Yield();

                if (Throw is not null)
                {
                    throw Throw;
                }

                if (FailOn.Contains(typed))
                {
                    throw new HttpRequestException("down");
                }

                return _known.TryGetValue(typed, out var match) ? [match] : [];
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
