using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RWSavegameConverter.Logic.Binary;
using PeraSource.X3RWSavegameConverter.Logic.Cli;

namespace PeraSource.X3RWSavegameConverter.Tests;

[TestClass]
public sealed class RepairTests
{
	[TestMethod]
	public void GcAndBlackmarketRepair_WithInPlaceBackup_CleansDeadAndPopulates29Wares()
	{
		using var services = TestFixtures.CreateLogicServiceProvider();
		var cliRunner = services.GetRequiredService<ICliRunner>();
		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var sav = TestFixtures.CopySaveToTemp("repair_leaks_and_blackmarket.sav", tmp, "X01.sav");
			var raw = BigEndianBinary.ReadGzipAllBytes(sav);
			var bakDir = Path.Combine(tmp, "backups");

			var rc = cliRunner.RunRepair(["--in-place", "--backup-dir", bakDir, sav], NullLogSink.Instance);
			Assert.AreEqual(0, rc);

			var baks = Directory.GetFiles(bakDir);
			Assert.HasCount(1, baks);
			CollectionAssert.AreEqual(raw, BigEndianBinary.ReadGzipAllBytes(baks[0]));

			var repaired = BigEndianBinary.ReadGzipAllBytes(sav);
			Assert.IsGreaterThanOrEqualTo(0, BigEndianBinary.IndexOf(repaired, "live\0"u8, 0));
			Assert.AreEqual(-1, BigEndianBinary.IndexOf(repaired, "dead\0"u8, 0));

			var expectedHeader = new byte[12];
			BigEndianBinary.WriteU32(expectedHeader, 0, 0x100u);
			BigEndianBinary.WriteU32(expectedHeader, 4, 1u);
			BigEndianBinary.WriteU32(expectedHeader, 8, 29u);
			Assert.IsGreaterThanOrEqualTo(0, BigEndianBinary.IndexOf(repaired, expectedHeader, 0));
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}
}
