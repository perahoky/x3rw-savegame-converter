using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using PeraSource.X3RW.SavegameConverter.Common.Models;

namespace PeraSource.X3RWSavegameConverter.Desktop.Native;

internal static partial class WindowsNativeInterop
{
	private const uint AttachParentProcess = 0xFFFFFFFF;
	private const uint MbIconInformation = 0x00000040;
	private const uint MbIconWarning = 0x00000030;
	private const uint MbIconError = 0x00000010;

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool AttachConsole(uint dwProcessId);

	[LibraryImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetConsoleOutputCP(uint wCodePageID);

	[LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);

	public static bool AttachParentConsoleIfNeeded()
	{
		if (!OperatingSystem.IsWindows())
		{
			return true;
		}

		if (!Console.IsOutputRedirected && !Console.IsErrorRedirected)
		{
			if (AttachConsole(AttachParentProcess))
			{
				try
				{
					_ = SetConsoleOutputCP(65001);
					var utf8 = new UTF8Encoding(false);
					var outWriter = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true };
					var errWriter = new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true };
					Console.SetOut(outWriter);
					Console.SetError(errWriter);
				}
				catch
				{
					// Ignore if standard handles cannot be reopened
				}
				return true;
			}

			return false;
		}

		return true;
	}

	public static void ShowMessageBox(string title, string message, FeedbackLevel level)
	{
		if (!OperatingSystem.IsWindows())
		{
			Console.Out.WriteLine($"{title}: {message}");
			return;
		}

		var flags = level switch
		{
			FeedbackLevel.Error => MbIconError,
			FeedbackLevel.Warning => MbIconWarning,
			_ => MbIconInformation,
		};

		_ = MessageBoxW(0, message, title, flags);
	}
}
