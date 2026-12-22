namespace PeraSource.X3RWSavegameConverter.Logic.Conversion;

public sealed record TextPage9500Patch(
	int RecordStart,
	int RecordEnd,
	byte[] NewG2Record,
	byte[] NewStrgRecord,
	string TextPath,
	uint NewStringId);