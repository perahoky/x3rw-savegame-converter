using System;
using System.Collections.Generic;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;

namespace PeraSource.X3RWSavegameConverter.Logic.Cli;

public interface ICliRunner
{
	int Run(
		IReadOnlyList<string> args,
		bool hasConsole,
		Action<string, FeedbackLevelEnum>? dialogCallback = null,
		ILogSink? log = null,
		string appTitle = "X3RW Savegame Tool",
		string appVersion = "1.0.0",
		string compatibleText = "");

	int RunConvert(IReadOnlyList<string> args, ILogSink? log = null);

	int RunRepair(IReadOnlyList<string> args, ILogSink? log = null);
}