namespace FootballManager.Api.Requests.Contracts;

public class TalksPressRequest
{
    /// <summary>The agent's button, as get_contract_talks lists it, e.g. "Gjennomfør løfter".</summary>
    public string? Button { get; set; }

    /// <summary>For a contract-stage button: the wage of the terms the user agreed to, as get_contract_talks shows it.</summary>
    public string? ExpectedWage { get; set; }

    /// <summary>For a contract-stage button: the length of the terms the user agreed to, as get_contract_talks shows it.</summary>
    public string? ExpectedLength { get; set; }
}
