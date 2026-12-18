using D47.Core.Audio;

namespace D47.Core.Stories;

public static class StoryForms
{
    extension(CastVoice)
    {
        public static Func<AudioClip, AudioClip>? Treatment(StorySpeaker speaker)
        {
            ArgumentNullException.ThrowIfNull(speaker);

            return CastVoice.Treatment(new PinnedVoice(string.Empty, string.Empty) { Link = speaker.Link, Effects = speaker.Effects });
        }
    }

    extension(StorySecret secret)
    {
        /// <summary>Every hidden text, named by the field it is in.</summary>
        public IEnumerable<(string Field, string Text)> Texts()
        {
            yield return ("secret", secret.Secret);
            yield return ("end", secret.End);

            foreach (var (key, line) in secret.Beats.All)
            {
                yield return ($"beats.{key}", line ?? string.Empty);
            }

            foreach (var line in (IEnumerable<StoryLine>)[.. secret.Opening ?? [], .. secret.Clues, .. secret.Finale])
            {
                yield return ("line", line.Text);
            }

            yield return ("scan", secret.Scan?.Text ?? string.Empty);

            foreach (var option in secret.Options)
            {
                yield return ($"options.{option.Id}.label", option.Label);
                yield return ($"options.{option.Id}.after", option.After);
            }

            foreach (var speaker in secret.Cast)
            {
                yield return ($"cast.{speaker.Id}.name", speaker.Name ?? string.Empty);
                yield return ($"cast.{speaker.Id}.for-man.name", speaker.Versions?.ForMan?.Name ?? string.Empty);
                yield return ($"cast.{speaker.Id}.for-woman.name", speaker.Versions?.ForWoman?.Name ?? string.Empty);
                yield return ($"cast.{speaker.Id}.who", speaker.Who);
            }
        }
    }

    extension(StoryFilter filter)
    {
        public bool Matches(StoryCard card) => filter.Matches(card, StoryRatings.Empty);
    }
}
