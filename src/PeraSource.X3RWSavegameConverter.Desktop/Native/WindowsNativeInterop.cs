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

	public static bool AttachParentConsoleIfNeeded()
	{
		if (!OperatingSystem.IsWindows())
		{
			return true;
		}

		if (!Console.IsOutputRedirected && !Console.IsErrorRedirected)
		{
			if (NativeMethods.AttachConsole(AttachParentProcess))
			{
				try
				{
					_ = NativeMethods.SetConsoleOutputCP(65001);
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

	public static void ShowMessageBox(string title, string message, FeedbackLevelEnum level)
	{
		if (!OperatingSystem.IsWindows())
		{
			Console.Out.WriteLine($"{title}: {message}");
			return;
		}

		var flags = level switch
		{
			FeedbackLevelEnum.Error => MbIconError,
			FeedbackLevelEnum.Warning => MbIconWarning,
			_ => MbIconInformation,
		};

		_ = NativeMethods.MessageBoxW(0, message, title, flags);
	}
}