namespace PeraSource.X3RW.SavegameConverter.Common.Logging;

public sealed class NullLogSink : ILogSink
{
	private NullLogSink()
	{
	}

	public static NullLogSink Instance { get; } = new();

	public void WriteLine(string message)
	{
	}

	public void WriteError(string message)
	{
	}
}