using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

public sealed record EditionInfo(
	SaveEditionEnum Edition,
	string BaseSource,
	KcObj BaseObject,
	string TargetSource,
	KcObj TargetObject);