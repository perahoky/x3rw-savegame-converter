using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public readonly record struct PtchEntry(uint BuildId, IReadOnlyList<(uint OldPc, uint NewPc)> Pairs);