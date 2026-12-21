using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using PeraSource.X3RWSavegameConverter.ViewModels;
using PeraSource.X3RWSavegameConverter.Views;

namespace PeraSource.X3RWSavegameConverter;

public sealed partial class App : Application
{
	private readonly IServiceProvider? services;

	public App()
	{
	}

	public App(IServiceProvider services)
	{
		this.services = services ?? throw new ArgumentNullException(nameof(services));
	}

	public override void Initialize()
	{
		AvaloniaXamlLoader.Load(this);
	}

	public override void OnFrameworkInitializationCompleted()
	{
		if (this.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && this.services is not null)
		{
			var window = this.services.GetRequiredService<MainWindow>();
			var viewModel = this.services.GetRequiredService<MainWindowViewModel>();
			window.DataContext = viewModel;
			desktop.MainWindow = window;
			viewModel.InitializeCommand.Execute(null);
		}

		base.OnFrameworkInitializationCompleted();
	}
}
