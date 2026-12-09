using FootballManager.Domain.Contracts;
using FootballManager.Domain.Scouting;

namespace FootballManager.Application.Interfaces;

public interface IContractTalksGameClient
{
    /// <summary>
    /// The player's contract talks with the user's club as the game holds them, read on him without opening them, and
    /// without the stage and notes (the service adds those); null when no list the tools read (the scouting lists, a
    /// squad, the game's search box) holds him.
    /// </summary>
    Task<ContractTalks?> ReadAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the player's talks in the game (the panel his menu's contract entry opens; this starts talks where none
    /// are under way), closing one left open first. False when it didn't show with the agent's buttons.
    /// </summary>
    Task<bool> OpenAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Presses the agent's button with that label in the open talks, and waits for the panel to answer. False when
    /// the panel isn't open or shows no such button of the agent's: nothing was pressed.
    /// </summary>
    Task<bool> PressAsync(string button, CancellationToken cancellationToken = default);

    /// <summary>Closes the talks panel, whoever opened it; nothing when none is open.</summary>
    Task CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Answers "Yes" to the confirmation dialog a press opened, only when its text holds <paramref name="confirmation"/>;
    /// the state says whether a dialog showed and was answered.
    /// </summary>
    Task<DialogAnswer> ConfirmAsync(string confirmation, CancellationToken cancellationToken = default);

    /// <summary>
    /// One money term of the contract on the table, as its editor in the game holds it, read without opening the talks;
    /// null when no list the tools read holds him.
    /// </summary>
    Task<ContractCashTerm?> ReadCashTermAsync(int playerId, ContractCashTermKind kind, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the term to one of the game's presets (its dropdown), given in the game's own unit. A bonus's or clause's
    /// amount is the one at its place in the list (<see cref="ContractCashTerm.AddOn"/>).
    /// </summary>
    Task SelectCashPresetAsync(int playerId, ContractCashTerm term, long preset, CancellationToken cancellationToken = default);

    /// <summary>Raises or lowers the term one step, as its + or - button does.</summary>
    Task StepCashTermAsync(int playerId, ContractCashTerm term, bool raise, CancellationToken cancellationToken = default);

    /// <summary>
    /// The bonuses and clauses of the contract on the table, in the game's order, as their editors hold them; null when
    /// no list the tools read holds him.
    /// </summary>
    Task<List<ContractAddOnEditor>?> ReadAddOnsAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>The bonuses and clauses the talks list to be added, greyed-out ones included (with the game's reason).</summary>
    Task<List<ContractAddOnOffer>> ReadAddOnOffersAsync(int playerId, CancellationToken cancellationToken = default);

    /// <summary>Adds the bonus or clause to the contract, as picking it in "Legg til bonus" or "Legg til klausul" does.</summary>
    Task AddAddOnAsync(int playerId, ContractAddOnOffer offer, CancellationToken cancellationToken = default);

    /// <summary>Removes the bonus or clause at that place in the list, as its bin button does.</summary>
    Task RemoveAddOnAsync(int playerId, ContractAddOnEditor addOn, CancellationToken cancellationToken = default);

    /// <summary>Sets the bonus's or clause's condition to one it offers (given in the game's unit), as its dropdown does.</summary>
    Task SetAddOnConditionAsync(int playerId, ContractAddOnEditor addOn, long condition, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the contract's length to the one the talks offer with that label, as their dropdown does. False when they
    /// offer no such length: nothing was changed.
    /// </summary>
    Task<bool> SetLengthAsync(int playerId, string length, CancellationToken cancellationToken = default);

    /// <summary>The padlock on a main term of the contract on the table; null when no list the tools read holds him.</summary>
    Task<ContractLock?> ReadLockAsync(int playerId, ContractMainTerm term, CancellationToken cancellationToken = default);

    /// <summary>Sets the padlock on a main term, as its dropdown does.</summary>
    Task SetLockAsync(int playerId, ContractMainTerm term, ContractTermLock value, CancellationToken cancellationToken = default);

    /// <summary>Sets the padlock on the bonus or clause at that place in the list, as its dropdown does.</summary>
    Task SetAddOnLockAsync(
        int playerId, ContractAddOnEditor addOn, ContractTermLock value, CancellationToken cancellationToken = default);
}
