using System;
using System.Collections.Generic;
using System.Linq;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Remapping;

public readonly record struct MethodKey(uint ClassId, string Name) : IComparable<MethodKey>
{
	public int CompareTo(MethodKey other)
	{
		var cmp = this.ClassId.CompareTo(other.ClassId);
		return cmp != 0 ? cmp : string.Compare(this.Name, other.Name, StringComparison.Ordinal);
	}
}

public readonly record struct MethodFrame(int Start, int End, uint FrameLocals, uint Argc);

public sealed class InsnKey : IEquatable<InsnKey>
{
	private readonly byte op;
	private readonly byte kind; // 0=none, 1=int, 2=uint, 3=double, 4=string, 5=method, 6=sw78, 7=sw79
	private readonly long intVal;
	private readonly ulong ulongVal;
	private readonly string? strVal;
	private readonly MethodKey? methodVal;
	private readonly int[]? sw79Ints;
	private readonly string[]? sw79Strs;
	private readonly int hashCode;

	public InsnKey(
		byte op,
		byte kind,
		long intVal = 0,
		ulong ulongVal = 0,
		string? strVal = null,
		MethodKey? methodVal = null,
		int[]? sw79Ints = null,
		string[]? sw79Strs = null)
	{
		this.op = op;
		this.kind = kind;
		this.intVal = intVal;
		this.ulongVal = ulongVal;
		this.strVal = strVal;
		this.methodVal = methodVal;
		this.sw79Ints = sw79Ints;
		this.sw79Strs = sw79Strs;

		var hc = new HashCode();
		hc.Add(op);
		hc.Add(kind);
		hc.Add(intVal);
		hc.Add(ulongVal);
		hc.Add(strVal, StringComparer.Ordinal);
		hc.Add(methodVal);
		if (sw79Ints is not null)
		{
			foreach (var x in sw79Ints)
			{
				hc.Add(x);
			}
		}
		if (sw79Strs is not null)
		{
			foreach (var s in sw79Strs)
			{
				hc.Add(s, StringComparer.Ordinal);
			}
		}
		this.hashCode = hc.ToHashCode();
	}

	public bool Equals(InsnKey? other)
	{
		if (other is null)
		{
			return false;
		}
		if (ReferenceEquals(this, other))
		{
			return true;
		}
		if (this.hashCode != other.hashCode
			|| this.op != other.op
			|| this.kind != other.kind
			|| this.intVal != other.intVal
			|| this.ulongVal != other.ulongVal
			|| !string.Equals(this.strVal, other.strVal, StringComparison.Ordinal)
			|| this.methodVal != other.methodVal)
		{
			return false;
		}

		if (this.sw79Ints is not null || other.sw79Ints is not null)
		{
			if (this.sw79Ints is null || other.sw79Ints is null || !this.sw79Ints.AsSpan().SequenceEqual(other.sw79Ints))
			{
				return false;
			}
		}

		if (this.sw79Strs is not null || other.sw79Strs is not null)
		{
			if (this.sw79Strs is null || other.sw79Strs is null || this.sw79Strs.Length != other.sw79Strs.Length)
			{
				return false;
			}
			for (var i = 0; i < this.sw79Strs.Length; i++)
			{
				if (!string.Equals(this.sw79Strs[i], other.sw79Strs[i], StringComparison.Ordinal))
				{
					return false;
				}
			}
		}

		return true;
	}

	public override bool Equals(object? obj) => obj is InsnKey other && this.Equals(other);

	public override int GetHashCode() => this.hashCode;
}

