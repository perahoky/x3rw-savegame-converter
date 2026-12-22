using System;
using System.Collections.Generic;
using PeraSource.X3RWSavegameConverter.Logic.Binary;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public sealed record Switch78Cases(int BaseValue, int DefaultTarget, IReadOnlyList<uint> Targets);