namespace D47.App.Theming;

/// <summary>The sizes d47 draws text at, named by the job the text is doing.</summary>
public static class TypeScale
{
    /// <summary>The minimum edge, in either dimension, of an interactive control's hit target.</summary>
    public const double MinimumTarget = 44;

    /// <summary>A live reading that is the point of its block, such as the distance walked since the last sample.</summary>
    public const double Reading = 32;

    /// <summary>A screen title.</summary>
    public const double Title = 28;

    /// <summary>The Catalogue's filter sentence.</summary>
    public const double Sentence = 22;

    /// <summary>A story's tagline on its page.</summary>
    public const double PageTagline = 22;

    /// <summary>A figure in mono on a goal's strip.</summary>
    public const double Readout = 24;

    /// <summary>A group heading.</summary>
    public const double Heading = 21;

    /// <summary>A journal event's headline on the Journal page.</summary>
    public const double Headline = 20;

    /// <summary>The value of a screen title's figure.</summary>
    public const double Figure = 18;

    /// <summary>A group within a surface: a settings section, a dialog's second rank.</summary>
    public const double Subheading = 17;

    /// <summary>Ordinary text.</summary>
    public const double Body = 16;

    /// <summary>The English under a line in another language.</summary>
    public const double Translation = 15;

    /// <summary>The glyph on a glyph button's face.</summary>
    public const double Glyph = 16;

    /// <summary>A section heading: upper-case Saira over a rule.</summary>
    public const double Section = 15;

    /// <summary>
    /// Supporting text that is genuinely subordinate: a row's help line, the provenance line under the
    /// transcript.
    /// </summary>
    public const double Secondary = 15;

    /// <summary>A pressable row's one-line description beside its name.</summary>
    public const double Description = 14;

    /// <summary>The value inside a stepper or an amount.</summary>
    public const double ControlLarge = 14;

    /// <summary>A tooltip's own prose (#381).</summary>
    public const double Tip = 14;

    /// <summary>The text in a search field.</summary>
    public const double Search = 14;

    /// <summary>The body type in Search › Bodies' Type cell.</summary>
    public const double BodyType = 14;

    /// <summary>A tile's label.</summary>
    public const double Control = 13;

    /// <summary>A badge, or a count beside something else.</summary>
    public const double Small = 13;

    /// <summary>The error or warning line under a text field.</summary>
    public const double FieldMessage = 13;

    /// <summary>Mono text about a control rather than in it: a stepper's position and its cost.</summary>
    public const double Meta = 12;

    /// <summary>Unit labels, machine captions.</summary>
    public const double Caption = 12;

    /// <summary>The smallest d47 will draw: a status line under a control's label.</summary>
    public const double MetaSmall = 11;
}