public static class PcRemapper
{
	public static Dictionary<MethodKey, (int Start, int End)> MethodSpans(KcObj obj)
	{
		var rows = new List<(int Entry, uint Cid, KcRow4 Row)>(obj.Symb.Count + obj.Classes.Sum(static c => c.Methods.Count));
		foreach (var r in obj.Symb)
		{
			rows.Add((checked((int)r.A), 0u, r));
		}
		foreach (var c in obj.Classes)
		{
			foreach (var r in c.Methods)
			{
				rows.Add((checked((int)r.A), c.Id, r));
			}
		}

		rows.Sort(static (l, r) =>
		{
			var cmp = l.Entry.CompareTo(r.Entry);
			if (cmp != 0)
			{
				return cmp;
			}
			cmp = l.Cid.CompareTo(r.Cid);
			if (cmp != 0)
			{
				return cmp;
			}
			return l.Row.B.CompareTo(r.Row.B);
		});

		var spans = new Dictionary<MethodKey, (int, int)>(rows.Count);
		for (var idx = 0; idx < rows.Count; idx++)
		{
			var (entry, cid, row) = rows[idx];
			var end = idx + 1 < rows.Count ? rows[idx + 1].Entry : obj.Code.Length;
			spans[new MethodKey(cid, obj.GetString(row.B))] = (entry, end);
		}

		return spans;
	}

	public static List<MethodFrame> MethodFrames(KcObj obj)
	{
		var rows = new List<KcRow4>(obj.Symb.Count + obj.Classes.Sum(static c => c.Methods.Count));
		rows.AddRange(obj.Symb);
		foreach (var c in obj.Classes)
		{
			rows.AddRange(c.Methods);
		}

		rows.Sort(static (l, r) =>
		{
			var cmp = l.A.CompareTo(r.A);
			if (cmp != 0)
			{
				return cmp;
			}
			cmp = l.B.CompareTo(r.B);
			if (cmp != 0)
			{
				return cmp;
			}
			cmp = l.C.CompareTo(r.C);
			return cmp != 0 ? cmp : l.D.CompareTo(r.D);
		});

		var frames = new List<MethodFrame>(rows.Count);
		for (var i = 0; i < rows.Count; i++)
		{
			var r = rows[i];
			var end = i + 1 < rows.Count ? checked((int)rows[i + 1].A) : obj.Code.Length;
			frames.Add(new MethodFrame(checked((int)r.A), end, r.C, r.D));
		}

		return frames;
	}

	public static (uint FrameLocals, uint Argc)? FrameAt(IReadOnlyList<MethodFrame> frames, int pc)
	{
		var lo = 0;
		var hi = frames.Count;
		while (lo < hi)
		{
			var mid = lo + ((hi - lo) / 2);
			if (frames[mid].Start <= pc)
			{
				lo = mid + 1;
			}
			else
			{
				hi = mid;
			}
		}

		return lo > 0 ? (frames[lo - 1].FrameLocals, frames[lo - 1].Argc) : null;
	}

	public static List<(int Pc, InsnKey Key)> InsnKeys(
		KcObj obj,
		int entry,
		int end,
		IReadOnlyDictionary<uint, MethodKey> names)
	{
		var insns = KcBytecodeDecoder.WalkCode(obj.Code, entry, end);
		var keys = new List<(int, InsnKey)>(insns.Count);
		foreach (var ins in insns)
		{
			var fmt = KcBytecodeDecoder.GetOperandFormat(ins.Op);
			InsnKey key;
			if (fmt == OperandFormat.JumpTarget)
			{
				key = new InsnKey(ins.Op, 0);
			}
			else if (fmt == OperandFormat.CallTarget)
			{
				key = names.TryGetValue(ins.UIntArg, out var mk)
					? new InsnKey(ins.Op, 5, methodVal: mk)
					: new InsnKey(ins.Op, 0);
			}
			else if (fmt is OperandFormat.StringOffset or OperandFormat.NativeName)
			{
				key = new InsnKey(ins.Op, 4, strVal: obj.GetString(ins.UIntArg));
			}
			else if (ins.Op == 0x78 && ins.Switch78 is not null)
			{
				key = new InsnKey(ins.Op, 6, intVal: ins.Switch78.BaseValue, ulongVal: (ulong)ins.Switch78.Targets.Count);
			}
			else if (ins.Op == 0x79 && ins.Switch79 is not null)
			{
				var intArr = new int[ins.Switch79.IntCases.Count];
				for (var i = 0; i < intArr.Length; i++)
				{
					intArr[i] = ins.Switch79.IntCases[i].Key;
				}
				var strArr = new string[ins.Switch79.StringCases.Count];
				for (var i = 0; i < strArr.Length; i++)
				{
					strArr[i] = obj.GetString(ins.Switch79.StringCases[i].KeyOffset);
				}
				key = new InsnKey(ins.Op, 7, sw79Ints: intArr, sw79Strs: strArr);
			}
			else if (fmt == OperandFormat.DoubleRaw)
			{
				key = new InsnKey(ins.Op, 3, ulongVal: ins.RawDoubleArg);
			}
			else if (fmt is OperandFormat.SignedByte or OperandFormat.SignedShort or OperandFormat.UnsignedShort or OperandFormat.SignedInt)
			{
				key = new InsnKey(ins.Op, 1, intVal: ins.IntArg);
			}
			else
			{
				key = new InsnKey(ins.Op, 0);
			}

			keys.Add((ins.Pc, key));
		}

		return keys;
	}

