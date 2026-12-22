using System;
using System.Threading.Tasks;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.DependencyInjection;
using PeraSource.X3RWSavegameConverter.Desktop.Native;
using PeraSource.X3RWSavegameConverter.Logic.Cli;
using PeraSource.X3RWSavegameConverter.Logic.DependencyInjection;
using PeraSource.X3RWSavegameConverter.Services;

namespace PeraSource.X3RWSavegameConverter.Desktop;

internal static class Program
{
	[STAThread]
	public static int Main(string[] args)
	{
		RegisterGlobalExceptionHandlers();

		try
		{
			using var services = ConfigureServices();

			if (args.Length == 0)
			{
				return BuildAvaloniaApp(services).StartWithClassicDesktopLifetime(args);
			}

			var hasConsole = WindowsNativeInterop.AttachParentConsoleIfNeeded();
			var cliRunner = services.GetRequiredService<ICliRunner>();
			return cliRunner.Run(
				args,
				hasConsole,
				dialogCallback: (message, level) => WindowsNativeInterop.ShowMessageBox(AppMetadata.AppTitle, message, level),
				appTitle: AppMetadata.AppTitle,
				appVersion: AppMetadata.AppVersion,
				compatibleText: AppMetadata.CompatibleX3rwText);
		}
		catch (Exception exc)
		{
			ShowFatalError("An unexpected error occurred and the application cannot continue.", exc);
			return 1;
		}
	}

	public static AppBuilder BuildAvaloniaApp() =>
		BuildAvaloniaApp(ConfigureServices());

	private static void RegisterGlobalExceptionHandlers()
	{
		AppDomain.CurrentDomain.UnhandledException += (_, e) =>
		{
			if (e.ExceptionObject is Exception exc)
			{
				ShowFatalError("An unhandled application error occurred.", exc);
			}
			else
			{
				WindowsNativeInterop.ShowMessageBox(
					AppMetadata.AppTitle,
					$"An unhandled error occurred:\n\n{e.ExceptionObject}",
					FeedbackLevelEnum.Error);
			}
		};

		TaskScheduler.UnobservedTaskException += (_, e) =>
		{
			e.SetObserved();
			ShowFatalError("An unexpected background task error occurred.", e.Exception);
		};
	}

	private static void ShowFatalError(string headline, Exception exc)
	{
		var details = $"{headline}\n\n{exc.GetType().FullName}: {exc.Message}\n\n{exc.StackTrace}";
		try
		{
			Console.Error.WriteLine(details);
		}
		catch
		{
			// Ignore if no console is attached
		}

		WindowsNativeInterop.ShowMessageBox(AppMetadata.AppTitle, details, FeedbackLevelEnum.Error);
	}

	private static ServiceProvider ConfigureServices()
	{
		var services = new ServiceCollection();
		services.AddX3rwSavegameConverterLogic();
		services.AddX3rwSavegameConverterUi(new AppDisplayInfo(
			AppMetadata.AppTitle,
			AppMetadata.AppVersion,
			AppMetadata.CompatibleX3rwText));
		return services.BuildServiceProvider();
	}

	private static AppBuilder BuildAvaloniaApp(IServiceProvider services) =>
		AppBuilder.Configure(() => new App(services))
			.UsePlatformDetect()
			.WithInterFont()
			.LogToTrace();
}