using FootballManager.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FootballManager.Application;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<ISquadService, SquadService>();
        services.AddScoped<ITacticsService, TacticsService>();
        services.AddScoped<ITacticEditingService, TacticEditingService>();
        services.AddScoped<IMatchesService, MatchesService>();
        services.AddScoped<ITeamsService, TeamsService>();
        services.AddScoped<IStatusService, StatusService>();
        services.AddScoped<IGameAdvanceService, GameAdvanceService>();
        services.AddScoped<IFitnessService, FitnessService>();
        services.AddScoped<IFinancesService, FinancesService>();
        services.AddScoped<IScoutingService, ScoutingService>();
        services.AddScoped<IScoutingEditingService, ScoutingEditingService>();
        services.AddScoped<IPlayerSearchService, PlayerSearchService>();
        services.AddScoped<IInboxService, InboxService>();
        services.AddScoped<IDatabaseSearchService, DatabaseSearchService>();
        services.AddScoped<ITrialsService, TrialsService>();
        services.AddScoped<ITrainingService, TrainingService>();
        services.AddScoped<IStaffService, StaffService>();
        services.AddScoped<IContractsService, ContractsService>();
        services.AddScoped<ITransferActivityService, TransferActivityService>();
        services.AddScoped<IPlayerTransferStatusService, PlayerTransferStatusService>();
        services.AddScoped<IContractTalksService, ContractTalksService>();
        services.AddScoped<ITransferTargetService, TransferTargetService>();
        services.AddScoped<ITransferService, TransferService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ISaveGuard, SaveGuard>();
        services.AddScoped<IContractActionsService, ContractActionsService>();
        services.AddScoped<ICompetitionsService, CompetitionsService>();
        services.AddScoped<IPlayerExitService, PlayerExitService>();
        services.AddScoped<IStaffEditingService, StaffEditingService>();
        return services;
    }
}
