using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PeraSource.X3RW.SavegameConverter.Common.Constants;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Catalog;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

public static partial class GameDiscovery
{
	public static IReadOnlyList<string> ParseSteamLibraryPaths(string steamRoot)
	{
		var libs = new List<string> { steamRoot };
		var vdfPath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
		if (!File.Exists(vdfPath))
		{
			return libs;
		}

		string text;
		try
		{
			text = File.ReadAllText(vdfPath);
		}
		catch (IOException)
		{
			return libs;
		}

		foreach (Match match in SteamLibraryPathRegex().Matches(text))
		{
			var rawPath = match.Groups[1].Value.Replace("\\\\", "\\", StringComparison.Ordinal);
			if (!string.IsNullOrEmpty(rawPath) && !libs.Contains(rawPath, StringComparer.Ordinal))
			{
				libs.Add(rawPath);
			}
		}

		return libs;
	}

	public static bool IsValidX3rwGameDir(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return false;
		}

		return Directory.Exists(Path.Combine(path, "addon2_mod"))
			|| Directory.Exists(Path.Combine(path, "addon_mod"))
			|| Directory.Exists(Path.Combine(path, "tc_mod"));
	}

	public static string? GuessGameDir()
	{
		var candidates = new List<string>
		{
			Environment.CurrentDirectory,
			AppContext.BaseDirectory,
		};

		if (OperatingSystem.IsWindows())
		{
			foreach (var steamRoot in WindowsRegistryHelper.GetSteamRoots())
			{
				foreach (var lib in ParseSteamLibraryPaths(steamRoot))
				{
					candidates.Add(Path.Combine(lib, "steamapps", "common", "X3 Terran Conflict"));
				}
			}

			candidates.AddRange(WindowsRegistryHelper.GetGogX3Paths());
		}

		candidates.Add(@"C:\Program Files (x86)\Steam\steamapps\common\X3 Terran Conflict");
		candidates.Add(@"C:\Program Files\Steam\steamapps\common\X3 Terran Conflict");
		candidates.Add(@"C:\GOG Games\X3 Terran Conflict");

		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var candidate in candidates)
		{
			if (string.IsNullOrWhiteSpace(candidate))
			{
				continue;
			}

			string norm;
			try
			{
				norm = Path.GetFullPath(candidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			}
			catch
			{
				continue;
			}

			if (!seen.Add(norm))
			{
				continue;
			}

			if (IsValidX3rwGameDir(norm))
			{
				return norm;
			}
		}

		return null;
	}

	public static string DetectDocumentsDir()
	{
		var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
		if (!string.IsNullOrWhiteSpace(docs))
		{
			return docs;
		}

		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
	}

	public static string DescribeX3rwBuild(uint buildId)
	{
		if (KnownBuilds.X3rwReleaseBuilds.TryGetValue(buildId, out var label))
		{
			return label;
		}

		if (buildId >= KnownBuilds.X3rwMinBuildId)
		{
			return buildId % 100_000u == 0
				? $"x3rw (build {buildId})"
				: "x3rw + KC mod";
		}

		return $"build {buildId}";
	}

	public static Dictionary<SaveEditionEnum, string> GuessSaveDirs()
	{
		var docs = DetectDocumentsDir();
		var found = new Dictionary<SaveEditionEnum, string>();
		var pairs = new (SaveEditionEnum Edition, string Subdir)[]
		{
			(SaveEditionEnum.FL, "X3FL"),
			(SaveEditionEnum.AP, "X3AP"),
			(SaveEditionEnum.TC, "X3TC"),
		};

		foreach (var (ed, sub) in pairs)
		{
			var candidate = Path.Combine(docs, "Egosoft", sub, "save");
			if (Directory.Exists(candidate))
			{
				found[ed] = candidate;
			}
		}

		return found;
	}

	public static (SaveEditionEnum Edition, KcObj BaseObject, KcObj TargetObject) ResolveEditionObjects(
		string gameDir,
		string objName,
		uint saveBuild,
		SaveEditionEnum? forcedEdition,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		var editions = forcedEdition is not null
			? new[] { forcedEdition.Value }
			: new[] { SaveEditionEnum.FL, SaveEditionEnum.AP, SaveEditionEnum.TC };

		var loaded = new List<EditionInfo>();
		foreach (var ed in editions)
		{
			var (stockSub, modSub) = ed.GetDirectories();
			var stockDir = string.IsNullOrEmpty(stockSub) ? gameDir : Path.Combine(gameDir, stockSub);
			var modDir = Path.Combine(gameDir, modSub);
			if (!Directory.Exists(stockDir) || !Directory.Exists(modDir))
			{
				continue;
			}

			var baseRes = CatDatReader.FindKcObjectInLayer(stockDir, objName);
			var targetRes = CatDatReader.FindKcObjectInLayer(modDir, objName);
			if (baseRes is not null && targetRes is not null)
			{
				loaded.Add(new EditionInfo(
					ed,
					baseRes.Value.SourceDescription,
					new KcObj(baseRes.Value.Data),
					targetRes.Value.SourceDescription,
					new KcObj(targetRes.Value.Data)));
			}
		}

		if (loaded.Count == 0)
		{
			throw new InvalidOperationException(
				$"Could not find stock and x3rw '{objName}.obj' in '{gameDir}'. "
				+ "Make sure --game-dir points to your 'X3 Terran Conflict' folder with X3 Engine Rewrite installed.");
		}

		foreach (var info in loaded)
		{
			if (saveBuild == info.BaseObject.Build || info.BaseObject.Ptch.Any(p => p.BuildId == saveBuild))
			{
				log.WriteLine($"[INFO] Matched edition: {info.Edition.ToCode().ToUpperInvariant()}");
				log.WriteLine($"       Base   : {info.BaseSource} (build {info.BaseObject.Build})");
				log.WriteLine($"       Target : {info.TargetSource} (build {info.TargetObject.Build})");
				return (info.Edition, info.BaseObject, info.TargetObject);
			}
		}

		var foundBuilds = string.Join(", ", loaded.Select(static x => $"{x.Edition.ToCode().ToUpperInvariant()}={x.BaseObject.Build}"));
		throw new InvalidOperationException(
			$"Savegame build {saveBuild} (0x{saveBuild:x8}) did not match any installed stock edition ({foundBuilds}). "
			+ "If this save was made with a KC mod (custom x3story.obj), pass it with --base-obj.");
	}

	public static Dictionary<SaveEditionEnum, EditionInfo> InspectGameDir(string? gameDir)
	{
		var found = new Dictionary<SaveEditionEnum, EditionInfo>();
		if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
		{
			return found;
		}

		foreach (var ed in new[] { SaveEditionEnum.FL, SaveEditionEnum.AP, SaveEditionEnum.TC })
		{
			var (stockSub, modSub) = ed.GetDirectories();
			var stockDir = string.IsNullOrEmpty(stockSub) ? gameDir : Path.Combine(gameDir, stockSub);
			var modDir = Path.Combine(gameDir, modSub);
			if (!Directory.Exists(stockDir) || !Directory.Exists(modDir))
			{
				continue;
			}

			var baseRes = CatDatReader.FindKcObjectInLayer(stockDir, "x3story");
			var targetRes = CatDatReader.FindKcObjectInLayer(modDir, "x3story");
			if (baseRes is not null && targetRes is not null)
			{
				try
				{
					found[ed] = new EditionInfo(
						ed,
						baseRes.Value.SourceDescription,
						new KcObj(baseRes.Value.Data),
						targetRes.Value.SourceDescription,
						new KcObj(targetRes.Value.Data));
				}
				catch
				{
					// Skip unreadable catalog/object
				}
			}
		}

		return found;
	}

	public static string FormatDetectedEditions(IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions)
	{
		var parts = new List<string>();
		foreach (var ed in new[] { SaveEditionEnum.TC, SaveEditionEnum.AP, SaveEditionEnum.FL })
		{
			if (!editions.TryGetValue(ed, out var info))
			{
				continue;
			}

			var targetLabel = DescribeX3rwBuild(info.TargetObject.Build);
			parts.Add($"{ed.ToFullName()} ({targetLabel})");
		}

		return "Detected: " + string.Join("  |  ", parts);
	}

	public static SaveRow ClassifySave(string path, IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions)
	{
		var name = Path.GetFileName(path);
		var modified = "—";
		var sizeMb = 0.0;
		SaveHeaderInfo hdr;
		try
		{
			var fi = new FileInfo(path);
			modified = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
			sizeMb = fi.Length / (1024.0 * 1024.0);
			hdr = SerializedCellHelper.ReadSaveHeaderInfo(path);
		}
		catch (Exception exc)
		{
			return new SaveRow(
				path,
				name,
				modified,
				sizeMb,
				"—",
				null,
				"?",
				$"Unreadable ({exc.Message})",
				SaveKindEnum.Error);
		}

		// Already an x3rw save (release or x3rw + KC mod)
		if (hdr.BuildId >= KnownBuilds.X3rwMinBuildId)
		{
			var label = DescribeX3rwBuild(hdr.BuildId);
			var status = label switch
			{
				"x3rw + KC mod" => "Already x3rw (+ KC mod)",
				"x3rw v1.0" => "Already x3rw (v1.0)",
				_ => $"Already {label}",
			};

			return new SaveRow(
				path,
				name,
				modified,
				sizeMb,
				hdr.Sector,
				hdr.BuildId,
				hdr.KcObjectName,
				status,
				SaveKindEnum.X3rw);
		}

		// Check if stock TC/AP/FL save or natively PTCH-compatible
		foreach (var (ed, info) in editions)
		{
			var label = ed.ToLabel();
			if (hdr.BuildId == info.TargetObject.Build || info.TargetObject.Ptch.Any(p => p.BuildId == hdr.BuildId))
			{
				return new SaveRow(
					path,
					name,
					modified,
					sizeMb,
					hdr.Sector,
					hdr.BuildId,
					hdr.KcObjectName,
					$"Native x3rw compatible ({label} via PTCH)",
					SaveKindExtensions.ForNative(ed));
			}

			if (hdr.BuildId == info.BaseObject.Build || info.BaseObject.Ptch.Any(p => p.BuildId == hdr.BuildId))
			{
				return new SaveRow(
					path,
					name,
					modified,
					sizeMb,
					hdr.Sector,
					hdr.BuildId,
					hdr.KcObjectName,
					$"Ready to convert ({label})",
					SaveKindExtensions.ForStock(ed));
			}
		}

		return new SaveRow(
			path,
			name,
			modified,
			sizeMb,
			hdr.Sector,
			hdr.BuildId,
			hdr.KcObjectName,
			$"Unsupported / custom KC mod (build {hdr.BuildId})",
			SaveKindEnum.Unknown);
	}

	public static List<SaveRow> ScanSaveFolder(string? saveDir, IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions)
	{
		if (string.IsNullOrWhiteSpace(saveDir) || !Directory.Exists(saveDir))
		{
			return [];
		}

		return Directory.GetFiles(saveDir, "*.sav")
			.OrderBy(static p => p, StringComparer.OrdinalIgnoreCase)
			.Select(p => ClassifySave(p, editions))
			.ToList();
	}

	[GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.CultureInvariant)]
	private static partial Regex SteamLibraryPathRegex();
}