using D47.Core.Callouts;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>"It's why we have pronouns".</summary>
public class SpokenReferentTests
{
    private const string Name = "Scorpii Sector BB-O a6-2";

    private static readonly DateTimeOffset Start = new(2026, 8, 23, 20, 0, 0, TimeSpan.Zero);

    private static string Say(SpokenReferent referent, string text, TimeSpan after = default) =>
        referent.Speak(text, [Name], Start + after);

    /// <summary>The first line says the name.</summary>
    [Fact]
    public void TheFirstMentionSurvives()
    {
        var referent = new SpokenReferent();

        Assert.Equal($"Arrived in {Name}.", Say(referent, $"Arrived in {Name}."));
    }

    /// <summary>And the second line does not.</summary>
    [Fact]
    public void TheNextLineSaysItInstead()
    {
        var referent = new SpokenReferent();

        Say(referent, $"Arrived in {Name}.");

        Assert.Equal(
            "It has a lore entry.",
            Say(referent, $"{Name} has a lore entry.", TimeSpan.FromSeconds(20)));
    }

    /// <summary>
    /// Within one line the first mention still survives and the rest go, so a line never opens with a
    /// dangling pronoun.
    /// </summary>
    [Fact]
    public void WithinOneLineOnlyTheRepeatsGo()
    {
        var referent = new SpokenReferent();

        Assert.Equal(
            $"{Name} has a station. It has high grade emissions.",
            Say(referent, $"{Name} has a station. {Name} has high grade emissions."));
    }

    [Fact]
    public void ARunOfLinesSaysItOnlyForTheSubject()
    {
        var referent = new SpokenReferent();

        var said = new[]
        {
            Say(referent, $"Arrived in {Name}."),
            Say(referent, $"{Name} is unexplored.", TimeSpan.FromSeconds(5)),
            Say(referent, $"No stations in {Name}.", TimeSpan.FromSeconds(9)),
            Say(referent, $"{Name} holds high grade emissions.", TimeSpan.FromSeconds(14)),
        };

        Assert.Equal($"Arrived in {Name}.", said[0]);
        Assert.Equal("It is unexplored.", said[1]);
        Assert.Equal($"No stations in {Name}.", said[2]);
        Assert.Equal("It holds high grade emissions.", said[3]);
    }

    /// <summary>A second system clears the referent rather than being pronouned.</summary>
    [Fact]
    public void TwoSystemsInOneLineLeaveBothNamed()
    {
        var referent = new SpokenReferent();

        Say(referent, $"Arrived in {Name}.");

        var both = referent.Speak(
            $"Sol is 40 light years from {Name}.", [Name, "Sol"], Start + TimeSpan.FromSeconds(10));

        Assert.Equal($"Sol is 40 light years from {Name}.", both);

        // And the referent is gone, so the line after it introduces the name again rather than reaching back
        // over the ambiguous one.
        Assert.Equal(
            $"{Name} is unexplored.",
            Say(referent, $"{Name} is unexplored.", TimeSpan.FromSeconds(20)));
    }

    /// <summary>It expires.</summary>
    [Fact]
    public void ItStopsMeaningAnythingAfterAWhile()
    {
        var referent = new SpokenReferent { Holds = TimeSpan.FromMinutes(3) };

        Say(referent, $"Arrived in {Name}.");

        Assert.Equal(
            $"{Name} is unexplored.",
            Say(referent, $"{Name} is unexplored.", TimeSpan.FromMinutes(4)));
    }

    /// <summary>
    /// The pronoun starts a sentence like a word that starts sentences. "it is unexplored" at the head
    /// of a line is the difference between sounding written and sounding substituted.
    /// </summary>
    [Fact]
    public void ItIsCapitalisedWhereASentenceStarts()
    {
        var referent = new SpokenReferent();

        Say(referent, $"Arrived in {Name}.");

        Assert.Equal(
            "It is unexplored. It has no stations.",
            Say(referent, $"{Name} is unexplored. {Name} has no stations.", TimeSpan.FromSeconds(5)));
    }

