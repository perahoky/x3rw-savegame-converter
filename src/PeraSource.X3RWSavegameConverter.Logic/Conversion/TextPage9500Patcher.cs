using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Binary;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Conversion;

public sealed record StrgScanResult(
	uint Count,
	int EndPos,
	HashSet<uint> ExistingStrIds,
	Dictionary<uint, string> PathHints);

public sealed record TextPage9500Patch(
	int RecordStart,
	int RecordEnd,
	byte[] NewG2Record,
	byte[] NewStrgRecord,
	string TextPath,
	uint NewStringId);

public static class TextPage9500Patcher
{
	public static StrgScanResult ScanStrgSection(ReadOnlySpan<byte> data, int strgPos)
	{
		if (!BigEndianBinary.HasTag(data, strgPos, "STRG"u8))
		{
			throw new InvalidDataException("Missing STRG section inside STOR.");
		}

		var nStr = BigEndianBinary.ReadU32(data, strgPos + 4);
		var p = strgPos + 8;
		var existingIds = new HashSet<uint>(checked((int)nStr));
		var pathHints = new Dictionary<uint, string>();

		for (uint i = 0; i < nStr; i++)
		{
			var sid = BigEndianBinary.ReadU32(data, p);
			var slen = checked((int)BigEndianBinary.ReadU32(data, p + 4));
			existingIds.Add(sid);
			if (slen <= 32)
			{
				var rawStr = data.Slice(p + 8, slen);
				if (rawStr.StartsWith("addon"u8) || rawStr.StartsWith("t/"u8))
				{
					pathHints[sid] = Encoding.ASCII.GetString(rawStr);
				}
			}
			p += 8 + slen + 1;
		}

		return new StrgScanResult(nStr, p, existingIds, pathHints);
	}

	public static TextPage9500Patch? PreparePatch(
		ReadOnlySpan<byte> data,
		int tabl2Pos,
		int objePos,
		uint? g2Tid,
		IReadOnlyDictionary<uint, string> pathHints,
		IdAllocator strAlloc,
		SaveEdition? edition = null)
	{
		if (g2Tid is null)
		{
			return null;
		}

		if (!BigEndianBinary.HasTag(data, tabl2Pos, "TABL"u8))
		{
			throw new InvalidDataException("Missing TABL#2 section.");
		}

		var nTab2 = BigEndianBinary.ReadU32(data, tabl2Pos + 4);
		var p = tabl2Pos + 8;
		(int RecStart, int RecEnd, uint Flags, uint Nent, int CellsStart, List<byte[]> Cells)? found = null;

		for (uint i = 0; i < nTab2; i++)
		{
			var recStart = p;
			var tid = BigEndianBinary.ReadU32(data, p);
			var flags = BigEndianBinary.ReadU32(data, p + 4);
			var nent = BigEndianBinary.ReadU32(data, p + 8);
			p += 12;
			var cellsStart = p;
			if (tid == g2Tid.Value)
			{
				var (cells, nextPos) = SerializedCellHelper.SplitSerializedCells(data, cellsStart, checked((int)(nent * 2u)));
				p = nextPos;
				found = (recStart, p, flags, nent, cellsStart, cells);
			}
			else
			{
				p = SerializedCellHelper.SkipSerializedCells(data, cellsStart, checked((int)(nent * 2u)));
			}
		}

		if (p != objePos)
		{
			throw new InvalidDataException($"TABL#2 end 0x{p:x} != OBJE 0x{objePos:x}");
		}

		if (found is null)
		{
			return null;
		}

		var (fRecStart, fRecEnd, fFlags, fNent, fCellsStart, fCells) = found.Value;
		string? inferredPrefix = null;
		for (var i = 0; i < fCells.Count; i += 2)
		{
			var kcell = fCells[i];
			var vcell = fCells[i + 1];
			if (kcell[0] == 1 && BigEndianBinary.ReadI32(kcell, 1) == 9500)
			{
				return null;
			}

			if (inferredPrefix is null && vcell[0] == 11)
			{
				var sid = BigEndianBinary.ReadU32(vcell, 1);
				if (pathHints.TryGetValue(sid, out var hint))
				{
					if (hint.StartsWith("addon2/t/", StringComparison.Ordinal))
					{
						inferredPrefix = "addon2/t/";
					}
					else if (hint.StartsWith("addon/t/", StringComparison.Ordinal))
					{
						inferredPrefix = "addon/t/";
					}
					else if (hint.StartsWith("t/", StringComparison.Ordinal))
					{
						inferredPrefix = "t/";
					}
				}
			}
		}

		if (inferredPrefix is null)
		{
			if (edition is null)
			{
				return null;
			}
			inferredPrefix = edition.Value.GetTextPathPrefix();
		}

		var textPath = inferredPrefix + "9500.xml";
		var textPathBytes = Encoding.ASCII.GetBytes(textPath);
		var newSid = strAlloc.Alloc();

		var newStrgRecord = new byte[8 + textPathBytes.Length + 1];
		BigEndianBinary.WriteU32(newStrgRecord, 0, newSid);
		BigEndianBinary.WriteU32(newStrgRecord, 4, (uint)textPathBytes.Length);
		Buffer.BlockCopy(textPathBytes, 0, newStrgRecord, 8, textPathBytes.Length);
		newStrgRecord[^1] = 0;

		var existingCellsLen = fRecEnd - fCellsStart;
		var newG2Record = new byte[12 + existingCellsLen + 10];
		BigEndianBinary.WriteU32(newG2Record, 0, g2Tid.Value);
		BigEndianBinary.WriteU32(newG2Record, 4, fFlags);
		BigEndianBinary.WriteU32(newG2Record, 8, fNent + 1u);
		data.Slice(fCellsStart, existingCellsLen).CopyTo(newG2Record.AsSpan(12));
		var tailOffset = 12 + existingCellsLen;
		newG2Record[tailOffset] = 1;
		BigEndianBinary.WriteU32(newG2Record, tailOffset + 1, 9500u);
		newG2Record[tailOffset + 5] = 11;
		BigEndianBinary.WriteU32(newG2Record, tailOffset + 6, newSid);

		return new TextPage9500Patch(fRecStart, fRecEnd, newG2Record, newStrgRecord, textPath, newSid);
	}

