using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Conversion;

public interface ISavegameConverterService
{
	void ConvertSave(
		string inPath,
		string? outPath,
		KcObj baseObj,
		KcObj targetObj,
		bool checkOnly = false,
		SaveEdition? edition = null,
		ILogSink? log = null);

	bool FixX3rwTexts(
		string inPath,
		string? outPath,
		SaveEdition? edition = null,
		bool checkOnly = false,
		ILogSink? log = null);
}

public sealed class SavegameConverterService : ISavegameConverterService
{
	public void ConvertSave(
		string inPath,
		string? outPath,
		KcObj baseObj,
		KcObj targetObj,
		bool checkOnly = false,
		SaveEdition? edition = null,
		ILogSink? log = null)
	{
		SavegameConverter.ConvertSave(inPath, outPath, baseObj, targetObj, checkOnly, edition, log);
	}

	public bool FixX3rwTexts(
		string inPath,
		string? outPath,
		SaveEdition? edition = null,
		bool checkOnly = false,
		ILogSink? log = null) =>
		TextPage9500Patcher.FixX3rwTexts(inPath, outPath, edition, checkOnly, log);
}