	public static List<(int Start, int? Delta)> NormalizeSegs(IEnumerable<(int Start, int? Delta)> segs)
	{
		var dict = new SortedDictionary<int, int?>();
		foreach (var (start, delta) in segs)
		{
			dict[start] = delta;
		}

		var result = new List<(int Start, int? Delta)>(dict.Count);
		foreach (var kv in dict)
		{
			if (result.Count > 0 && result[^1].Delta == kv.Value)
			{
				continue;
			}
			result.Add((kv.Key, kv.Value));
		}

		return result;
	}

	public static int? LookupSeg(IReadOnlyList<(int Start, int? Delta)> segs, int pc)
	{
		var lo = 0;
		var hi = segs.Count;
		while (lo < hi)
		{
			var mid = lo + ((hi - lo) / 2);
			if (segs[mid].Start <= pc)
			{
				lo = mid + 1;
			}
			else
			{
				hi = mid;
			}
		}

		return lo > 0 ? segs[lo - 1].Delta : 0;
	}

	public static uint? ApplyPtchPairs(IReadOnlyList<(uint OldPc, uint NewPc)> pairs, uint pc)
	{
		if (pc == 0)
		{
			return 0u;
		}

		var lo = 0;
		var hi = pairs.Count;
		while (lo < hi)
		{
			var mid = lo + ((hi - lo) / 2);
			if (pairs[mid].OldPc <= pc)
			{
				lo = mid + 1;
			}
			else
			{
				hi = mid;
			}
		}

		if (lo == 0)
		{
			return pc;
		}

		var (oldStart, newStart) = pairs[lo - 1];
		if (newStart == 0)
		{
			return null;
		}

		return checked((uint)((long)pc + ((long)newStart - (long)oldStart)));
	}

