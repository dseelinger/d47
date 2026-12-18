using System.Text.Json;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Knowledge.Tests;

public sealed class ASpanshSystemSummaryGivesASurveyTests
{
    private static SystemSurvey Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        return SpanshStarSystemService.ReadSurvey(document.RootElement);
    }

    [Fact]
    public void ARecordWithABodyCountAndThreeStarsCountsBoth()
    {
        var survey = Read("""
            {"name":"Sol","body_count":28,"population":22780919531,"bodies":[
              {"type":"Star"},{"type":"Star"},{"type":"Star"}]}
            """);

        Assert.Equal("Sol", survey.Name);
        Assert.Equal(28, survey.BodyCount);
        Assert.Equal(3, survey.KnownBodies);
    }

    [Fact]
    public void ARecordWithNoBodyCountOrBodiesIsEmpty()
    {
        var survey = Read("""{"name":"Nowhere","population":0}""");

        Assert.Null(survey.BodyCount);
        Assert.Equal(0, survey.KnownBodies);
        Assert.Equal(0, survey.Population);
    }

    [Fact]
    public void APopulatedRecordKeepsItsPopulation()
    {
        Assert.Equal(22780919531, Read("""{"name":"Sol","population":22780919531}""").Population);
    }

    [Fact]
    public void ABodyThatIsNeitherAStarNorAPlanetIsNotCounted()
    {
        var survey = Read("""
            {"name":"Pair","bodies":[{"type":"Star"},{"type":"Barycentre"},{"type":"Planet"},{"type":"Station"}]}
            """);

        Assert.Equal(2, survey.KnownBodies);
    }
}
