using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

internal static partial class WindowsRegistryHelper
{
	private static readonly nint HkeyCurrentUser = unchecked((nint)0x80000001);
	private static readonly nint HkeyLocalMachine = unchecked((nint)0x80000002);
	private const uint KeyRead = 0x20019;
	private const uint RegSz = 1;
	private const uint RegExpandSz = 2;

	[LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int RegOpenKeyExW(
		nint hKey,
		string lpSubKey,
		uint ulOptions,
		uint samDesired,
		out nint phkResult);

	[LibraryImport("advapi32.dll", EntryPoint = "RegQueryValueExW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int RegQueryValueExW(
		nint hKey,
		string lpValueName,
		nint lpReserved,
		out uint lpType,
		nint lpData,
		ref uint lpcbData);

	[LibraryImport("advapi32.dll", EntryPoint = "RegEnumKeyExW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int RegEnumKeyExW(
		nint hKey,
		uint dwIndex,
		[Out] char[] lpName,
		ref uint lpcchName,
		nint lpReserved,
		nint lpClass,
		nint lpcchClass,
		nint lpftLastWriteTime);

	[LibraryImport("advapi32.dll", EntryPoint = "RegCloseKey")]
	private static partial int RegCloseKey(nint hKey);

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
			if (RegOpenKeyExW(HkeyLocalMachine, baseSubKey, 0, KeyRead, out var baseKey) != 0)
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
					var rc = RegEnumKeyExW(baseKey, idx, nameBuf, ref nameLen, 0, 0, 0, 0);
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
				_ = RegCloseKey(baseKey);
			}
		}

		return results;
	}

	private static unsafe string? TryReadStringValue(nint rootKey, string subKey, string valueName)
	{
		if (RegOpenKeyExW(rootKey, subKey, 0, KeyRead, out var hKey) != 0)
		{
			return null;
		}

		try
		{
			uint size = 0;
			if (RegQueryValueExW(hKey, valueName, 0, out var type, 0, ref size) != 0)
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
				if (RegQueryValueExW(hKey, valueName, 0, out type, (nint)ptr, ref size) != 0)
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
			_ = RegCloseKey(hKey);
		}
	}
}
