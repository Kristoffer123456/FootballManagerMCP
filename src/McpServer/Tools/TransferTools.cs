using System.ComponentModel;
using System.Net.Http.Json;
using ModelContextProtocol.Server;

namespace McpServer.Tools;

[McpServerToolType]
public static class TransferTools
{
    [McpServerTool(Name = "make_transfer_offer", Destructive = true, OpenWorld = false)]
    [Description("Make a transfer offer for a player of another club in the user's running Football Manager 27 save, " +
                 "through the game's transfer offer panel: it opens from his menu, its fee is moved with the panel's " +
                 "+/− buttons to exactly the fee asked, and its \"make offer\" button (\"Legg inn bud\" in Norwegian) " +
                 "sends it with the panel's other terms as they start (no instalments or clauses). The player must be " +
                 "one the scouting tools or a team's squad have listed (FM id). By default a dry run that opens nothing: " +
                 "it shows the player, his club and the fee. An offer commits the club's money if accepted: show the " +
                 "user the player, club and fee, and apply only once the user has explicitly agreed to that fee. With " +
                 "apply=true it refuses (nothing sent) while an offer panel is already open; otherwise it opens the " +
                 "panel, moves the fee and sends it only if the panel then shows exactly that fee. A fee the buttons " +
                 "can't reach exactly, or more than 100 presses from where the panel starts, is refused with nothing " +
                 "sent and the panel left open for the user to close. Returns startingFee (the panel's own starting " +
                 "value, in the game's currency units), advice (the director of football's lines beside the panel, in " +
                 "the game's language), sent, and response (what the panel showed after). The club answers later, in " +
                 "the inbox: read it with get_inbox and get_transfer_activity; never send the same offer again while " +
                 "it waits. Tell the user, before applying, not to click in the game for about a minute: a few seconds " +
                 "to open, about a second per press. Refused while a match is being played." +
                 " Writes are refused (400, nothing sent) unless the open save is the test save, or the configured real " +
                 "save on a game version cleared for writes; the real save is copied first.")]
    public static async Task<string> MakeTransferOffer(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id.")]
        int playerId,
        [Description("The fee offered, in the game's currency units (NOK here), e.g. 5000000 for kr 5 mill.")]
        long fee,
        [Description("False (the default) only checks. True opens the panel and sends the offer: only once the user has agreed to this fee.")]
        bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync(
            $"/api/v1/transfers/offer?apply={apply.ToString().ToLowerInvariant()}", new { playerId, fee });
        return await response.ReadContentOrError();
    }
}
