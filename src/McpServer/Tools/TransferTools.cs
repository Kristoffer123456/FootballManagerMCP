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

    [McpServerTool(Name = "manage_player_exit", Destructive = true, OpenWorld = false)]
    [Description("Change how one of the user's own players may leave the club, through his own menu in the running " +
                 "Football Manager 27 save (the right click on him). action: SetTransferStatus (the menu's transfer and " +
                 "loan statuses, e.g. put him on the transfer list or make him available for loan), RemoveFromTransferList, " +
                 "RemoveFromLoanList, OfferToClubs, Recall (a player the club has out on loan comes back) or ExtendLoan. " +
                 "Player by FM id from get_squad: one of the club's own players, or one it has out on loan. The game " +
                 "offers only what fits where he stands: an action his menu doesn't offer now is refused (400) with " +
                 "where he stands, and nothing is sent. By default a dry run that sends nothing: it returns choices " +
                 "(every entry the menu offers for the action, labelled as the game labels each level in its display " +
                 "language, Norwegian here, joined with \" > \"), choice (the entry picked: the only one, or the one " +
                 "named), confirmation (what the game would ask, in its language) and status (transferListed, " +
                 "loanListed, outOnLoan, read from the same menu). When the menu has more than one entry, pass one of " +
                 "choices, copied exactly, as choice. Show the user the player, the action, the entry and the " +
                 "confirmation, and apply only once the user has explicitly agreed: apply=true sends the entry as the " +
                 "game does once its own confirmation is answered \"Yes\" (the user agreeing to the dry run is that " +
                 "answer; no confirmation dialog shows). Applying refuses (400, nothing sent) when the menu no longer " +
                 "has the entry, greys it out, shows another confirmation, when the game warns against it, or while a " +
                 "dialog is open in the game. A recall or an offer can't be taken back. After the send it returns " +
                 "status as the game then shows him, applied (Written, NotWritten for a dry run, or Unknown when the " +
                 "game's answer was lost and the read back doesn't show the change: check get_squad and never send it " +
                 "again blindly), confirmed (true when the read back shows the change, false with a warning in notes " +
                 "when it doesn't, null when the menu can't show it: an offer to clubs, a loan extension, a loan status " +
                 "off the loan list, or a status label the tool doesn't recognise) and dialogText (a dialog the game " +
                 "showed after it, e.g. that a recalled player comes back soon: it is left open, so ask the user to " +
                 "close it before the next change). A recall shows only once he's back a few days later; the game " +
                 "greying the recall out right after is taken as confirmed. A status he already has is refused. An " +
                 "entry that opens a screen of its own (the asking price dialog, the Transfer Room panel for " +
                 "OfferToClubs) or that the game greys out is refused, nothing sent: let the user do it in the game. " +
                 "Clubs answer offers and loan extensions later, in the inbox (get_inbox). get_squad shows the listing " +
                 "among a player's statuses (TransferListed, ListedForLoan). Refused while a match is being played." +
                 " Writes are refused (400, nothing sent) unless the open save is the test save, or the configured real " +
                 "save on a game version cleared for writes; the real save is copied first.")]
    public static async Task<string> ManagePlayerExit(
        IHttpClientFactory httpFactory,
        [Description("The player's FM id: one of the club's own players, or one it has out on loan.")]
        int playerId,
        [Description("SetTransferStatus, RemoveFromTransferList, RemoveFromLoanList, OfferToClubs, Recall or ExtendLoan.")]
        string action,
        [Description("The menu entry to pick, exactly as the dry run lists it in choices. Needed when there's more than one.")]
        string? choice = null,
        [Description("False (the default) only checks. True sends the entry: only once the user has agreed to the dry run.")]
        bool apply = false)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.PostAsJsonAsync(
            $"/api/v1/transfers/exit?apply={apply.ToString().ToLowerInvariant()}", new { playerId, action, choice });
        return await response.ReadContentOrError();
    }
}
