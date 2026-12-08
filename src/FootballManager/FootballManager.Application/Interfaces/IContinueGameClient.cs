using FootballManager.Domain.Status;

namespace FootballManager.Application.Interfaces;

/// <summary>
/// The game's Continue button, as the user presses it. Throws <see cref="Exceptions.GameUnavailableException"/> when the
/// game doesn't answer, and <see cref="Exceptions.GameRejectedException"/> when it refuses a write.
/// </summary>
public interface IContinueGameClient
{
    /// <summary>The button's state and the game's date.</summary>
    Task<ContinueStatus> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Presses Continue once and waits until the game has done what it does (the next screen, or processing the next
    /// days), up to a few minutes; the state then. Still <c>Processing</c> if the game hadn't finished by then.
    /// </summary>
    Task<ContinueStatus> PressAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens, one by one, the unread messages the game's message list shows, as a click on each does, which marks them
    /// read; their titles. Empty when the list isn't on screen or shows none unread.
    /// </summary>
    Task<List<string>> OpenUnreadMessagesAsync(CancellationToken cancellationToken = default);
}
