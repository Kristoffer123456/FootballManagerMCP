using FootballManager.Domain.Scouting;

namespace FootballManager.Domain.Staff;

/// <summary>A staff menu action as planned or sent: who it's on, the menu the game offers for it and the entry picked.</summary>
public class StaffAction
{
    /// <summary>The entry was sent and the game answered the send.</summary>
    public bool Applied { get; set; }

    /// <summary>
    /// The entry was sent but the game's answer was lost: it may have taken it. Never send it again before checking the
    /// game (get_staff, or the menu in a new dry run).
    /// </summary>
    public bool SendUnconfirmed { get; set; }

    public StaffMenuAction Action { get; set; }

    /// <summary>The staff member it's on; null for the club's job adverts.</summary>
    public int? StaffId { get; set; }

    public string? StaffName { get; set; }

    /// <summary>The menu's entries as the game offers them now, in its display language.</summary>
    public List<MenuEntry> Menu { get; set; } = [];

    /// <summary>The entry picked, each level's label joined by " > "; null when the menu has several and none was named.</summary>
    public string? Choice { get; set; }

    /// <summary>
    /// Whether the tool can send the entry picked: only an entry that runs the menu's own event (EventFmxDoAction) is
    /// sent. An entry that opens a panel or dialog in the game (e.g. a contract offer) is for the user to pick there.
    /// </summary>
    public bool? CanApply { get; set; }

    /// <summary>What the game asks the user to confirm for that entry, when it asks (for a sacking, its cost).</summary>
    public string? Confirmation { get; set; }

    public bool ConfirmationIsWarning { get; set; }

    /// <summary>After an apply: whether the game's menu still offers the action (a course or a sacking can take it away).</summary>
    public bool? StillOffered { get; set; }

    public List<string> Notes { get; set; } = [];
}
