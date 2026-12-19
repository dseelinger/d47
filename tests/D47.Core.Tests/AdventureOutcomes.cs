using D47.Core.Adventures;

namespace D47.Core.Tests;

internal static class AdventureOutcomes
{
    extension(AdventureOutcome outcome)
    {
        /// <summary>Whether the write ended with a draft.</summary>
        public bool Succeeded => outcome.Draft is not null;
    }
}
