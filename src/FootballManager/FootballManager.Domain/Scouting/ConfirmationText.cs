namespace FootballManager.Domain.Scouting;

/// <summary>
/// The text of a confirmation the game asks before a menu entry runs (for a release, its cost), compared case and runs
/// of white space aside.
/// </summary>
public static class ConfirmationText
{
    /// <summary>Lower case, every run of white space as one space, trimmed.</summary>
    public static string Normalize(string? text)
    {
        return string.Join(' ', (text ?? string.Empty).ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Both say the same, case and white space aside.</summary>
    public static bool SameAs(string? text, string? other)
    {
        return Normalize(text) == Normalize(other);
    }

    /// <summary>
    /// The dialog's text is the confirmation or holds the whole of it. The game's UI tree as the plugin lists it cuts a
    /// text past 80 characters with "…": then what the dialog shows of it, at least <see cref="ShortestCut"/>
    /// characters, must start the confirmation. An empty confirmation is held by no dialog: there is nothing to tell the
    /// action's dialog from another one by.
    /// </summary>
    public static bool IsHeldBy(string? dialogText, string? confirmation)
    {
        var expected = Normalize(confirmation);
        var dialog = Normalize(dialogText);

        if (expected.Length == 0)
        {
            return false;
        }

        if (dialog.Contains(expected, StringComparison.Ordinal))
        {
            return true;
        }

        if (!dialog.EndsWith(Cut, StringComparison.Ordinal))
        {
            return false;
        }

        // The dialog's text is its title and the cut description: the description starts where the confirmation does.
        var shown = dialog[..^Cut.Length].TrimEnd();
        var start = shown.IndexOf(expected[..Math.Min(expected.Length, ShortestCut)], StringComparison.Ordinal);

        return start >= 0 && shown.Length - start >= ShortestCut && expected.StartsWith(shown[start..], StringComparison.Ordinal);
    }

    private const string Cut = "…";

    /// <summary>How much of a cut confirmation the dialog has to show for it to be told apart.</summary>
    public const int ShortestCut = 40;
}
