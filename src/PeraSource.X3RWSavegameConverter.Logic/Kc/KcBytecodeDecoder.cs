using System;
using System.Collections.Generic;
using PeraSource.X3RWSavegameConverter.Logic.Binary;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public enum OperandFormat : byte
{
	None = 0,
	SignedByte,     // 'b'
	SignedShort,    // 'h'
	UnsignedShort,  // 'H'
	SignedInt,      // 'i'
	StringOffset,   // 's'
	JumpTarget,     // 't'
	CallTarget,     // 'c'
	NativeName,     // 'n'
	DoubleRaw,      // 'd'
}

public sealed record Switch78Cases(int BaseValue, int DefaultTarget, IReadOnlyList<uint> Targets);

public sealed record Switch79Cases(uint DefaultTarget, IReadOnlyList<(int Key, uint Target)> IntCases, IReadOnlyList<(uint KeyOffset, uint Target)> StringCases);

public sealed class KcInstruction
{
	public int Pc { get; }
	public byte Op { get; }
	public int Size { get; }
	public long IntArg { get; }
	public uint UIntArg { get; }
	public ulong RawDoubleArg { get; }
	public Switch78Cases? Switch78 { get; }
	public Switch79Cases? Switch79 { get; }

	public int End => this.Pc + this.Size;

	public KcInstruction(
		int pc,
		byte op,
		int size = 1,
		long intArg = 0,
		uint uIntArg = 0,
		ulong rawDoubleArg = 0,
		Switch78Cases? switch78 = null,
		Switch79Cases? switch79 = null)
	{
		this.Pc = pc;
		this.Op = op;
		this.Size = size;
		this.IntArg = intArg;
		this.UIntArg = uIntArg;
		this.RawDoubleArg = rawDoubleArg;
		this.Switch78 = switch78;
		this.Switch79 = switch79;
	}
}

public static class KcBytecodeDecoder
{
	private static readonly OperandFormat[] FormatTable = BuildFormatTable();

	private static OperandFormat[] BuildFormatTable()
	{
		var table = new OperandFormat[256];
		foreach (var op in new byte[] { 0x05, 0x47, 0x4C })
		{
			table[op] = OperandFormat.SignedByte;
		}

		foreach (var op in new byte[]
		{
			0x06, 0x0D, 0x0E, 0x0F, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x18, 0x19, 0x1A,
			0x1B, 0x1C, 0x1D, 0x1F, 0x20, 0x21, 0x28, 0x29, 0x2C, 0x30, 0x48, 0x4D, 0x6E,
		})
		{
			table[op] = OperandFormat.SignedShort;
		}

		table[0x23] = OperandFormat.UnsignedShort;

		foreach (var op in new byte[] { 0x07, 0x49, 0x4E })
		{
			table[op] = OperandFormat.SignedInt;
		}

		table[0x0B] = OperandFormat.StringOffset;

		for (var op = 0x32; op < 0x3B; op++)
		{
			table[op] = OperandFormat.JumpTarget;
		}

		foreach (var op in new byte[] { 0x84, 0x86, 0x88 })
		{
			table[op] = OperandFormat.CallTarget;
		}

		foreach (var op in new byte[] { 0x82, 0x85, 0x87 })
		{
			table[op] = OperandFormat.NativeName;
		}

		table[0x0A] = OperandFormat.DoubleRaw;
		return table;
	}

	public static OperandFormat GetOperandFormat(byte op) => FormatTable[op];

	public static KcInstruction DecodeInsn(ReadOnlySpan<byte> code, int pc)
	{
		var op = code[pc];
		var fmt = FormatTable[op];
		if (fmt == OperandFormat.None)
		{
			if (op == 0x78)
			{
				var n = BigEndianBinary.ReadU16(code, pc + 1);
				var baseVal = BigEndianBinary.ReadI32(code, pc + 3);
				var def = BigEndianBinary.ReadI32(code, pc + 7);
				var tgts = new uint[n];
				for (var i = 0; i < n; i++)
				{
					tgts[i] = BigEndianBinary.ReadU32(code, pc + 11 + (i * 4));
				}

				return new KcInstruction(pc, op, 11 + (4 * n), intArg: n, switch78: new Switch78Cases(baseVal, def, tgts));
			}

			if (op == 0x79)
			{
				var ni = BigEndianBinary.ReadU16(code, pc + 1);
				var ns = BigEndianBinary.ReadU16(code, pc + 3);
				var def = BigEndianBinary.ReadU32(code, pc + 5);
				var ints = new (int, uint)[ni];
				var strs = new (uint, uint)[ns];
				var pos = pc + 9;
				for (var k = 0; k < ni; k++)
				{
					var key = BigEndianBinary.ReadI32(code, pos);
					var tgt = BigEndianBinary.ReadU32(code, pos + 4);
					ints[k] = (key, tgt);
					pos += 8;
				}
				for (var k = 0; k < ns; k++)
				{
					var keyOff = BigEndianBinary.ReadU32(code, pos);
					var tgt = BigEndianBinary.ReadU32(code, pos + 4);
					strs[k] = (keyOff, tgt);
					pos += 8;
				}

				return new KcInstruction(pc, op, 9 + (8 * (ni + ns)), switch79: new Switch79Cases(def, ints, strs));
			}

			return new KcInstruction(pc, op);
		}

		return fmt switch
		{
			OperandFormat.SignedByte => new KcInstruction(pc, op, 2, intArg: BigEndianBinary.ReadI8(code, pc + 1)),
			OperandFormat.SignedShort => new KcInstruction(pc, op, 3, intArg: BigEndianBinary.ReadI16(code, pc + 1)),
			OperandFormat.UnsignedShort => new KcInstruction(pc, op, 3, intArg: BigEndianBinary.ReadU16(code, pc + 1)),
			OperandFormat.SignedInt => new KcInstruction(pc, op, 5, intArg: BigEndianBinary.ReadI32(code, pc + 1)),
			OperandFormat.StringOffset or OperandFormat.JumpTarget or OperandFormat.CallTarget or OperandFormat.NativeName =>
				new KcInstruction(pc, op, 5, uIntArg: BigEndianBinary.ReadU32(code, pc + 1)),
			OperandFormat.DoubleRaw => new KcInstruction(
				pc,
				op,
				9,
				rawDoubleArg: System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(code.Slice(pc + 1, 8))),
			_ => throw new InvalidOperationException($"Unknown operand format {fmt}"),
		};
	}

	public static List<KcInstruction> WalkCode(ReadOnlySpan<byte> code, int start, int end)
	{
		var result = new List<KcInstruction>();
		var pc = start;
		while (pc < end)
		{
			var ins = DecodeInsn(code, pc);
			result.Add(ins);
			pc = ins.End;
		}

		return result;
	}
}
