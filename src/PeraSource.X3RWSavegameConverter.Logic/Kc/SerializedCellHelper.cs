using System;
using System.Collections.Generic;
using System.IO;
using PeraSource.X3RW.SavegameConverter.Common.Models;
using PeraSource.X3RWSavegameConverter.Logic.Binary;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public sealed class IdAllocator
{
	private readonly HashSet<uint> existing;
	private readonly List<uint> allocated = [];

	public uint NextId { get; private set; }
	public IReadOnlyList<uint> Allocated => this.allocated;

	public IdAllocator(uint startId, HashSet<uint> existing)
	{
		this.NextId = startId > 0 ? startId : 1u;
		this.existing = existing;
	}

	public uint Alloc()
	{
		while (this.NextId == 0 || this.existing.Contains(this.NextId))
		{
			this.NextId = (this.NextId + 1u) & 0x7FFFFFFFu;
			if (this.NextId == 0)
			{
				this.NextId = 1u;
			}
		}

		var val = this.NextId;
		this.existing.Add(val);
		this.allocated.Add(val);
		this.NextId = (this.NextId + 1u) & 0x7FFFFFFFu;
		if (this.NextId == 0)
		{
			this.NextId = 1u;
		}

		return val;
	}
}

public static class SerializedCellHelper
{
	// Verified directly against FUN_1401ec5b0 (X3FL_x3.exe) and stock LoadVmState (X3FL.exe):
	// tags 0 (empty) and 4 carry NO 4-byte payload (1 byte total on disk);
	// tags 1, 2, 3, 8, 9, 10, 11, 13, 14, 15 carry a 4-byte big-endian payload (5 bytes total).
	public static bool Is1ByteTag(byte tag) => tag is 0 or 4;

	public static bool Is5ByteTag(byte tag) => tag is 1 or 2 or 3 or 8 or 9 or 10 or 11 or 13 or 14 or 15;

	public static (List<byte[]> Cells, int NextPos) SplitSerializedCells(ReadOnlySpan<byte> data, int start, int count)
	{
		var cells = new List<byte[]>(count);
		var p = start;
		for (var i = 0; i < count; i++)
		{
			var tag = data[p];
			if (Is5ByteTag(tag))
			{
				cells.Add(data.Slice(p, 5).ToArray());
				p += 5;
			}
			else if (Is1ByteTag(tag))
			{
				cells.Add([tag]);
				p += 1;
			}
			else
			{
				throw new InvalidDataException($"Unknown serialized KC cell tag 0x{tag:x2} at offset 0x{p:x}");
			}
		}

		return (cells, p);
	}

	public static int SkipSerializedCells(ReadOnlySpan<byte> data, int start, int count)
	{
		var p = start;
		for (var i = 0; i < count; i++)
		{
			var tag = data[p];
			if (Is5ByteTag(tag))
			{
				p += 5;
			}
			else if (Is1ByteTag(tag))
			{
				p += 1;
			}
			else
			{
				throw new InvalidDataException($"Unknown serialized KC cell tag 0x{tag:x2} at offset 0x{p:x}");
			}
		}

		return p;
	}

	public static (List<uint> ReturnPcs, int NextPos) ScanTaskStackRetPcs(ReadOnlySpan<byte> data, int start, int count)
	{
		var rets = new List<uint>();
		var p = start;
		for (var i = 0; i < count; i++)
		{
			var tag = data[p];
			if (tag == 3)
			{
				rets.Add(BigEndianBinary.ReadU32(data, p + 1));
				p += 5;
			}
			else if (Is5ByteTag(tag))
			{
				p += 5;
			}
			else if (Is1ByteTag(tag))
			{
				p += 1;
			}
			else
			{
				throw new InvalidDataException($"Unknown serialized KC stack cell tag 0x{tag:x2} at offset 0x{p:x}");
			}
		}

		return (rets, p);
	}

	public static List<KcClass> GetClassChain(IReadOnlyDictionary<uint, KcClass> clsMap, uint cid)
	{
		var chain = new List<KcClass>();
		var seen = new HashSet<uint>();
		var curId = cid;
		while (clsMap.TryGetValue(curId, out var cur) && seen.Add(cur.Id))
		{
			chain.Add(cur);
			curId = cur.Parent;
		}

		chain.Reverse(); // root -> leaf
		return chain;
	}

	public static byte[] InitCellBytes(KcRow4 fieldRow, IdAllocator arrAlloc, IdAllocator tabAlloc)
	{
		var val = fieldRow.B;
		var ftype = fieldRow.C;
		var cell = new byte[5];
		switch (ftype)
		{
			case 0:
				cell[0] = 1;
				BigEndianBinary.WriteU32(cell, 1, 0u);
				return cell;
			case 1:
				cell[0] = 1;
				BigEndianBinary.WriteU32(cell, 1, val);
				return cell;
			case 2:
				cell[0] = 2;
				BigEndianBinary.WriteU32(cell, 1, val);
				return cell;
			case 8:
				cell[0] = 8;
				BigEndianBinary.WriteU32(cell, 1, arrAlloc.Alloc());
				return cell;
			case 9:
				cell[0] = 9;
				BigEndianBinary.WriteU32(cell, 1, tabAlloc.Alloc());
				return cell;
			default:
				throw new InvalidOperationException($"Unsupported KC field initializer type={ftype} row=({fieldRow.A}, {fieldRow.B}, {fieldRow.C}, {fieldRow.D})");
		}
	}

	public static string SanitizeX3DisplayText(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}

		var sb = new System.Text.StringBuilder(text.Length);
		for (var i = 0; i < text.Length; i++)
		{
			var ch = text[i];
			// X3 inline color escape codes in save headers: 0x03 or 0x1B followed by a 1-char color code (e.g. \x03B, \x03R, \x03X)
			if ((ch == '\x03' || ch == '\x1B') && i + 1 < text.Length)
			{
				i++;
				continue;
			}

			if (char.IsControl(ch))
			{
				continue;
			}

			sb.Append(ch);
		}

		return sb.ToString().Trim();
	}

	public static SaveHeaderInfo ReadSaveHeaderInfo(string savePath)
	{
		var head = BigEndianBinary.ReadGzipPrefix(savePath, 4096);
		if (!BigEndianBinary.HasTag(head, 0, "XSA3"u8))
		{
			throw new InvalidDataException($"'{savePath}' is not an XSA3 savegame");
		}

		var p = 4;
		var strings = new string[3];
		for (var i = 0; i < 3; i++)
		{
			var len = checked((int)BigEndianBinary.ReadU32(head, p));
			p += 4;
			strings[i] = BigEndianBinary.ReadUtf8Lossy(head.AsSpan(p, len));
			p += len;
		}

		var buildId = BigEndianBinary.ReadU32(head, p);
		return new SaveHeaderInfo(
			strings[2],
			buildId,
			SanitizeX3DisplayText(strings[1]),
			SanitizeX3DisplayText(strings[0]));
	}
}
