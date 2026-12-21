using System.Collections.Generic;

namespace PeraSource.X3RW.SavegameConverter.Common.Constants;

public static class KnownBuilds
{
	public const uint X3rwMinBuildId = 1_800_000_000u;

	public static IReadOnlyDictionary<uint, string> X3rwReleaseBuilds { get; } = new Dictionary<uint, string>
	{
		[1_800_000_000u] = "x3rw (initial release)",
		[1_801_100_000u] = "x3rw (build 1801100000)",
		[1_802_200_000u] = "x3rw (build 1802200000)",
		[1_803_300_000u] = "x3rw (build 1803300000)",
		[1_804_400_000u] = "x3rw (build 1804400000)",
		[1_805_500_000u] = "x3rw (build 1805500000)",
		[1_806_600_000u] = "x3rw v1.0",
		[1_807_700_000u] = "x3rw (2026-12-14)",
	};

	public static IReadOnlyDictionary<uint, string> StockBuilds { get; } = new Dictionary<uint, string>
	{
		[1_510_657_421u] = "X3TC 3.4",
		[1_510_658_513u] = "X3AP 3.3",
		[1_636_047_691u] = "X3FL 1.3",
		[1_722_702_842u] = "X3FL 1.3 + Community Patch",
	};

	public static IReadOnlySet<uint> LeakCandidateClassIds { get; } = new HashSet<uint> { 313u, 2273u, 317u };

	// Exact 29 (ware_type, probability) entries written by FL MerchantManager(306)::Init()
	public static IReadOnlyList<(uint WareId, uint Chance)> FlBlackmarketWares { get; } =
	[
		(1048701u, 10u),
		(1048702u, 5u),
		(1048610u, 10u),
		(1048611u, 5u),
		(1048608u, 20u),
		(1048609u, 20u),
		(1048628u, 15u),
		(1048684u, 25u),
		(1048695u, 20u),
		(1048694u, 80u),
		(1048696u, 20u),
		(1048697u, 10u),
		(1048698u, 20u),
		(1048706u, 10u),
		(1048712u, 10u),
		(524311u, 10u),
		(524313u, 5u),
		(524314u, 5u),
		(524315u, 5u),
		(524305u, 5u),
		(524306u, 5u),
		(524303u, 5u),
		(524304u, 5u),
		(524301u, 5u),
		(524299u, 5u),
		(524300u, 5u),
		(524309u, 5u),
		(524310u, 5u),
		(524308u, 5u),
	];
}
