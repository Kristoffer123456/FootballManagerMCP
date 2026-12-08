using FM.UI;
using FootballManager.Plugin.Data;
using SI.Core;

namespace FootballManager.Plugin.Writes;

// Opens a game panel the way a menu entry with IsOpenPanelAction does (make an offer for a player, set a transfer
// target, talk to a player): the UI's OpenNewsActionPanelEvent with the entry's NewsAction id and its
// ActionDataReferences (and DynamicCardId, card=, for the quick chat cards such as a talk with a player), read from the game as the entry carries them (field=References:@Items[0].ActionData.ActionDataReferences).
// A panel opened this way has no source on screen, so the user may have no way to close it: the reply names the
// panels that appeared, GamePanels remembers them, and /closepanel closes them (PanelManager.Close).
internal static class NewsActionPanel
{
    public const string ReferencesField = "References";

    public static async Task<string> OpenAsync(
        DataQuery query, int actionId, int dynamicCardId, IReadOnlyDictionary<string, ValueSource> given, bool send, TimeSpan timeout)
    {
        if (!given.ContainsKey(ReferencesField))
        {
            throw new ArgumentException("Give field=References:@<path to the entry's ActionData>.ActionDataReferences.");
        }

        var (source, contexts) = await DataQueries.ResolveSourceAsync(query, timeout);
        var values = await ValueSources.ResolveAsync(source, contexts, given, timeout);

        // Sent again while the bridge's panel for this action is open, the event opens a second panel on top of it
        // rather than bringing it back, and neither can then be closed in the game: refuse until it's closed.
        var stillOpen = await MainThreadDispatcher.RunAsync(() => GamePanels.StillOpenFor(actionId).Select(panel => GamePanels.Info(panel, true)).ToList());

        if (send && stillOpen.Count > 0)
        {
            throw new ArgumentException(
                $"The panel this action opened is still open ({string.Join(", ", stillOpen.Select(panel => panel.Name))}): " +
                "close it with /closepanel before opening it again.");
        }

        var before = await MainThreadDispatcher.RunAsync(GamePanels.Snapshot);

        var references = await MainThreadDispatcher.RunAsync(() =>
        {
            var list = TypedValueReader.AsList(values[ReferencesField])
                ?? throw new ArgumentException("References isn't a list.");
            var typed = new Il2CppSystem.Collections.Generic.List<TypedValue>();

            for (var i = 0; i < list.Count; i++)
            {
                typed.Add(list[i]);
            }

            if (send)
            {
                Subsystems.Get<EventSubsystem>().SendEvent(new OpenNewsActionPanelEvent
                {
                    ActionId = actionId,
                    DynamicCardId = dynamicCardId,
                    ActionDataReferences = typed,
                    PortalSourceId = 0
                });
            }

            return typed.Count;
        });

        // The panel shows over the next frames; what appears is remembered as this action's, so it can be closed.
        var opened = new List<GamePanels.PanelInfo>();

        if (send)
        {
            var deadline = System.DateTime.UtcNow + GamePanels.OpenWait;

            while (opened.Count == 0 && System.DateTime.UtcNow < deadline)
            {
                await Task.Delay(100);
                opened = await MainThreadDispatcher.RunAsync(() =>
                    GamePanels.RecordNew(actionId, before).Select(panel => GamePanels.Info(panel, true)).ToList());
            }
        }

        return Json.Serialize(new Dictionary<string, object?>
        {
            ["event"] = "FM.UI.OpenNewsActionPanelEvent",
            ["actionId"] = actionId,
            ["dynamicCardId"] = dynamicCardId,
            ["references"] = references,
            ["sent"] = send,
            ["opened"] = opened.Select(GamePanels.Row).ToList(),
            ["closeWith"] = opened.Count > 0 ? "POST /closepanel?confirm=true (all the bridge opened) or /closepanel?name=<name>&confirm=true" : null,
            ["note"] = send && opened.Count == 0 ? "No new panel appeared: check /panels." : null
        });
    }
}
