using System.ComponentModel;
using System.Net.Http.Json;
using ModelContextProtocol.Server;

namespace McpServer.Tools;

[McpServerToolType]
public static class StatusTools
{
    [McpServerTool(Name = "get_status", ReadOnly = true, OpenWorld = false)]
    [Description("Check the game's state before other calls: whether the game is running with the MCPFM plugin, " +
                 "whether a save is open, the user's club, the in-game date, and whether the game is processing " +
                 "(continuing to the next day), when other reads may wait or fail. Cheap. Never fails because the " +
                 "game is closed: it then reports isGameRunning false.")]
    public static async Task<string> GetStatus(IHttpClientFactory httpFactory)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");

        var response = await http.GetAsync("/api/v1/status");
        return await response.ReadContentOrError();
    }

    [McpServerTool(Name = "advance_game", Destructive = true, OpenWorld = false)]
    [Description("Move the user's running Football Manager 27 save on in time by pressing its Continue button " +
                 "(\"Fortsett\"), as the user would, for up to days in-game days. Unread messages that need no answer " +
                 "are opened (marked read) so the game goes on. It stops early when a new message whose title, subtitle " +
                 "or sender contains stopOnMessage arrives (e.g. a player's name, to wait for a club's answer to an " +
                 "offer), when an unread message needs the user's answer (get_message_options, reply_to_message), and " +
                 "at anything else the game wants of the user, above all a match day (team selection, the match): it " +
                 "never plays a match. By default a dry run that presses nothing and says where Continue stands. " +
                 "Returns startDate/endDate, endState (Continue's state where it stopped, e.g. CanContinue, Tactics), " +
                 "stoppedBecause (DaysPassed, MessageArrived, NeedsReply, NeedsUser, Stuck, StepLimit), presses, " +
                 "messagesRead (titles) and newMessages (id, date, sender, title, needsReply). Time can't be turned " +
                 "back: advance only when the user asked to. Tell the user not to click in the game while it runs; a " +
                 "week can take a few minutes." +
                 " Writes are refused (400, nothing pressed) unless the open save is the test save, or the configured " +
                 "real save on a game version cleared for writes; the real save is copied first.")]
    public static async Task<string> AdvanceGame(
        IHttpClientFactory httpFactory,
        [Description("How many in-game days to advance at most, 1 to 31.")]
        int days = 1,
        [Description("Stop as soon as a new message whose title, subtitle or sender contains this arrives, e.g. \"Aalberg\".")]
        string? stopOnMessage = null,
        [Description("False (the default) presses nothing. True advances the game: only when the user asked to.")]
        bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync(
            $"/api/v1/game/advance?apply={apply.ToString().ToLowerInvariant()}", new { days, stopOnMessage });
        return await response.ReadContentOrError();
    }
}