	/// <summary>
	/// Patch an already-converted x3rw savegame to register text file 9500 in gLoadedTextPages (g[2]).
	/// Returns true if text page 9500 was added (or would be added in checkOnly mode), false if already present.
	/// </summary>
	public static bool FixX3rwTexts(
		string inPath,
		string? outPath,
		SaveEdition? edition = null,
		bool checkOnly = false,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		log.WriteLine($"[FIX-TEXTS] Reading {inPath} ...");
		var data = BigEndianBinary.ReadGzipAllBytes(inPath);

		var p = 0;
		if (!BigEndianBinary.HasTag(data, p, "XSA3"u8))
		{
			throw new InvalidDataException("Not an XSA3 savegame.");
		}
		p += 4;
		for (var i = 0; i < 3; i++)
		{
			p += 4 + checked((int)BigEndianBinary.ReadU32(data, p));
		}
		var saveBuild = BigEndianBinary.ReadU32(data, p);
		p += 16;

		if (!BigEndianBinary.HasTag(data, p, "SYSB"u8))
		{
			throw new InvalidDataException("Missing SYSB chunk.");
		}
		p += 28;
		if (!BigEndianBinary.HasTag(data, p, "TIME"u8))
		{
			throw new InvalidDataException("Missing TIME chunk.");
		}
		p += 4;
		p += 4 + (checked((int)BigEndianBinary.ReadU32(data, p)) * 20);
		if (!BigEndianBinary.HasTag(data, p, "STOR"u8))
		{
			throw new InvalidDataException("Missing STOR chunk.");
		}
		p += 4;
		var sver = BigEndianBinary.ReadU32(data, p);
		if (sver != 4)
		{
			throw new InvalidDataException($"Unsupported STOR save version {sver} (expected 4).");
		}
		p += 4;
		p += 4 + checked((int)BigEndianBinary.ReadU32(data, p));
		var storBuild = BigEndianBinary.ReadU32(data, p);
		if (storBuild != saveBuild)
		{
			throw new InvalidDataException($"Header build {saveBuild} != STOR build {storBuild}.");
		}
		p += 4;

		var countersPos = p;
		var counters = new uint[5];
		for (var i = 0; i < 5; i++)
		{
			counters[i] = BigEndianBinary.ReadU32(data, p + (i * 4));
		}
		p += 20;

		var strgPos = p;
		var strgScan = ScanStrgSection(data, strgPos);
		p = strgScan.EndPos;
		var arra1Pos = p;

		if (!BigEndianBinary.HasTag(data, p, "ARRA"u8))
		{
			throw new InvalidDataException("Missing ARRA#1 section.");
		}
		var nArr1 = BigEndianBinary.ReadU32(data, p + 4);
		p += 8;
		var arrLens = new Dictionary<uint, int>(checked((int)nArr1));
		for (uint i = 0; i < nArr1; i++)
		{
			var aid = BigEndianBinary.ReadU32(data, p);
			var alen = BigEndianBinary.ReadI32(data, p + 4);
			arrLens[aid] = alen > 0 ? alen : 0;
			p += 12;
		}

		if (!BigEndianBinary.HasTag(data, p, "TABL"u8))
		{
			throw new InvalidDataException("Missing TABL#1 section.");
		}
		var nTab1 = BigEndianBinary.ReadU32(data, p + 4);
		p += 8 + (checked((int)nTab1) * 4);

		if (!BigEndianBinary.HasTag(data, p, "INST"u8))
		{
			throw new InvalidDataException("Missing INST#1 section.");
		}
		var nInst1 = BigEndianBinary.ReadU32(data, p + 4);
		p += 8 + (checked((int)nInst1) * 4);

		// Walk ARRA#2 exactly to reach TABL#2
		if (!BigEndianBinary.HasTag(data, p, "ARRA"u8))
		{
			throw new InvalidDataException("Missing ARRA#2 section.");
		}
		var nArr2 = BigEndianBinary.ReadU32(data, p + 4);
		if (nArr2 != nArr1)
		{
			throw new InvalidDataException($"ARRA count mismatch: {nArr1} vs {nArr2}");
		}
		p += 8;
		for (uint i = 0; i < nArr2; i++)
		{
			var aid = BigEndianBinary.ReadU32(data, p);
			p += 4;
			p = SerializedCellHelper.SkipSerializedCells(data, p, arrLens[aid]);
		}

		var tabl2Pos = p;
		if (!BigEndianBinary.HasTag(data, tabl2Pos, "TABL"u8))
		{
			throw new InvalidDataException("Missing TABL#2 section.");
		}
		var nTab2 = BigEndianBinary.ReadU32(data, tabl2Pos + 4);
		if (nTab2 != nTab1)
		{
			throw new InvalidDataException($"TABL count mismatch: {nTab1} vs {nTab2}");
		}
		p = tabl2Pos + 8;
		for (uint i = 0; i < nTab2; i++)
		{
			var nent = BigEndianBinary.ReadU32(data, p + 8);
			p += 12;
			p = SerializedCellHelper.SkipSerializedCells(data, p, checked((int)(nent * 2u)));
		}

		var objePos = p;
		if (!BigEndianBinary.HasTag(data, objePos, "OBJE"u8))
		{
			throw new InvalidDataException("Missing OBJE section.");
		}
		var nStat = BigEndianBinary.ReadU32(data, objePos + 4);
		var op = objePos + 8;
		uint? g2Tid = null;
		for (uint i = 0; i < nStat; i++)
		{
			var cid = BigEndianBinary.ReadU32(data, op);
			var nf = checked((int)BigEndianBinary.ReadU32(data, op + 4));
			op += 8;
			if (cid == 0 && nf > 2)
			{
				var (c0Cells, nextOp) = SerializedCellHelper.SplitSerializedCells(data, op, nf);
				op = nextOp;
				if (c0Cells[2][0] == 9)
				{
					g2Tid = BigEndianBinary.ReadU32(c0Cells[2], 1);
				}
			}
			else
			{
				op = SerializedCellHelper.SkipSerializedCells(data, op, nf);
			}
		}

		if (!BigEndianBinary.HasTag(data, op, "INST"u8))
		{
			throw new InvalidDataException("OBJE end does not meet INST#2.");
		}

		var strAlloc = new IdAllocator(counters[4], strgScan.ExistingStrIds);
		var patch = PreparePatch(data, tabl2Pos, objePos, g2Tid, strgScan.PathHints, strAlloc, edition);
		if (patch is null)
		{
			log.WriteLine($"[FIX-TEXTS] Build {saveBuild}: text page 9500 is already registered in g[2] (nothing to do).");
			if (!checkOnly && outPath is not null)
			{
				BigEndianBinary.WriteGzipAllBytes(outPath, data);
			}
			return false;
		}

		if (checkOnly)
		{
			log.WriteLine(
				$"[FIX-TEXTS] Build {saveBuild}: text page 9500 MISSING from g[2]; "
				+ $"would add '{patch.TextPath}' (str_id={patch.NewStringId}).");
			return true;
		}

		if (outPath is null)
		{
			throw new ArgumentNullException(nameof(outPath));
		}

		var prefixLen = arra1Pos + patch.NewStrgRecord.Length;
		var fullOutLen = prefixLen + (patch.RecordStart - arra1Pos) + patch.NewG2Record.Length + (data.Length - patch.RecordEnd);
		var fullOut = new byte[fullOutLen];

		Buffer.BlockCopy(data, 0, fullOut, 0, arra1Pos);
		counters[4] = strAlloc.NextId;
		for (var i = 0; i < 5; i++)
		{
			BigEndianBinary.WriteU32(fullOut, countersPos + (i * 4), counters[i]);
		}
		BigEndianBinary.WriteU32(fullOut, strgPos + 4, strgScan.Count + 1u);
		Buffer.BlockCopy(patch.NewStrgRecord, 0, fullOut, arra1Pos, patch.NewStrgRecord.Length);

		var pos = prefixLen;
		var midLen = patch.RecordStart - arra1Pos;
		Buffer.BlockCopy(data, arra1Pos, fullOut, pos, midLen);
		pos += midLen;
		Buffer.BlockCopy(patch.NewG2Record, 0, fullOut, pos, patch.NewG2Record.Length);
		pos += patch.NewG2Record.Length;
		var tailLen = data.Length - patch.RecordEnd;
		Buffer.BlockCopy(data, patch.RecordEnd, fullOut, pos, tailLen);

		// Structural self-check before writing
		VerifyPatchedOutput(fullOut, strgPos, strgScan.Count, tabl2Pos, nTab2, g2Tid!.Value, patch);

		BigEndianBinary.WriteGzipAllBytes(outPath, fullOut);
		var writtenSize = new FileInfo(outPath).Length;
		log.WriteLine(
			$"[FIX-TEXTS] Build {saveBuild}: added 9500 -> '{patch.TextPath}' (str_id={patch.NewStringId}) to g[2], "
			+ $"wrote {outPath} ({writtenSize:N0} bytes) [VERIFIED].");
		return true;
	}

