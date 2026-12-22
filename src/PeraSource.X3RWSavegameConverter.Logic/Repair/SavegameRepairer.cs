using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using PeraSource.X3RW.SavegameConverter.Common.Constants;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RWSavegameConverter.Logic.Binary;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Repair;

public static class SavegameRepairer
{
	public static string MakeBackup(string srcPath, string? backupDir)
	{
		var absSrc = Path.GetFullPath(srcPath);
		var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
		var baseName = Path.GetFileName(absSrc);
		var targetDir = !string.IsNullOrWhiteSpace(backupDir)
			? backupDir
			: Path.GetDirectoryName(absSrc) ?? ".";
		Directory.CreateDirectory(targetDir);

		var dst = Path.Combine(targetDir, $"{baseName}.backup_{stamp}");
		var counter = 1;
		while (File.Exists(dst))
		{
			dst = Path.Combine(targetDir, $"{baseName}.backup_{stamp}_{counter}");
			counter++;
		}

		File.Copy(absSrc, dst, overwrite: false);
		var srcLen = new FileInfo(absSrc).Length;
		var dstLen = new FileInfo(dst).Length;
		if (dstLen != srcLen)
		{
			throw new IOException($"Backup size mismatch for '{dst}' ({dstLen} != {srcLen})");
		}

		return dst;
	}

	/// <summary>
	/// Inspect and optionally repair a savegame. Returns true if any repairs were applied/needed.
	/// </summary>
	public static bool RepairSave(
		string inPath,
		string? outPath,
		bool runGc = true,
		bool fixBlackmarket = true,
		bool checkOnly = false,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		log.WriteLine($"[1/5] Reading {inPath} ...");
		var data = BigEndianBinary.ReadGzipAllBytes(inPath);
		var inComp = new FileInfo(inPath).Length;

		var parsed = ParseSaveForRepair(data, inPath);
		log.WriteLine(
			$"[2/5] Save: {Path.GetFileName(inPath)} | sector='{parsed.Sector}' | build={parsed.BuildId} | "
			+ $"STRG={parsed.StrOrder.Count:N0}, ARRA={parsed.ArrOrder.Count:N0}, TABL={parsed.TabOrder.Count:N0}, "
			+ $"INST={parsed.Inst2Order.Count:N0}, TASK={parsed.TaskRoots.Count:N0}");

		var reach = runGc
			? RunMarkAndSweepGc(data, parsed, log)
			: new GcReachability(
				new HashSet<int>(parsed.OidToCid.Keys),
				new HashSet<uint>(parsed.ArrBodyRecs.Keys),
				new HashSet<uint>(parsed.TabBodyRecs.Keys),
				new HashSet<uint>(parsed.StrRecs.Keys),
				0);

		var needsBmFix = CheckBlackmarketFixNeeded(parsed, reach, fixBlackmarket, log);
		var anythingToDo = reach.TotalDead > 0 || needsBmFix;
		if (checkOnly)
		{
			log.WriteLine(anythingToDo
				? "[CHECK] Repairs available (dry-run, no files written)."
				: "[CHECK] Savegame is already clean (no repairs needed).");
			return anythingToDo;
		}

		if (outPath is null)
		{
			throw new ArgumentNullException(nameof(outPath), "outPath is required when not in checkOnly mode.");
		}

		log.WriteLine("[4/5] Rebuilding & compressing repaired savegame ...");
		var outBytes = RebuildRepairedSaveBytes(data, parsed, reach, needsBmFix);
		BigEndianBinary.WriteGzipAllBytes(outPath, outBytes);
		var outComp = new FileInfo(outPath).Length;

		var msg = string.Create(
			CultureInfo.InvariantCulture,
			$"      Uncompressed: {data.Length / 1e6:F1} MB -> {outBytes.Length / 1e6:F1} MB ({(outBytes.Length - data.Length) / 1e6:+0.0;-0.0;+0.0} MB)\n      Compressed  : {inComp / 1e6:F1} MB -> {outComp / 1e6:F1} MB ({(outComp - inComp) / 1e6:+0.0;-0.0;+0.0} MB)");

		log.WriteLine(msg);

		log.WriteLine("[5/5] Verifying repaired savegame ...");
		VerifySaveIntegrity(outPath, log);
		return anythingToDo;
	}

