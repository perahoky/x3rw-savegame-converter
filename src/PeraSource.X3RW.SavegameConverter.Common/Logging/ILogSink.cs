using System;

namespace PeraSource.X3RW.SavegameConverter.Common.Logging;

public interface ILogSink
{
	void WriteLine(string message);
	void WriteError(string message);
}

public sealed class NullLogSink : ILogSink
{
	public static NullLogSink Instance { get; } = new();

	private NullLogSink()
	{
	}

	public void WriteLine(string message)
	{
	}

	public void WriteError(string message)
	{
	}
}

public sealed class ConsoleLogSink : ILogSink
{
	public static ConsoleLogSink Instance { get; } = new();

	private ConsoleLogSink()
	{
	}

	public void WriteLine(string message)
	{
		Console.Out.WriteLine(message);
	}

	public void WriteError(string message)
	{
		Console.Error.WriteLine(message);
	}
}

public sealed class DelegateLogSink : ILogSink
{
	private readonly Action<string> onInfo;
	private readonly Action<string> onError;

	public DelegateLogSink(Action<string> onInfo, Action<string>? onError = null)
	{
		this.onInfo = onInfo ?? throw new ArgumentNullException(nameof(onInfo));
		this.onError = onError ?? onInfo;
	}

	public void WriteLine(string message)
	{
		this.onInfo(message);
	}

	public void WriteError(string message)
	{
		this.onError(message);
	}
}
