using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Conversion;

public sealed record StrgScanResult(
	uint Count,
	int EndPos,
	HashSet<uint> ExistingStrIds,
	Dictionary<uint, string> PathHints);