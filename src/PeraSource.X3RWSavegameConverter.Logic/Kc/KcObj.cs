using System;
using System.Collections.Generic;
using System.Text;
using PeraSource.X3RWSavegameConverter.Logic.Binary;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public readonly record struct PtchEntry(uint BuildId, IReadOnlyList<(uint OldPc, uint NewPc)> Pairs);

public sealed class KcObj
{
	private readonly Dictionary<uint, string> strCache = [];

	public uint Version { get; }
	public uint Build { get; }
	public byte[] Code { get; } = [];
	public IReadOnlyList<KcClass> Classes { get; }
	public IReadOnlyList<KcRow4> Symb { get; }
	public IReadOnlyList<KcRow4> Vars { get; }
	public byte[] Strings { get; } = [0];
	public IReadOnlyList<PtchEntry> Ptch { get; }

	public KcObj(ReadOnlySpan<byte> raw)
	{
		if (raw.Length < 12 || !BigEndianBinary.HasTag(raw, 0, "STOR"u8))
		{
			throw new ArgumentException("Invalid KC object: missing STOR magic", nameof(raw));
		}

		this.Version = BigEndianBinary.ReadU32(raw, 4);
		this.Build = BigEndianBinary.ReadU32(raw, 8);

		var classes = new List<KcClass>();
		var symb = new List<KcRow4>();
		var vars = new List<KcRow4>();
		var ptch = new List<PtchEntry>();

		var p = 12;
		while (p + 4 <= raw.Length && !BigEndianBinary.HasTag(raw, p, "/STO"u8))
		{
			var tag = Encoding.Latin1.GetString(raw.Slice(p, 4));
			var size = checked((int)BigEndianBinary.ReadU32(raw, p + 4));
			var body = raw.Slice(p + 8, size);

			switch (tag)
			{
				case "CODE":
					this.Code = body.ToArray();
					break;
				case "STRG":
					this.Strings = DecodeStrg(body);
					break;
				case "STRU":
					this.Strings = body.ToArray();
					break;
				case "SYMB":
				{
					var pos = 0;
					var count = BigEndianBinary.ReadU32(body, pos);
					pos += 4;
					for (uint i = 0; i < count; i++)
					{
						symb.Add(ReadRow(body, ref pos));
					}
					break;
				}
				case "VARS":
				{
					var pos = 0;
					var count = BigEndianBinary.ReadU32(body, pos);
					pos += 4;
					for (uint i = 0; i < count; i++)
					{
						vars.Add(ReadRow(body, ref pos));
					}
					break;
				}
				case "CLAS":
				{
					var pos = 0;
					var count = BigEndianBinary.ReadU32(body, pos);
					pos += 4;
					for (uint i = 0; i < count; i++)
					{
						var cid = BigEndianBinary.ReadU32(body, pos);
						var parent = BigEndianBinary.ReadU32(body, pos + 4);
						var stamp = BigEndianBinary.ReadU32(body, pos + 8);
						pos += 12;

						var mCount = BigEndianBinary.ReadU32(body, pos);
						pos += 4;
						var methods = new List<KcRow4>(checked((int)mCount));
						for (uint m = 0; m < mCount; m++)
						{
							methods.Add(ReadRow(body, ref pos));
						}

						var fCount = BigEndianBinary.ReadU32(body, pos);
						pos += 4;
						var fields = new List<KcRow4>(checked((int)fCount));
						for (uint f = 0; f < fCount; f++)
						{
							fields.Add(ReadRow(body, ref pos));
						}

						classes.Add(new KcClass(cid, parent, stamp, methods, fields));
					}
					break;
				}
				case "PTCH":
				{
					var pos = 0;
					var count = BigEndianBinary.ReadU32(body, pos);
					pos += 4;
					for (uint i = 0; i < count; i++)
					{
						var buildId = BigEndianBinary.ReadU32(body, pos);
						var pairCount = BigEndianBinary.ReadU32(body, pos + 4);
						pos += 8;
						var pairs = new List<(uint, uint)>(checked((int)pairCount));
						for (uint k = 0; k < pairCount; k++)
						{
							var oldPc = BigEndianBinary.ReadU32(body, pos);
							var newPc = BigEndianBinary.ReadU32(body, pos + 4);
							pos += 8;
							pairs.Add((oldPc, newPc));
						}
						ptch.Add(new PtchEntry(buildId, pairs));
					}
					break;
				}
			}

			p += 8 + size;
		}

		this.Classes = classes;
		this.Symb = symb;
		this.Vars = vars;
		this.Ptch = ptch;
	}

	public string GetString(uint offset)
	{
		if (this.strCache.TryGetValue(offset, out var cached))
		{
			return cached;
		}

		var off = checked((int)offset);
		var end = Array.IndexOf(this.Strings, (byte)0, off);
		var length = end == -1 ? this.Strings.Length - off : end - off;
		var text = Encoding.Latin1.GetString(this.Strings, off, length);
		this.strCache[offset] = text;
		return text;
	}

	private static KcRow4 ReadRow(ReadOnlySpan<byte> buf, ref int pos)
	{
		var row = new KcRow4(
			BigEndianBinary.ReadU32(buf, pos),
			BigEndianBinary.ReadU32(buf, pos + 4),
			BigEndianBinary.ReadU32(buf, pos + 8),
			BigEndianBinary.ReadU32(buf, pos + 12));
		pos += 16;
		return row;
	}

	private static byte[] DecodeStrg(ReadOnlySpan<byte> src)
	{
		var dst = new byte[src.Length];
		if (src.Length > 0)
		{
			dst[0] = unchecked((byte)(~src[0]));
		}

		for (var i = 1; i < src.Length; i++)
		{
			dst[i] = unchecked((byte)((~src[i]) - src[i - 1]));
		}

		return dst;
	}
}
