using Microsoft.Extensions.DependencyInjection;
using PeraSource.X3RWSavegameConverter.Services;
using PeraSource.X3RWSavegameConverter.ViewModels;
using PeraSource.X3RWSavegameConverter.Views;

namespace PeraSource.X3RWSavegameConverter.DependencyInjection;

public static class UiServiceCollectionExtensions
{
	public static IServiceCollection AddX3rwSavegameConverterUi(
		this IServiceCollection services,
		AppDisplayInfo displayInfo)
	{
		services.AddSingleton(displayInfo);
		services.AddSingleton<MainWindow>();
		services.AddSingleton<IUiInteractionService, AvaloniaUiInteractionService>();
		services.AddSingleton<MainWindowViewModel>();
		return services;
	}
}
