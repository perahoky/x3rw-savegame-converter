using System;

namespace PeraSource.X3RW.SavegameConverter.Common.Logging;

public sealed class ConsoleLogSink : ILogSink
{
	private ConsoleLogSink()
	{
	}

	public static ConsoleLogSink Instance { get; } = new();

	public void WriteLine(string message)
	{
		Console.Out.WriteLine(message);
	}

	public void WriteError(string message)
	{
		Console.Error.WriteLine(message);
	}
}