using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Listening;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Listening;

/// <summary>The names transcription is biased towards.</summary>
public class ProperNounTests
{
    private static CommanderGameState StateFrom(params string[] lines) => JournalScript.State(
    [
        """{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        .. lines,
    ]);

    /// <summary>No Commander at all is no list.</summary>
    [Fact]
    public void NothingKnownOffersOnlyWhatD47AlreadyShips()
    {
        Assert.Empty(ProperNouns.From(null));

        var fresh = ProperNouns.From(StateFrom());

        var engineers = D47.Core.Knowledge.EngineerDirectory.All.Select(engineer => engineer.Name).ToList();

        Assert.NotEmpty(fresh);
        Assert.Equal("gear", fresh[0]);
        Assert.All(
            fresh.SkipWhile(name => !engineers.Contains(name)),
            name => Assert.Contains(name, engineers));
    }

    [Fact]
    public void TheShipAisNamesLeadTheList()
    {
        var names = ProperNouns.From(
            StateFrom("""{"timestamp":"3311-01-01T00:01:00Z","event":"Docked","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial"}"""),
            shipAi: ["Cora", "D47"]);

        Assert.Equal(["Cora", "D47"], names.Take(2));
        Assert.Contains("Shinrarta Dezhra", names);
    }

    [Fact]
    public void TheShipAisNamesAreOfferedWithNoCommander() =>
        Assert.Equal(["Cora", "D47"], ProperNouns.From(null, shipAi: ["Cora", "D47"]));

    [Fact]
    public void WhereTheCommanderIsAndWhatTheyFlyAreOffered()
    {
        var names = ProperNouns.From(StateFrom(
            """{"timestamp":"3311-01-01T00:01:00Z","event":"Docked","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial"}""",
            """{"timestamp":"3311-01-01T00:02:00Z","event":"Loadout","Ship":"Anaconda","ShipName":"Bold Endeavour"}"""));

        // These are exactly the words a general-purpose recogniser has never seen, and where it fails
        // silently — a misheard system name comes back as a plausible English phrase.
        Assert.Contains("Shinrarta Dezhra", names);
        Assert.Contains("Jameson Memorial", names);
        Assert.Contains("Bold Endeavour", names);
        Assert.Contains("Anaconda", names);
    }

    [Fact]
    public void TheHomeSystemFollowsWhereTheCommanderIs()
    {
        var names = ProperNouns.From(
            StateFrom("""{"timestamp":"3311-01-01T00:01:00Z","event":"Docked","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial"}"""),
            home: "Eurybia");

        Assert.Equal(["Shinrarta Dezhra", "Jameson Memorial", "Eurybia"], names.Take(3));
    }

    [Fact]
    public void TheNewestBookmarksFollowTheFleetUpToTheirShare()
    {
        var bookmarks = Enumerable.Range(0, 30)
            .Select(number => new Bookmark(
                $"Label {number}", $"Marked System {number}", DateTimeOffset.UnixEpoch.AddDays(-number), BookmarkKind.Station, $"Port {number}"))
            .ToList();

        var names = ProperNouns.From(
            StateFrom(
                """{"timestamp":"3311-01-01T00:01:00Z","event":"Location","StarSystem":"Sol"}""",
                """{"timestamp":"3311-01-01T00:02:00Z","event":"StoredShips","StarSystem":"Sol","StationName":"Abraham Lincoln","ShipsHere":[{"ShipID":1,"ShipType":"Krait","Name":"Wandering Albatross","Value":1}],"ShipsRemote":[]}"""),
            bookmarks: bookmarks).ToList();

        var first = names.IndexOf("Label 0");

        Assert.True(names.IndexOf("Wandering Albatross") < first);
        Assert.Equal(["Label 0", "Port 0", "Marked System 0", "Label 1"], names.Skip(first).Take(4));
        Assert.Equal("gear", names[first + ProperNouns.BookmarkShare]);
    }

    [Fact]
    public void TheRouteAheadIsOfferedSoArrivalsAreNotSurprises()
    {
        var route = new NavRoute
        {
            Hops =
            [
                new RouteHop("Sol", "G"),
                new RouteHop("Wredguia WD-K d8-30", "M"),
                new RouteHop("Praea Euq QI-T d3-3", "N"),
            ],
        };

        var names = ProperNouns.From(
            StateFrom("""{"timestamp":"3311-01-01T00:01:00Z","event":"FSDJump","StarSystem":"Sol","JumpDist":1}"""),
            route);

        Assert.Contains("Wredguia WD-K d8-30", names);
        Assert.Contains("Praea Euq QI-T d3-3", names);
    }

    [Fact]
    public void ANameIsOfferedOnceHoweverManyPlacesItAppears()
    {
        var names = ProperNouns.From(StateFrom(
            """{"timestamp":"3311-01-01T00:01:00Z","event":"FSDJump","StarSystem":"Deciat","JumpDist":1}""",
            """{"timestamp":"3311-01-01T00:02:00Z","event":"CarrierStats","CarrierID":1,"Callsign":"K7Q-BQL","Name":"Bootstrap"}""",
            """{"timestamp":"3311-01-01T00:03:00Z","event":"CarrierLocation","CarrierID":1,"Callsign":"K7Q-BQL","StarSystem":"Deciat"}"""));

        // A repeated name spends the bias budget without adding a word.
        Assert.Single(names, name => name == "Deciat");
    }

    [Fact]
    public void TheListIsCappedSoItCannotDisplaceTheModelsOwnContext()
    {
        var many = Enumerable.Range(0, 200)
            .Select(index => new RouteHop($"Synthetic System {index}", "K"))
            .ToArray();

        var names = ProperNouns.From(
            StateFrom("""{"timestamp":"3311-01-01T00:01:00Z","event":"FSDJump","StarSystem":"Sol","JumpDist":1}"""),
            new NavRoute { Hops = many });

        // An overlong prompt does not fail loudly — it silently displaces the model's own context and makes
        // transcription worse than no biasing at all.
        Assert.True(names.Count <= ProperNouns.Limit);
    }

    [Fact]
    public void VeryShortNamesAreLeftOut()
    {
        var names = ProperNouns.From(StateFrom(
            """{"timestamp":"3311-01-01T00:01:00Z","event":"FSDJump","StarSystem":"Li","JumpDist":1}"""));

        // Two-letter fragments are already in every recogniser's vocabulary and would spend a slot that a
        // real name needs.
        Assert.DoesNotContain("Li", names);
    }
}
