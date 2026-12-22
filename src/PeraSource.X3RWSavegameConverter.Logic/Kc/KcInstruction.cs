using System;
using System.Collections.Generic;
using PeraSource.X3RWSavegameConverter.Logic.Binary;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public sealed class KcInstruction
{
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

	public int Pc { get; }

	public byte Op { get; }

	public int Size { get; }

	public long IntArg { get; }

	public uint UIntArg { get; }

	public ulong RawDoubleArg { get; }

	public Switch78Cases? Switch78 { get; }

	public Switch79Cases? Switch79 { get; }

	public int End => this.Pc + this.Size;
}