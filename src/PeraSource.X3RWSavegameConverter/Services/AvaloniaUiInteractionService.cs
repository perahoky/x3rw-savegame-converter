using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using DialogHostAvalonia;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.ViewModels;
using PeraSource.X3RWSavegameConverter.Views;

namespace PeraSource.X3RWSavegameConverter.Services;

public sealed class AvaloniaUiInteractionService : IUiInteractionService
{
	public const string MainDialogHostId = "MainDialogHost";

	private readonly Window owner;

	public AvaloniaUiInteractionService(MainWindow owner)
	{
		this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
	}

	public async Task<string?> PickFolderAsync(string title, string? initialDirectory = null)
	{
		IStorageFolder? startFolder = null;
		if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
		{
			startFolder = await this.owner.StorageProvider.TryGetFolderFromPathAsync(initialDirectory);
		}

		var result = await this.owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
		{
			Title = title,
			AllowMultiple = false,
			SuggestedStartLocation = startFolder,
		});

		if (result.Count == 0)
		{
			return null;
		}

		return result[0].TryGetLocalPath();
	}

	public async Task ShowMessageAsync(string title, string message, FeedbackLevelEnum level = FeedbackLevelEnum.Info)
	{
		var vm = new MessageDialogViewModel(
			title,
			message,
			level,
			() => DialogHost.Close(MainDialogHostId));

		_ = await DialogHost.Show(vm, MainDialogHostId);
	}

	public void OpenDirectoryInExplorer(string directoryPath)
	{
		if (!Directory.Exists(directoryPath))
		{
			Directory.CreateDirectory(directoryPath);
		}

		if (OperatingSystem.IsWindows())
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = directoryPath,
				UseShellExecute = true,
			});
		}
		else if (OperatingSystem.IsMacOS())
		{
			Process.Start("open", directoryPath);
		}
		else
		{
			Process.Start("xdg-open", directoryPath);
		}
	}
}