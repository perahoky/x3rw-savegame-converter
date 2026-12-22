using System;
using System.Collections.Generic;
using System.IO;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Conversion;
using PeraSource.X3RWSavegameConverter.Logic.Discovery;
using PeraSource.X3RWSavegameConverter.Logic.Repair;

namespace PeraSource.X3RWSavegameConverter.Logic.Workflows;

public sealed class SavegameWorkflowService : ISavegameWorkflowService
{
	public const string BackupSubdirectory = "x3rw_converter_backups";

	private readonly ISavegameConverterService converterService;
	private readonly ISavegameRepairService repairService;
	private readonly IGameDiscoveryService discoveryService;

	public SavegameWorkflowService(
		ISavegameConverterService converterService,
		ISavegameRepairService repairService,
		IGameDiscoveryService discoveryService)
	{
		ArgumentNullException.ThrowIfNull(converterService);
		ArgumentNullException.ThrowIfNull(repairService);
		ArgumentNullException.ThrowIfNull(discoveryService);

		this.converterService = converterService;
		this.repairService = repairService;
		this.discoveryService = discoveryService;
	}

	public string ConvertSaveInPlace(
		string path,
		SaveEditionEnum edition,
		EditionInfo info,
		bool alsoRepair = true,
		string backupSubdir = BackupSubdirectory,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		var absPath = Path.GetFullPath(path);
		var backupDir = Path.Combine(Path.GetDirectoryName(absPath) ?? ".", backupSubdir);
		var bak = this.repairService.MakeBackup(absPath, backupDir);
		log.WriteLine($"[BACKUP] Verified backup saved to: {bak}");
		this.WriteConvertedSave(absPath, absPath, edition, info, alsoRepair, log);
		return bak;
	}

	public string ConvertSaveToCopy(
		string srcPath,
		string outDir,
		SaveEditionEnum edition,
		EditionInfo info,
		bool alsoRepair = true,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		var absSrc = Path.GetFullPath(srcPath);
		var finalPath = Path.Combine(outDir, Path.GetFileName(absSrc));
		this.WriteConvertedSave(absSrc, finalPath, edition, info, alsoRepair, log);
		return finalPath;
	}

	public string RepairSaveInPlace(
		string path,
		bool isX3rw,
		SaveEditionEnum? edition = null,
		string backupSubdir = BackupSubdirectory,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		var absPath = Path.GetFullPath(path);
		var backupDir = Path.Combine(Path.GetDirectoryName(absPath) ?? ".", backupSubdir);
		var bak = this.repairService.MakeBackup(absPath, backupDir);
		log.WriteLine($"[BACKUP] Verified backup saved to: {bak}");
		this.WriteRepairedSave(absPath, absPath, fixTexts: isX3rw, edition: edition, log: log);
		return bak;
	}

	public string RepairSaveToCopy(
		string srcPath,
		string outDir,
		bool isX3rw,
		SaveEditionEnum? edition = null,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		var absSrc = Path.GetFullPath(srcPath);
		var finalPath = Path.Combine(outDir, Path.GetFileName(absSrc));
		this.WriteRepairedSave(absSrc, finalPath, fixTexts: isX3rw, edition: edition, log: log);
		return finalPath;
	}