	public static void VerifySaveIntegrity(string path, ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		var data = BigEndianBinary.ReadGzipAllBytes(path);

		var p = SkipToStorData(data);
		var index = ReadIntegrityIndex(data, ref p);

		VerifyArrayBodies(data, ref p, index);
		VerifyTableBodies(data, ref p, index);
		VerifyObjectStatics(data, ref p, index);
		VerifyInstanceBodies(data, ref p, index);
		var nTasks = VerifyTasks(data, ref p, index);

		AssertTrue(BigEndianBinary.HasTag(data, p, "B3D "u8), "TASK did not meet B3D");
		AssertTrue(BigEndianBinary.HasTag(data, data.Length - 4, "/XSA"u8), "Missing /XSA trailer");
		log.WriteLine(
			$"[VERIFY] PASSED 100%! 0 dangling refs across {index.StringIds.Count:N0} STRG, {index.ArrayLengths.Count:N0} ARRA, "
			+ $"{index.TableIds.Count:N0} TABL, {index.InstanceIds.Count:N0} INST, {nTasks:N0} TASK.");
	}

	private static int SkipToStorData(byte[] data)
	{
		var p = 0;
		AssertTrue(BigEndianBinary.HasTag(data, p, "XSA3"u8), "Missing XSA3");
		p += 4;
		for (var i = 0; i < 3; i++)
		{
			p += 4 + checked((int)BigEndianBinary.ReadU32(data, p));
		}

		p += 16;
		AssertTrue(BigEndianBinary.HasTag(data, p, "SYSB"u8), "Missing SYSB");
		p += 28;
		AssertTrue(BigEndianBinary.HasTag(data, p, "TIME"u8), "Missing TIME");
		p += 4;
		p += 4 + (checked((int)BigEndianBinary.ReadU32(data, p)) * 20);
		AssertTrue(BigEndianBinary.HasTag(data, p, "STOR"u8), "Missing STOR");
		p += 8;
		p += 4 + checked((int)BigEndianBinary.ReadU32(data, p)) + 24;
		return p;
	}

	private static StorIntegrityIndex ReadIntegrityIndex(byte[] data, ref int p)
	{
		var sids = ReadStringIds(data, ref p);
		var alens = ReadArrayHeaders(data, ref p);
		var tids = ReadTableIds(data, ref p);
		var oids = ReadInstanceIds(data, ref p);
		return new StorIntegrityIndex(sids, alens, tids, oids);
	}

