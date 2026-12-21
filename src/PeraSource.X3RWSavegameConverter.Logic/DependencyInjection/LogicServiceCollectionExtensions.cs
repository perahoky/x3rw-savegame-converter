using Microsoft.Extensions.DependencyInjection;
using PeraSource.X3RWSavegameConverter.Logic.Cli;
using PeraSource.X3RWSavegameConverter.Logic.Conversion;
using PeraSource.X3RWSavegameConverter.Logic.Discovery;
using PeraSource.X3RWSavegameConverter.Logic.Repair;
using PeraSource.X3RWSavegameConverter.Logic.Workflows;

namespace PeraSource.X3RWSavegameConverter.Logic.DependencyInjection;

public static class LogicServiceCollectionExtensions
{
	public static IServiceCollection AddX3rwSavegameConverterLogic(this IServiceCollection services)
	{
		services.AddSingleton<ISavegameConverterService, SavegameConverterService>();
		services.AddSingleton<ISavegameRepairService, SavegameRepairService>();
		services.AddSingleton<IGameDiscoveryService, GameDiscoveryService>();
		services.AddSingleton<ISavegameWorkflowService, SavegameWorkflowService>();
		services.AddSingleton<ICliRunner, CliRunner>();
		return services;
	}
}