	public static Dictionary<uint, uint> BuildPcMap(
		KcObj baseObj,
		KcObj targetObj,
		IReadOnlySet<uint> rawSavePcs,
		uint saveBuild)
	{
		var (stage1, basePcs) = MapStage1ViaPtch(baseObj, rawSavePcs, saveBuild);

		var bs = MethodSpans(baseObj);
		var ns = MethodSpans(targetObj);
		var bnames = bs.ToDictionary(static kv => (uint)kv.Value.Start, static kv => kv.Key);
		var nnames = ns.ToDictionary(static kv => (uint)kv.Value.Start, static kv => kv.Key);
		var usedMethods = GroupBasePcsByMethod(bs, basePcs);
		var bfr = MethodFrames(baseObj);
		var nfr = MethodFrames(targetObj);

		var stage2 = new Dictionary<uint, uint> { [0u] = 0u };
		var errors = new List<string>();

		foreach (var (key, mPcs) in usedMethods)
		{
			if (!ns.TryGetValue(key, out var nSpan))
			{
				errors.Add($"Method {key.ClassId}::{key.Name} was removed in target object");
				continue;
			}

			var (be, bend) = bs[key];
			var (ne, nend) = nSpan;
			var fb = FrameAt(bfr, be);
			var fn = FrameAt(nfr, ne);
			if (fb != fn)
			{
				errors.Add(
					$"Method {key.ClassId}::{key.Name} changed stack frame/params ({fb} -> {fn}); "
					+ "savegame has a task suspended inside it (close menus / fly to space and re-save in stock game)");
				continue;
			}

			var a = InsnKeys(baseObj, be, bend, bnames);
			var b = InsnKeys(targetObj, ne, nend, nnames);
			var ak = a.Select(static x => x.Key).ToList();
			var bk = b.Select(static x => x.Key).ToList();

			if (ak.Count == bk.Count && ak.SequenceEqual(bk))
			{
				var delta = ne - be;
				foreach (var bpc in mPcs)
				{
					stage2[(uint)bpc] = checked((uint)(bpc + delta));
				}
				continue;
			}

			var bInsns = KcBytecodeDecoder.WalkCode(baseObj.Code, be, bend);
			var nInsns = KcBytecodeDecoder.WalkCode(targetObj.Code, ne, nend);

			if (a.Count <= 2000 && b.Count <= 2000)
			{
				RemapMethodWithSequenceMatcher(
					key, mPcs, be, bend, a, b, ak, bk, bInsns, nInsns, baseObj, targetObj, bnames, nnames, stage2, errors);
			}
			else
			{
				RemapLargeMethodWithContextWindow(
					key, mPcs, ak, bk, bInsns, nInsns, baseObj, targetObj, bnames, nnames, stage2, errors);
			}
		}

		if (errors.Count > 0)
		{
			throw new InvalidOperationException("Incompatible suspended task PCs found:\n  - " + string.Join("\n  - ", errors));
		}

		var result = new Dictionary<uint, uint>(stage1.Count);
		foreach (var (rawPc, bpc) in stage1)
		{
			result[rawPc] = stage2[bpc];
		}

		return result;
	}

	private static (Dictionary<uint, uint> Stage1, SortedSet<uint> BasePcs) MapStage1ViaPtch(
		KcObj baseObj,
		IReadOnlySet<uint> rawSavePcs,
		uint saveBuild)
	{
		IReadOnlyList<(uint OldPc, uint NewPc)>? ptchPairs = null;
		if (saveBuild != baseObj.Build)
		{
			foreach (var entry in baseObj.Ptch)
			{
				if (entry.BuildId == saveBuild)
				{
					ptchPairs = entry.Pairs;
					break;
				}
			}

			if (ptchPairs is null)
			{
				throw new InvalidOperationException(
					$"Savegame build {saveBuild} (0x{saveBuild:x8}) is neither base build {baseObj.Build} nor present in base object's PTCH table.");
			}
		}

		var stage1 = new Dictionary<uint, uint> { [0u] = 0u };
		var basePcs = new SortedSet<uint>();
		foreach (var rawPc in rawSavePcs.OrderBy(static x => x))
		{
			if (rawPc == 0)
			{
				continue;
			}

			uint bpc;
			if (ptchPairs is null)
			{
				bpc = rawPc;
			}
			else
			{
				var mapped = ApplyPtchPairs(ptchPairs, rawPc);
				if (mapped is null)
				{
					throw new InvalidOperationException(
						$"PC 0x{rawPc:x6} from older build {saveBuild} is marked gone in stock PTCH table.");
				}
				bpc = mapped.Value;
			}

			stage1[rawPc] = bpc;
			basePcs.Add(bpc);
		}

		return (stage1, basePcs);
	}

	private static SortedDictionary<MethodKey, List<int>> GroupBasePcsByMethod(
		Dictionary<MethodKey, (int Start, int End)> bs,
		SortedSet<uint> basePcs)
	{
		var spans = bs.Select(static kv => (kv.Value.Start, kv.Value.End, kv.Key))
			.OrderBy(static s => s.Start)
			.ThenBy(static s => s.End)
			.ThenBy(static s => s.Key)
			.ToList();
		var starts = spans.Select(static s => s.Start).ToList();

		var usedMethods = new SortedDictionary<MethodKey, List<int>>();
		foreach (var bpcU in basePcs)
		{
			var bpc = checked((int)bpcU);
			var idx = UpperBound(starts, bpc) - 1;
			if (idx < 0 || bpc > spans[idx].End)
			{
				throw new InvalidOperationException($"Base PC 0x{bpc:x6} lies outside all methods in base x3story.obj");
			}

			var mkey = spans[idx].Key;
			if (!usedMethods.TryGetValue(mkey, out var list))
			{
				list = [];
				usedMethods[mkey] = list;
			}
			list.Add(bpc);
		}

		return usedMethods;
	}

