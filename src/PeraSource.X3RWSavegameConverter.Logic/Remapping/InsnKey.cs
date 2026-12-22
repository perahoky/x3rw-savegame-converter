using System;
using System.Collections.Generic;
using System.Linq;
using PeraSource.X3RWSavegameConverter.Logic.Kc;

namespace PeraSource.X3RWSavegameConverter.Logic.Remapping;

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

		HashCode hc = default;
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