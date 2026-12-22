using System.Collections.Generic;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

public interface IGameDiscoveryService
{
	string? GuessGameDir();

	Dictionary<SaveEditionEnum, string> GuessSaveDirs();

	Dictionary<SaveEditionEnum, EditionInfo> InspectGameDir(string? gameDir);

	string FormatDetectedEditions(IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions);

	SaveRow ClassifySave(string path, IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions);

	List<SaveRow> ScanSaveFolder(string? saveDir, IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions);

	(SaveEditionEnum Edition, KcObj BaseObject, KcObj TargetObject) ResolveEditionObjects(
		string gameDir,
		string objName,
		uint saveBuild,
		SaveEditionEnum? forcedEdition,
		ILogSink? log = null);
}

public sealed class GameDiscoveryService : IGameDiscoveryService
{
	public string? GuessGameDir() => GameDiscovery.GuessGameDir();

	public Dictionary<SaveEditionEnum, string> GuessSaveDirs() => GameDiscovery.GuessSaveDirs();

	public Dictionary<SaveEditionEnum, EditionInfo> InspectGameDir(string? gameDir) => GameDiscovery.InspectGameDir(gameDir);

	public string FormatDetectedEditions(IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions) =>
		GameDiscovery.FormatDetectedEditions(editions);

	public SaveRow ClassifySave(string path, IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions) =>
		GameDiscovery.ClassifySave(path, editions);

	public List<SaveRow> ScanSaveFolder(string? saveDir, IReadOnlyDictionary<SaveEditionEnum, EditionInfo> editions) =>
		GameDiscovery.ScanSaveFolder(saveDir, editions);

	public (SaveEditionEnum Edition, KcObj BaseObject, KcObj TargetObject) ResolveEditionObjects(
		string gameDir,
		string objName,
		uint saveBuild,
		SaveEditionEnum? forcedEdition,
		ILogSink? log = null) =>
		GameDiscovery.ResolveEditionObjects(gameDir, objName, saveBuild, forcedEdition, log);
}