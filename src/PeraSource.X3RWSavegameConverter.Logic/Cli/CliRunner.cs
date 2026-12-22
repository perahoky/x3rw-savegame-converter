using System;
using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Conversion;
using PeraSource.X3RWSavegameConverter.Logic.Discovery;
using PeraSource.X3RWSavegameConverter.Logic.Kc;
using PeraSource.X3RWSavegameConverter.Logic.Repair;
using PeraSource.X3RWSavegameConverter.Logic.Workflows;

namespace PeraSource.X3RWSavegameConverter.Logic.Cli;

public sealed class CliRunner : ICliRunner
{
	private readonly ISavegameConverterService converterService;
	private readonly ISavegameRepairService repairService;
	private readonly IGameDiscoveryService discoveryService;
	private readonly ISavegameWorkflowService workflowService;

	public CliRunner(
		ISavegameConverterService converterService,
		ISavegameRepairService repairService,
		IGameDiscoveryService discoveryService,
		ISavegameWorkflowService workflowService)
	{
		ArgumentNullException.ThrowIfNull(converterService);
		ArgumentNullException.ThrowIfNull(repairService);
		ArgumentNullException.ThrowIfNull(discoveryService);
		ArgumentNullException.ThrowIfNull(workflowService);

		this.converterService = converterService;
		this.repairService = repairService;
		this.discoveryService = discoveryService;
		this.workflowService = workflowService;
	}

	public int Run(
		IReadOnlyList<string> args,
		bool hasConsole,
		Action<string, FeedbackLevelEnum>? dialogCallback = null,
		ILogSink? log = null,
		string appTitle = "X3RW Savegame Tool",
		string appVersion = "1.0.0",
		string compatibleText = "")
	{
		log ??= ConsoleLogSink.Instance;
		if (args.Count == 0)
		{
			return 0;
		}

		// Handle -v / --version explicitly so we show our formatted compatibility string
		if (args.Count == 1 && (args[0].Equals("-v", StringComparison.OrdinalIgnoreCase)
			|| args[0].Equals("--version", StringComparison.OrdinalIgnoreCase)))
		{
			var ver = string.IsNullOrEmpty(compatibleText)
				? $"X3RW Savegame Tool v{appVersion}"
				: $"X3RW Savegame Tool v{appVersion} ({compatibleText})";
			if (hasConsole)
			{
				log.WriteLine(ver);
			}
			else
			{
				dialogCallback?.Invoke(ver, FeedbackLevelEnum.Info);
			}

			return 0;
		}

		// Direct Drag & Drop / file-path invocation (e.g. X3RW-Savegame-Tool.exe X01.sav X02.sav)
		if (IsDirectFileInvocation(args))
		{
			return this.workflowService.ProcessDirectSavePaths(
				args,
				showDialog: !hasConsole,
				dialogCallback: dialogCallback,
				log: log);
		}

		var description = string.IsNullOrEmpty(compatibleText)
			? $"{appTitle} v{appVersion}\nDrag & drop .sav file(s) onto the executable for instant in-place backup & update."
			: $"{appTitle} v{appVersion}\n{compatibleText}\nDrag & drop .sav file(s) onto the executable for instant in-place backup & update.";

		var root = new RootCommand(description);
		root.Subcommands.Add(this.BuildConvertCommand(log));
		root.Subcommands.Add(this.BuildRepairCommand(log));

		return InvokeCommand(root, args, hasConsole, dialogCallback, log);
	}

	public int RunConvert(IReadOnlyList<string> args, ILogSink? log = null)
	{
		log ??= ConsoleLogSink.Instance;
		var cmd = this.BuildConvertCommand(log);
		return InvokeCommand(cmd, args, hasConsole: true, dialogCallback: null, log);
	}

	public int RunRepair(IReadOnlyList<string> args, ILogSink? log = null)
	{
		log ??= ConsoleLogSink.Instance;
		var cmd = this.BuildRepairCommand(log);
		return InvokeCommand(cmd, args, hasConsole: true, dialogCallback: null, log);
	}

