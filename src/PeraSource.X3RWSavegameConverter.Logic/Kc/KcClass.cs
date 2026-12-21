using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public readonly record struct KcRow4(uint A, uint B, uint C, uint D);

public sealed class KcClass
{
	public uint Id { get; }
	public uint Parent { get; }
	public uint Stamp { get; }

	// [code_offset, name_offset, frame_locals, argc]
	public IReadOnlyList<KcRow4> Methods { get; }

	// [field_index, init_val, field_type, build_stamp]
	public IReadOnlyList<KcRow4> Fields { get; }

	public KcClass(uint id, uint parent, uint stamp, IReadOnlyList<KcRow4> methods, IReadOnlyList<KcRow4> fields)
	{
		this.Id = id;
		this.Parent = parent;
		this.Stamp = stamp;
		this.Methods = methods;
		this.Fields = fields;
	}
}
