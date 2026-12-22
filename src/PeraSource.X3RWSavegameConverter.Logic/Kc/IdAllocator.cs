using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Kc;

public sealed class IdAllocator
{
	private readonly HashSet<uint> existing;
	private readonly List<uint> allocated = [];

	public IdAllocator(uint startId, HashSet<uint> existing)
	{
		this.NextId = startId > 0 ? startId : 1u;
		this.existing = existing;
	}

	public uint NextId { get; private set; }

	public IReadOnlyList<uint> Allocated => this.allocated;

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