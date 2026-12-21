using System;

namespace PeraSource.X3RW.SavegameConverter.Common.Models;

public enum SaveEdition
{
	Tc,
	Ap,
	Fl,
}

public static class SaveEditionExtensions
{
	public static string ToCode(this SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => "tc",
		SaveEdition.Ap => "ap",
		SaveEdition.Fl => "fl",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static string ToLabel(this SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => "X3TC",
		SaveEdition.Ap => "X3AP",
		SaveEdition.Fl => "X3FL",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static string ToFullName(this SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => "X3: Terran Conflict",
		SaveEdition.Ap => "X3: Albion Prelude",
		SaveEdition.Fl => "X3: Farnham's Legacy",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static (string StockSubdir, string ModSubdir) GetDirectories(this SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => ("", "tc_mod"),
		SaveEdition.Ap => ("addon", "addon_mod"),
		SaveEdition.Fl => ("addon2", "addon2_mod"),
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static string GetTextPathPrefix(this SaveEdition edition) => edition switch
	{
		SaveEdition.Tc => "t/",
		SaveEdition.Ap => "addon/t/",
		SaveEdition.Fl => "addon2/t/",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static bool TryParseCode(string? code, out SaveEdition edition)
	{
		if (string.Equals(code, "tc", StringComparison.OrdinalIgnoreCase))
		{
			edition = SaveEdition.Tc;
			return true;
		}
		if (string.Equals(code, "ap", StringComparison.OrdinalIgnoreCase))
		{
			edition = SaveEdition.Ap;
			return true;
		}
		if (string.Equals(code, "fl", StringComparison.OrdinalIgnoreCase))
		{
			edition = SaveEdition.Fl;
			return true;
		}

		edition = default;
		return false;
	}
}