	private static HashSet<uint> ReadStringIds(byte[] data, ref int p)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "STRG"u8), "Missing STRG");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var sids = new HashSet<uint>(checked((int)count));
		for (uint i = 0; i < count; i++)
		{
			var sid = BigEndianBinary.ReadU32(data, p);
			var slen = checked((int)BigEndianBinary.ReadU32(data, p + 4));
			sids.Add(sid);
			p += 8 + slen + 1;
		}

		return sids;
	}

	private static Dictionary<uint, int> ReadArrayHeaders(byte[] data, ref int p)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "ARRA"u8), "Missing ARRA#1");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var alens = new Dictionary<uint, int>(checked((int)count));
		for (uint i = 0; i < count; i++)
		{
			var aid = BigEndianBinary.ReadU32(data, p);
			var alen = BigEndianBinary.ReadI32(data, p + 4);
			alens[aid] = alen > 0 ? alen : 0;
			p += 12;
		}

		return alens;
	}

	private static HashSet<uint> ReadTableIds(byte[] data, ref int p)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "TABL"u8), "Missing TABL#1");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var tids = new HashSet<uint>(checked((int)count));
		for (uint i = 0; i < count; i++)
		{
			tids.Add(BigEndianBinary.ReadU32(data, p));
			p += 4;
		}

		return tids;
	}

	private static HashSet<int> ReadInstanceIds(byte[] data, ref int p)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "INST"u8), "Missing INST#1");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var oids = new HashSet<int>(checked((int)count));
		for (uint i = 0; i < count; i++)
		{
			oids.Add(BigEndianBinary.ReadI32(data, p));
			p += 4;
		}

		return oids;
	}

	private static void VerifyArrayBodies(byte[] data, ref int p, StorIntegrityIndex index)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "ARRA"u8), "Missing ARRA#2");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		AssertTrue(count == (uint)index.ArrayLengths.Count, "ARRA#2 count mismatch");
		p += 4;
		for (uint i = 0; i < count; i++)
		{
			var aid = BigEndianBinary.ReadU32(data, p);
			p += 4;
			AssertTrue(index.ArrayLengths.TryGetValue(aid, out var alen), $"Unknown ARRA id 0x{aid:x}");
			p = VerifyCells(data, p, alen, index);
		}
	}

	private static void VerifyTableBodies(byte[] data, ref int p, StorIntegrityIndex index)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "TABL"u8), "Missing TABL#2");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		AssertTrue(count == (uint)index.TableIds.Count, "TABL#2 count mismatch");
		p += 4;
		for (uint i = 0; i < count; i++)
		{
			var tid = BigEndianBinary.ReadU32(data, p);
			var nent = BigEndianBinary.ReadU32(data, p + 8);
			p += 12;
			AssertTrue(index.TableIds.Contains(tid), $"Unknown TABL id 0x{tid:x}");
			p = VerifyCells(data, p, checked((int)(nent * 2u)), index);
		}
	}

	private static void VerifyObjectStatics(byte[] data, ref int p, StorIntegrityIndex index)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "OBJE"u8), "Missing OBJE");
		p += 4;
		var nStat = BigEndianBinary.ReadU32(data, p);
		p += 4;
		for (uint i = 0; i < nStat; i++)
		{
			var nf = checked((int)BigEndianBinary.ReadU32(data, p + 4));
			p += 8;
			p = VerifyCells(data, p, nf, index);
		}
	}

	private static void VerifyInstanceBodies(byte[] data, ref int p, StorIntegrityIndex index)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "INST"u8), "Missing INST#2");
		p += 4;
		var count = BigEndianBinary.ReadU32(data, p);
		AssertTrue(count == (uint)index.InstanceIds.Count, "INST#2 count mismatch");
		p += 4;
		for (uint i = 0; i < count; i++)
		{
			var oid = BigEndianBinary.ReadI32(data, p);
			var nf = checked((int)BigEndianBinary.ReadU32(data, p + 8));
			p += 12;
			AssertTrue(index.InstanceIds.Contains(oid), $"Unknown INST oid {oid}");
			p = VerifyCells(data, p, nf, index);
		}
	}

	private static uint VerifyTasks(byte[] data, ref int p, StorIntegrityIndex index)
	{
		AssertTrue(BigEndianBinary.HasTag(data, p, "TASK"u8), "Missing TASK");
		p += 4;
		var nTasks = BigEndianBinary.ReadU32(data, p);
		p += 4;
		for (uint i = 0; i < nTasks; i++)
		{
			var spNeg = BigEndianBinary.ReadI32(data, p + 12);
			var thisObj = BigEndianBinary.ReadI32(data, p + 32);
			p += 36;
			if (thisObj < 0)
			{
				AssertTrue(index.InstanceIds.Contains(thisObj), $"Dangling TASK this_obj {thisObj}");
			}

			p = VerifyCells(data, p, spNeg < 0 ? -spNeg : 0, index);
		}

		return nTasks;
	}

	private static int VerifyCells(byte[] data, int start, int count, StorIntegrityIndex index)
	{
		var q = start;
		for (var i = 0; i < count; i++)
		{
			var tag = data[q];
			if (SerializedCellHelper.Is1ByteTag(tag))
			{
				q += 1;
				continue;
			}

			if (!SerializedCellHelper.Is5ByteTag(tag))
			{
				throw new InvalidDataException($"Unknown cell tag 0x{tag:x2} at 0x{q:x}");
			}

			var val = BigEndianBinary.ReadU32(data, q + 1);
			q += 5;
			if (tag == 8 && val != 0)
			{
				AssertTrue(index.ArrayLengths.ContainsKey(val), $"Dangling ARRA 0x{val:x}");
			}
			else if (tag == 9 && val != 0)
			{
				AssertTrue(index.TableIds.Contains(val), $"Dangling TABL 0x{val:x}");
			}
			else if (tag == 11 && val != 0)
			{
				AssertTrue(index.StringIds.Contains(val), $"Dangling STRG 0x{val:x}");
			}
			else if (tag == 10)
			{
				var ival = unchecked((int)val);
				if (ival != -1 && ival < 0)
				{
					AssertTrue(index.InstanceIds.Contains(ival), $"Dangling tag-10 INST {ival}");
				}
			}
		}

		return q;
	}

	private static ParsedRepairSave ParseSaveForRepair(byte[] data, string inPath)
	{
		var p = 0;
		if (!BigEndianBinary.HasTag(data, p, "XSA3"u8))
		{
			throw new InvalidDataException($"'{inPath}' is not an XSA3 savegame");
		}

		p += 4;
		var hdrStrs = new string[3];
		for (var i = 0; i < 3; i++)
		{
			var n = checked((int)BigEndianBinary.ReadU32(data, p));
			p += 4;
			hdrStrs[i] = BigEndianBinary.ReadUtf8Lossy(data.AsSpan(p, n));
			p += n;
		}

		var buildId = BigEndianBinary.ReadU32(data, p);
		p += 16;
		AssertTrue(BigEndianBinary.HasTag(data, p, "SYSB"u8), "Missing SYSB");
		p += 28;
		AssertTrue(BigEndianBinary.HasTag(data, p, "TIME"u8), "Missing TIME");
		p += 4;
		p += 4 + (checked((int)BigEndianBinary.ReadU32(data, p)) * 20);
		AssertTrue(BigEndianBinary.HasTag(data, p, "STOR"u8), "Missing STOR");
		p += 4;
		var sver = BigEndianBinary.ReadU32(data, p);
		if (sver != 4)
		{
			throw new InvalidDataException($"Unsupported STOR version {sver}");
		}

		p += 4;
		p += 4 + checked((int)BigEndianBinary.ReadU32(data, p)) + 24;

		var strgPos = p;
		AssertTrue(BigEndianBinary.HasTag(data, p, "STRG"u8), "Missing STRG");
		p += 4;
		var nStr = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var strRecs = new Dictionary<uint, (int Start, int End)>(checked((int)nStr));
		var strOrder = new List<uint>(checked((int)nStr));
		for (uint i = 0; i < nStr; i++)
		{
			var rs = p;
			var sid = BigEndianBinary.ReadU32(data, p);
			var slen = checked((int)BigEndianBinary.ReadU32(data, p + 4));
			p += 8 + slen + 1;
			strRecs[sid] = (rs, p);
			strOrder.Add(sid);
		}

		AssertTrue(BigEndianBinary.HasTag(data, p, "ARRA"u8), "Missing ARRA#1");
		p += 4;
		var nArr = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var arrHdrRecs = new Dictionary<uint, (int Start, int End)>(checked((int)nArr));
		var arrLens = new Dictionary<uint, int>(checked((int)nArr));
		var arrOrder = new List<uint>(checked((int)nArr));
		for (uint i = 0; i < nArr; i++)
		{
			var rs = p;
			var aid = BigEndianBinary.ReadU32(data, p);
			var alen = BigEndianBinary.ReadI32(data, p + 4);
			p += 12;
			arrHdrRecs[aid] = (rs, p);
			arrLens[aid] = alen > 0 ? alen : 0;
			arrOrder.Add(aid);
		}

		AssertTrue(BigEndianBinary.HasTag(data, p, "TABL"u8), "Missing TABL#1");
		p += 4;
		var nTab = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var tabOrder = new List<uint>(checked((int)nTab));
		for (uint i = 0; i < nTab; i++)
		{
			tabOrder.Add(BigEndianBinary.ReadU32(data, p));
			p += 4;
		}

		AssertTrue(BigEndianBinary.HasTag(data, p, "INST"u8), "Missing INST#1");
		p += 4;
		var nInst1 = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var inst1Order = new List<int>(checked((int)nInst1));
		for (uint i = 0; i < nInst1; i++)
		{
			inst1Order.Add(BigEndianBinary.ReadI32(data, p));
			p += 4;
		}

		AssertTrue(BigEndianBinary.HasTag(data, p, "ARRA"u8), "Missing ARRA#2");
		p += 4;
		var nArr2 = BigEndianBinary.ReadU32(data, p);
		p += 4;
		AssertTrue(nArr2 == nArr, "ARRA#2 count mismatch");
		var arrBodyRecs = new Dictionary<uint, (int Start, int End, int CellsStart, int Len)>(checked((int)nArr2));
		var arr2Order = new List<uint>(checked((int)nArr2));
		for (uint i = 0; i < nArr2; i++)
		{
			var rs = p;
			var aid = BigEndianBinary.ReadU32(data, p);
			p += 4;
			var alen = arrLens[aid];
			var cs = p;
			p = SerializedCellHelper.SkipSerializedCells(data, p, alen);
			arrBodyRecs[aid] = (rs, p, cs, alen);
			arr2Order.Add(aid);
		}

		AssertTrue(BigEndianBinary.HasTag(data, p, "TABL"u8), "Missing TABL#2");
		p += 4;
		var nTab2 = BigEndianBinary.ReadU32(data, p);
		p += 4;
		AssertTrue(nTab2 == nTab, "TABL#2 count mismatch");
		var tabBodyRecs = new Dictionary<uint, (int Start, int End, int CellsStart, int NCells, uint Unk)>(checked((int)nTab2));
		var tab2Order = new List<uint>(checked((int)nTab2));
		for (uint i = 0; i < nTab2; i++)
		{
			var rs = p;
			var tid = BigEndianBinary.ReadU32(data, p);
			var unk = BigEndianBinary.ReadU32(data, p + 4);
			var nent = BigEndianBinary.ReadU32(data, p + 8);
			p += 12;
			var cs = p;
			var ncells = checked((int)(nent * 2u));
			p = SerializedCellHelper.SkipSerializedCells(data, p, ncells);
			tabBodyRecs[tid] = (rs, p, cs, ncells, unk);
			tab2Order.Add(tid);
		}

		var objePos = p;
		AssertTrue(BigEndianBinary.HasTag(data, p, "OBJE"u8), "Missing OBJE");
		p += 4;
		var nStat = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var objeCells = new List<(int CellsStart, int Nf)>(checked((int)nStat));
		uint? bmTid = null;
		for (uint i = 0; i < nStat; i++)
		{
			var cid = BigEndianBinary.ReadU32(data, p);
			var nf = checked((int)BigEndianBinary.ReadU32(data, p + 4));
			p += 8;
			var cs = p;
			var (cells, nextP) = SerializedCellHelper.SplitSerializedCells(data, p, nf);
			p = nextP;
			objeCells.Add((cs, nf));
			if (cid == 306 && nf >= 3 && cells[2].Length == 5)
			{
				var tag = cells[2][0];
				var val = BigEndianBinary.ReadU32(cells[2], 1);
				if (tag == 9 && tabBodyRecs.ContainsKey(val))
				{
					bmTid = val;
				}
			}
		}

		var inst2Pos = p;
		AssertTrue(BigEndianBinary.HasTag(data, p, "INST"u8), "Missing INST#2");
		p += 4;
		var nInst2 = BigEndianBinary.ReadU32(data, p);
		p += 4;
		AssertTrue(nInst2 == nInst1, "INST#2 count mismatch");
		var oidToCid = new Dictionary<int, uint>(checked((int)nInst2));
		var instBodyRecs = new Dictionary<int, (int Start, int End, int CellsStart, int Nf)>(checked((int)nInst2));
		var inst2Order = new List<int>(checked((int)nInst2));
		for (uint i = 0; i < nInst2; i++)
		{
			var rs = p;
			var oid = BigEndianBinary.ReadI32(data, p);
			var cid = BigEndianBinary.ReadU32(data, p + 4);
			var nf = checked((int)BigEndianBinary.ReadU32(data, p + 8));
			p += 12;
			var cs = p;
			p = SerializedCellHelper.SkipSerializedCells(data, p, nf);
			oidToCid[oid] = cid;
			instBodyRecs[oid] = (rs, p, cs, nf);
			inst2Order.Add(oid);
		}

		var taskPos = p;
		AssertTrue(BigEndianBinary.HasTag(data, p, "TASK"u8), "Missing TASK");
		p += 4;
		var nTasks = BigEndianBinary.ReadU32(data, p);
		p += 4;
		var taskRoots = new List<(int ThisObj, int CellsStart, int Nc)>(checked((int)nTasks));
		for (uint i = 0; i < nTasks; i++)
		{
			var spNeg = BigEndianBinary.ReadI32(data, p + 12);
			var thisObj = BigEndianBinary.ReadI32(data, p + 32);
			p += 36;
			var nc = spNeg < 0 ? -spNeg : 0;
			var cs = p;
			p = SerializedCellHelper.SkipSerializedCells(data, p, nc);
			taskRoots.Add((thisObj, cs, nc));
		}

		AssertTrue(BigEndianBinary.HasTag(data, p, "B3D "u8), "TASK section did not meet B3D");
		return new ParsedRepairSave(
			hdrStrs[1],
			buildId,
			strgPos,
			objePos,
			inst2Pos,
			taskPos,
			bmTid,
			strRecs,
			strOrder,
			arrHdrRecs,
			arrOrder,
			tabOrder,
			inst1Order,
			arrBodyRecs,
			arr2Order,
			tabBodyRecs,
			tab2Order,
			objeCells,
			oidToCid,
			instBodyRecs,
			inst2Order,
			taskRoots);
	}

	private static GcReachability RunMarkAndSweepGc(byte[] data, ParsedRepairSave parsed, ILogSink log)
	{
		log.WriteLine("[3/5] Running conservative Mark-and-Sweep GC on {313, 2273, 317} ...");
		var allOids = new HashSet<int>(parsed.OidToCid.Keys);
		var reachInst = new HashSet<int>();
		var reachArr = new HashSet<uint>();
		var reachTab = new HashSet<uint>();
		var reachStr = new HashSet<uint>();
		var qi = new Queue<int>();
		var qa = new Queue<uint>();
		var qt = new Queue<uint>();

		void MarkCells(int start, int count)
		{
			var q = start;
			for (var i = 0; i < count; i++)
			{
				var tag = data[q];
				if (SerializedCellHelper.Is1ByteTag(tag))
				{
					q += 1;
					continue;
				}

				var val = BigEndianBinary.ReadU32(data, q + 1);
				q += 5;
				if (tag == 8 && val != 0)
				{
					if (parsed.ArrBodyRecs.ContainsKey(val) && reachArr.Add(val))
					{
						qa.Enqueue(val);
					}
				}
				else if (tag == 9 && val != 0)
				{
					if (parsed.TabBodyRecs.ContainsKey(val) && reachTab.Add(val))
					{
						qt.Enqueue(val);
					}
				}
				else if (tag == 11 && val != 0)
				{
					reachStr.Add(val);
				}
				else if (tag is 1 or 10)
				{
					var ival = unchecked((int)val);
					if (ival < 0 && allOids.Contains(ival) && reachInst.Add(ival))
					{
						qi.Enqueue(ival);
					}
				}
			}
		}

		foreach (var (cs, nf) in parsed.ObjeCells)
		{
			MarkCells(cs, nf);
		}

		foreach (var (thisObj, cs, nc) in parsed.TaskRoots)
		{
			if (thisObj < 0 && allOids.Contains(thisObj) && reachInst.Add(thisObj))
			{
				qi.Enqueue(thisObj);
			}

			MarkCells(cs, nc);
		}

		foreach (var (oid, cid) in parsed.OidToCid)
		{
			if (!KnownBuilds.LeakCandidateClassIds.Contains(cid) && reachInst.Add(oid))
			{
				qi.Enqueue(oid);
			}
		}

		while (qi.Count > 0 || qa.Count > 0 || qt.Count > 0)
		{
			while (qi.Count > 0)
			{
				var (_, _, cs, nf) = parsed.InstBodyRecs[qi.Dequeue()];
				MarkCells(cs, nf);
			}

			while (qa.Count > 0)
			{
				var (_, _, cs, alen) = parsed.ArrBodyRecs[qa.Dequeue()];
				MarkCells(cs, alen);
			}

			while (qt.Count > 0)
			{
				var (_, _, cs, ncells, _) = parsed.TabBodyRecs[qt.Dequeue()];
				MarkCells(cs, ncells);
			}
		}

		var deadInst = parsed.Inst2Order.Count - reachInst.Count;
		var deadArr = parsed.ArrOrder.Count - reachArr.Count;
		var deadTab = parsed.TabOrder.Count - reachTab.Count;
		var deadStr = parsed.StrOrder.Count - reachStr.Count;
		var dead313 = parsed.OidToCid.Count(kv => kv.Value == 313 && !reachInst.Contains(kv.Key));
		var dead317 = parsed.OidToCid.Count(kv => kv.Value == 317 && !reachInst.Contains(kv.Key));
		var dead2273 = parsed.OidToCid.Count(kv => kv.Value == 2273 && !reachInst.Contains(kv.Key));
		log.WriteLine(
			$"      Dead instances: {deadInst:N0} (313={dead313:N0}, 317={dead317:N0}, 2273={dead2273:N0}) | "
			+ $"dead ARRA={deadArr:N0}, TABL={deadTab:N0}, STRG={deadStr:N0}");

		return new GcReachability(reachInst, reachArr, reachTab, reachStr, deadInst + deadArr + deadTab + deadStr);
	}

	private static bool CheckBlackmarketFixNeeded(
		ParsedRepairSave parsed,
		GcReachability reach,
		bool fixBlackmarket,
		ILogSink log)
	{
		if (!fixBlackmarket || parsed.BlackmarketTableId is null || !reach.Tables.Contains(parsed.BlackmarketTableId.Value))
		{
			return false;
		}

		var bmTid = parsed.BlackmarketTableId.Value;
		var (_, _, _, ncells, _) = parsed.TabBodyRecs[bmTid];
		if (ncells == 0)
		{
			log.WriteLine(
				$"      FL MerchantManager(306)::m2 (TABL 0x{bmTid:x}) is empty -> "
				+ $"will populate {KnownBuilds.FlBlackmarketWares.Count} default blackmarket wares.");
			return true;
		}

		log.WriteLine($"      FL MerchantManager(306)::m2 (TABL 0x{bmTid:x}) already populated ({ncells / 2} entries).");
		return false;
	}

	private static byte[] RebuildRepairedSaveBytes(
		byte[] data,
		ParsedRepairSave parsed,
		GcReachability reach,
		bool needsBmFix)
	{
		using var ms = new MemoryStream(data.Length);
		ms.Write(data, 0, parsed.StrgPos);

		var liveStrs = parsed.StrOrder.Where(reach.Strings.Contains).ToList();
		ms.Write("STRG"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveStrs.Count);
		foreach (var sid in liveStrs)
		{
			var (rs, re) = parsed.StrRecs[sid];
			ms.Write(data, rs, re - rs);
		}

		var liveArrs = parsed.ArrOrder.Where(reach.Arrays.Contains).ToList();
		ms.Write("ARRA"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveArrs.Count);
		foreach (var aid in liveArrs)
		{
			var (rs, re) = parsed.ArrHdrRecs[aid];
			ms.Write(data, rs, re - rs);
		}

		var liveTabs = parsed.TabOrder.Where(reach.Tables.Contains).ToList();
		ms.Write("TABL"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveTabs.Count);
		foreach (var tid in liveTabs)
		{
			BigEndianBinary.AppendU32(ms, tid);
		}

		var liveInst1 = parsed.Inst1Order.Where(reach.Instances.Contains).ToList();
		ms.Write("INST"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveInst1.Count);
		foreach (var oid in liveInst1)
		{
			BigEndianBinary.AppendI32(ms, oid);
		}

		var liveArr2 = parsed.Arr2Order.Where(reach.Arrays.Contains).ToList();
		ms.Write("ARRA"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveArr2.Count);
		foreach (var aid in liveArr2)
		{
			var (rs, re, _, _) = parsed.ArrBodyRecs[aid];
			ms.Write(data, rs, re - rs);
		}

		var liveTab2 = parsed.Tab2Order.Where(reach.Tables.Contains).ToList();
		ms.Write("TABL"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveTab2.Count);
		foreach (var tid in liveTab2)
		{
			if (needsBmFix && tid == parsed.BlackmarketTableId)
			{
				var (_, _, _, _, unk) = parsed.TabBodyRecs[tid];
				BigEndianBinary.AppendU32(ms, tid);
				BigEndianBinary.AppendU32(ms, unk);
				BigEndianBinary.AppendU32(ms, (uint)KnownBuilds.FlBlackmarketWares.Count);
				foreach (var (wareId, chance) in KnownBuilds.FlBlackmarketWares)
				{
					BigEndianBinary.AppendCell5(ms, 1, wareId);
					BigEndianBinary.AppendCell5(ms, 1, chance);
				}
			}
			else
			{
				var (rs, re, _, _, _) = parsed.TabBodyRecs[tid];
				ms.Write(data, rs, re - rs);
			}
		}

		ms.Write(data, parsed.ObjePos, parsed.Inst2Pos - parsed.ObjePos);

		var liveInst2 = parsed.Inst2Order.Where(reach.Instances.Contains).ToList();
		ms.Write("INST"u8);
		BigEndianBinary.AppendU32(ms, (uint)liveInst2.Count);
		foreach (var oid in liveInst2)
		{
			var (rs, re, _, _) = parsed.InstBodyRecs[oid];
			ms.Write(data, rs, re - rs);
		}

		ms.Write(data, parsed.TaskPos, data.Length - parsed.TaskPos);
		return ms.ToArray();
	}

	private static void AssertTrue(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidDataException($"Integrity check failed: {message}");
		}
	}

	private sealed record ParsedRepairSave(
		string Sector,
		uint BuildId,
		int StrgPos,
		int ObjePos,
		int Inst2Pos,
		int TaskPos,
		uint? BlackmarketTableId,
		Dictionary<uint, (int Start, int End)> StrRecs,
		List<uint> StrOrder,
		Dictionary<uint, (int Start, int End)> ArrHdrRecs,
		List<uint> ArrOrder,
		List<uint> TabOrder,
		List<int> Inst1Order,
		Dictionary<uint, (int Start, int End, int CellsStart, int Len)> ArrBodyRecs,
		List<uint> Arr2Order,
		Dictionary<uint, (int Start, int End, int CellsStart, int NCells, uint Unk)> TabBodyRecs,
		List<uint> Tab2Order,
		List<(int CellsStart, int Nf)> ObjeCells,
		Dictionary<int, uint> OidToCid,
		Dictionary<int, (int Start, int End, int CellsStart, int Nf)> InstBodyRecs,
		List<int> Inst2Order,
		List<(int ThisObj, int CellsStart, int Nc)> TaskRoots);

	private sealed record GcReachability(
		HashSet<int> Instances,
		HashSet<uint> Arrays,
		HashSet<uint> Tables,
		HashSet<uint> Strings,
		int TotalDead);

	private sealed record StorIntegrityIndex(
		HashSet<uint> StringIds,
		Dictionary<uint, int> ArrayLengths,
		HashSet<uint> TableIds,
		HashSet<int> InstanceIds);
}