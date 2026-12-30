using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using Xunit;
using static D47.Core.Tests.Conversation.TurnRuns;
using static D47.Core.Tests.Conversation.TurnLoops;

namespace D47.Core.Tests.Conversation;

/// <summary>A course phrase with a destination no phrase names goes to the model rather than to a near-miss offer.</summary>
public class ANamedDestinationIsLeftToTheModelTests
{
    private readonly FakeLlmProvider _provider = FakeLlmProvider.Answering("From the model.");

    private readonly List<string> _ran = [];

    [Theory]
    [InlineData("set course for Diaguandri")]
    [InlineData("set course for Sol")]
    [InlineData("set course for there")]
    [InlineData("um, set course for Sol please")]
    [InlineData("set a course for Sol")]
    [InlineData("set course to Sol")]
    [InlineData("set course Sol")]
    [InlineData("plot a course to Sol")]
    [InlineData("plot a route there")]
    [InlineData("take me there")]
    [InlineData("take us there")]
    [InlineData("navigate there")]
    [InlineData("navigate to Sol")]
    [InlineData("set course for my squadron")]
    public async Task TheModelTakesIt(string said)
    {
        var loop = Loop(_provider);

        var result = await RunAsync(loop, said);

        Assert.Equal(TurnRoute.Model, result.Route);
        Assert.False(loop.Offers.IsStanding);
        Assert.Equal(1, _provider.CallCount);
        Assert.Empty(_ran);
    }

    [Theory]
    [InlineData("set coarse for home", "Did you mean 'set course for home'?")]
    [InlineData("take be home", "Did you mean 'take me home'?")]
    [InlineData("set a curse", "Did you mean 'set a course'?")]
    [InlineData("take be back", "Did you mean 'take me back'?")]
    public async Task AMisheardCommandWordIsStillOffered(string said, string offer)
    {
        var result = await RunAsync(Loop(_provider), said);

        Assert.Equal(TurnRoute.Offer, result.Route);
        Assert.Equal(offer, result.Text);
        Assert.Equal(0, _provider.CallCount);
    }

    [Theory]
    [InlineData("set course for home", "plot_course")]
    [InlineData("take me home", "plot_course")]
    [InlineData("navigate home", "plot_course")]
    [InlineData("set course for my carrier", "plot_course")]
    [InlineData("set course for Jameson", "plot_course")]
    [InlineData("set course for objective", AdventureCapability.SetCourseTool)]
    public async Task ADestinationWithAPhraseRunsWithoutTheModel(string said, string tool)
    {
        await RunAsync(Loop(_provider), said);

        Assert.Equal([tool], _ran);
        Assert.Equal(0, _provider.CallCount);
    }

    [Fact]
    public async Task WithNoModelTheOfferIsMade()
    {
        var loop = Loop(null);

        var result = await RunAsync(loop, "set course for Diaguandri");

        Assert.Equal(TurnRoute.Offer, result.Route);
        Assert.Contains("'set course for home'", result.Text, StringComparison.Ordinal);
        Assert.True(loop.Offers.IsStanding);
    }

    private TurnLoop Loop(FakeLlmProvider? provider)
    {
        var registry = CapabilityRegistry.Build(
        [
            Spy(NavigationCapability.Id, Tool("plot_course")),
            Spy(
                "adventures",
                Tool(AdventureCapability.SetCourseTool, "set course for objective", "set course for my objective")),
            Spy("panel", Tool("go_back", "take me back")),
        ]);

        DynamicCommand[] dynamic =
        [
            .. HomeCourse.Phrases(() => "Kestrel Reach"),
            .. CarrierCourse.CourseSpellings.Concat(BookmarkCourse.Spellings("Jameson")).Select(Plot),
        ];

        return Build(registry, provider, new KeywordRouter(registry, () => dynamic));
    }

    private static DynamicCommand Plot(string phrase) => new(
        phrase,
        NavigationCapability.Id,
        "plot_course",
        new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = "Deciat" });

    private static CapabilityDescriptor Spy(string id, ToolDefinition tool) => new()
    {
        Id = id,
        Group = "Test",
        Name = id,
        Summary = "Records what ran.",
        Tools = [tool],
    };

    private ToolDefinition Tool(string name, params string[] phrases) => new()
    {
        Name = name,
        Description = "Records that it ran.",
        SendsInput = true,
        Parameters = name == "plot_course" ? [ToolParameter.Text("system", "Where to.", required: true)] : [],
        Commands = [.. phrases.Select(phrase => new ToolCommandPhrase(phrase))],
        Handler = (_, _) =>
        {
            _ran.Add(name);
            return Task.FromResult(ToolResult.Ok($"Ran {name}."));
        },
    };
}