	private static void RemapMethodWithSequenceMatcher(
		MethodKey key,
		List<int> mPcs,
		int be,
		int bend,
		List<(int Pc, InsnKey Key)> a,
		List<(int Pc, InsnKey Key)> b,
		List<InsnKey> ak,
		List<InsnKey> bk,
		List<KcInstruction> bInsns,
		List<KcInstruction> nInsns,
		KcObj baseObj,
		KcObj targetObj,
		Dictionary<uint, MethodKey> bnames,
		Dictionary<uint, MethodKey> nnames,
		Dictionary<uint, uint> stage2,
		List<string> errors)
	{
		var bByEnd = bInsns.ToDictionary(static i => i.End);
		var nByEnd = nInsns.ToDictionary(static i => i.End);
		var blocks = new SequenceMatcher<InsnKey>(ak, bk).GetMatchingBlocks().Where(static blk => blk.Size > 0).ToList();

		var rawSegs = new List<(int Start, int? Delta)> { (be, null) };
		foreach (var blk in blocks)
		{
			var d = b[blk.B].Pc - a[blk.A].Pc;
			if (blk.A == 0)
			{
				rawSegs.Add((a[0].Pc, d));
			}
			rawSegs.Add((a[blk.A].Pc + 1, d));
			var after = blk.A + blk.Size < a.Count ? a[blk.A + blk.Size].Pc : bend;
			rawSegs.Add((after, d));
			rawSegs.Add((after + 1, null));
		}

		var segs = NormalizeSegs(rawSegs);
		foreach (var bpc in mPcs)
		{
			bByEnd.TryGetValue(bpc, out var bi);
			var d = LookupSeg(segs, bpc);
			if (d is null)
			{
				errors.Add($"Method {key.ClassId}::{key.Name} pc=0x{bpc:x6}: instruction deleted or rewritten");
				continue;
			}

			var npc = bpc + d.Value;
			nByEnd.TryGetValue(npc, out var ni);
			var bcall = DescribeCall(bi, baseObj, bnames);
			var ncall = DescribeCall(ni, targetObj, nnames);
			if (!string.Equals(bcall, ncall, StringComparison.Ordinal))
			{
				errors.Add($"Method {key.ClassId}::{key.Name} pc=0x{bpc:x6}: call mismatch {bcall} -> {ncall}");
				continue;
			}

			stage2[(uint)bpc] = checked((uint)npc);
		}
	}

