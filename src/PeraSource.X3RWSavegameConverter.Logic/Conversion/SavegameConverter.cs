using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PeraSource.X3RW.SavegameConverter.Common.Logging;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Binary;
using PeraSource.X3RWSavegameConverter.Logic.Kc;
using PeraSource.X3RWSavegameConverter.Logic.Remapping;

namespace PeraSource.X3RWSavegameConverter.Logic.Conversion;

public static class SavegameConverter
{
	public static void VerifyConvertedSave(string path, KcObj targetObj, ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		log.WriteLine($"[VERIFY] Verifying {path} against target build {targetObj.Build} ...");
		var data = BigEndianBinary.ReadGzipAllBytes(path);

		var newCls = targetObj.Classes.ToDictionary(static c => c.Id);
		var p = 4;
		for (var i = 0; i < 3; i++)
		{
			p += 4 + checked((int)BigEndianBinary.ReadU32(data, p));
		}

		AssertTrue(BigEndianBinary.ReadU32(data, p) == targetObj.Build, "Header build mismatch");
		p += 16;
		AssertTrue(BigEndianBinary.HasTag(data, p, "SYSB"u8), "Missing SYSB");
		p += 28;
		AssertTrue(BigEndianBinary.HasTag(data, p, "TIME"u8), "Missing TIME");
		p += 4;
		p += 4 + (checked((int)BigEndianBinary.ReadU32(data, p)) * 20);
		AssertTrue(BigEndianBinary.HasTag(data, p, "STOR"u8), "Missing STOR");
		p += 8;
		p += 4 + checked((int)BigEndianBinary.ReadU32(data, p));
		AssertTrue(BigEndianBinary.ReadU32(data, p) == targetObj.Build, "STOR build mismatch");
		p += 24;

		var strgScan = TextPage9500Patcher.ScanStrgSection(data, p);
		p = strgScan.EndPos;
		AssertTrue(BigEndianBinary.HasTag(data, p, "ARRA"u8), "Missing ARRA#1");
		p += 4;
		var nArr1 = BigEndianBinary.ReadU32(data, p);
		p += 4 + (checked((int)nArr1) * 12);
		AssertTrue(BigEndianBinary.HasTag(data, p, "TABL"u8), "Missing TABL#1");
		p += 4;
		var nTab1 = BigEndianBinary.ReadU32(data, p);
		p += 4 + (checked((int)nTab1) * 4);
		AssertTrue(BigEndianBinary.HasTag(data, p, "INST"u8), "Missing INST#1");
		p += 4;
		var nInst1 = BigEndianBinary.ReadU32(data, p);
		p += 4 + (checked((int)nInst1) * 4);
		AssertTrue(BigEndianBinary.HasTag(data, p, "ARRA"u8), "Missing ARRA#2");
		AssertTrue(BigEndianBinary.ReadU32(data, p + 4) == nArr1, "ARRA#2 count mismatch");

		var b3d = BigEndianBinary.IndexOf(data, "B3D "u8, p);
		var taskPos = BigEndianBinary.LastIndexOf(data, "TASK"u8, p, b3d);
		var objePos = BigEndianBinary.LastIndexOf(data, "OBJE"u8, p, taskPos);
		var inst2Pos = BigEndianBinary.IndexOf(data, "INST"u8, objePos, taskPos);
		var tabl2Pos = BigEndianBinary.LastIndexOf(data, "TABL"u8, p, objePos);
		AssertTrue(BigEndianBinary.ReadU32(data, tabl2Pos + 4) == nTab1, "TABL#2 count mismatch");

		var op = objePos + 4;
		var nCls = BigEndianBinary.ReadU32(data, op);
		op += 4;
		AssertTrue(nCls == (uint)(targetObj.Classes.Count + 1), "OBJE class count mismatch");
		uint? g2Tid = null;
		for (uint i = 0; i < nCls; i++)
		{
			var cid = BigEndianBinary.ReadU32(data, op);
			var nf = checked((int)BigEndianBinary.ReadU32(data, op + 4));
			op += 8;
			var expected = cid == 0
				? targetObj.Vars.Count
				: SerializedCellHelper.GetClassChain(newCls, cid).Sum(static c => c.Fields.Count);
			AssertTrue(nf == expected, $"OBJE cid={cid}: {nf} != {expected}");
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

		AssertTrue(op == inst2Pos, "OBJE did not meet INST#2");

		// Walk TABL#2 and verify structure (+ text page 9500 presence when g[2] is a text table)
		var t2p = tabl2Pos + 8;
		for (uint i = 0; i < nTab1; i++)
		{
			var tid = BigEndianBinary.ReadU32(data, t2p);
			var nent = BigEndianBinary.ReadU32(data, t2p + 8);
			t2p += 12;
			if (tid == g2Tid)
			{
				var (g2Cells, nextPos) = SerializedCellHelper.SplitSerializedCells(data, t2p, checked((int)(nent * 2u)));
				t2p = nextPos;
				var hasAddonPaths = false;
				uint? text9500Sid = null;
				for (var j = 0; j < g2Cells.Count; j += 2)
				{
					var kcell = g2Cells[j];
					var vcell = g2Cells[j + 1];
					if (vcell[0] == 11)
					{
						var sid = BigEndianBinary.ReadU32(vcell, 1);
						if (strgScan.PathHints.TryGetValue(sid, out var vs)
							&& (vs.StartsWith("addon2/t/", StringComparison.Ordinal) || vs.StartsWith("addon/t/", StringComparison.Ordinal)))
						{
							hasAddonPaths = true;
						}
					}

					if (kcell[0] == 1 && BigEndianBinary.ReadI32(kcell, 1) == 9500 && vcell[0] == 11)
					{
						text9500Sid = BigEndianBinary.ReadU32(vcell, 1);
					}
				}

				if (hasAddonPaths)
				{
					AssertTrue(
						text9500Sid is not null
						&& strgScan.PathHints.TryGetValue(text9500Sid.Value, out var pathVal)
						&& (pathVal == "addon2/t/9500.xml" || pathVal == "addon/t/9500.xml"),
						"Expected x3rw text page 9500 to be registered in gLoadedTextPages (g[2])");
				}
			}
			else
			{
				t2p = SerializedCellHelper.SkipSerializedCells(data, t2p, checked((int)(nent * 2u)));
			}
		}

		AssertTrue(t2p == objePos, $"TABL#2 end 0x{t2p:x} != OBJE 0x{objePos:x}");

		var ip = inst2Pos + 4;
		var nInst2 = BigEndianBinary.ReadU32(data, ip);
		ip += 4;
		AssertTrue(nInst2 == nInst1, "INST#2 count mismatch");
		for (uint i = 0; i < nInst2; i++)
		{
			var cid = BigEndianBinary.ReadU32(data, ip + 4);
			var nf = checked((int)BigEndianBinary.ReadU32(data, ip + 8));
			ip += 12;
			var expected = SerializedCellHelper.GetClassChain(newCls, cid).Sum(static c => c.Fields.Count);
			AssertTrue(nf == expected, $"INST cid={cid}: {nf} != {expected}");
			ip = SerializedCellHelper.SkipSerializedCells(data, ip, nf);
		}

		AssertTrue(ip == taskPos, "INST#2 did not meet TASK");

		var tp = taskPos + 4;
		var nTasks = BigEndianBinary.ReadU32(data, tp);
		tp += 4;
		var outTaskPcs = new HashSet<uint>();
		var outRetPcs = new HashSet<uint>();
		for (uint i = 0; i < nTasks; i++)
		{
			var spNeg = BigEndianBinary.ReadI32(data, tp + 12);
			var pc = BigEndianBinary.ReadU32(data, tp + 16);
			outTaskPcs.Add(pc);
			tp += 36;
			var (rets, nextTp) = SerializedCellHelper.ScanTaskStackRetPcs(data, tp, spNeg < 0 ? -spNeg : 0);
			tp = nextTp;
			foreach (var r in rets)
			{
				outRetPcs.Add(r);
			}
		}

		AssertTrue(tp == b3d, "TASK did not meet B3D");
		PcRemapper.VerifyTargetPcOpcodes(targetObj, outTaskPcs, outRetPcs);
		AssertTrue(BigEndianBinary.HasTag(data, data.Length - 4, "/XSA"u8), "Missing /XSA trailer");
		log.WriteLine($"[VERIFY] PASSED! ({nCls} static classes, {nInst2:N0} instances, {nTasks:N0} tasks & PC opcodes verified)");
	}

	public static void ConvertSave(
		string inPath,
		string? outPath,
		KcObj baseObj,
		KcObj targetObj,
		bool checkOnly = false,
		SaveEditionEnum? edition = null,
		ILogSink? log = null)
	{
		log ??= NullLogSink.Instance;
		log.WriteLine($"[1/6] Reading and decompressing {inPath} ...");
		var data = BigEndianBinary.ReadGzipAllBytes(inPath);

		if (targetObj.Strings.Length < baseObj.Strings.Length
			|| !targetObj.Strings.AsSpan(0, baseObj.Strings.Length).SequenceEqual(baseObj.Strings))
		{
			throw new InvalidOperationException("Target KC object STRG string pool is not an append-only superset of base STRG pool.");
		}

		var layout = ParseConvertLayout(data, targetObj);
		log.WriteLine(
			$"[2/6] Parsed '{layout.StoreName}' build {layout.SaveBuild} -> {targetObj.Build}: "
			+ $"STRG={layout.StrgScan.Count:N0}, ARRA={layout.NArr1:N0}, TABL={layout.NTab1:N0}, INST={layout.NInst1:N0}");

		var (pcMap, nTasks) = CollectAndVerifyTaskPcs(data, layout, baseObj, targetObj, log);

		var saveBuild = layout.SaveBuild;
		var counters = layout.Counters;
		var objePos = layout.ObjePos;
		var inst2Pos = layout.Inst2Pos;
		var taskPos = layout.TaskPos;
		var nInst1 = layout.NInst1;
		var existingArrIds = layout.ExistingArrIds;
		var existingTabIds = layout.ExistingTabIds;
		var strgScan = layout.StrgScan;

		// Class schema verification
		var oldCls = baseObj.Classes.ToDictionary(static c => c.Id);
		var newCls = targetObj.Classes.ToDictionary(static c => c.Id);
		var removedCids = oldCls.Keys.Where(cid => !newCls.ContainsKey(cid)).OrderBy(static x => x).ToList();
		if (removedCids.Count > 0)
		{
			throw new InvalidOperationException($"Target object removed classes present in base: [{string.Join(", ", removedCids)}]");
		}

		int SavedFieldCountForLevel(KcClass clsObj)
		{
			if (saveBuild == baseObj.Build)
			{
				return clsObj.Fields.Count;
			}

			return clsObj.Fields.Count(row => row.D <= saveBuild);
		}

		int SavedGlobalCount()
		{
			if (saveBuild == baseObj.Build)
			{
				return baseObj.Vars.Count;
			}

			return baseObj.Vars.Count(row => row.D <= saveBuild);
		}

		var arrAlloc = new IdAllocator(counters[1], existingArrIds);
		var tabAlloc = new IdAllocator(counters[2], existingTabIds);
		var strAlloc = new IdAllocator(counters[4], strgScan.ExistingStrIds);

		(uint NewCount, byte[] NewBytes) UpgradeFieldCells(uint cid, List<byte[]> oldCellList)
		{
			if (cid == 0)
			{
				var expectedOld = SavedGlobalCount();
				if (oldCellList.Count != expectedOld)
				{
					throw new InvalidDataException($"Globals count mismatch in save: got {oldCellList.Count}, expected {expectedOld}");
				}

				using var ms = new MemoryStream();
				foreach (var cell in oldCellList)
				{
					ms.Write(cell);
				}

				for (var i = expectedOld; i < targetObj.Vars.Count; i++)
				{
					ms.Write(SerializedCellHelper.InitCellBytes(targetObj.Vars[i], arrAlloc, tabAlloc));
				}

				return ((uint)targetObj.Vars.Count, ms.ToArray());
			}

			if (!oldCls.ContainsKey(cid))
			{
				throw new InvalidOperationException($"Unsupported class/prototype id {cid} (not in base KC class table)");
			}

			var chOld = SerializedCellHelper.GetClassChain(oldCls, cid);
			var chNew = SerializedCellHelper.GetClassChain(newCls, cid);
			if (chOld.Count != chNew.Count || !chOld.Select(static c => c.Id).SequenceEqual(chNew.Select(static c => c.Id)))
			{
				throw new InvalidOperationException($"Inheritance chain changed for class {cid}");
			}

			using var outMs = new MemoryStream();
			var idx = 0;
			var totalNew = 0u;
			for (var level = 0; level < chOld.Count; level++)
			{
				var oc = chOld[level];
				var nc = chNew[level];
				var oldN = SavedFieldCountForLevel(oc);
				var newN = nc.Fields.Count;
				if (newN < oldN)
				{
					throw new InvalidOperationException($"Class {oc.Id} lost fields ({oldN} -> {newN})");
				}

				for (var j = 0; j < oldN; j++)
				{
					outMs.Write(oldCellList[idx + j]);
				}

				idx += oldN;

				for (var j = oldN; j < newN; j++)
				{
					outMs.Write(SerializedCellHelper.InitCellBytes(nc.Fields[j], arrAlloc, tabAlloc));
				}

				totalNew += (uint)newN;
			}

			if (idx != oldCellList.Count)
			{
				throw new InvalidDataException($"Field count mismatch for class {cid}: save has {oldCellList.Count} fields, expected {idx}");
			}

			return (totalNew, outMs.ToArray());
		}

		// Rebuild OBJE (static class fields)
		log.WriteLine("[4/6] Validating & rebuilding OBJE (static class fields) and INST#2 (object instances) ...");
		var op = objePos + 4;
		var nStatOld = BigEndianBinary.ReadU32(data, op);
		op += 4;
		var statEntries = new List<(uint Cid, uint Nf, byte[] Cells)>(checked((int)nStatOld));
		var presentStatCids = new HashSet<uint>();
		uint? g2Tid = null;

		for (uint i = 0; i < nStatOld; i++)
		{
			var cid = BigEndianBinary.ReadU32(data, op);
			var nf = checked((int)BigEndianBinary.ReadU32(data, op + 4));
			op += 8;
			var (cellList, nextOp) = SerializedCellHelper.SplitSerializedCells(data, op, nf);
			op = nextOp;
			presentStatCids.Add(cid);
			if (cid == 0 && cellList.Count > 2 && cellList[2][0] == 9)
			{
				g2Tid = BigEndianBinary.ReadU32(cellList[2], 1);
			}

			var (newNf, newCells) = UpgradeFieldCells(cid, cellList);
			statEntries.Add((cid, newNf, newCells));
		}

		if (op != inst2Pos)
		{
			throw new InvalidDataException($"OBJE end 0x{op:x} != INST#2 0x{inst2Pos:x}");
		}

		// Insert any classes present in targetObj that were absent in this save
		var missingCids = newCls.Keys.Where(cid => !presentStatCids.Contains(cid)).OrderBy(static x => x).ToList();
		foreach (var cid in missingCids)
		{
			var chNew = SerializedCellHelper.GetClassChain(newCls, cid);
			var rows = chNew.SelectMany(static c => c.Fields).ToList();
			using var ms = new MemoryStream();
			foreach (var r in rows)
			{
				ms.Write(SerializedCellHelper.InitCellBytes(r, arrAlloc, tabAlloc));
			}

			var insIdx = 0;
			for (var idx = 0; idx < statEntries.Count; idx++)
			{
				if (statEntries[idx].Cid < cid)
				{
					insIdx = idx + 1;
				}
			}

			statEntries.Insert(insIdx, (cid, (uint)rows.Count, ms.ToArray()));
		}

		// Precompute which classes need instance field upgrades
		var cidsNeedingUpgrade = new HashSet<uint>();
		var expectedNfCache = new Dictionary<uint, int>();
		foreach (var cid in oldCls.Keys)
		{
			var chO = SerializedCellHelper.GetClassChain(oldCls, cid);
			var chN = SerializedCellHelper.GetClassChain(newCls, cid);
			var needsUpgrade = false;
			var expectedNf = 0;
			for (var i = 0; i < chO.Count; i++)
			{
				var oldN = SavedFieldCountForLevel(chO[i]);
				expectedNf += oldN;
				if (chN[i].Fields.Count != oldN)
				{
					needsUpgrade = true;
				}
			}

			expectedNfCache[cid] = expectedNf;
			if (needsUpgrade)
			{
				cidsNeedingUpgrade.Add(cid);
			}
		}

		// Walk / rebuild INST#2
		var ip = inst2Pos + 4;
		var nInst2 = BigEndianBinary.ReadU32(data, ip);
		if (nInst2 != nInst1)
		{
			throw new InvalidDataException($"INST count mismatch: {nInst1} vs {nInst2}");
		}

		ip += 4;

		using var inst2Stream = new MemoryStream();
		if (!checkOnly)
		{
			inst2Stream.Write("INST"u8);
			BigEndianBinary.AppendU32(inst2Stream, nInst2);
		}

		var upgradedInstances = 0;
		for (uint i = 0; i < nInst2; i++)
		{
			var oid = BigEndianBinary.ReadI32(data, ip);
			var cidSigned = BigEndianBinary.ReadI32(data, ip + 4);
			var nf = checked((int)BigEndianBinary.ReadU32(data, ip + 8));
			ip += 12;

			if (cidSigned < 0)
			{
				throw new InvalidOperationException(
					$"Instance {oid} uses negative prototype-class id {cidSigned}, which is not supported for field migration.");
			}

			var cid = (uint)cidSigned;
			if (cidsNeedingUpgrade.Contains(cid))
			{
				var (cellList, nextIp) = SerializedCellHelper.SplitSerializedCells(data, ip, nf);
				ip = nextIp;
				var (newNf, newCells) = UpgradeFieldCells(cid, cellList);
				if (!checkOnly)
				{
					BigEndianBinary.AppendI32(inst2Stream, oid);
					BigEndianBinary.AppendU32(inst2Stream, cid);
					BigEndianBinary.AppendU32(inst2Stream, newNf);
					inst2Stream.Write(newCells);
				}

				upgradedInstances++;
			}
			else
			{
				var expectedNf = expectedNfCache[cid];
				if (nf != expectedNf)
				{
					throw new InvalidDataException($"Instance {oid} (class {cid}) has {nf} fields, expected {expectedNf}");
				}

				var cellStart = ip;
				ip = SerializedCellHelper.SkipSerializedCells(data, ip, nf);
				if (!checkOnly)
				{
					BigEndianBinary.AppendI32(inst2Stream, oid);
					BigEndianBinary.AppendU32(inst2Stream, cid);
					BigEndianBinary.AppendU32(inst2Stream, (uint)nf);
					inst2Stream.Write(data, cellStart, ip - cellStart);
				}
			}
		}

		if (ip != taskPos)
		{
			throw new InvalidDataException($"INST#2 end 0x{ip:x} != TASK 0x{taskPos:x}");
		}

		log.WriteLine(
			$"      OBJE: {nStatOld} -> {statEntries.Count} classes; "
			+ $"INST#2: {upgradedInstances:N0}/{nInst2:N0} instances upgraded; "
			+ $"new empty containers: {arrAlloc.Allocated.Count} arrays, {tabAlloc.Allocated.Count} tables");

		if (checkOnly)
		{
			log.WriteLine("[CHECK] Savegame is 100% compatible and ready for conversion (dry-run, no file written).");
			return;
		}

		if (outPath is null)
		{
			throw new ArgumentNullException(nameof(outPath));
		}

		var taskOut = RemapTaskBuffer(data, layout, nTasks, pcMap, log);
		var text9500Patch = TextPage9500Patcher.PreparePatch(
			data, layout.Tabl2Pos, layout.ObjePos, g2Tid, layout.StrgScan.PathHints, strAlloc, edition);

		var outBytes = AssembleConvertedSave(
			data, layout, targetObj, arrAlloc, tabAlloc, strAlloc, statEntries, inst2Stream, taskOut, text9500Patch, log);

		log.WriteLine($"[6/6] Compressing & writing {outPath} ({outBytes.Length:N0} bytes uncompressed) ...");
		BigEndianBinary.WriteGzipAllBytes(outPath, outBytes);
		log.WriteLine($"      Wrote {new FileInfo(outPath).Length:N0} bytes.");

		VerifyConvertedSave(outPath, targetObj, log);
	}

	private static ConvertSaveLayout ParseConvertLayout(byte[] data, KcObj targetObj)
	{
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

		var hdrBuildPos = p;
		var saveBuild = BigEndianBinary.ReadU32(data, p);
		p += 16;

		if (saveBuild == targetObj.Build || targetObj.Ptch.Any(entry => entry.BuildId == saveBuild))
		{
			throw new InvalidOperationException(
				$"Savegame build {saveBuild} is already directly compatible with target x3rw build {targetObj.Build}!");
		}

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
		var tCnt = checked((int)BigEndianBinary.ReadU32(data, p));
		p += 4 + (tCnt * 20);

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
		var nlen = checked((int)BigEndianBinary.ReadU32(data, p));
		var sname = Encoding.ASCII.GetString(data, p + 4, nlen);
		p += 4 + nlen;
		var storBuildPos = p;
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
		var strgScan = TextPage9500Patcher.ScanStrgSection(data, strgPos);
		p = strgScan.EndPos;

		var arra1Pos = p;
		if (!BigEndianBinary.HasTag(data, p, "ARRA"u8))
		{
			throw new InvalidDataException("Missing ARRA#1 section.");
		}

		var nArr1 = BigEndianBinary.ReadU32(data, p + 4);
		p += 8;
		var existingArrIds = new HashSet<uint>(checked((int)nArr1));
		for (uint i = 0; i < nArr1; i++)
		{
			existingArrIds.Add(BigEndianBinary.ReadU32(data, p));
			p += 12;
		}

		var arra1End = p;

		var tabl1Pos = p;
		if (!BigEndianBinary.HasTag(data, p, "TABL"u8))
		{
			throw new InvalidDataException("Missing TABL#1 section.");
		}

		var nTab1 = BigEndianBinary.ReadU32(data, p + 4);
		p += 8;
		var existingTabIds = new HashSet<uint>(checked((int)nTab1));
		for (uint i = 0; i < nTab1; i++)
		{
			existingTabIds.Add(BigEndianBinary.ReadU32(data, p));
			p += 4;
		}

		var tabl1End = p;

		if (!BigEndianBinary.HasTag(data, p, "INST"u8))
		{
			throw new InvalidDataException("Missing INST#1 section.");
		}

		var nInst1 = BigEndianBinary.ReadU32(data, p + 4);
		p += 8 + (checked((int)nInst1) * 4);

		var arra2Pos = p;
		if (!BigEndianBinary.HasTag(data, arra2Pos, "ARRA"u8))
		{
			throw new InvalidDataException("Missing ARRA#2 section.");
		}

		var nArr2 = BigEndianBinary.ReadU32(data, arra2Pos + 4);
		if (nArr2 != nArr1)
		{
			throw new InvalidDataException($"ARRA count mismatch: {nArr1} vs {nArr2}");
		}

		var b3dPos = BigEndianBinary.IndexOf(data, "B3D "u8, arra2Pos);
		if (b3dPos == -1)
		{
			throw new InvalidDataException("Missing B3D section.");
		}

		var taskPos = BigEndianBinary.LastIndexOf(data, "TASK"u8, arra2Pos, b3dPos);
		var objePos = BigEndianBinary.LastIndexOf(data, "OBJE"u8, arra2Pos, taskPos);
		var inst2Pos = BigEndianBinary.IndexOf(data, "INST"u8, objePos, taskPos);
		var tabl2Pos = BigEndianBinary.LastIndexOf(data, "TABL"u8, arra2Pos, objePos);
		if (Math.Min(Math.Min(taskPos, objePos), Math.Min(inst2Pos, tabl2Pos)) <= arra2Pos)
		{
			throw new InvalidDataException("Unexpected STOR section ordering.");
		}

		var nTab2 = BigEndianBinary.ReadU32(data, tabl2Pos + 4);
		if (nTab2 != nTab1)
		{
			throw new InvalidDataException($"TABL count mismatch: {nTab1} vs {nTab2}");
		}

		return new ConvertSaveLayout(sname, saveBuild, hdrBuildPos, storBuildPos, countersPos, counters, strgPos, strgScan, arra1Pos, arra1End, nArr1, existingArrIds, tabl1Pos, tabl1End, nTab1, existingTabIds, nInst1, arra2Pos, nArr2, tabl2Pos, nTab2, objePos, inst2Pos, taskPos, b3dPos);
	}

	private static (Dictionary<uint, uint> PcMap, uint TaskCount) CollectAndVerifyTaskPcs(
		byte[] data,
		ConvertSaveLayout layout,
		KcObj baseObj,
		KcObj targetObj,
		ILogSink log)
	{
		log.WriteLine("[3/6] Collecting & verifying all suspended TASK PCs and stack return addresses ...");
		var tp = layout.TaskPos + 4;
		var nTasks = BigEndianBinary.ReadU32(data, tp);
		tp += 4;
		var taskPcsRaw = new HashSet<uint>();
		var retPcsRaw = new HashSet<uint>();
		var scanP = tp;
		for (uint i = 0; i < nTasks; i++)
		{
			var spNeg = BigEndianBinary.ReadI32(data, scanP + 12);
			var pc = BigEndianBinary.ReadU32(data, scanP + 16);
			scanP += 36;
			var ncells = spNeg < 0 ? -spNeg : 0;
			taskPcsRaw.Add(pc);
			var (rets, nextP) = SerializedCellHelper.ScanTaskStackRetPcs(data, scanP, ncells);
			scanP = nextP;
			foreach (var r in rets)
			{
				retPcsRaw.Add(r);
			}
		}

		if (scanP != layout.B3dPos)
		{
			throw new InvalidDataException($"TASK section end 0x{scanP:x} does not meet B3D at 0x{layout.B3dPos:x}");
		}

		var neededPcs = new HashSet<uint>(taskPcsRaw);
		neededPcs.UnionWith(retPcsRaw);
		var pcMap = PcRemapper.BuildPcMap(baseObj, targetObj, neededPcs, layout.SaveBuild);

		var mappedTaskPcs = new HashSet<uint>(taskPcsRaw.Select(pc => pcMap[pc]));
		var mappedRetPcs = new HashSet<uint>(retPcsRaw.Select(pc => pcMap[pc]));
		PcRemapper.VerifyTargetPcOpcodes(targetObj, mappedTaskPcs, mappedRetPcs);

		var nonzeroPcs = neededPcs.Count - (neededPcs.Contains(0u) ? 1 : 0);
		log.WriteLine(
			$"      Verified {nonzeroPcs}/{nonzeroPcs} unique non-zero PCs across {nTasks:N0} tasks (opcodes 0x82 / 0x84..0x88) -> 100% OK!");
		return (pcMap, nTasks);
	}

	private static byte[] RemapTaskBuffer(
		byte[] data,
		ConvertSaveLayout layout,
		uint nTasks,
		Dictionary<uint, uint> pcMap,
		ILogSink log)
	{
		log.WriteLine("[5/6] Remapping TASK PCs and stack return addresses ...");
		var taskLen = layout.B3dPos - layout.TaskPos;
		var taskOut = new byte[taskLen];
		Buffer.BlockCopy(data, layout.TaskPos, taskOut, 0, taskLen);
		var pRel = 8;
		var remappedTaskPcs = 0;
		var remappedRetPcs = 0;
		for (uint i = 0; i < nTasks; i++)
		{
			var spNeg = BigEndianBinary.ReadI32(taskOut, pRel + 12);
			var pc = BigEndianBinary.ReadU32(taskOut, pRel + 16);
			if (pc != 0)
			{
				BigEndianBinary.WriteU32(taskOut, pRel + 16, pcMap[pc]);
				remappedTaskPcs++;
			}

			pRel += 36;
			var ncells = spNeg < 0 ? -spNeg : 0;
			for (var c = 0; c < ncells; c++)
			{
				var tag = taskOut[pRel];
				if (tag == 3)
				{
					var oldRet = BigEndianBinary.ReadU32(taskOut, pRel + 1);
					if (oldRet != 0)
					{
						BigEndianBinary.WriteU32(taskOut, pRel + 1, pcMap[oldRet]);
						remappedRetPcs++;
					}

					pRel += 5;
				}
				else if (SerializedCellHelper.Is5ByteTag(tag))
				{
					pRel += 5;
				}
				else if (SerializedCellHelper.Is1ByteTag(tag))
				{
					pRel += 1;
				}
				else
				{
					throw new InvalidDataException($"Unknown serialized KC stack cell tag 0x{tag:x2}");
				}
			}
		}

		if (pRel != taskOut.Length)
		{
			throw new InvalidOperationException("Internal error: TASK buffer length mismatch");
		}

		log.WriteLine($"      Remapped {remappedTaskPcs:N0} task PCs and {remappedRetPcs:N0} stack return addresses.");
		return taskOut;
	}

	private static byte[] AssembleConvertedSave(
		byte[] data,
		ConvertSaveLayout layout,
		KcObj targetObj,
		IdAllocator arrAlloc,
		IdAllocator tabAlloc,
		IdAllocator strAlloc,
		List<(uint Cid, uint Nf, byte[] Cells)> statEntries,
		MemoryStream inst2Stream,
		byte[] taskOut,
		TextPage9500Patch? text9500Patch,
		ILogSink log)
	{
		using var fullOut = new MemoryStream(data.Length + 65536);

		var prefix = new byte[layout.Arra1Pos];
		Buffer.BlockCopy(data, 0, prefix, 0, layout.Arra1Pos);
		BigEndianBinary.WriteU32(prefix, layout.HdrBuildPos, targetObj.Build);
		BigEndianBinary.WriteU32(prefix, layout.StorBuildPos, targetObj.Build);
		layout.Counters[1] = arrAlloc.NextId;
		layout.Counters[2] = tabAlloc.NextId;
		if (text9500Patch is not null)
		{
			layout.Counters[4] = strAlloc.NextId;
			BigEndianBinary.WriteU32(prefix, layout.StrgPos + 4, layout.StrgScan.Count + 1u);
			log.WriteLine(
				$"      Registered x3rw text file 9500 -> '{text9500Patch.TextPath}' (str_id={text9500Patch.NewStringId}) in gLoadedTextPages (g[2]).");
		}

		for (var i = 0; i < 5; i++)
		{
			BigEndianBinary.WriteU32(prefix, layout.CountersPos + (i * 4), layout.Counters[i]);
		}

		fullOut.Write(prefix);
		if (text9500Patch is not null)
		{
			fullOut.Write(text9500Patch.NewStrgRecord);
		}

		fullOut.Write("ARRA"u8);
		BigEndianBinary.AppendU32(fullOut, layout.NArr1 + (uint)arrAlloc.Allocated.Count);
		fullOut.Write(data, layout.Arra1Pos + 8, layout.Arra1End - (layout.Arra1Pos + 8));
		foreach (var aid in arrAlloc.Allocated)
		{
			BigEndianBinary.AppendU32(fullOut, aid);
			BigEndianBinary.AppendU32(fullOut, 0u);
			BigEndianBinary.AppendU32(fullOut, 0u);
		}

		fullOut.Write("TABL"u8);
		BigEndianBinary.AppendU32(fullOut, layout.NTab1 + (uint)tabAlloc.Allocated.Count);
		fullOut.Write(data, layout.Tabl1Pos + 8, layout.Tabl1End - (layout.Tabl1Pos + 8));
		foreach (var tid in tabAlloc.Allocated)
		{
			BigEndianBinary.AppendU32(fullOut, tid);
		}

		fullOut.Write(data, layout.Tabl1End, layout.Arra2Pos - layout.Tabl1End);

		fullOut.Write("ARRA"u8);
		BigEndianBinary.AppendU32(fullOut, layout.NArr2 + (uint)arrAlloc.Allocated.Count);
		fullOut.Write(data, layout.Arra2Pos + 8, layout.Tabl2Pos - (layout.Arra2Pos + 8));
		foreach (var aid in arrAlloc.Allocated)
		{
			BigEndianBinary.AppendU32(fullOut, aid);
		}

		fullOut.Write("TABL"u8);
		BigEndianBinary.AppendU32(fullOut, layout.NTab2 + (uint)tabAlloc.Allocated.Count);
		if (text9500Patch is not null)
		{
			fullOut.Write(data, layout.Tabl2Pos + 8, text9500Patch.RecordStart - (layout.Tabl2Pos + 8));
			fullOut.Write(text9500Patch.NewG2Record);
			fullOut.Write(data, text9500Patch.RecordEnd, layout.ObjePos - text9500Patch.RecordEnd);
		}
		else
		{
			fullOut.Write(data, layout.Tabl2Pos + 8, layout.ObjePos - (layout.Tabl2Pos + 8));
		}

		foreach (var tid in tabAlloc.Allocated)
		{
			BigEndianBinary.AppendU32(fullOut, tid);
			BigEndianBinary.AppendU32(fullOut, 1u);
			BigEndianBinary.AppendU32(fullOut, 0u);
		}

		fullOut.Write("OBJE"u8);
		BigEndianBinary.AppendU32(fullOut, (uint)statEntries.Count);
		foreach (var (cid, nf, cells) in statEntries)
		{
			BigEndianBinary.AppendU32(fullOut, cid);
			BigEndianBinary.AppendU32(fullOut, nf);
			fullOut.Write(cells);
		}

		inst2Stream.WriteTo(fullOut);
		fullOut.Write(taskOut);
		fullOut.Write(data, layout.B3dPos, data.Length - layout.B3dPos);
		return fullOut.ToArray();
	}

	private static void AssertTrue(bool condition, string message)
	{
		if (!condition)
		{
			throw new InvalidDataException($"Verification failed: {message}");
		}
	}

	private sealed record ConvertSaveLayout(
		string StoreName,
		uint SaveBuild,
		int HdrBuildPos,
		int StorBuildPos,
		int CountersPos,
		uint[] Counters,
		int StrgPos,
		StrgScanResult StrgScan,
		int Arra1Pos,
		int Arra1End,
		uint NArr1,
		HashSet<uint> ExistingArrIds,
		int Tabl1Pos,
		int Tabl1End,
		uint NTab1,
		HashSet<uint> ExistingTabIds,
		uint NInst1,
		int Arra2Pos,
		uint NArr2,
		int Tabl2Pos,
		uint NTab2,
		int ObjePos,
		int Inst2Pos,
		int TaskPos,
		int B3dPos);
}