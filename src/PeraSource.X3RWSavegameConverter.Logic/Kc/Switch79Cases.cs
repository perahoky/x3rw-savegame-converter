using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public sealed record Switch79Cases(uint DefaultTarget, IReadOnlyList<(int Key, uint Target)> IntCases, IReadOnlyList<(uint KeyOffset, uint Target)> StringCases);