	private static void RemapLargeMethodWithContextWindow(
		MethodKey key,
		List<int> mPcs,
		List<InsnKey> ak,
		List<InsnKey> bk,
		List<KcInstruction> bInsns,
		List<KcInstruction> nInsns,
		KcObj baseObj,
		KcObj targetObj,
		Dictionary<uint, MethodKey> bnames,
		Dictionary<uint, MethodKey> nnames,
		Dictionary<uint, uint> stage2,
		List<string> errors)
	{
		var aEndToIdx = new Dictionary<int, int>(bInsns.Count);
		for (var idx = 0; idx < bInsns.Count; idx++)
		{
			aEndToIdx[bInsns[idx].End] = idx;
		}

		var windows = new[] { 10, 7, 5, 3 };
		foreach (var bpc in mPcs)
		{
			if (!aEndToIdx.TryGetValue(bpc, out var idx))
			{
				errors.Add($"Method {key.ClassId}::{key.Name} pc=0x{bpc:x6}: not at instruction boundary");
				continue;
			}

			int? matchedJ = null;
			foreach (var window in windows)
			{
				var lo = Math.Max(0, idx - window);
				var hi = Math.Min(ak.Count, idx + window + 1);
				var patLen = hi - lo;
				var rel = idx - lo;
				var hits = new List<int>();
				for (var j = 0; j <= bk.Count - patLen; j++)
				{
					var match = true;
					for (var k = 0; k < patLen; k++)
					{
						if (!bk[j + k].Equals(ak[lo + k]))
						{
							match = false;
							break;
						}
					}
					if (match)
					{
						hits.Add(j + rel);
						if (hits.Count > 1)
						{
							break;
						}
					}
				}

				if (hits.Count == 1)
				{
					matchedJ = hits[0];
					break;
				}
			}

			if (matchedJ is null)
			{
				errors.Add($"Method {key.ClassId}::{key.Name} pc=0x{bpc:x6}: ambiguous or missing match");
				continue;
			}

			var bi = bInsns[idx];
			var ni = nInsns[matchedJ.Value];
			var bcall = DescribeCall(bi, baseObj, bnames);
			var ncall = DescribeCall(ni, targetObj, nnames);
			if (!string.Equals(bcall, ncall, StringComparison.Ordinal))
			{
				errors.Add($"Method {key.ClassId}::{key.Name} pc=0x{bpc:x6}: call mismatch {bcall} -> {ncall}");
				continue;
			}

			stage2[(uint)bpc] = checked((uint)ni.End);
		}
	}

	private static string DescribeCall(KcInstruction? ins, KcObj obj, IReadOnlyDictionary<uint, MethodKey> names)
	{
		if (ins is null)
		{
			return "<none>";
		}

		if (ins.Op is 0x82 or 0x85 or 0x87)
		{
			return $"{ins.Op:x2}:str:{obj.GetString(ins.UIntArg)}";
		}

		return names.TryGetValue(ins.UIntArg, out var mk)
			? $"{ins.Op:x2}:m:{mk.ClassId}:{mk.Name}"
			: $"{ins.Op:x2}:u:{ins.UIntArg}";
	}

	private static int UpperBound(IReadOnlyList<int> list, int value)
	{
		var lo = 0;
		var hi = list.Count;
		while (lo < hi)
		{
			var mid = lo + ((hi - lo) / 2);
			if (list[mid] <= value)
			{
				lo = mid + 1;
			}
			else
			{
				hi = mid;
			}
		}
		return lo;
	}

	/// <summary>
	/// Enforce exact engine invariants from FUN_1401ed680 (X3FL_x3.exe LoadTasks):
	/// - every non-zero task PC must immediately follow a 5-byte native (0x82) instruction;
	/// - every non-zero stack return address (tag 3) must immediately follow a 5-byte call (0x84..0x88).
	/// </summary>
	public static void VerifyTargetPcOpcodes(KcObj targetObj, IReadOnlySet<uint> taskPcs, IReadOnlySet<uint> retPcs)
	{
		var code = targetObj.Code;
		foreach (var pcU in taskPcs.OrderBy(static x => x))
		{
			if (pcU == 0)
			{
				continue;
			}

			var pc = checked((int)pcU);
			if (pc < 5 || pc > code.Length || code[pc - 5] != 0x82)
			{
				var op = pc >= 5 && pc <= code.Length ? code[pc - 5] : -1;
				throw new InvalidOperationException(
					$"Engine invariant failed: remapped task PC 0x{pc:x6} does not follow native (0x82), got 0x{op:x2}");
			}
		}

		foreach (var pcU in retPcs.OrderBy(static x => x))
		{
			if (pcU == 0)
			{
				continue;
			}

			var pc = checked((int)pcU);
			if (pc < 5 || pc > code.Length || code[pc - 5] < 0x84 || code[pc - 5] > 0x88)
			{
				var op = pc >= 5 && pc <= code.Length ? code[pc - 5] : -1;
				throw new InvalidOperationException(
					$"Engine invariant failed: remapped return PC 0x{pc:x6} does not follow call (0x84..0x88), got 0x{op:x2}");
			}
		}
	}
}
