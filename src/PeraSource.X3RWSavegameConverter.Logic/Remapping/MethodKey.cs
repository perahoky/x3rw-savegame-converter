using System;

namespace PeraSource.X3RWSavegameConverter.Logic.Remapping;

public readonly record struct MethodKey(uint ClassId, string Name) : IComparable<MethodKey>
{
	public int CompareTo(MethodKey other)
	{
		var cmp = this.ClassId.CompareTo(other.ClassId);
		return cmp != 0 ? cmp : string.Compare(this.Name, other.Name, StringComparison.Ordinal);
	}
}