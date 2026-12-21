using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PeraSource.X3RWSavegameConverter.Logic.Remapping;

namespace PeraSource.X3RWSavegameConverter.Tests;

[TestClass]
public sealed class PcRemapperTests
{
	[TestMethod]
	public void PtchPiecewiseLookup_MapsAndDetectsGonePcs()
	{
		var pairs = new (uint, uint)[]
		{
			(0x100u, 0x110u),
			(0x200u, 0u),
			(0x250u, 0x280u),
		};

		Assert.AreEqual(0x50u, PcRemapper.ApplyPtchPairs(pairs, 0x50u));
		Assert.AreEqual(0x130u, PcRemapper.ApplyPtchPairs(pairs, 0x120u));
		Assert.IsNull(PcRemapper.ApplyPtchPairs(pairs, 0x210u));
		Assert.AreEqual(0x290u, PcRemapper.ApplyPtchPairs(pairs, 0x260u));
	}

	[TestMethod]
	public void SequenceMatcher_MatchesPythonDifflibBlocks()
	{
		var a = new[] { "a", "b", "c", "d", "e" };
		var b = new[] { "a", "x", "b", "c", "e" };
		var blocks = new SequenceMatcher<string>(a, b).GetMatchingBlocks();

		Assert.HasCount(4, blocks);
		Assert.AreEqual(new MatchBlock(0, 0, 1), blocks[0]);
		Assert.AreEqual(new MatchBlock(1, 2, 2), blocks[1]);
		Assert.AreEqual(new MatchBlock(4, 4, 1), blocks[2]);
		Assert.AreEqual(new MatchBlock(5, 5, 0), blocks[3]);
	}

	[TestMethod]
	public void OpcodeInvariantCheck_EnforcesNativeAndCallOpcodes()
	{
		var obj = TestFixtures.LoadKcObj("opcode_invariants.obj");
		PcRemapper.VerifyTargetPcOpcodes(obj, new HashSet<uint> { 0u, 6u }, new HashSet<uint> { 0u, 11u });

		Assert.ThrowsExactly<InvalidOperationException>(() =>
			PcRemapper.VerifyTargetPcOpcodes(obj, new HashSet<uint> { 11u }, new HashSet<uint>()));
		Assert.ThrowsExactly<InvalidOperationException>(() =>
			PcRemapper.VerifyTargetPcOpcodes(obj, new HashSet<uint>(), new HashSet<uint> { 6u }));
	}
}
