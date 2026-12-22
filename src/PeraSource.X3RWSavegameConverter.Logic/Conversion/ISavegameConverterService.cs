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
		SaveEditionEnum? edition = null,
		ILogSink? log = null);

	bool FixX3rwTexts(
		string inPath,
		string? outPath,
		SaveEditionEnum? edition = null,
		bool checkOnly = false,
		ILogSink? log = null);
}