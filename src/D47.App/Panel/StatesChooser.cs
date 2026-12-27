using Avalonia.Controls;
using Avalonia.Layout;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>The controlling faction's states a search asks for: a CHOOSE STATES button and a removable tile for each state chosen.</summary>
public sealed class StatesChooser
{
    public const string ChooseName = "ChooseStates";

    public const string Argument = GalaxyFilters.State;

    private readonly Action<IReadOnlyList<string>, Action<IReadOnlyList<string>>> _choose;
    private readonly WrapPanel _tiles = new() { ItemSpacing = Gaps.Tile, LineSpacing = Gaps.Tile };

    public StatesChooser(Action<IReadOnlyList<string>, Action<IReadOnlyList<string>>> choose)
    {
        _choose = choose;

        var button = new Button { Name = ChooseName, Content = "CHOOSE STATES", Height = TypeScale.MinimumTarget, HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => _choose(States, Set);

        View = new StackPanel { Spacing = 8, Children = { button, _tiles } };
    }

    public static IReadOnlyList<string> Offered { get; } = GalaxyFilters.Find(Argument)?.Choices ?? [];

    public Control View { get; }

    /// <summary>Raised after <see cref="States"/> is set.</summary>
    public event Action? Changed;

    public IReadOnlyList<string> States { get; private set; } = [];

    /// <summary>The states as the tool reads them, or null for none.</summary>
    public string? Asked => States.Count == 0 ? null : string.Join(", ", States);

    /// <summary>Help line on the PickerPage.</summary>
    public static string Help(string things) => $"{things} whose controlling faction is in any state you tick.";

    /// <summary>Sets the states, keeping those the form offers, once each.</summary>
    public void Set(IReadOnlyList<string> states)
    {
        States = [.. states
            .Select(state => Offered.FirstOrDefault(offered => string.Equals(offered, state.Trim(), StringComparison.OrdinalIgnoreCase)))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
        Draw();
        Changed?.Invoke();
    }

    /// <summary>Sets the states from a comma list.</summary>
    public void SetList(string? list) =>
        Set(list?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? []);

    private void Draw()
    {
        _tiles.Children.Clear();

        foreach (var state in States)
        {
            var tile = new Button
            {
                Content = $"{state.ToUpperInvariant()}  ✕",
                Height = TypeScale.MinimumTarget,
                Classes = { StationSearchPage.ServiceClass },
                Tag = state,
            };
            Avalonia.Automation.AutomationProperties.SetName(tile, $"Remove {state}");

            var name = state;
            tile.Click += (_, _) => Set([.. States.Where(kept => kept != name)]);
            _tiles.Children.Add(tile);
        }
    }
}
