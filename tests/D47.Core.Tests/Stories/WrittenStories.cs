using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>An invented story document with every part of the format in it.</summary>
internal static class WrittenStories
{
    /// <summary>Two beats of two chapters of two objectives. Each line's words say where it is; private text says PRIVATE.</summary>
    public const string Document =
        """
        # Sample Title

        id: sample-title
        tagline: One sample sentence.
        genre: Whydunit

        starts:

        narrator: story starts

        ends:

        narrator: story ends

        ## Genre

        ### Whydunit

        note: PRIVATE genre answer

        ## Blurb

        The sample blurb
        runs on.

        Its second paragraph.

        ## Cast

        ### narrator

        ### core

        which: kex

        ### pat

        name: Pat Sample
        role: sample mechanic
        who: A sample person.
        link: 0.6

        ## Beat: B1

        note: PRIVATE beat answer
        over two lines

        starts:

        pat: B1 starts

        ends:

        pat: B1 ends

        ### Chapter: C1

        note: PRIVATE chapter answer
        boards: pat

        starts:

        core: C1 starts

        ends:

        core: C1 ends

        #### Objective: O1

        do: bounty
        count: 3
        why: O1 why

        starts:

        narrator: O1 starts

        ends:

        narrator: O1 ends

        #### Objective: O2

        do: footfall
        count: 1
        why: O2 why

        starts:

        narrator: O2 starts

        ends:

        narrator: O2 ends

        ### Chapter: C2

        <!-- PRIVATE comment
        on two lines -->

        starts:

        core: C2 starts

        ends:

        core: C2 ends

        #### Objective: O3

        do: claim
        why: O3 why

        #### Objective: O4

        leaves: pat

        ##### Step

        do: mine
        count: 1,000
        commodity: gold
        why: O4 first why

        ##### Step

        do: dock
        find: station
        why: O4 second why

        ## Beat: B2

        starts:

        pat: B2 starts

        ends:

        pat: B2 ends

        ### Chapter: C3

        #### Objective: O5

        do: srv
        count: 1
        why: O5 why

        ### Chapter: C4

        #### Objective: O6

        do: srv
        count: 1
        why: O6 why

        ends:

        pat: O6 ends
        say: oh six ends
        image: a sample door
        """;

    /// <summary>The document with <paramref name="old"/>, which is in it once, replaced.</summary>
    public static string With(string old, string replacement)
    {
        var document = Document.ReplaceLineEndings("\n");
        var from = document.IndexOf(old, StringComparison.Ordinal);

        Assert.True(from >= 0 && document.IndexOf(old, from + 1, StringComparison.Ordinal) < 0, $"\"{old}\" is not in the document once.");

        return document.Replace(old, replacement, StringComparison.Ordinal);
    }

    /// <summary>The document with the Commander as a speaker, who says <paramref name="line"/> in place of the first line of the beat B1.</summary>
    public static string WithCommander(string line = "cmdr: B1 starts") =>
        With("### pat", "### cmdr\n\n### pat").Replace("pat: B1 starts", line, StringComparison.Ordinal);

    /// <summary>The number of the line of <paramref name="document"/> that is <paramref name="line"/>.</summary>
    public static int LineOf(string document, string line) =>
        Array.IndexOf(document.ReplaceLineEndings("\n").Split('\n'), line) + 1;
}
