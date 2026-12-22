using System;
using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

internal static partial class WindowsRegistryHelper
{
	private const uint KeyRead = 0x20019;
	private const uint RegSz = 1;
	private const uint RegExpandSz = 2;

	private static readonly nint HkeyCurrentUser = unchecked((nint)0x80000001);
	private static readonly nint HkeyLocalMachine = unchecked((nint)0x80000002);

	public static IReadOnlyList<string> GetSteamRoots()
	{
		if (!OperatingSystem.IsWindows())
		{
			return [];
		}

		var roots = new List<string>();
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		var queries = new (nint Root, string SubKey, string ValueName)[]
		{
			(HkeyCurrentUser, @"Software\Valve\Steam", "SteamPath"),
			(HkeyLocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
			(HkeyLocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath"),
		};

		foreach (var (root, subKey, valueName) in queries)
		{
			var value = TryReadStringValue(root, subKey, valueName);
			if (!string.IsNullOrWhiteSpace(value))
			{
				var norm = System.IO.Path.GetFullPath(value);
				if (seen.Add(norm))
				{
					roots.Add(norm);
				}
			}
		}

		return roots;
	}

	public static IReadOnlyList<string> GetGogX3Paths()
	{
		if (!OperatingSystem.IsWindows())
		{
			return [];
		}

		var results = new List<string>();
		var bases = new[]
		{
			@"SOFTWARE\WOW6432Node\GOG.com\Games",
			@"SOFTWARE\GOG.com\Games",
		};

		foreach (var baseSubKey in bases)
		{
			if (NativeMethods.RegOpenKeyExW(HkeyLocalMachine, baseSubKey, 0, KeyRead, out var baseKey) != 0)
			{
				continue;
			}

			try
			{
				uint idx = 0;
				var nameBuf = new char[256];
				while (true)
				{
					var nameLen = (uint)nameBuf.Length;
					var rc = NativeMethods.RegEnumKeyExW(baseKey, idx, nameBuf, ref nameLen, 0, 0, 0, 0);
					if (rc != 0)
					{
						break;
					}

					idx++;
					var subName = new string(nameBuf, 0, checked((int)nameLen));
					var gamePath = TryReadStringValue(baseKey, subName, "path");
					if (!string.IsNullOrWhiteSpace(gamePath)
						&& gamePath.Contains("x3", StringComparison.OrdinalIgnoreCase))
					{
						results.Add(System.IO.Path.GetFullPath(gamePath));
					}
				}
			}
			finally
			{
				_ = NativeMethods.RegCloseKey(baseKey);
			}
		}

		return results;
	}

	private static unsafe string? TryReadStringValue(nint rootKey, string subKey, string valueName)
	{
		if (NativeMethods.RegOpenKeyExW(rootKey, subKey, 0, KeyRead, out var hKey) != 0)
		{
			return null;
		}

		try
		{
			uint size = 0;
			if (NativeMethods.RegQueryValueExW(hKey, valueName, 0, out var type, 0, ref size) != 0)
			{
				return null;
			}

			if (type is not (RegSz or RegExpandSz) || size == 0)
			{
				return null;
			}

			var bytes = new byte[size];
			fixed (byte* ptr = bytes)
			{
				if (NativeMethods.RegQueryValueExW(hKey, valueName, 0, out type, (nint)ptr, ref size) != 0)
				{
					return null;
				}
			}

			var str = System.Text.Encoding.Unicode.GetString(bytes, 0, checked((int)size));
			var nul = str.IndexOf('\0');
			return nul >= 0 ? str[..nul] : str;
		}
		finally
		{
			_ = NativeMethods.RegCloseKey(hKey);
		}
	}
}