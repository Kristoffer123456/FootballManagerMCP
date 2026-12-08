using SI.Bindable;

namespace FootballManager.Plugin.Writes;

// The game's open panels, as its PanelManager holds them, and closing one the way the game does (PanelManager.Close).
// A panel opened through OpenNewsActionPanelEvent without a source on screen (PortalSourceId 0) has nothing the user
// can close it with: Escape, a click outside and the back button all leave it open, and sending the event again opens
// a second one on top. So every panel the bridge opens is remembered here, the bridge won't open the same action's
// panel twice, and /closepanel closes it again.
internal static class GamePanels
{
    // How long a panel opened by an event may take to appear.
    public static readonly TimeSpan OpenWait = TimeSpan.FromSeconds(3);

    // The panels the bridge opened, by NewsAction id, that may still be open.
    private static readonly Dictionary<int, List<IntPtr>> OpenedByAction = [];

    public sealed record PanelInfo(string Name, uint? PanelId, string State, bool OpenedByBridge);

    /// <summary>Every open panel, on the main thread.</summary>
    public static List<Panel> OpenPanels()
    {
        if (!PanelManager.Exists())
        {
            return [];
        }

        var list = new Il2CppSystem.Collections.Generic.List<Panel>();
        PanelManager.Instance.GetAllOpenPanels(list);

        var panels = new List<Panel>();

        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] is { } panel)
            {
                panels.Add(panel);
            }
        }

        return panels;
    }

    public static List<PanelInfo> Describe()
    {
        var opened = OpenedByAction.Values.SelectMany(pointers => pointers).ToHashSet();
        return OpenPanels().Select(panel => Info(panel, opened.Contains(panel.Pointer))).ToList();
    }

    /// <summary>The bridge's panels for this NewsAction that are still open, dropping those closed since.</summary>
    public static List<Panel> StillOpenFor(int actionId)
    {
        if (!OpenedByAction.TryGetValue(actionId, out var pointers))
        {
            return [];
        }

        var open = OpenPanels().Where(panel => pointers.Contains(panel.Pointer)).ToList();
        pointers.RemoveAll(pointer => open.All(panel => panel.Pointer != pointer));
        return open;
    }

    public static HashSet<IntPtr> Snapshot()
    {
        return OpenPanels().Select(panel => panel.Pointer).ToHashSet();
    }

    /// <summary>The panels open now that weren't before; remembered as the action's.</summary>
    public static List<Panel> RecordNew(int actionId, HashSet<IntPtr> before)
    {
        var added = OpenPanels().Where(panel => !before.Contains(panel.Pointer)).ToList();

        if (added.Count > 0)
        {
            if (!OpenedByAction.TryGetValue(actionId, out var pointers))
            {
                OpenedByAction[actionId] = pointers = [];
            }

            pointers.AddRange(added.Select(panel => panel.Pointer));
        }

        return added;
    }

    /// <summary>
    /// Closes the open panels named <paramref name="name"/> (the panel element's name, as /panels and /ui show it), or
    /// with <paramref name="name"/> null every panel the bridge opened. Returns what was closed.
    /// </summary>
    public static List<PanelInfo> Close(string? name)
    {
        var opened = OpenedByAction.Values.SelectMany(pointers => pointers).ToHashSet();
        var targets = OpenPanels()
            .Where(panel => name is null ? opened.Contains(panel.Pointer) : panel.name == name)
            .ToList();

        var closed = new List<PanelInfo>();

        foreach (var panel in targets)
        {
            closed.Add(Info(panel, opened.Contains(panel.Pointer)));
            PanelManager.Instance.Close(panel, PanelCloseOptions.None);
        }

        foreach (var pointers in OpenedByAction.Values)
        {
            pointers.RemoveAll(pointer => targets.Any(panel => panel.Pointer == pointer));
        }

        return closed;
    }

    public static PanelInfo Info(Panel panel, bool openedByBridge)
    {
        uint? id = null;

        try
        {
            id = panel.PanelID?.ID;
        }
        catch (Exception)
        {
        }

        return new PanelInfo(panel.name ?? "", id, panel.CurrentState.ToString(), openedByBridge);
    }

    public static string ToJson(IEnumerable<PanelInfo> panels)
    {
        return Data.Json.Serialize(panels.Select(Row).ToList());
    }

    public static Dictionary<string, object?> Row(PanelInfo panel)
    {
        return new Dictionary<string, object?>
        {
            ["name"] = panel.Name,
            ["panelId"] = panel.PanelId,
            ["state"] = panel.State,
            ["openedByBridge"] = panel.OpenedByBridge
        };
    }
}
