namespace PeraSource.X3RW.SavegameConverter.Common.Models;

public sealed record SaveRow(
	string Path,
	string Name,
	string Modified,
	double SizeMb,
	string Sector,
	uint? BuildId,
	string ObjectName,
	string Status,
	SaveKindEnum Kind);