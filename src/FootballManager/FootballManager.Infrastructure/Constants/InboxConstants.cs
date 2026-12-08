namespace FootballManager.Infrastructure.Constants;

// The user's inbox, on the user's manager with the user's manager and team as contexts. The whole inbox is the
// portal's message list, which takes the tab shown and the text it's searched for (none).
internal static class InboxConstants
{
    public const string Messages = "HumanPortalFilteredMessages";
    public const string UnreadMessages = "HumanPortalUnreadMessages";
    public const string UnreadCount = "NumberUnreadMessages";

    public const string Tab = "PortalMessagesTab";
    public const int AllMessagesTab = 0;
    public const string SearchText = "StringType";

    // On a message.
    public const string Date = "Date";
    public const string Time = "NewsItemTimeSent";
    public const string Sender = "NewsPersonSender.Name";
    public const string Title = "NewsTitleString";
    public const string Subtitle = "HeadlineSubTitle";
    public const string Body = "NewsBodyString";
    public const string IsRead = "NewsItemHasBeenRead";
    public const string IsImportant = "NewsItemIsImportant";
    public const string IsPriority = "NewsItemIsPriority";
    public const string CanReply = "CanRespond";
    public const string HasReplied = "NewsHasResponded";
    public const string IsForwarded = "IsForwarded";
    public const string Source = "NewsMediaSource.Name";

    // A message's answers, read from the message in the portal's list (selected by its id, so the plugin refuses an id
    // no message has): read from its SpeakTo record, they stay pending until the message is opened. The buttons are
    // the answers the message shows.
    public const string MessageById = "HumanPortalFilteredMessages[UniqueId={0}]";
    public const string Actions = "SpeakTo.Actions";
    public const string RequiredResponses = "ManagerResponseRequiredCount";

    // A plain answer: the native event a reply button sends, to the message's SpeakTo record, with the record the
    // button carries (the sender, the answer's id and value, no action of its own). As recorded from the game's own
    // click by the upstream fork (viniciuscffreitas); not yet seen on this save.
    public const string ReplyEvent = "EventFmxNewsResponseAction";
    public const string ReplyTarget = "Target:@SpeakTo";
    public const string ReplySender = "@NewsPersonSender";
    public const string NoActionId = "u:0";

    public static readonly string[] OptionProperties = [GameConstants.UniqueId, Title, CanReply, HasReplied, Actions];

    // A forwarded message attaches the article; any other attaches itself.
    public const string Article = "AttachmentsNewsItem.NewsBodyString";

    public static readonly string[] MessageProperties =
    [
        GameConstants.UniqueId, Date, Time, Sender, Title, Subtitle, Body, IsRead, IsImportant, IsPriority, CanReply,
        HasReplied, IsForwarded, Source
    ];
}
