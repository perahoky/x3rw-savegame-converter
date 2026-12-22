namespace PeraSource.X3RW.SavegameConverter.Common.Logging;

public interface ILogSink
{
	void WriteLine(string message);

	void WriteError(string message);
}