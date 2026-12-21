using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PeraSource.X3RWSavegameConverter.Logic.Catalog;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Tests;

[TestClass]
public sealed class CatDatAndKcFormatTests
{
	[TestMethod]
	public void CatDatReader_ResolvesHighestNumberedCatAndLooseOverride()
	{
		var found = CatDatReader.FindKcObjectInLayer(TestFixtures.GetPath("Catalog"), "x3story");
		Assert.IsNotNull(found);
		CollectionAssert.AreEqual("STOR_V2"u8.ToArray(), found.Value.Data);

		var foundLoose = CatDatReader.FindKcObjectInLayer(TestFixtures.GetPath("CatalogLoose"), "x3story");
		Assert.IsNotNull(foundLoose);
		CollectionAssert.AreEqual("STOR_LOOSE"u8.ToArray(), foundLoose.Value.Data);
	}

	[TestMethod]
	public void VariableLengthCellParsing_Handles1ByteAnd5ByteTags()
	{
		var buf = new byte[]
		{
			0x00,
			0x01, 0x00, 0x00, 0x00, 0x2A,
			0x04,
			0x03, 0x00, 0x12, 0x34, 0x56,
			0x0E, 0x00, 0x00, 0x03, 0xE8,
		};

		var (cells, end) = SerializedCellHelper.SplitSerializedCells(buf, 0, 5);
		Assert.AreEqual(buf.Length, end);
		CollectionAssert.AreEqual(new[] { 1, 5, 1, 5, 5 }, new[] { cells[0].Length, cells[1].Length, cells[2].Length, cells[3].Length, cells[4].Length });
		Assert.AreEqual(buf.Length, SerializedCellHelper.SkipSerializedCells(buf, 0, 5));

		var (rets, end2) = SerializedCellHelper.ScanTaskStackRetPcs(buf, 0, 5);
		Assert.AreEqual(buf.Length, end2);
		CollectionAssert.AreEqual(new[] { 0x123456u }, rets);
	}

	[TestMethod]
	public void UnknownCellTag_ThrowsInvalidDataException()
	{
		var bad = new byte[] { 0x7F, 0x00, 0x00, 0x00, 0x00 };
		Assert.ThrowsExactly<InvalidDataException>(() => SerializedCellHelper.SplitSerializedCells(bad, 0, 1));
	}

	[TestMethod]
	public void IdAllocator_SkipsZeroAndExistingIds()
	{
		var existing = new HashSet<uint> { 1u, 2u, 4u };
		var alloc = new IdAllocator(1u, existing);
		Assert.AreEqual(3u, alloc.Alloc());
		Assert.AreEqual(5u, alloc.Alloc());
		Assert.AreEqual(6u, alloc.NextId);
	}

	[TestMethod]
	public void KcObj_ParsesStringPoolAndClasses()
	{
		var obj = TestFixtures.LoadKcObj("minimal_1807700000.obj");
		Assert.AreEqual(1807700000u, obj.Build);
		Assert.AreEqual("Tick", obj.GetString(1u));
		Assert.AreEqual("Wait", obj.GetString(6u));
		Assert.AreEqual("Helper", obj.GetString(11u));
		Assert.HasCount(1, obj.Classes);
	}

	[TestMethod]
	public void SanitizeX3DisplayText_StripsInlineColorEscapeCodes()
	{
		Assert.AreEqual("Argonischer Sektor M148", SerializedCellHelper.SanitizeX3DisplayText("A\u0003Brgonischer Sektor M148\u0003X"));
		Assert.AreEqual("Kha'ak Sektor 931", SerializedCellHelper.SanitizeX3DisplayText("\u0003RK\u0003Rha'ak Sektor\u0003X 931"));
		Assert.AreEqual("Farnhams Legende", SerializedCellHelper.SanitizeX3DisplayText("F\u0003Rarnhams Legende\u0003X"));
		Assert.AreEqual("Unbekannter Sektor", SerializedCellHelper.SanitizeX3DisplayText("Unbekannter Sektor"));
	}
}
