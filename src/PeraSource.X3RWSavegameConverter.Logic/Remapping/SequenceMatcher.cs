using System;
using System.Collections.Generic;

namespace PeraSource.X3RWSavegameConverter.Logic.Remapping;

public readonly record struct MatchBlock(int A, int B, int Size);

/// <summary>
/// Faithful port of Python's difflib.SequenceMatcher(None, a, b, autojunk=False).get_matching_blocks().
/// </summary>
public sealed class SequenceMatcher<T>
	where T : notnull
{
	private readonly IReadOnlyList<T> a;
	private readonly IReadOnlyList<T> b;
	private readonly IEqualityComparer<T> comparer;
	private readonly Dictionary<T, List<int>> b2j;

	public SequenceMatcher(IReadOnlyList<T> a, IReadOnlyList<T> b, IEqualityComparer<T>? comparer = null)
	{
		this.a = a ?? throw new ArgumentNullException(nameof(a));
		this.b = b ?? throw new ArgumentNullException(nameof(b));
		this.comparer = comparer ?? EqualityComparer<T>.Default;
		this.b2j = new Dictionary<T, List<int>>(this.comparer);
		this.ChainB();
	}

	private void ChainB()
	{
		for (var i = 0; i < this.b.Count; i++)
		{
			var elt = this.b[i];
			if (!this.b2j.TryGetValue(elt, out var indices))
			{
				indices = [];
				this.b2j[elt] = indices;
			}
			indices.Add(i);
		}
	}

	private MatchBlock FindLongestMatch(int alo, int ahi, int blo, int bhi)
	{
		var besti = alo;
		var bestj = blo;
		var bestsize = 0;

		var j2len = new Dictionary<int, int>();
		for (var i = alo; i < ahi; i++)
		{
			var newj2len = new Dictionary<int, int>();
			if (this.b2j.TryGetValue(this.a[i], out var indices))
			{
				foreach (var j in indices)
				{
					if (j < blo)
					{
						continue;
					}
					if (j >= bhi)
					{
						break;
					}

					var k = (j2len.TryGetValue(j - 1, out var prev) ? prev : 0) + 1;
					newj2len[j] = k;
					if (k > bestsize)
					{
						besti = i - k + 1;
						bestj = j - k + 1;
						bestsize = k;
					}
				}
			}

			j2len = newj2len;
		}

		while (besti > alo && bestj > blo && this.comparer.Equals(this.a[besti - 1], this.b[bestj - 1]))
		{
			besti--;
			bestj--;
			bestsize++;
		}

		while (besti + bestsize < ahi && bestj + bestsize < bhi && this.comparer.Equals(this.a[besti + bestsize], this.b[bestj + bestsize]))
		{
			bestsize++;
		}

		return new MatchBlock(besti, bestj, bestsize);
	}

	public List<MatchBlock> GetMatchingBlocks()
	{
		var la = this.a.Count;
		var lb = this.b.Count;
		var queue = new Stack<(int Alo, int Ahi, int Blo, int Bhi)>();
		queue.Push((0, la, 0, lb));
		var matchingBlocks = new List<MatchBlock>();

		while (queue.Count > 0)
		{
			var (alo, ahi, blo, bhi) = queue.Pop();
			var x = this.FindLongestMatch(alo, ahi, blo, bhi);
			if (x.Size > 0)
			{
				matchingBlocks.Add(x);
				if (alo < x.A && blo < x.B)
				{
					queue.Push((alo, x.A, blo, x.B));
				}
				if (x.A + x.Size < ahi && x.B + x.Size < bhi)
				{
					queue.Push((x.A + x.Size, ahi, x.B + x.Size, bhi));
				}
			}
		}

		matchingBlocks.Sort(static (l, r) =>
		{
			var c = l.A.CompareTo(r.A);
			if (c != 0)
			{
				return c;
			}
			c = l.B.CompareTo(r.B);
			return c != 0 ? c : l.Size.CompareTo(r.Size);
		});

		var nonAdjacent = new List<MatchBlock>();
		var i1 = 0;
		var j1 = 0;
		var k1 = 0;
		foreach (var (i2, j2, k2) in matchingBlocks)
		{
			if (i1 + k1 == i2 && j1 + k1 == j2)
			{
				k1 += k2;
			}
			else
			{
				if (k1 > 0)
				{
					nonAdjacent.Add(new MatchBlock(i1, j1, k1));
				}
				i1 = i2;
				j1 = j2;
				k1 = k2;
			}
		}

		if (k1 > 0)
		{
			nonAdjacent.Add(new MatchBlock(i1, j1, k1));
		}

		nonAdjacent.Add(new MatchBlock(la, lb, 0));
		return nonAdjacent;
	}
}