	private static bool IsDirectFileInvocation(IReadOnlyList<string> args)
	{
		if (args.Count == 0)
		{
			return false;
		}

		var first = args[0];
		if (first.Equals("convert", StringComparison.OrdinalIgnoreCase)
			|| first.Equals("repair", StringComparison.OrdinalIgnoreCase)
			|| first.Equals("help", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		return args.All(static a => !string.IsNullOrEmpty(a) && !a.StartsWith('-'));
	}

	private static int InvokeCommand(
		Command command,
		IReadOnlyList<string> args,
		bool hasConsole,
		Action<string, FeedbackLevelEnum>? dialogCallback,
		ILogSink log)
	{
		using var outWriter = new StringWriter();
		using var errWriter = new StringWriter();
		var config = new InvocationConfiguration
		{
			Output = outWriter,
			Error = errWriter,
			EnableDefaultExceptionHandler = false,
		};

		var exitCode = command.Parse(args).Invoke(config);
		var stdout = outWriter.ToString().TrimEnd();
		var stderr = errWriter.ToString().TrimEnd();

		if (hasConsole)
		{
			if (!string.IsNullOrEmpty(stdout))
			{
				log.WriteLine(stdout);
			}

			if (!string.IsNullOrEmpty(stderr))
			{
				log.WriteError(stderr);
			}
		}
		else if (dialogCallback is not null)
		{
			var combined = string.Join("\n", new[] { stdout, stderr }.Where(static s => !string.IsNullOrEmpty(s)));
			if (!string.IsNullOrEmpty(combined))
			{
				dialogCallback(combined, exitCode == 0 ? FeedbackLevelEnum.Info : FeedbackLevelEnum.Error);
			}
		}

		return exitCode;
	}

	private Command BuildConvertCommand(ILogSink log)
	{
		var gameDirOpt = new Option<string?>("--game-dir") { Description = "Path to 'X3 Terran Conflict' folder containing tc_mod, addon_mod, and/or addon2_mod" };
		var editionOpt = new Option<string?>("--edition") { Description = "Force edition ('tc', 'ap', or 'fl'); auto-detected by default" };
		var outputDirOpt = new Option<string?>("--output-dir") { Description = "Output folder for batch conversion (keeps original filenames)" };
		var checkOpt = new Option<bool>("--check") { Description = "Dry-run: check compatibility without writing output files" };
		var fixTextsOpt = new Option<bool>("--fix-texts") { Description = "Patch already-converted x3rw savegame(s) to register missing text file 9500 in g[2]" };
		var baseObjOpt = new Option<string?>("--base-obj") { Description = "Optional explicit path to base L/x3story.obj (for custom KC mods)" };
		var targetObjOpt = new Option<string?>("--target-obj") { Description = "Optional explicit path to target x3rw L/x3story.obj" };
		var inputsArg = new Argument<string[]>("inputs")
		{
			Description = "Input .sav file(s). Single-file mode: <input.sav> <output.sav>.",
			Arity = ArgumentArity.OneOrMore,
		};

		var cmd = new Command("convert", "Convert stock X3TC / X3AP / X3FL savegames to X3 Engine Rewrite (x3rw) format.")
		{
			gameDirOpt,
			editionOpt,
			outputDirOpt,
			checkOpt,
			fixTextsOpt,
			baseObjOpt,
			targetObjOpt,
			inputsArg,
		};

		cmd.SetAction(parseResult =>
		{
			var gameDir = parseResult.GetValue(gameDirOpt);
			var editionStr = parseResult.GetValue(editionOpt);
			var outputDir = parseResult.GetValue(outputDirOpt);
			var checkOnly = parseResult.GetValue(checkOpt);
			var fixTexts = parseResult.GetValue(fixTextsOpt);
			var baseObjPath = parseResult.GetValue(baseObjOpt);
			var targetObjPath = parseResult.GetValue(targetObjOpt);
			var inputs = parseResult.GetValue(inputsArg) ?? [];

			SaveEditionEnum? forcedEdition = null;
			if (!string.IsNullOrWhiteSpace(editionStr))
			{
				if (!SaveEditionExtensions.TryParseCode(editionStr, out var parsedEd))
				{
					log.WriteError($"ERROR: Invalid --edition '{editionStr}' (expected tc, ap, or fl).");
					return 2;
				}

				forcedEdition = parsedEd;
			}

			return this.ExecuteConvert(inputs, gameDir, forcedEdition, outputDir, checkOnly, fixTexts, baseObjPath, targetObjPath, log);
		});

		return cmd;
	}

	private Command BuildRepairCommand(ILogSink log)
	{
		var inPlaceOpt = new Option<bool>("--in-place") { Description = "Repair file(s) in place after creating a verified timestamped backup" };
		var backupDirOpt = new Option<string?>("--backup-dir") { Description = "Optional folder for backups (used with --in-place or --backup)" };
		var backupOpt = new Option<bool>("--backup") { Description = "Also create a backup of the input file(s) when writing to a new output path" };
		var outputDirOpt = new Option<string?>("--output-dir") { Description = "Output folder for batch mode (keeps original filenames)" };
		var checkOpt = new Option<bool>("--check") { Description = "Dry-run: inspect and report issues without writing any files" };
		var noGcOpt = new Option<bool>("--no-gc") { Description = "Skip Mark-and-Sweep GC of leaked 313/2273/317 instances" };
		var noFixBmOpt = new Option<bool>("--no-fix-blackmarket") { Description = "Skip populating empty FL MerchantManager(306)::m2 table" };
		var inputsArg = new Argument<string[]>("inputs")
		{
			Description = "Input .sav file(s). Single-file mode: <input.sav> <output.sav>.",
			Arity = ArgumentArity.OneOrMore,
		};

		var cmd = new Command("repair", "Clean leaked KC objects (313/2273/317) and repair FL blackmarket wares (306.m2).")
		{
			inPlaceOpt,
			backupDirOpt,
			backupOpt,
			outputDirOpt,
			checkOpt,
			noGcOpt,
			noFixBmOpt,
			inputsArg,
		};

		cmd.SetAction(parseResult => this.ExecuteRepair(
			parseResult.GetValue(inputsArg) ?? [],
			parseResult.GetValue(inPlaceOpt),
			parseResult.GetValue(backupDirOpt),
			parseResult.GetValue(backupOpt),
			parseResult.GetValue(outputDirOpt),
			parseResult.GetValue(checkOpt),
			!parseResult.GetValue(noGcOpt),
			!parseResult.GetValue(noFixBmOpt),
			log));

		return cmd;
	}

	private int ExecuteConvert(
		IReadOnlyList<string> inputs,
		string? gameDir,
		SaveEditionEnum? forcedEdition,
		string? outputDir,
		bool checkOnly,
		bool fixTexts,
		string? baseObjPath,
		string? targetObjPath,
		ILogSink log)
	{
		var jobs = new List<(string Input, string? Output)>();
		if (inputs.Count == 0)
		{
			log.WriteError("ERROR: Provide input .sav file(s).");
			return 2;
		}

		if (checkOnly)
		{
			jobs.AddRange(inputs.Select(static inp => (inp, (string?)null)));
		}
		else if (!string.IsNullOrWhiteSpace(outputDir))
		{
			jobs.AddRange(inputs.Select(inp => (inp, (string?)Path.Combine(outputDir, Path.GetFileName(inp)))));
		}
		else if (inputs.Count == 2 && !Directory.Exists(inputs[1]))
		{
			jobs.Add((inputs[0], inputs[1]));
		}
		else
		{
			log.WriteError("ERROR: Provide either '<input.sav> <output.sav>', '--output-dir <dir> <files...>', or '--check <files...>'.");
			return 2;
		}

		foreach (var (inp, outp) in jobs)
		{
			if (!File.Exists(inp))
			{
				log.WriteError($"ERROR: Input file not found: {inp}");
				return 2;
			}

			if (outp is not null && string.Equals(Path.GetFullPath(inp), Path.GetFullPath(outp), StringComparison.OrdinalIgnoreCase))
			{
				log.WriteError($"ERROR: Refusing to overwrite input file in place: {inp}");
				return 2;
			}
		}

		if (fixTexts)
		{
			var failedFix = 0;
			for (var idx = 0; idx < jobs.Count; idx++)
			{
				var (inp, outp) = jobs[idx];
				if (jobs.Count > 1)
				{
					log.WriteLine($"\n=== [{idx + 1}/{jobs.Count}] {Path.GetFileName(inp)} ===");
				}

				try
				{
					_ = this.converterService.FixX3rwTexts(inp, outp, edition: forcedEdition, checkOnly: checkOnly, log: log);
				}
				catch (Exception exc)
				{
					failedFix++;
					log.WriteError($"ERROR fixing texts in {inp}: {exc.Message}");
				}
			}

			if (failedFix > 0)
			{
				log.WriteError($"\nFinished with {failedFix} error(s) out of {jobs.Count} file(s).");
				return 1;
			}

			return 0;
		}

		var resolvedGameDir = gameDir ?? this.discoveryService.GuessGameDir();
		if ((string.IsNullOrWhiteSpace(baseObjPath) || string.IsNullOrWhiteSpace(targetObjPath))
			&& string.IsNullOrWhiteSpace(resolvedGameDir))
		{
			log.WriteError("ERROR: Could not auto-detect 'X3 Terran Conflict' folder. Please pass --game-dir \"<path>\".");
			return 2;
		}

		var objCache = new Dictionary<(string ObjName, uint Build), (SaveEditionEnum? Edition, KcObj BaseObj, KcObj TargetObj)>();
		var failed = 0;

		for (var idx = 0; idx < jobs.Count; idx++)
		{
			var (inp, outp) = jobs[idx];
			if (jobs.Count > 1)
			{
				log.WriteLine($"\n=== [{idx + 1}/{jobs.Count}] {Path.GetFileName(inp)} ===");
			}

			try
			{
				var hdr = SerializedCellHelper.ReadSaveHeaderInfo(inp);
				log.WriteLine($"[INFO] Save: {Path.GetFileName(inp)} | obj={hdr.KcObjectName} | build={hdr.BuildId} | sector='{hdr.Sector}'");
				var cacheKey = (hdr.KcObjectName, hdr.BuildId);
				if (!objCache.TryGetValue(cacheKey, out var cached))
				{
					SaveEditionEnum? resolvedEd;
					KcObj baseObj;
					KcObj targetObj;
					if (!string.IsNullOrWhiteSpace(baseObjPath) && !string.IsNullOrWhiteSpace(targetObjPath))
					{
						resolvedEd = forcedEdition;
						baseObj = new KcObj(File.ReadAllBytes(baseObjPath));
						targetObj = new KcObj(File.ReadAllBytes(targetObjPath));
					}
					else
					{
						var (ed, bo, to) = this.discoveryService.ResolveEditionObjects(resolvedGameDir!, hdr.KcObjectName, hdr.BuildId, forcedEdition, log);
						resolvedEd = ed;
						baseObj = !string.IsNullOrWhiteSpace(baseObjPath) ? new KcObj(File.ReadAllBytes(baseObjPath)) : bo;
						targetObj = !string.IsNullOrWhiteSpace(targetObjPath) ? new KcObj(File.ReadAllBytes(targetObjPath)) : to;
					}

					cached = (resolvedEd, baseObj, targetObj);
					objCache[cacheKey] = cached;
				}

				this.converterService.ConvertSave(inp, outp, cached.BaseObj, cached.TargetObj, checkOnly: checkOnly, edition: cached.Edition, log: log);
			}
			catch (Exception exc)
			{
				failed++;
				log.WriteError($"ERROR converting {inp}: {exc.Message}");
			}
		}

		if (failed > 0)
		{
			log.WriteError($"\nFinished with {failed} error(s) out of {jobs.Count} file(s).");
			return 1;
		}

		return 0;
	}

	private int ExecuteRepair(
		IReadOnlyList<string> inputs,
		bool inPlace,
		string? backupDir,
		bool backup,
		string? outputDir,
		bool checkOnly,
		bool runGc,
		bool fixBlackmarket,
		ILogSink log)
	{
		var jobs = new List<(string Input, string? Output)>();
		if (inputs.Count == 0)
		{
			log.WriteError("ERROR: Provide input .sav file(s).");
			return 2;
		}

		if (checkOnly)
		{
			jobs.AddRange(inputs.Select(static p => (p, (string?)null)));
		}
		else if (inPlace)
		{
			jobs.AddRange(inputs.Select(static p => (p, (string?)p)));
		}
		else if (!string.IsNullOrWhiteSpace(outputDir))
		{
			jobs.AddRange(inputs.Select(p => (p, (string?)Path.Combine(outputDir, Path.GetFileName(p)))));
		}
		else if (inputs.Count == 2 && !Directory.Exists(inputs[1]))
		{
			if (string.Equals(Path.GetFullPath(inputs[0]), Path.GetFullPath(inputs[1]), StringComparison.OrdinalIgnoreCase))
			{
				log.WriteError("ERROR: Input and output paths are identical; use --in-place if you want backed-up in-place repair.");
				return 2;
			}

			jobs.Add((inputs[0], inputs[1]));
		}
		else
		{
			log.WriteError("ERROR: Use '<in.sav> <out.sav>', '--in-place <files...>', '--output-dir <dir> <files...>', or '--check <files...>'.");
			return 2;
		}

		var failed = 0;
		for (var idx = 0; idx < jobs.Count; idx++)
		{
			var (inp, outp) = jobs[idx];
			if (jobs.Count > 1)
			{
				log.WriteLine($"\n=== [{idx + 1}/{jobs.Count}] {Path.GetFileName(inp)} ===");
			}

			if (!File.Exists(inp))
			{
				log.WriteError($"ERROR: File not found: {inp}");
				failed++;
				continue;
			}

			try
			{
				if (checkOnly)
				{
					_ = this.repairService.RepairSave(inp, null, runGc: runGc, fixBlackmarket: fixBlackmarket, checkOnly: true, log: log);
				}
				else if (inPlace)
				{
					var bak = this.repairService.MakeBackup(inp, backupDir);
					log.WriteLine($"[BACKUP] Created verified backup: {bak}");
					var targetDir = Path.GetDirectoryName(Path.GetFullPath(inp)) ?? ".";
					var tmpPath = Path.Combine(targetDir, $".x3repair_{Guid.NewGuid():N}.sav.tmp");
					try
					{
						_ = this.repairService.RepairSave(inp, tmpPath, runGc: runGc, fixBlackmarket: fixBlackmarket, checkOnly: false, log: log);
						File.Move(tmpPath, inp, overwrite: true);
						log.WriteLine($"[DONE] Atomically updated {inp} (backup kept at {bak}).");
					}
					catch
					{
						if (File.Exists(tmpPath))
						{
							File.Delete(tmpPath);
						}

						throw;
					}
				}
				else
				{
					if (backup)
					{
						var bak = this.repairService.MakeBackup(inp, backupDir);
						log.WriteLine($"[BACKUP] Created verified backup: {bak}");
					}

					_ = this.repairService.RepairSave(inp, outp, runGc: runGc, fixBlackmarket: fixBlackmarket, checkOnly: false, log: log);
				}
			}
			catch (Exception exc)
			{
				failed++;
				log.WriteError($"ERROR repairing {inp}: {exc.Message}");
			}
		}

		return failed > 0 ? 1 : 0;
	}
}