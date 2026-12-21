using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PeraSource.X3RWSavegameConverter.Logic.Binary;
using PeraSource.X3RWSavegameConverter.Logic.Conversion;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Tests;

[TestClass]
public sealed class ConverterTests
{
	[TestMethod]
	public void EndToEndSyntheticSave_With1ByteCells_ConvertsAndRemapsPcs()
	{
		var baseObj = TestFixtures.LoadKcObj("base_1000.obj");
		var targetObj = TestFixtures.LoadKcObj("target_2000.obj");
		var inSav = TestFixtures.GetPath("Saves", "convert_1byte_cells.sav");

		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var outSav = Path.Combine(tmp, "out.sav");
			SavegameConverter.ConvertSave(inSav, outSav, baseObj, targetObj, checkOnly: false);

			var outData = BigEndianBinary.ReadGzipAllBytes(outSav);
			var tp = BigEndianBinary.LastIndexOf(outData, "TASK"u8, 0, outData.Length) + 8;
			var spNeg = BigEndianBinary.ReadI32(outData, tp + 12);
			var newPc = BigEndianBinary.ReadU32(outData, tp + 16);
			Assert.AreEqual(-3, spNeg);
			Assert.AreEqual(19u, newPc);

			var (rets, _) = SerializedCellHelper.ScanTaskStackRetPcs(outData, tp + 36, 3);
			CollectionAssert.AreEqual(new[] { 14u }, rets);
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	[TestMethod]
	public void TextPage9500_RegisteredOnConvertAndFixTextsIdempotently()
	{
		var baseObj = TestFixtures.LoadKcObj("text9500_base_1000.obj");
		var targetObj = TestFixtures.LoadKcObj("text9500_target_2000.obj");
		var inSav = TestFixtures.GetPath("Saves", "text9500_fl_missing.sav");

		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var convSav = Path.Combine(tmp, "conv.sav");
			var fixedSav = Path.Combine(tmp, "fixed.sav");
			var fixed2Sav = Path.Combine(tmp, "fixed2.sav");

			SavegameConverter.ConvertSave(inSav, convSav, baseObj, targetObj, checkOnly: false);
			var outData = BigEndianBinary.ReadGzipAllBytes(convSav);
			var strgPos = BigEndianBinary.IndexOf(outData, "STRG"u8, 0);
			var scan = TextPage9500Patcher.ScanStrgSection(outData, strgPos);
			Assert.AreEqual(2u, scan.Count);
			Assert.IsTrue(scan.ExistingStrIds.Contains(50u));
			Assert.AreEqual("addon2/t/9500.xml", scan.PathHints[50u]);
			Assert.AreEqual(51u, BigEndianBinary.ReadU32(outData, strgPos - 4));

			Assert.IsTrue(TextPage9500Patcher.FixX3rwTexts(inSav, fixedSav));
			Assert.IsFalse(TextPage9500Patcher.FixX3rwTexts(fixedSav, fixed2Sav));
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}

	[TestMethod]
	public void TextPage9500_RegisteredForX3tc()
	{
		var inSav = TestFixtures.GetPath("Saves", "text9500_tc_missing.sav");
		var tmp = TestFixtures.CreateTempDirectory();
		try
		{
			var outSav = Path.Combine(tmp, "tc_fixed.sav");
			Assert.IsTrue(TextPage9500Patcher.FixX3rwTexts(inSav, outSav));
			var outData = BigEndianBinary.ReadGzipAllBytes(outSav);
			var strgPos = BigEndianBinary.IndexOf(outData, "STRG"u8, 0);
			var scan = TextPage9500Patcher.ScanStrgSection(outData, strgPos);
			Assert.AreEqual(2u, scan.Count);
			Assert.AreEqual("t/9500.xml", scan.PathHints[50u]);
		}
		finally
		{
			Directory.Delete(tmp, recursive: true);
		}
	}
}
