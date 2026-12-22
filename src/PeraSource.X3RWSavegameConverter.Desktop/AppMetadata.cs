using System;
using System.Reflection;

namespace PeraSource.X3RWSavegameConverter.Desktop;

internal static class AppMetadata
{
	public const string AppTitle = "X3 Engine Rewrite (x3rw) - Savegame Converter & Repair Tool";
	public const string CompatibleX3rwText = "Compatible with X3 Engine Rewrite v1.0.1 2026-12-14 (build 1807700000, commit 66238bcd6 - X3TC / X3AP / X3FL) & newer builds";
	public static readonly string AppVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? throw new InvalidOperationException("Unable to retrieve assembly version.");
}