using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace D47.Core.Tests;

/// <summary>No string literal in src/ names a third-party service outside the places allowed to.</summary>
[Trait("Category", "Gate")]
public sealed partial class NoTextNamesAThirdPartyServiceGateTests
{
    [GeneratedRegex(@"\b(?:Spansh|Inara|Canonn|Raven Colonial|EDDN|Ardent|EDSM|EDAstro)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ServiceName();

    [Fact]
    public void NoStringLiteralInSourceNamesAThirdPartyServiceOutsideTheAllowedPlaces()
    {
        var source = Path.Combine(RepositoryFolder.Root(), "src");
        var found = new List<string>();

        foreach (var path in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, path).Replace(Path.DirectorySeparatorChar, '/');
            var parts = relative.Split('/');

            if (parts.Any(part => part is "obj" or "bin" or "vendor") || relative.EndsWith("Configuration/EgressDisclosure.cs", StringComparison.Ordinal))
            {
                continue;
            }

            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path), new CSharpParseOptions(LanguageVersion.Preview), path, cancellationToken: TestContext.Current.CancellationToken);

            foreach (var token in tree.GetRoot(TestContext.Current.CancellationToken).DescendantTokens())
            {
                var isText = token.Parent switch
                {
                    LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.StringLiteralExpression),
                    InterpolatedStringTextSyntax => true,
                    _ => false,
                };

                if (isText && ServiceName().IsMatch(token.ValueText) && !IsAllowed(token, relative))
                {
                    var line = token.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    found.Add($"{relative}:{line}");
                }
            }
        }

        Assert.True(
            found.Count == 0,
            "These string literals name a third-party service outside Settings rows, the egress disclosure, "
            + "log calls, hosts and the listed exceptions:" + Environment.NewLine
            + string.Join(Environment.NewLine, found));
    }

    private static bool IsAllowed(SyntaxToken token, string relative)
    {
        var text = token.ValueText;

        // A setting key or a file name is an identifier, not text.
        if (text.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            || (text.All(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_') && text.Any(c => c is '.' or '-' or '_')))
        {
            return true;
        }

        // The notes that ColonisationProgress puts on its Settings row.
        if (relative == "D47.Core/Knowledge/ColonisationProgress.cs")
        {
            return true;
        }

        // Reporting a region first names Canonn on purpose (#2591): the offer, the tool's phrases and its replies, and the panel's tile and sent line (#2597).
        if (relative is "D47.Core/Capabilities/Builtin/RegionFirstReporting.cs" or "D47.App/Panel/RegionFirstPress.cs")
        {
            return true;
        }

        // The refusal lines a watch's save puts on its form fields.
        if (relative == "D47.Core/Watches/WatchSetup.cs")
        {
            return true;
        }

        foreach (var node in token.Parent!.Ancestors())
        {
            switch (node)
            {
                case ObjectCreationExpressionSyntax { Type: IdentifierNameSyntax { Identifier.Text: "SettingRow" } }:
                    return true;

                case InvocationExpressionSyntax invocation when InvokedName(invocation).StartsWith("Log", StringComparison.Ordinal):
                    return true;

                // The helper that builds the callout rows on the Settings page.
                case InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "Toggle" } }
                    when relative == "D47.Core/Capabilities/Builtin/CalloutCapability.cs":
                    return true;

                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "Remove", Expression: IdentifierNameSyntax { Identifier.Text: "secrets" } } }
                    when relative == "D47.App/AppHost.cs":
                    return true;

                case VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Parent: FieldDeclarationSyntax field } } declarator
                    when field.Modifiers.Any(SyntaxKind.ConstKeyword)
                        && (declarator.Identifier.Text is "Host" or "Endpoint" || declarator.Identifier.Text.EndsWith("Schema", StringComparison.Ordinal)):
                    return true;

                // Feeds the ColonisationProgress row note.
                case VariableDeclaratorSyntax { Identifier.Text: "NoKey" } when relative == "D47.Knowledge/RavenColonialPlanWriter.cs":
                    return true;

                // The footer mark Find shows while Spansh is asked.
                case VariableDeclaratorSyntax { Identifier.Text: "AskingMark" } when relative == "D47.App/Controls/FindDialog.cs":
                    return true;

                // The two lines on the next-system watch form that say where Galaxy search sends.
                case VariableDeclaratorSyntax { Identifier.Text: "GalaxyOffText" or "NextEgress" } when relative == "D47.App/Panel/WatchFormPage.cs":
                    return true;

                // The line under a search's filter values that says the filter sends nothing to Galaxy search's service.
                case VariableDeclaratorSyntax { Identifier.Text: "KeptSearch" } when relative == "D47.App/Controls/ColumnFilter.cs":
                    return true;

                // The line for a jump target with no record names the service that has none (#2917).
                case VariableDeclaratorSyntax { Identifier.Text: "NoRecordSaid" } when relative == "D47.Core/Callouts/UnrecordedTargetCallout.cs":
                    return true;

                // The words the local voices are taught to say, which are matched, not shown.
                case VariableDeclaratorSyntax { Identifier.Text: "Shipped" } when relative == "D47.Core/Speech/PronunciationOverrides.cs":
                    return true;

                // The ship note and the sentence naming stations left out of a ship search after EDSM's shipyard report.
                case VariableDeclaratorSyntax { Identifier.Text: "CrowdReported" } when relative == "D47.Core/Capabilities/Builtin/GalaxyCapability.cs":
                    return true;

                case MethodDeclarationSyntax { Identifier.Text: "StockLeftOutSaid" } when relative == "D47.Core/Capabilities/Builtin/GalaxyCapability.cs":
                    return true;

                // The answer that a system has no record names the service that has none (#3091).
                case MethodDeclarationSyntax { Identifier.Text: "DescribeUndiscovered" } when relative == "D47.Core/Capabilities/Builtin/GalaxyCapability.cs":
                    return true;

                case MethodDeclarationSyntax { Identifier.Text: "LeftOutSaid" } when relative == "D47.Core/Knowledge/OutfittingStockCheck.cs":
                    return true;

                // The two browser tooltips.
                case MethodDeclarationSyntax { Identifier.Text: "TitleRow" } when relative == "D47.App/Panel/ConstructionPage.cs":
                    return true;
            }
        }

        return false;
    }

    private static string InvokedName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        IdentifierNameSyntax name => name.Identifier.Text,
        GenericNameSyntax generic => generic.Identifier.Text,
        _ => "",
    };
}