	private static void VerifyPatchedOutput(
		byte[] fullOut,
		int strgPos,
		uint origNStr,
		int origTabl2Pos,
		uint nTab2,
		uint g2Tid,
		TextPage9500Patch patch)
	{
		if (!BigEndianBinary.HasTag(fullOut, fullOut.Length - 4, "/XSA"u8))
		{
			throw new InvalidDataException("Patched output missing /XSA trailer.");
		}

		var outScan = ScanStrgSection(fullOut, strgPos);
		if (outScan.Count != origNStr + 1u)
		{
			throw new InvalidDataException("Patched output STRG count mismatch.");
		}

		if (!outScan.PathHints.TryGetValue(patch.NewStringId, out var hint) || hint != patch.TextPath)
		{
			throw new InvalidDataException("Patched output STRG entry mismatch.");
		}

		if (!BigEndianBinary.HasTag(fullOut, outScan.EndPos, "ARRA"u8))
		{
			throw new InvalidDataException("Patched output ARRA#1 alignment mismatch.");
		}

		var outTabl2 = origTabl2Pos + patch.NewStrgRecord.Length;
		if (!BigEndianBinary.HasTag(fullOut, outTabl2, "TABL"u8))
		{
			throw new InvalidDataException("Patched output TABL#2 alignment mismatch.");
		}

		var t2p = outTabl2 + 8;
		var verified9500 = false;
		for (uint i = 0; i < nTab2; i++)
		{
			var tid = BigEndianBinary.ReadU32(fullOut, t2p);
			var nent = BigEndianBinary.ReadU32(fullOut, t2p + 8);
			t2p += 12;
			if (tid == g2Tid)
			{
				var (cells, nextPos) = SerializedCellHelper.SplitSerializedCells(fullOut, t2p, checked((int)(nent * 2u)));
				t2p = nextPos;
				for (var j = 0; j < cells.Count; j += 2)
				{
					if (cells[j][0] == 1
						&& BigEndianBinary.ReadI32(cells[j], 1) == 9500
						&& cells[j + 1][0] == 11
						&& BigEndianBinary.ReadU32(cells[j + 1], 1) == patch.NewStringId)
					{
						verified9500 = true;
					}
				}
			}
			else
			{
				t2p = SerializedCellHelper.SkipSerializedCells(fullOut, t2p, checked((int)(nent * 2u)));
			}
		}

		if (!verified9500)
		{
			throw new InvalidDataException("Failed to verify 9500 entry in patched TABL#2.");
		}

		if (!BigEndianBinary.HasTag(fullOut, t2p, "OBJE"u8))
		{
			throw new InvalidDataException("Patched output TABL#2 did not meet OBJE.");
		}
	}
}