	/// <summary>
	/// Process one or more savegame paths in place (Drag &amp; Drop / direct-path mode).
	/// </summary>
	public int ProcessDirectSavePaths(
		IReadOnlyList<string> paths,
		string? gameDir = null,
		IReadOnlyDictionary<SaveEditionEnum, EditionInfo>? editions = null,
		bool showDialog = false,
		Action<string, FeedbackLevelEnum>? dialogCallback = null,
		ILogSink? log = null)
	{
		log ??= showDialog ? NullLogSink.Instance : ConsoleLogSink.Instance;
		IReadOnlyDictionary<SaveEditionEnum, EditionInfo> resolvedEditions;
		if (editions is not null)
		{
			resolvedEditions = editions;
		}
		else
		{
			var detectedGameDir = gameDir ?? this.discoveryService.GuessGameDir();
			resolvedEditions = !string.IsNullOrWhiteSpace(detectedGameDir)
				? this.discoveryService.InspectGameDir(detectedGameDir)
				: new Dictionary<SaveEditionEnum, EditionInfo>();
		}

		var okLines = new List<string>();
		var errLines = new List<string>();

		foreach (var rawPath in paths)
		{
			var absPath = Path.GetFullPath(rawPath);
			var name = Path.GetFileName(absPath);
			if (string.IsNullOrEmpty(name))
			{
				name = rawPath;
			}

			if (!File.Exists(absPath))
			{
				errLines.Add($"{name}: File not found ({rawPath})");
				continue;
			}

			var row = this.discoveryService.ClassifySave(absPath, resolvedEditions);
			try
			{
				if (row.Kind.IsStock())
				{
					var ed = row.Kind.TryGetEdition()!.Value;
					var bak = this.ConvertSaveInPlace(absPath, ed, resolvedEditions[ed], alsoRepair: true, log: log);
					okLines.Add($"{row.Name}: Converted ({ed.ToLabel()} -> x3rw) + cleaned/repaired (backup: {Path.GetFileName(bak)})");
				}
				else if (row.Kind.IsNative())
				{
					var ed = row.Kind.TryGetEdition()!.Value;
					var bak = this.RepairSaveInPlace(absPath, isX3rw: true, edition: ed, log: log);
					okLines.Add($"{row.Name}: Native x3rw-compatible ({ed.ToLabel()} via PTCH) — repaired/cleaned + text-fix 9500 (backup: {Path.GetFileName(bak)})");
				}
				else if (row.Kind == SaveKindEnum.X3rw)
				{
					var bak = this.RepairSaveInPlace(absPath, isX3rw: true, log: log);
					okLines.Add($"{row.Name}: Repaired/cleaned + text-fix 9500 (backup: {Path.GetFileName(bak)})");
				}
				else if (row.Kind == SaveKindEnum.Error)
				{
					errLines.Add($"{row.Name}: {row.Status}");
				}
				else
				{
					if (resolvedEditions.Count == 0)
					{
						errLines.Add(
							$"{row.Name}: X3 Engine Rewrite game folder not auto-detected "
							+ "(open X3RW-Savegame-Tool.exe to select your 'X3 Terran Conflict' folder).");
					}
					else
					{
						errLines.Add($"{row.Name}: {row.Status}");
					}
				}
			}
			catch (Exception exc)
			{
				errLines.Add($"{row.Name}: {exc.Message}");
			}
		}

		var okCount = okLines.Count;
		var failCount = errLines.Count;
		var summaryParts = new List<string>();
		if (failCount == 0)
		{
			summaryParts.Add($"Updated {okCount} savegame(s) in place.");
		}
		else if (okCount == 0)
		{
			summaryParts.Add($"Failed to process {failCount} savegame(s).");
		}
		else
		{
			summaryParts.Add($"Completed with {okCount} succeeded and {failCount} failed.");
		}

		if (okLines.Count > 0)
		{
			summaryParts.Add(string.Empty);
			foreach (var line in okLines)
			{
				summaryParts.Add($"[OK] {line}");
			}

			summaryParts.Add($"\nVerified backups are stored in '{BackupSubdirectory}\\' inside each save folder.");
		}

		if (errLines.Count > 0)
		{
			summaryParts.Add(string.Empty);
			foreach (var line in errLines)
			{
				summaryParts.Add($"[ERROR] {line}");
			}
		}

		var summary = string.Join("\n", summaryParts);
		if (showDialog && dialogCallback is not null)
		{
			var level = failCount == 0
				? FeedbackLevelEnum.Info
				: okCount == 0 ? FeedbackLevelEnum.Error : FeedbackLevelEnum.Warning;
			dialogCallback(summary, level);
		}
		else
		{
			if (okLines.Count > 0)
			{
				log.WriteLine("\n" + summary);
			}
			else if (errLines.Count > 0)
			{
				log.WriteError(summary);
			}
		}

		return failCount == 0 ? 0 : 1;
	}

	private static void TryDeleteFile(string? path)
	{
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
		{
			return;
		}

		try
		{
			File.Delete(path);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private static string CreateTempSavePath(string targetDir, string prefix) =>
		Path.Combine(targetDir, $"{prefix}{Guid.NewGuid():N}.sav.tmp");

	private void WriteConvertedSave(
		string srcPath,
		string finalPath,
		SaveEditionEnum edition,
		EditionInfo info,
		bool alsoRepair,
		ILogSink log)
	{
		var absFinal = Path.GetFullPath(finalPath);
		var targetDir = Path.GetDirectoryName(absFinal) ?? ".";
		Directory.CreateDirectory(targetDir);

		var tmpConv = CreateTempSavePath(targetDir, ".x3conv_");
		var tmpFinal = tmpConv;
		string? tmpRep = null;
		try
		{
			this.converterService.ConvertSave(srcPath, tmpConv, info.BaseObject, info.TargetObject, checkOnly: false, edition: edition, log: log);
			if (alsoRepair)
			{
				log.WriteLine("[POST] Running conservative GC & FL blackmarket repair on converted save ...");
				tmpRep = CreateTempSavePath(targetDir, ".x3rep_");
				this.repairService.RepairSave(tmpConv, tmpRep, runGc: true, fixBlackmarket: true, checkOnly: false, log: log);
				tmpFinal = tmpRep;
			}

			File.Move(tmpFinal, absFinal, overwrite: true);
			log.WriteLine($"[DONE] Saved converted file to: {absFinal}");
		}
		finally
		{
			TryDeleteFile(tmpConv);
			TryDeleteFile(tmpRep);
		}
	}

	private void WriteRepairedSave(
		string srcPath,
		string finalPath,
		bool fixTexts,
		SaveEditionEnum? edition,
		ILogSink log)
	{
		var absFinal = Path.GetFullPath(finalPath);
		var targetDir = Path.GetDirectoryName(absFinal) ?? ".";
		Directory.CreateDirectory(targetDir);

		var tmp1 = CreateTempSavePath(targetDir, ".x3rep_");
		string? tmp2 = null;
		try
		{
			var srcForRepair = srcPath;
			if (fixTexts)
			{
				tmp2 = CreateTempSavePath(targetDir, ".x3txt_");
				if (this.converterService.FixX3rwTexts(srcPath, tmp2, edition: edition, checkOnly: false, log: log))
				{
					srcForRepair = tmp2;
				}
			}

			this.repairService.RepairSave(srcForRepair, tmp1, runGc: true, fixBlackmarket: true, checkOnly: false, log: log);
			File.Move(tmp1, absFinal, overwrite: true);
			log.WriteLine($"[DONE] Saved repaired file to: {absFinal}");
		}
		finally
		{
			TryDeleteFile(tmp1);
			TryDeleteFile(tmp2);
		}
	}
}