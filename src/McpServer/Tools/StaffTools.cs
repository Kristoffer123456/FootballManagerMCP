using System.ComponentModel;
using System.Net.Http.Json;
using ModelContextProtocol.Server;

namespace McpServer.Tools;

[McpServerToolType]
public static class StaffTools
{
    [McpServerTool(Name = "get_staff", ReadOnly = true, OpenWorld = false)]
    [Description("The first team's staff in the user's running Football Manager 27 save, read live from the game. " +
                 "Returns: members (every staff member the game lists for the first team, the user's manager among " +
                 "them: FM id, name, age, job, coaching style, coachingAttributes and medicalAttributes as name, value " +
                 "1-20 and the game's word for it, the wage as the game writes it with its period, e.g. " +
                 "\"Kr 1,88mill p/å\", and contractEnd yyyy-MM-dd); allCount (the club's whole staff), coachingCount, " +
                 "medicalCount, analyst (the analyst the game names for the team) and vacancies (staff jobs the club has " +
                 "open). Scouts are listed by get_scouting. Staff stars and responsibilities aren't read. Texts are in the " +
                 "game's display language. Fails with a 503 when the game isn't running or no save is loaded.")]
    public static async Task<string> GetStaff(IHttpClientFactory httpFactory)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");
        var response = await http.GetAsync("/api/v1/staff");
        return await response.ReadContentOrError();
    }

    // Writes go only to the test save, or to the real save once its game version is released for writes (SaveGuard);
    // the real save is copied to the backup folder before each one.
    private const string Guarded =
        " Writes are refused (400, nothing sent) unless the open save is the test save, or the configured real save on a " +
        "game version cleared for writes; the real save is copied first.";

    [McpServerTool(Name = "manage_staff", Destructive = true, OpenWorld = false)]
    [Description("Run a staff action through the game's own menu, as the staff screen offers it. On a first-team " +
                 "staff member (staffId from get_staff): Dismiss (sack him, paying off his contract), MutualTermination " +
                 "(end his contract by agreement), CoachingCourse, LeadershipCourse, OfferContract (a new contract: the " +
                 "game opens its contract negotiation, which the tool can't fill in, so it is dry run only). On the club " +
                 "(leave staffId out): AdvertiseJob, AdvertiseCoachingJob, AdvertiseScoutingJob, AdvertiseMedicalJob " +
                 "(place a job advert to hire staff). Actions are told by the game's action ids, so any display language " +
                 "works. The game offers only what fits now (no sacking the user's own manager, no course for someone " +
                 "already on one): an action it doesn't offer fails with the ones it does. By default a DRY RUN that " +
                 "writes nothing: it returns the menu's entries in the game's language (Norwegian here), the entry it " +
                 "would pick, canApply (false for an entry that opens a panel or dialog in the game: the user does those " +
                 "there) and the game's confirmation (e.g. the compensation a sacking costs). When the menu has several " +
                 "entries (a course's levels, an advert's jobs), name one by its label at each level in entry, exactly " +
                 "as the dry run lists them. The user forbids hiring, sacking, courses and contract offers without " +
                 "approval: ALWAYS show the user the dry run (who, the entry, the confirmation/cost) and apply only " +
                 "after the user has explicitly agreed, by calling again with apply=true. Dismiss and MutualTermination " +
                 "CAN'T BE UNDONE: they also need confirmDestructive=true and expectedConfirmation set to the dry run's " +
                 "confirmation, unchanged (refused, nothing sent, when the game now shows another one or none). Applying " +
                 "checks the menu entry again, refuses while a dialog is open in the game, and sends the entry as the " +
                 "game does once its own confirmation is answered \"Yes\" (no dialog shows). stillOffered then says " +
                 "whether the menu still offers the action; sendUnconfirmed true means the game's answer was lost: never " +
                 "send it again before checking get_staff. Refused while a match is being played." + Guarded)]
    public static async Task<string> ManageStaff(
        IHttpClientFactory httpFactory,
        [Description("Dismiss, MutualTermination, CoachingCourse, LeadershipCourse, OfferContract, AdvertiseJob, " +
                     "AdvertiseCoachingJob, AdvertiseScoutingJob or AdvertiseMedicalJob.")]
        string action,
        [Description("The staff member's FM id from get_staff; leave out for a job advert.")]
        int? staffId = null,
        [Description("The menu entry to pick, by its label at each level exactly as the dry run lists them.")]
        List<string>? entry = null,
        [Description("False (the default) only checks. True runs it: only once the user has explicitly agreed.")]
        bool apply = false,
        [Description("Needed with apply=true for Dismiss and MutualTermination: true once the user has explicitly agreed to the dry run's terms.")]
        bool confirmDestructive = false,
        [Description("Needed with apply=true for Dismiss and MutualTermination: the dry run's confirmation (its cost), exactly as it returned it and the user agreed to.")]
        string? expectedConfirmation = null)
    {
        var http = httpFactory.CreateClient("FootballManagerApi");

        var response = await http.PostAsJsonAsync(
            $"/api/v1/staff/actions?apply={apply.ToString().ToLowerInvariant()}&confirmDestructive={confirmDestructive.ToString().ToLowerInvariant()}",
            new { staffId, action, entry, expectedConfirmation });

        return await response.ReadContentOrError();
    }
}
