using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Conversion;
using PeraSource.X3RWSavegameConverter.Logic.Discovery;
using PeraSource.X3RWSavegameConverter.Logic.Repair;
using PeraSource.X3RWSavegameConverter.Logic.Workflows;
using PeraSource.X3RWSavegameConverter.Services;

namespace PeraSource.X3RWSavegameConverter.ViewModels;

public sealed record SaveFolderOption(string Label, string Path);

public sealed partial class MainWindowViewModel : ObservableObject
{
	private readonly IUiInteractionService uiService;
	private readonly IGameDiscoveryService discoveryService;
	private readonly ISavegameConverterService converterService;
	private readonly ISavegameRepairService repairService;
	private readonly ISavegameWorkflowService workflowService;
	private readonly string appTitle;
	private readonly string appVersion;
	private Dictionary<SaveEdition, EditionInfo> editions = [];
	private readonly StringBuilder logBuffer = new();

	public string WindowTitle => $"{this.appTitle} v{this.appVersion}";
	public string CompatibleText { get; }
	public string InPlaceOptionLabel => $"Update selected save(s) in place (auto-backup to '{SavegameWorkflowService.BackupSubdirectory}\\' first)";

	public ObservableCollection<SaveFolderOption> SaveLocations { get; } = [];

	public ObservableCollection<SaveRowViewModel> SaveRows { get; } = [];

	private bool updatingSelectAll;

	[ObservableProperty]
	public partial SaveFolderOption? SelectedSaveLocation { get; set; }

	[ObservableProperty]
	public partial bool AreAllSelected { get; set; }

	[ObservableProperty]
	public partial string GameDir { get; set; }

	[ObservableProperty]
	public partial string SaveDir { get; set; }

	[ObservableProperty]
	public partial string GameStatus { get; set; } = "Scanning game installation...";

	[ObservableProperty]
	public partial bool IsGameDetected { get; set; }

	[ObservableProperty]
	public partial bool IsInPlaceMode { get; set; } = true;

	[ObservableProperty]
	public partial bool IsCopyMode { get; set; }

	[ObservableProperty]
	public partial bool AlsoRepair { get; set; } = true;

