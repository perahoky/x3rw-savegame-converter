using System.Collections.Generic;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

public interface IGameDiscoveryService
{
	string? GuessGameDir();
	Dictionary<SaveEdition, string> GuessSaveDirs();
	Dictionary<SaveEdition, EditionInfo> InspectGameDir(string? gameDir);
	string FormatDetectedEditions(IReadOnlyDictionary<SaveEdition, EditionInfo> editions);
	SaveRow ClassifySave(string path, IReadOnlyDictionary<SaveEdition, EditionInfo> editions);
	List<SaveRow> ScanSaveFolder(string? saveDir, IReadOnlyDictionary<SaveEdition, EditionInfo> editions);
	(SaveEdition Edition, KcObj BaseObject, KcObj TargetObject) ResolveEditionObjects(
		string gameDir,
		string objName,
		uint saveBuild,
		SaveEdition? forcedEdition,
		ILogSink? log = null);
}

public sealed class GameDiscoveryService : IGameDiscoveryService
{
	public string? GuessGameDir() => GameDiscovery.GuessGameDir();

	public Dictionary<SaveEdition, string> GuessSaveDirs() => GameDiscovery.GuessSaveDirs();

	public Dictionary<SaveEdition, EditionInfo> InspectGameDir(string? gameDir) => GameDiscovery.InspectGameDir(gameDir);

	public string FormatDetectedEditions(IReadOnlyDictionary<SaveEdition, EditionInfo> editions) =>
		GameDiscovery.FormatDetectedEditions(editions);

	public SaveRow ClassifySave(string path, IReadOnlyDictionary<SaveEdition, EditionInfo> editions) =>
		GameDiscovery.ClassifySave(path, editions);

	public List<SaveRow> ScanSaveFolder(string? saveDir, IReadOnlyDictionary<SaveEdition, EditionInfo> editions) =>
		GameDiscovery.ScanSaveFolder(saveDir, editions);

	public (SaveEdition Edition, KcObj BaseObject, KcObj TargetObject) ResolveEditionObjects(
		string gameDir,
		string objName,
		uint saveBuild,
		SaveEdition? forcedEdition,
		ILogSink? log = null) =>
		GameDiscovery.ResolveEditionObjects(gameDir, objName, saveBuild, forcedEdition, log);
}
