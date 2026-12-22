using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Binary;
using PeraSource.X3RWSavegameConverter.Logic.Cli;
using PeraSource.X3RWSavegameConverter.Logic.Conversion;
using PeraSource.X3RWSavegameConverter.Logic.Discovery;
using PeraSource.X3RWSavegameConverter.Logic.Repair;
using PeraSource.X3RWSavegameConverter.Logic.Workflows;
using PeraSource.X3RWSavegameConverter.Services;
using PeraSource.X3RWSavegameConverter.ViewModels;

namespace PeraSource.X3RWSavegameConverter.Tests;

[TestClass]
public sealed class DiscoveryAndWorkflowTests
{
	[TestMethod]
	public void DependencyInjection_ResolvesAllLogicServices()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		Assert.IsNotNull(services.GetRequiredService<ISavegameConverterService>());
		Assert.IsNotNull(services.GetRequiredService<ISavegameRepairService>());
		Assert.IsNotNull(services.GetRequiredService<IGameDiscoveryService>());
		Assert.IsNotNull(services.GetRequiredService<ISavegameWorkflowService>());
		Assert.IsNotNull(services.GetRequiredService<ICliRunner>());
	}

	[TestMethod]
	public void ParseSteamLibraryVdf_ExtractsAllLibraryPaths()
	{
		var steamRoot = TestFixtures.GetPath("Steam");
		var libs = GameDiscovery.ParseSteamLibraryPaths(steamRoot);
		Assert.IsTrue(libs.Contains(steamRoot));
		Assert.IsTrue(libs.Contains(@"C:\Program Files (x86)\Steam"));
		Assert.IsTrue(libs.Contains(@"E:\Games\SteamLibrary"));
	}

	[TestMethod]
	public void DescribeX3rwBuild_ReturnsHumanReadableLabels()
	{
		Assert.AreEqual("x3rw v1.0", GameDiscovery.DescribeX3rwBuild(1_806_600_000u));
		Assert.AreEqual("x3rw + KC mod", GameDiscovery.DescribeX3rwBuild(1_806_600_124u));
		Assert.AreEqual("x3rw (2026-12-14)", GameDiscovery.DescribeX3rwBuild(1_807_700_000u));
		Assert.AreEqual("x3rw (build 1808800000)", GameDiscovery.DescribeX3rwBuild(1_808_800_000u));
	}

	[TestMethod]
	public void ClassifySaveAndScanFolder_HandlesX3rwModAndCorruptFiles()
	{
		var classifyDir = TestFixtures.GetPath("Saves", "Classify");
		var rows = GameDiscovery.ScanSaveFolder(classifyDir, new Dictionary<SaveEditionEnum, EditionInfo>());
		Assert.HasCount(3, rows);
		Assert.AreEqual("Already x3rw (v1.0)", rows[0].Status);
		Assert.AreEqual("Already x3rw (+ KC mod)", rows[1].Status);
		Assert.AreEqual(SaveKindEnum.Error, rows[2].Kind);
	}

	[TestMethod]
	public void CliRunner_HelpAndVersionReturnZero()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var cliRunner = services.GetRequiredService<ICliRunner>();
		Assert.AreEqual(0, cliRunner.Run(["--help"], hasConsole: true, log: NullLogSink.Instance));
		Assert.AreEqual(0, cliRunner.Run(["--version"], hasConsole: true, log: NullLogSink.Instance));
	}

	[TestMethod]
	public void CliRunner_DragAndDropDirectPath_BacksUpRepairsInPlaceAndShowsDialog()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var cliRunner = services.GetRequiredService<ICliRunner>();
		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var sav = TestFixtures.CopySaveToTemp("repair_leaks_and_blackmarket.sav", tmp, "X01.sav");
			var original = BigEndianBinary.ReadGzipAllBytes(sav);

			string? dialogMsg = null;
			FeedbackLevelEnum? dialogLevel = null;
			var rc = cliRunner.Run(
				[sav],
				hasConsole: false,
				dialogCallback: (msg, lvl) =>
				{
					dialogMsg = msg;
					dialogLevel = lvl;
				},
				log: NullLogSink.Instance);

			Assert.AreEqual(0, rc);
			Assert.AreEqual(FeedbackLevelEnum.Info, dialogLevel);
			Assert.IsNotNull(dialogMsg);
			Assert.Contains("[OK]", dialogMsg);

			var backupDir = Path.Combine(tmp, SavegameWorkflowService.BackupSubdirectory);
			var baks = Directory.GetFiles(backupDir);
			Assert.HasCount(1, baks);
			CollectionAssert.AreEqual(original, BigEndianBinary.ReadGzipAllBytes(baks[0]));

			var repaired = BigEndianBinary.ReadGzipAllBytes(sav);
			Assert.IsGreaterThanOrEqualTo(0, BigEndianBinary.IndexOf(repaired, "live\0"u8, 0));
			Assert.AreEqual(-1, BigEndianBinary.IndexOf(repaired, "dead\0"u8, 0));
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	[TestMethod]
	public void DirectPath_RepairsX3rwSaveInPlaceWithBackup()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var workflowService = services.GetRequiredService<ISavegameWorkflowService>();
		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var sav = TestFixtures.CopySaveToTemp("repair_leaks_and_blackmarket.sav", tmp, "X01.sav");
			var raw = BigEndianBinary.ReadGzipAllBytes(sav);

			var dialogCalled = false;
			var rc = workflowService.ProcessDirectSavePaths(
				[sav],
				editions: new Dictionary<SaveEditionEnum, EditionInfo>(),
				showDialog: false,
				dialogCallback: (_, _) => dialogCalled = true,
				log: NullLogSink.Instance);

			Assert.AreEqual(0, rc);
			Assert.IsFalse(dialogCalled);

			var backupDir = Path.Combine(tmp, SavegameWorkflowService.BackupSubdirectory);
			Assert.IsTrue(Directory.Exists(backupDir));
			var baks = Directory.GetFiles(backupDir);
			Assert.HasCount(1, baks);
			CollectionAssert.AreEqual(raw, BigEndianBinary.ReadGzipAllBytes(baks[0]));

			var repaired = BigEndianBinary.ReadGzipAllBytes(sav);
			Assert.IsGreaterThanOrEqualTo(0, BigEndianBinary.IndexOf(repaired, "live\0"u8, 0));
			Assert.AreEqual(-1, BigEndianBinary.IndexOf(repaired, "dead\0"u8, 0));
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	[TestMethod]
	public void DirectPath_ConsolelessMixedSuccessAndMissing_ShowsWarningDialog()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var workflowService = services.GetRequiredService<ISavegameWorkflowService>();
		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var sav = TestFixtures.CopySaveToTemp("repair_leaks_and_blackmarket.sav", tmp, "X01.sav");
			var missing = Path.Combine(tmp, "MISSING.sav");

			string? capturedMsg = null;
			FeedbackLevelEnum? capturedLevel = null;
			var rc = workflowService.ProcessDirectSavePaths(
				[sav, missing],
				editions: new Dictionary<SaveEditionEnum, EditionInfo>(),
				showDialog: true,
				dialogCallback: (msg, level) =>
				{
					capturedMsg = msg;
					capturedLevel = level;
				},
				log: NullLogSink.Instance);

			Assert.AreEqual(1, rc);
			Assert.IsNotNull(capturedMsg);
			Assert.Contains("[OK]", capturedMsg);
			Assert.Contains("[ERROR]", capturedMsg);
			Assert.AreEqual(FeedbackLevelEnum.Warning, capturedLevel);
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	[TestMethod]
	public void TcModDetection_NativePtchClassificationAndDirectRepair()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var workflowService = services.GetRequiredService<ISavegameWorkflowService>();
		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			Directory.CreateDirectory(Path.Combine(tmp, "tc_mod"));
			Assert.IsTrue(GameDiscovery.IsValidX3rwGameDir(tmp));

			var tcBase = TestFixtures.LoadKcObj("tc_base_1510657421.obj");
			var tcTarget = TestFixtures.LoadKcObj("tc_target_1801100000.obj");
			var editions = new Dictionary<SaveEditionEnum, EditionInfo>
			{
				[SaveEditionEnum.TC] = new EditionInfo(SaveEditionEnum.TC, "base", tcBase, "target", tcTarget),
			};

			Assert.Contains("X3: Terran Conflict", GameDiscovery.FormatDetectedEditions(editions));

			var sav = TestFixtures.CopySaveToTemp("text9500_tc_missing.sav", tmp, "X01.sav");
			var row = GameDiscovery.ClassifySave(sav, editions);
			Assert.AreEqual(SaveKindEnum.NativeTc, row.Kind);
			Assert.Contains("Native x3rw compatible", row.Status);

			var rc = workflowService.ProcessDirectSavePaths([sav], editions: editions, showDialog: false, log: NullLogSink.Instance);
			Assert.AreEqual(0, rc);
			var updated = BigEndianBinary.ReadGzipAllBytes(sav);
			Assert.IsGreaterThanOrEqualTo(0, BigEndianBinary.IndexOf(updated, "t/9500.xml"u8, 0));
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	[TestMethod]
	public async Task OpenBackupFolder_WhenAccessDenied_ShowsErrorDialogInsteadOfCrashing()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var fakeUi = new FailingOpenFolderUiService();
		var vm = new MainWindowViewModel(
			fakeUi,
			services.GetRequiredService<IGameDiscoveryService>(),
			services.GetRequiredService<ISavegameConverterService>(),
			services.GetRequiredService<ISavegameRepairService>(),
			services.GetRequiredService<ISavegameWorkflowService>(),
			new AppDisplayInfo("Test App", "1.0.0", string.Empty));

		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			vm.SaveDir = tmp;
			await vm.OpenBackupFolderCommand.ExecuteAsync(null);

			Assert.AreEqual(FeedbackLevelEnum.Error, fakeUi.LastLevel);
			Assert.IsNotNull(fakeUi.LastMessage);
			Assert.Contains("UnauthorizedAccessException", fakeUi.LastMessage);
			Assert.Contains("Access to backup folder denied", fakeUi.LastMessage);
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	private sealed class FailingOpenFolderUiService : IUiInteractionService
	{
		public string? LastMessage { get; private set; }

		public FeedbackLevelEnum? LastLevel { get; private set; }

		public Task<string?> PickFolderAsync(string title, string? initialDirectory = null) =>
			Task.FromResult<string?>(null);

		public Task ShowMessageAsync(string title, string message, FeedbackLevelEnum level = FeedbackLevelEnum.Info)
		{
			this.LastMessage = message;
			this.LastLevel = level;
			return Task.CompletedTask;
		}

		public void OpenDirectoryInExplorer(string directoryPath) =>
			throw new UnauthorizedAccessException("Access to backup folder denied");
	}
}