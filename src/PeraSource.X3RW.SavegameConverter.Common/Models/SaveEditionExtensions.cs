using System;

namespace PeraSource.X3RW.SavegameConverter.Common.Models;

public static class SaveEditionExtensions
{
	public static string ToCode(this SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => "tc",
		SaveEditionEnum.AP => "ap",
		SaveEditionEnum.FL => "fl",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static string ToLabel(this SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => "X3TC",
		SaveEditionEnum.AP => "X3AP",
		SaveEditionEnum.FL => "X3FL",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static string ToFullName(this SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => "X3: Terran Conflict",
		SaveEditionEnum.AP => "X3: Albion Prelude",
		SaveEditionEnum.FL => "X3: Farnham's Legacy",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static (string StockSubdir, string ModSubdir) GetDirectories(this SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => (string.Empty, "tc_mod"),
		SaveEditionEnum.AP => ("addon", "addon_mod"),
		SaveEditionEnum.FL => ("addon2", "addon2_mod"),
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static string GetTextPathPrefix(this SaveEditionEnum edition) => edition switch
	{
		SaveEditionEnum.TC => "t/",
		SaveEditionEnum.AP => "addon/t/",
		SaveEditionEnum.FL => "addon2/t/",
		_ => throw new ArgumentOutOfRangeException(nameof(edition), edition, null),
	};

	public static bool TryParseCode(string? code, out SaveEditionEnum edition)
	{
		if (string.Equals(code, "tc", StringComparison.OrdinalIgnoreCase))
		{
			edition = SaveEditionEnum.TC;
			return true;
		}

		if (string.Equals(code, "ap", StringComparison.OrdinalIgnoreCase))
		{
			edition = SaveEditionEnum.AP;
			return true;
		}

		if (string.Equals(code, "fl", StringComparison.OrdinalIgnoreCase))
		{
			edition = SaveEditionEnum.FL;
			return true;
		}

		edition = default;
		return false;
	}
}