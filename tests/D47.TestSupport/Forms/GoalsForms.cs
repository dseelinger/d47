namespace D47.Core.Goals;

public static class GoalForms
{
    extension(GoalCatalogue)
    {
        /// <summary>The arc whose key is <paramref name="key"/>, or null.</summary>
        public static GoalArc? Find(string key) =>
            GoalCatalogue.Every.FirstOrDefault(arc => string.Equals(arc.Key, key, StringComparison.OrdinalIgnoreCase));
    }
}
