namespace PeraSource.X3RW.SavegameConverter.Common.Models;

public sealed record SaveHeaderInfo(
	string KcObjectName,
	uint BuildId,
	string Sector,
	string Description);
