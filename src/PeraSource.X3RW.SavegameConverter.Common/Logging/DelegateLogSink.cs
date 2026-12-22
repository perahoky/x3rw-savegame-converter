using System;

namespace PeraSource.X3RW.SavegameConverter.Common.Logging;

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