    /// <summary>A line about no system at all is untouched, and forgets nothing it should keep.</summary>
    [Fact]
    public void ALineAboutNothingIsLeftAlone()
    {
        var referent = new SpokenReferent();

        Assert.Equal("Fuel is low.", referent.Speak("Fuel is low.", [], Start));
    }

    /// <summary>After a station's name, "it" would point at the station.</summary>
    [Fact]
    public void ASystemAfterAStationKeepsItsName()
    {
        var referent = new SpokenReferent();

        Assert.Equal(
            "Ship's log, LTT 7786. Next: dock at Wolff's Haven in LTT 7786.",
            referent.Speak("Ship's log, LTT 7786. Next: dock at Wolff's Haven in LTT 7786.", ["LTT 7786"], Start));

        Assert.Equal(
            "Dock at Wolff's Haven in LTT 7786.",
            referent.Speak("Dock at Wolff's Haven in LTT 7786.", ["LTT 7786"], Start + TimeSpan.FromSeconds(5)));

        Assert.Equal(
            "Arrived in LTT 7786. No stations in LTT 7786.",
            referent.Speak("Arrived in LTT 7786. No stations in LTT 7786.", ["LTT 7786"], Start + TimeSpan.FromSeconds(9)));
    }

    [Theory]
    [InlineData("Nobody has set foot on Eotienses ABC 2 c.", "Nobody has set foot on Eotienses ABC 2 c.")]
    [InlineData("Eotienses is unexplored.", "It is unexplored.")]
    [InlineData("Eotienses 2 has biology.", "Eotienses 2 has biology.")]
    [InlineData("Docked in Eotienses and refuelled.", "Docked in Eotienses and refuelled.")]
    public void ABodyNameKeepsItsSystemName(string line, string spoken)
    {
        var referent = new SpokenReferent();

        referent.Speak("Arrived in Eotienses.", ["Eotienses"], Start);

        Assert.Equal(spoken, referent.Speak(line, ["Eotienses"], Start + TimeSpan.FromSeconds(20)));
    }

    [Theory]
    [InlineData("Home. Welcome back to Sol.")]
    [InlineData("You've done it. You arrived at Sol.")]
    [InlineData("Next jump is a white dwarf at Sol. Throttle down on arrival.")]
    [InlineData("2 jumps remaining. Next is a white dwarf, Sol. Throttle down on arrival.")]
    [InlineData("1 jump remaining. Next is Sol, a white dwarf — not scoopable.")]
    [InlineData("Plotting the course to Sol.")]
    [InlineData("Arrival confirmed. Sol, well done.")]
    [InlineData("The border runs between Sol and the next sector.")]
    [InlineData("Next jump: Sol is a white dwarf.")]
    [InlineData("Welcome home. Sol's star is scoopable.")]
    [InlineData("Course laid in. Sol next.")]
    public void ANameThatIsNotTheSubjectIsSaidAgain(string line)
    {
        var referent = new SpokenReferent();

        Assert.Equal(line, referent.Speak(line, ["Sol"], Start));
        Assert.Equal(line, referent.Speak(line, ["Sol"], Start + TimeSpan.FromSeconds(20)));
    }

    [Theory]
    [InlineData("Sol is a neutron star — no fuel there.", "It is a neutron star — no fuel there.")]
    [InlineData("Sol could be running high grade emissions for Iron.", "It could be running high grade emissions for Iron.")]
    [InlineData("Route warning. Sol is a white dwarf.", "Route warning. It is a white dwarf.")]
    [InlineData("Sol hasn’t been scanned.", "It hasn’t been scanned.")]
    public void ANameThatStartsASentenceBeforeAVerbBecomesIt(string line, string spoken)
    {
        var referent = new SpokenReferent();

        referent.Speak("Arrived in Sol.", ["Sol"], Start);

        Assert.Equal(spoken, referent.Speak(line, ["Sol"], Start + TimeSpan.FromSeconds(20)));
    }
}
