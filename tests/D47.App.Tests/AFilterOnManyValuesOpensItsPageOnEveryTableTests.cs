using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace D47.App.Tests;

/// <summary>Every table with a FILTER tile is given the panel's prompts, so a column with many values opens its page (#3095).</summary>
[Trait("Category", "Gate")]
public class AFilterOnManyValuesOpensItsPageOnEveryTableTests
{
    private static bool NamesPrompts(ExpressionSyntax expression) => expression switch
    {
        IdentifierNameSyntax name => name.Identifier.ValueText is "prompts" or "_prompts" or "Prompts",
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText == "Prompts",
        _ => false,
    };

    private static bool PassesPrompts(ArgumentListSyntax? arguments, InitializerExpressionSyntax? initializer = null) =>
        arguments?.Arguments.Any(argument => NamesPrompts(argument.Expression)) == true
        || initializer?.Expressions.OfType<AssignmentExpressionSyntax>()
            .Any(set => set.Left.ToString() == "Prompts" && NamesPrompts(set.Right)) == true;

    private static string Last(SyntaxNode name) => name.ToString().Split('.')[^1];

    private static string Where(SyntaxNode node)
    {
        var at = node.GetLocation().GetLineSpan();

        return $"{Path.GetFileName(at.Path)}:{at.StartLinePosition.Line + 1}";
    }

    private static bool DrawsAFilter(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax member
        && (Last(member.Expression), member.Name.Identifier.ValueText) is ("LedgerTables", "Arranger") or ("ColumnFilter", "Bar");

    [Fact]
    public void EveryFilteredTablePassesItsPromptsAndEveryPageThatDrawsOneIsGivenThem()
    {
        var nodes = AppSource.Files.SelectMany(file => file.Tree.GetRoot().DescendantNodes()).ToList();
        var calls = nodes.OfType<InvocationExpressionSyntax>().ToList();
        var made = nodes.OfType<ObjectCreationExpressionSyntax>().ToList();
        var types = nodes.OfType<ClassDeclarationSyntax>().ToList();

        var filters = calls.Where(DrawsAFilter).ToList();
        var missing = filters
            .Where(call => !PassesPrompts(call.ArgumentList))
            .Select(call => $"{Where(call)} draws a filter without its prompts")
            .ToList();

        var drawing = filters.Select(AppSource.EnclosingTypeName).Where(type => type != "LedgerTables").ToHashSet(StringComparer.Ordinal);
        Assert.Contains("EngineerDirectoryPage", drawing);

        // A derived page draws the table too, and a type that hands on prompts it was given needs them itself.
        for (var before = 0; before != drawing.Count;)
        {
            before = drawing.Count;

            drawing.UnionWith(types
                .Where(type => type.BaseList?.Types.Any(parent => drawing.Contains(Last(parent.Type))) == true)
                .Select(type => type.Identifier.ValueText)
                .ToList());

            drawing.UnionWith(made
                .Where(creation => drawing.Contains(Last(creation.Type))
                    && creation.ArgumentList?.Arguments.Any(argument => argument.Expression is IdentifierNameSyntax given && NamesPrompts(given)) == true)
                .Select(AppSource.EnclosingTypeName)
                .ToList());
        }

        missing.AddRange(made
            .Where(creation => drawing.Contains(Last(creation.Type)) && !PassesPrompts(creation.ArgumentList, creation.Initializer))
            .Select(creation => $"{Where(creation)} makes {Last(creation.Type)} without prompts"));

        var builders = types
            .Where(type => drawing.Contains(type.Identifier.ValueText))
            .SelectMany(type => type.Members.OfType<MethodDeclarationSyntax>()
                .Where(method => method.ParameterList.Parameters.Any(parameter => parameter.Type?.ToString().TrimEnd('?') == "PanelPrompts"))
                .Select(method => $"{type.Identifier.ValueText}.{method.Identifier.ValueText}"))
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("EngineersPages.Build", builders);

        missing.AddRange(calls
            .Where(call => builders.Contains(call.Expression.ToString()) && !PassesPrompts(call.ArgumentList))
            .Select(call => $"{Where(call)} calls {call.Expression} without prompts"));

        Assert.True(missing.Count == 0, string.Join(Environment.NewLine, missing));
    }
}
