using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace PeraSource.X3RWSavegameConverter.Desktop.Native;

internal static partial class NativeMethods
{
	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static partial bool AttachConsole(uint dwProcessId);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static partial bool SetConsoleOutputCP(uint wCodePageID);

	[LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
	public static partial int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);
}