using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The home remark follows the flying Commander's home, whatever order startup ran in.</summary>
public class ArrivingHomeUsesTheFlyingCommandersHomeTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("3311-01-01T00:00:00Z");

    private static (CalloutEngine Engine, SettingsService Settings) Started(string? commandersHome)
    {
        var install = new MemoryInstall();
        var settings = new SettingsService(
            new SettingsStore(install.Paths, install.Files, NullLogger<SettingsStore>.Instance),
            new SecretStore(install.Paths, new ReversibleProtector(), install.Files, NullLogger<SecretStore>.Instance),
            new D47Settings
            {
                Callouts = new CalloutSettings { HomeSystem = "Sol" },
                Commanders = [new CommanderSettings { CommanderFid = "F1", HomeSystem = commandersHome }],
            },
            NullLogger<SettingsService>.Instance);

        var engine = new CalloutEngine(NullLogger<CalloutEngine>.Instance).Add(new ArrivalCallout());
        ShippedCallouts.Apply(engine, settings, Start);
        settings.UseCommander("F1", "Jameson");
        return (engine, settings);
    }

    private static CommanderGameState In(string system)
    {
        var store = new GameStateStore();
        store.Apply(Parse("""{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));
        store.Apply(Parse($$"""{"timestamp":"3311-01-01T00:00:01Z","event":"FSDJump","StarSystem":"{{system}}","JumpDist":1}"""));
        return store.Active!;
    }

    private static JournalEvent Parse(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static bool SaysHome(CalloutEngine engine, string system) =>
        engine.Callouts.OfType<ArrivalCallout>().Single()
            .Examine(new CalloutContext(Start.AddSeconds(1), false, In(system), GameStatus.Unknown, NavRoute.None, []))
            .Any(a => a.Key == "arrival.home");

    [Fact]
    public void TheCommandersHomeIsSaidAndTheInstallationValueIsNot()
    {
        var (engine, _) = Started("Shinrarta Dezhra");

        Assert.False(SaysHome(engine, "Sol"));
        Assert.True(SaysHome(engine, "Shinrarta Dezhra"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ACommanderWithoutAHomeHearsNoHomeRemarkAnywhere(string? blank)
    {
        var (engine, _) = Started(blank);

        Assert.False(SaysHome(engine, "Sol"));
    }
}
