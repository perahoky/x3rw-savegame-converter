using PeraSource.X3RW.SavegameConverter.Common.Logging;

namespace PeraSource.X3RWSavegameConverter.Logic.Repair;

public interface ISavegameRepairService
{
	bool RepairSave(
		string inPath,
		string? outPath,
		bool runGc = true,
		bool fixBlackmarket = true,
		bool checkOnly = false,
		ILogSink? log = null);

	string MakeBackup(string srcPath, string? backupDir);

	void VerifySaveIntegrity(string path, ILogSink? log = null);
}

public sealed class SavegameRepairService : ISavegameRepairService
{
	public bool RepairSave(
		string inPath,
		string? outPath,
		bool runGc = true,
		bool fixBlackmarket = true,
		bool checkOnly = false,
		ILogSink? log = null) =>
		SavegameRepairer.RepairSave(inPath, outPath, runGc, fixBlackmarket, checkOnly, log);

	public string MakeBackup(string srcPath, string? backupDir) =>
		SavegameRepairer.MakeBackup(srcPath, backupDir);

	public void VerifySaveIntegrity(string path, ILogSink? log = null)
	{
		SavegameRepairer.VerifySaveIntegrity(path, log);
	}
}
