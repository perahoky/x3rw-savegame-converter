using System.Runtime.InteropServices;

namespace PeraSource.X3RWSavegameConverter.Logic.Discovery;

internal static partial class NativeMethods
{
	[LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int RegOpenKeyExW(
		nint hKey,
		string lpSubKey,
		uint ulOptions,
		uint samDesired,
		out nint phkResult);

	[LibraryImport("advapi32.dll", EntryPoint = "RegQueryValueExW", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int RegQueryValueExW(
		nint hKey,
		string lpValueName,
		nint lpReserved,
		out uint lpType,
		nint lpData,
		ref uint lpcbData);

	[LibraryImport("advapi32.dll", EntryPoint = "RegEnumKeyExW", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int RegEnumKeyExW(
		nint hKey,
		uint dwIndex,
		[Out] char[] lpName,
		ref uint lpcchName,
		nint lpReserved,
		nint lpClass,
		nint lpcchClass,
		nint lpftLastWriteTime);

	[LibraryImport("advapi32.dll", EntryPoint = "RegCloseKey")]
	public static partial int RegCloseKey(nint hKey);
}