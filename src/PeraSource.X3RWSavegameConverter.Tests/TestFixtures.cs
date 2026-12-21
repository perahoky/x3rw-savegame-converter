using System;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using PeraSource.X3RWSavegameConverter.Logic.DependencyInjection;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Tests;

internal static class TestFixtures
{
	public static ServiceProvider CreateLogicServiceProvider()
	{
		var services = new ServiceCollection();
		services.AddX3rwSavegameConverterLogic();
		return services.BuildServiceProvider();
	}

	public static string GetPath(params string[] relativeParts)
	{
		var parts = new string[relativeParts.Length + 2];
		parts[0] = AppContext.BaseDirectory;
		parts[1] = "TestData";
		Array.Copy(relativeParts, 0, parts, 2, relativeParts.Length);
		return Path.Combine(parts);
	}

	public static KcObj LoadKcObj(string fileName) =>
		new(File.ReadAllBytes(GetPath("KcObjects", fileName)));

	public static string CopySaveToTemp(string saveFileName, string tempDir, string? destFileName = null)
	{
		var src = GetPath("Saves", saveFileName);
		var dst = Path.Combine(tempDir, destFileName ?? saveFileName);
		File.Copy(src, dst, overwrite: true);
		return dst;
	}

	public static string CreateTempDirectory()
	{
		var dir = Path.Combine(Path.GetTempPath(), "x3rw_tests_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		return dir;
	}
}
