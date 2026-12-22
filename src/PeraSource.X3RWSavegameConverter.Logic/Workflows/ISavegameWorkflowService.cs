using System;
using System.Collections.Generic;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Discovery;

namespace PeraSource.X3RWSavegameConverter.Logic.Workflows;

public interface ISavegameWorkflowService
{
	string ConvertSaveInPlace(
		string path,
		SaveEditionEnum edition,
		EditionInfo info,
		bool alsoRepair = true,
		string backupSubdir = SavegameWorkflowService.BackupSubdirectory,
		ILogSink? log = null);

	string ConvertSaveToCopy(
		string srcPath,
		string outDir,
		SaveEditionEnum edition,
		EditionInfo info,
		bool alsoRepair = true,
		ILogSink? log = null);

	string RepairSaveInPlace(
		string path,
		bool isX3rw,
		SaveEditionEnum? edition = null,
		string backupSubdir = SavegameWorkflowService.BackupSubdirectory,
		ILogSink? log = null);

	string RepairSaveToCopy(
		string srcPath,
		string outDir,
		bool isX3rw,
		SaveEditionEnum? edition = null,
		ILogSink? log = null);

	int ProcessDirectSavePaths(
		IReadOnlyList<string> paths,
		string? gameDir = null,
		IReadOnlyDictionary<SaveEditionEnum, EditionInfo>? editions = null,
		bool showDialog = false,
		Action<string, FeedbackLevelEnum>? dialogCallback = null,
		ILogSink? log = null);
}