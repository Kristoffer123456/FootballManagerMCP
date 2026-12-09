using FootballManager.Domain.Contracts;

namespace FootballManager.Api.Responses.Contracts;

public class ContractTalksPressResponse
{
    public int PlayerId { get; set; }
    public required string Name { get; set; }
    public required string Button { get; set; }
    public ContractTalksStage Stage { get; set; }
    public bool Applied { get; set; }

    /// <summary>What the agent said after the press.</summary>
    public List<string> AgentReply { get; set; } = [];

    /// <summary>The game's confirmation an ending button asks for: what expectedConfirmation must be to press it.</summary>
    public string? Confirmation { get; set; }

    /// <summary>The talks after the press, or now for a dry run.</summary>
    public ContractTalksResponse? Talks { get; set; }

    public List<string> Notes { get; set; } = [];
}