	[ObservableProperty]
	public partial bool DryRun { get; set; }

	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ConvertSelectedCommand))]
	[NotifyCanExecuteChangedFor(nameof(RepairSelectedCommand))]
	[NotifyCanExecuteChangedFor(nameof(RefreshSavesCommand))]
	[NotifyCanExecuteChangedFor(nameof(ReloadGameDirCommand))]
	public partial bool IsBusy { get; set; }

	[ObservableProperty]
	public partial string BusyText { get; set; } = string.Empty;

	[ObservableProperty]
	public partial string LogText { get; set; } = string.Empty;

	public MainWindowViewModel(
		IUiInteractionService uiService,
		IGameDiscoveryService discoveryService,
		ISavegameConverterService converterService,
		ISavegameRepairService repairService,
		ISavegameWorkflowService workflowService,
		AppDisplayInfo displayInfo)
	{
		this.uiService = uiService ?? throw new ArgumentNullException(nameof(uiService));
		this.discoveryService = discoveryService ?? throw new ArgumentNullException(nameof(discoveryService));
		this.converterService = converterService ?? throw new ArgumentNullException(nameof(converterService));
		this.repairService = repairService ?? throw new ArgumentNullException(nameof(repairService));
		this.workflowService = workflowService ?? throw new ArgumentNullException(nameof(workflowService));
		ArgumentNullException.ThrowIfNull(displayInfo);
		this.appTitle = displayInfo.AppTitle;
		this.appVersion = displayInfo.AppVersion;
		this.CompatibleText = displayInfo.CompatibleText;

		var detectedSaveDirs = this.discoveryService.GuessSaveDirs();
		foreach (var ed in new[] { SaveEdition.Fl, SaveEdition.Ap, SaveEdition.Tc })
		{
			if (detectedSaveDirs.TryGetValue(ed, out var dirPath))
			{
				this.SaveLocations.Add(new SaveFolderOption($"{ed.ToLabel()} Saves", dirPath));
			}
		}

		this.GameDir = this.discoveryService.GuessGameDir() ?? string.Empty;
		var initialFolder = this.SaveLocations.FirstOrDefault();
		this.SaveDir = initialFolder?.Path ?? string.Empty;
		this.SelectedSaveLocation = initialFolder;
	}

	private bool CanRunWork() => !this.IsBusy;

	partial void OnSelectedSaveLocationChanged(SaveFolderOption? value)
	{
		if (value is null || string.Equals(this.SaveDir, value.Path, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		this.SaveDir = value.Path;
		if (!this.IsBusy)
		{
			_ = this.RefreshSavesAsync();
		}
	}

	partial void OnAreAllSelectedChanged(bool value)
	{
		if (this.updatingSelectAll)
		{
			return;
		}

		this.updatingSelectAll = true;
		try
		{
			foreach (var row in this.SaveRows)
			{
				row.IsSelected = value;
			}
		}
		finally
		{
			this.updatingSelectAll = false;
		}
	}

	private void SyncAreAllSelected()
	{
		if (this.updatingSelectAll)
		{
			return;
		}

		this.updatingSelectAll = true;
		try
		{
			this.AreAllSelected = this.SaveRows.Count > 0 && this.SaveRows.All(static r => r.IsSelected);
		}
		finally
		{
			this.updatingSelectAll = false;
		}
	}

	partial void OnIsInPlaceModeChanged(bool value)
	{
		if (value && this.IsCopyMode)
		{
			this.IsCopyMode = false;
		}
	}

	partial void OnIsCopyModeChanged(bool value)
	{
		if (value && this.IsInPlaceMode)
		{
			this.IsInPlaceMode = false;
		}
	}

	[RelayCommand]
	public async Task InitializeAsync()
	{
		await this.ReloadGameDirAsync();
	}

	[RelayCommand]
	private async Task BrowseGameDirAsync()
	{
		try
		{
			var chosen = await this.uiService.PickFolderAsync("Select your 'X3 Terran Conflict' folder", this.GameDir);
			if (!string.IsNullOrWhiteSpace(chosen))
			{
				this.GameDir = Path.GetFullPath(chosen);
				await this.ReloadGameDirAsync();
			}
		}
		catch (Exception exc)
		{
			await this.ReportErrorAsync("Failed to select game folder", exc);
		}
	}

	[RelayCommand]
	private async Task AutoDetectGameDirAsync()
	{
		try
		{
			var detected = this.discoveryService.GuessGameDir();
			if (!string.IsNullOrWhiteSpace(detected))
			{
				this.GameDir = detected;
				await this.ReloadGameDirAsync();
			}
			else
			{
				await this.uiService.ShowMessageAsync(
					this.appTitle,
					"Could not auto-detect 'X3 Terran Conflict' with X3 Engine Rewrite installed.\n"
					+ "Please click 'Browse...' and select your X3 Terran Conflict game folder.",
					FeedbackLevel.Info);
			}
		}
		catch (Exception exc)
		{
			await this.ReportErrorAsync("Failed to auto-detect game folder", exc);
		}
	}

	[RelayCommand(CanExecute = nameof(CanRunWork))]
	private async Task ReloadGameDirAsync()
	{
		var gdir = this.GameDir.Trim();
		var sdir = this.SaveDir.Trim();
		this.SetBusy(true, "Scanning...");
		this.GameStatus = "Scanning game installation...";

		try
		{
			var (foundEditions, rows) = await Task.Run(() =>
			{
				var eds = this.discoveryService.InspectGameDir(gdir);
				var scanned = this.discoveryService.ScanSaveFolder(sdir, eds);
				return (eds, scanned);
			});

			this.editions = foundEditions;
			this.IsGameDetected = foundEditions.Count > 0;
			this.GameStatus = foundEditions.Count > 0
				? this.discoveryService.FormatDetectedEditions(foundEditions)
				: "X3 Engine Rewrite not detected in this folder (expected tc_mod\\, addon_mod\\, or addon2_mod\\ with 01.cat).";
			this.ApplySaveRows(rows);
		}
		catch (Exception exc)
		{
			this.IsGameDetected = false;
			this.GameStatus = $"Scan error: {exc.Message}";
			await this.ReportErrorAsync("Failed to scan game or savegame folder", exc);
		}
		finally
		{
			this.SetBusy(false);
		}
	}

	[RelayCommand]
	private async Task BrowseSaveDirAsync()
	{
		try
		{
			var chosen = await this.uiService.PickFolderAsync("Select your X3 savegame folder", this.SaveDir);
			if (!string.IsNullOrWhiteSpace(chosen))
			{
				var full = Path.GetFullPath(chosen);
				var existing = this.SaveLocations.FirstOrDefault(
					f => string.Equals(f.Path, full, StringComparison.OrdinalIgnoreCase));
				if (existing is null)
				{
					existing = new SaveFolderOption("Custom", full);
					this.SaveLocations.Add(existing);
				}

				this.SaveDir = full;
				this.SelectedSaveLocation = existing;
				await this.RefreshSavesAsync();
			}
		}
		catch (Exception exc)
		{
			await this.ReportErrorAsync("Failed to select savegame folder", exc);
		}
	}

	[RelayCommand(CanExecute = nameof(CanRunWork))]
	private async Task RefreshSavesAsync()
	{
		var sdir = this.SaveDir.Trim();
		var eds = this.editions;
		this.SetBusy(true, "Scanning saves...");
		try
		{
			var rows = await Task.Run(() => this.discoveryService.ScanSaveFolder(sdir, eds));
			this.ApplySaveRows(rows);
		}
		catch (Exception exc)
		{
			this.ApplySaveRows([]);
			await this.ReportErrorAsync($"Failed to scan savegame folder '{sdir}'", exc);
		}
		finally
		{
			this.SetBusy(false);
		}
	}

	[RelayCommand]
	private async Task OpenBackupFolderAsync()
	{
		var sdir = this.SaveDir.Trim();
		if (string.IsNullOrWhiteSpace(sdir) || !Directory.Exists(sdir))
		{
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				"Please select a valid savegame folder first.",
				FeedbackLevel.Info);
			return;
		}

		var bdir = Path.Combine(sdir, SavegameWorkflowService.BackupSubdirectory);
		try
		{
			this.uiService.OpenDirectoryInExplorer(bdir);
		}
		catch (Exception exc)
		{
			await this.ReportErrorAsync($"Failed to open backup folder '{bdir}'", exc);
		}
	}

	[RelayCommand(CanExecute = nameof(CanRunWork))]
	private async Task ConvertSelectedAsync()
	{
		if (this.editions.Count == 0)
		{
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				"Please select a valid 'X3 Terran Conflict' folder containing X3 Engine Rewrite (tc_mod\\, addon_mod\\, or addon2_mod\\) first.",
				FeedbackLevel.Error);
			return;
		}

		var selected = this.SaveRows.Where(static r => r.IsSelected).Select(static r => r.Model).ToList();
		if (selected.Count == 0)
		{
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				"Please select one or more savegames from the list first.",
				FeedbackLevel.Info);
			return;
		}

		var nonStock = selected.Where(static r => !r.Kind.IsStock()).ToList();
		if (nonStock.Count > 0)
		{
			var names = string.Join(", ", nonStock.Select(static r => r.Name));
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				$"These selected saves do not require stock-to-x3rw conversion:\n{names}\n\n"
				+ "If a save is already x3rw or natively compatible via PTCH (such as X3TC 3.4), "
				+ "use 'Repair / Clean Selected x3rw Save(s)' instead.",
				FeedbackLevel.Warning);
			return;
		}

		var dryRun = this.DryRun;
		var inPlace = this.IsInPlaceMode;
		var alsoRepair = this.AlsoRepair;
		string? copyOutDir = null;
		if (!dryRun && !inPlace)
		{
			copyOutDir = await this.ChooseCopyOutputDirAsync("Select output folder for converted savegames");
			if (string.IsNullOrWhiteSpace(copyOutDir))
			{
				return;
			}
		}

		this.SetBusy(true, "Converting...");
		var log = this.CreateUiLogSink();
		var (okCount, failCount) = await Task.Run(() =>
		{
			var ok = 0;
			var fail = 0;
			for (var idx = 0; idx < selected.Count; idx++)
			{
				var row = selected[idx];
				log.WriteLine($"\n================ [{idx + 1}/{selected.Count}] Converting {row.Name} ================");
				try
				{
					var ed = row.Kind.TryGetEdition()!.Value;
					var info = this.editions[ed];
					if (dryRun)
					{
						this.converterService.ConvertSave(row.Path, null, info.BaseObject, info.TargetObject, checkOnly: true, edition: ed, log: log);
					}
					else if (inPlace)
					{
						_ = this.workflowService.ConvertSaveInPlace(row.Path, ed, info, alsoRepair: alsoRepair, log: log);
					}
					else
					{
						_ = this.workflowService.ConvertSaveToCopy(row.Path, copyOutDir!, ed, info, alsoRepair: alsoRepair, log: log);
					}
					ok++;
				}
				catch (Exception exc)
				{
					fail++;
					log.WriteError($"ERROR converting {row.Name}: {exc.Message}");
				}
			}

			return (ok, fail);
		});

		await this.FinishOperationAsync("Conversion", okCount, failCount, dryRun);
	}

	[RelayCommand(CanExecute = nameof(CanRunWork))]
	private async Task RepairSelectedAsync()
	{
		var selected = this.SaveRows.Where(static r => r.IsSelected).Select(static r => r.Model).ToList();
		if (selected.Count == 0)
		{
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				"Please select one or more savegames from the list first.",
				FeedbackLevel.Info);
			return;
		}

		var dryRun = this.DryRun;
		var inPlace = this.IsInPlaceMode;
		string? copyOutDir = null;
		if (!dryRun && !inPlace)
		{
			copyOutDir = await this.ChooseCopyOutputDirAsync("Select output folder for repaired savegames");
			if (string.IsNullOrWhiteSpace(copyOutDir))
			{
				return;
			}
		}

		this.SetBusy(true, "Repairing...");
		var log = this.CreateUiLogSink();
		var (okCount, failCount) = await Task.Run(() =>
		{
			var ok = 0;
			var fail = 0;
			for (var idx = 0; idx < selected.Count; idx++)
			{
				var row = selected[idx];
				log.WriteLine($"\n================ [{idx + 1}/{selected.Count}] Repairing {row.Name} ================");
				try
				{
					var needsTextFix = row.Kind == SaveKind.X3rw || row.Kind.IsNative();
					var edition = row.Kind.IsNative() ? row.Kind.TryGetEdition() : null;
					if (dryRun)
					{
						if (needsTextFix)
						{
							_ = this.converterService.FixX3rwTexts(row.Path, null, edition: edition, checkOnly: true, log: log);
						}
						_ = this.repairService.RepairSave(row.Path, null, runGc: true, fixBlackmarket: true, checkOnly: true, log: log);
					}
					else if (inPlace)
					{
						_ = this.workflowService.RepairSaveInPlace(row.Path, isX3rw: needsTextFix, edition: edition, log: log);
					}
					else
					{
						_ = this.workflowService.RepairSaveToCopy(row.Path, copyOutDir!, isX3rw: needsTextFix, edition: edition, log: log);
					}
					ok++;
				}
				catch (Exception exc)
				{
					fail++;
					log.WriteError($"ERROR repairing {row.Name}: {exc.Message}");
				}
			}

			return (ok, fail);
		});

		await this.FinishOperationAsync("Repair", okCount, failCount, dryRun);
	}

	[RelayCommand]
	private async Task HandleDroppedFilesAsync(IReadOnlyList<string>? paths)
	{
		if (this.IsBusy || paths is null || paths.Count == 0)
		{
			return;
		}

		var savFiles = paths.Where(static p => File.Exists(p) && p.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)).ToList();
		if (savFiles.Count == 0)
		{
			return;
		}

		this.SetBusy(true, "Processing dropped save(s)...");
		var log = this.CreateUiLogSink();
		string? dialogMsg = null;
		var dialogLevel = FeedbackLevel.Info;

		try
		{
			await Task.Run(() =>
			{
				_ = this.workflowService.ProcessDirectSavePaths(
					savFiles,
					editions: this.editions,
					showDialog: true,
					dialogCallback: (msg, lvl) =>
					{
						dialogMsg = msg;
						dialogLevel = lvl;
					},
					log: log);
			});
		}
		catch (Exception exc)
		{
			await this.ReportErrorAsync("Failed to process dropped savegame(s)", exc);
			return;
		}
		finally
		{
			this.SetBusy(false);
		}

		await this.RefreshSavesAsync();
		if (!string.IsNullOrEmpty(dialogMsg))
		{
			await this.uiService.ShowMessageAsync(this.appTitle, dialogMsg, dialogLevel);
		}
	}

	private async Task<string?> ChooseCopyOutputDirAsync(string dialogTitle)
	{
		try
		{
			var outDir = await this.uiService.PickFolderAsync(dialogTitle);
			if (string.IsNullOrWhiteSpace(outDir))
			{
				return null;
			}

			var currentSaveDir = this.SaveDir.Trim();
			if (!string.IsNullOrWhiteSpace(currentSaveDir)
				&& string.Equals(Path.GetFullPath(outDir), Path.GetFullPath(currentSaveDir), StringComparison.OrdinalIgnoreCase))
			{
				await this.uiService.ShowMessageAsync(
					this.appTitle,
					"Output folder is the same as the save folder. Choose a different folder or select 'Update in place'.",
					FeedbackLevel.Error);
				return null;
			}

			return outDir;
		}
		catch (Exception exc)
		{
			await this.ReportErrorAsync("Failed to choose output folder", exc);
			return null;
		}
	}

	private async Task ReportErrorAsync(string actionDescription, Exception exc)
	{
		var details = $"{actionDescription}.\n\nDetails ({exc.GetType().Name}):\n{exc.Message}";
		this.AppendLog($"[ERROR] {actionDescription}: {exc.GetType().Name}: {exc.Message}");
		await this.uiService.ShowMessageAsync(this.appTitle, details, FeedbackLevel.Error);
	}

	private async Task FinishOperationAsync(string opName, int okCount, int failCount, bool dryRun)
	{
		this.SetBusy(false);
		await this.RefreshSavesAsync();
		var suffix = dryRun ? " (dry run)" : string.Empty;
		if (failCount == 0)
		{
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				$"{opName}{suffix} finished successfully for {okCount} savegame(s).\n\n"
				+ "Tip: After loading a converted save in X3FL_x3.exe / X3AP_x3.exe, save once inside the game.",
				FeedbackLevel.Info);
		}
		else
		{
			await this.uiService.ShowMessageAsync(
				this.appTitle,
				$"{opName}{suffix} completed with {okCount} succeeded and {failCount} failed.\n"
				+ "See the Log Output box for details.",
				FeedbackLevel.Warning);
		}
	}

	private void ApplySaveRows(IReadOnlyList<SaveRow> rows)
	{
		this.SaveRows.Clear();
		foreach (var row in rows)
		{
			var rowVm = new SaveRowViewModel(row);
			rowVm.PropertyChanged += (_, args) =>
			{
				if (args.PropertyName == nameof(SaveRowViewModel.IsSelected))
				{
					this.SyncAreAllSelected();
				}
			};
			this.SaveRows.Add(rowVm);
		}
		this.SyncAreAllSelected();
	}

	private void SetBusy(bool busy, string text = "")
	{
		this.IsBusy = busy;
		this.BusyText = busy ? text : string.Empty;
	}

	private ILogSink CreateUiLogSink() => new DelegateLogSink(
		msg => this.AppendLog(msg),
		err => this.AppendLog(err));

	private void AppendLog(string line)
	{
		if (Dispatcher.UIThread.CheckAccess())
		{
			this.logBuffer.AppendLine(line);
			this.LogText = this.logBuffer.ToString();
		}
		else
		{
			Dispatcher.UIThread.Post(() =>
			{
				this.logBuffer.AppendLine(line);
				this.LogText = this.logBuffer.ToString();
			});
		}
	}
}
