using System.Collections.Concurrent;
using BadDerelict.Core;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;
using BadDerelict.Render;

namespace BadDerelict.Tests;

/// <summary>Assembled warships: the point of a seed is a different ship, not different panelling.</summary>
public class FleetTests
{
    private static ShipModel Ship(ulong seed, string? design = null, string? parts = null) => Family.Build(new("halvorn", ShipClass.Warship, seed, design, parts));

    private static List<Survey.Outline> Trace(IEnumerable<ShipModel> ships) => [.. ships.AsParallel().AsOrdered().Select(s => Survey.Trace(s))];

    private static List<float> Pairs(List<Survey.Outline> all) => [.. from i in Enumerable.Range(0, all.Count) from j in Enumerable.Range(0, i) select Survey.Likeness(all[i], all[j])];

    [Theory] [InlineData(1)] [InlineData(3443)]
    public void NeighbouringSeedsHaveDifferentOutlines(ulong first)
    {
        var p = Pairs(Trace(Enumerable.Range(0, 24).Select(i => Ship(first + (ulong)i))));
        Assert.True(p.Max() < .85f, $"closest pair {p.Max()}"); Assert.True(p.Average() < .5f, $"average {p.Average()}");
    }

    [Theory] [InlineData("longhull")] [InlineData("bastion")] [InlineData("anvil")] [InlineData("outrigger")]
    public void SeedsStillDifferWithinOneFrame(string design)
    {
        var p = Pairs(Trace(Enumerable.Range(1, 10).Select(i => Ship((ulong)i, design))));
        Assert.True(p.Average() < .72f, $"average {p.Average()}"); Assert.True(p.Count(q => q > .85f) <= 2, $"{p.Count(q => q > .85f)} look-alikes");
    }

    [Fact]
    public void EveryInteriorOnOfferCanBeWalked()
    {
        var bad = new ConcurrentBag<string>(); int found = 0;
        Parallel.For(1, 81, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
        {
            var s = Ship((ulong)i); if (!s.SupportsInterior) return;
            s.BuildInterior(); var m = s.Interior!; var r = new Walker(m).Report(); Interlocked.Increment(ref found);
            if (!r.Ok) bad.Add($"{i}: not walkable"); if (m.Rooms.Any(q => q.Kind == "?")) bad.Add($"{i}: unassigned room");
            foreach (var kind in new[] { "bridge", "captain", "engine room", "mess hall", "hangar" }) if (m.Rooms.All(q => q.Kind != kind)) bad.Add($"{i}: no {kind}");
            for (int a = 0; a < m.Rooms.Count; a++) for (int b = 0; b < a; b++) if (m.Rooms[a].Box.Overlaps(m.Rooms[b].Box, .01f)) bad.Add($"{i}: {m.Rooms[a].Kind} overlaps {m.Rooms[b].Kind}");
            var doors = m.Windows.Where(w => w.IsField).ToList(); if (doors.Count is not (1 or 2) || m.Windows.Count <= doors.Count) bad.Add($"{i}: openings missing");
            foreach (var d in doors) { float side = MathF.Sign(d.Tunnel.Centre.X); int clear = 0; for (int a = -3; a <= 3; a++) for (int b = -1; b <= 1; b++) if (s.Mesh.IsClear(new(side * (MathF.Abs(d.Tunnel.Centre.X) + d.Tunnel.Size.X / 2 + 2.5f), d.Tunnel.Centre.Y + b * 1.6f, d.Tunnel.Centre.Z + a * d.Tunnel.Size.Z / 8), System.Numerics.Vector3.UnitX * side, 90)) clear++; if (clear < 20) bad.Add($"{i}: launch opening blocked, {clear}/21 clear"); } if (m.Slots.Count(q => q.Kind == "fighter") < 1) bad.Add($"{i}: nowhere to park");
        });
        Assert.True(bad.IsEmpty, string.Join("; ", bad)); Assert.True(found >= 12, $"only {found}");
    }

    [Fact]
    public void PinnedPartsAreUsedAndTheRestStaysPut()
    {
        var free = Ship(5); var s = Ship(5, free.Recipe.Design, "bow=wedge,stern=blades");
        Assert.Equal("wedge", s.Parts["bow"]); Assert.Equal("blades", s.Parts["stern"]);
        foreach (var slot in new[] { "bridge", "flank", "belly", "deck" }) Assert.Equal(free.Parts[slot], s.Parts[slot]);
    }

    [Fact]
    public void WrongPartsSayWhatWouldWork()
    {
        Assert.Contains("wedge", Assert.Throws<ArgumentException>(() => Ship(1, "longhull", "bow=banana")).Message);
        Assert.Contains("stern", Assert.Throws<ArgumentException>(() => Ship(1, "longhull", "hat=big")).Message);
        Assert.Contains("bow=split", Assert.Throws<ArgumentException>(() => Ship(1, "longhull", "bow")).Message);
        Assert.Throws<ArgumentException>(() => Ship(1, "monolith", "bow=split")); Assert.Throws<ArgumentException>(() => Family.Build(new("grubb", ShipClass.Freighter, 1, null, "bow=split")));
    }
}
