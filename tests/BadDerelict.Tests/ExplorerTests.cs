using System.Numerics;
using BadDerelict.Core;
using BadDerelict.Core.Families;
using BadDerelict.Core.Interiors;

namespace BadDerelict.Tests;

/// <summary>Walking around in the app: the same ships the <see cref="Walker"/> approves of must also work step by step.</summary>
public class ExplorerTests
{
    private static InteriorModel Inside(string family, ShipClass cls, ulong seed, string? design) => Family.Build(new(family, cls, seed, design)).BuildInterior();
    private static void Wait(Explorer e, float seconds) { for (float t = 0; t < seconds; t += 1 / 60f) e.Advance(1 / 60f); }

    public static TheoryData<string, ShipClass, ulong, string?> Ships() => new()
    {
        { "grubb", ShipClass.Freighter, 8, "mothership" }, { "grubb", ShipClass.Freighter, 3, "mothership" }, { "kestrane", ShipClass.Freighter, 2, "mothership" }, { "choir", ShipClass.Freighter, 2, "mothership" }, { "halvorn", ShipClass.Freighter, 2, "mothership" }, { "grubb", ShipClass.Freighter, 1, null },
        { "halvorn", ShipClass.Freighter, 1, "bulk" }, { "halvorn", ShipClass.Freighter, 2, "lifter" }, { "halvorn", ShipClass.Warship, 7, "monolith" },
    };

    [Theory] [MemberData(nameof(Ships))]
    public void EveryRoomCanBeVisited(string family, ShipClass cls, ulong seed, string? design)
    {
        var m = Inside(family, cls, seed, design); var e = new Explorer(m); var walker = new Walker(m); Assert.NotNull(e.Room);
        foreach (var r in m.Rooms.Where(r => m.Lifts.All(l => l.Room != r.Id)))
        {
            Assert.NotNull(e.Visit(r)); Assert.True(r.Box.Grow(.12f).Contains(e.Feet + new Vector3(0, .3f, 0)), $"{r.Kind} {r.Id}: put down at {e.Feet}");
            Assert.True(walker.StepTo(e.Feet.X, e.Feet.Z, e.Feet.Y) != null, $"{r.Kind} {r.Id}: stuck at {e.Feet}");
        }
    }

    [Theory] [MemberData(nameof(Ships))]
    public void LiftsGoToEveryFloorAndBack(string family, ShipClass cls, ulong seed, string? design)
    {
        var m = Inside(family, cls, seed, design); var e = new Explorer(m); int tried = 0;
        foreach (var l in m.Lifts)
        {
            var doors = m.Doors.Where(d => d.A == l.Room || d.B == l.Room).ToList(); int floors = doors.Select(d => MathF.Round(d.Position.Y, 1)).Distinct().Count();
            var low = doors.MinBy(d => d.Position.Y)!; e.Visit(m.Rooms[low.A == l.Room ? low.B : low.A]);
            // Visiting may use another door of that room, so walk up to this one
            var at = low.Position + (low.A == l.Room ? low.Normal : -low.Normal) * .95f; if (!Reach(e, m, at)) continue; tried++;
            foreach (int way in new[] { 1, -1 })
            {
                for (int i = 1; i < floors; i++) { float y = e.Feet.Y; Assert.True(e.Go(way), $"floor {i}, way {way}, at {e.Feet}"); Wait(e, 25); Assert.False(e.Travelling); Assert.True((e.Feet.Y - y) * way > 1, $"stayed at {e.Feet}"); Assert.NotNull(e.Room); }
                Assert.False(e.Go(way));
            }
        }
        Assert.Equal(m.Lifts.Count, tried);
    }

    [Fact]
    public void LaddersWorkBothWays()
    {
        var m = Inside("halvorn", ShipClass.Warship, 7, "monolith"); var e = new Explorer(m); int tried = 0;
        foreach (var l in m.Ladders)
        {
            var room = m.RoomAt(l.Foot + new Vector3(0, .3f, 0))!; e.Visit(room); if (!Reach(e, m, l.Foot)) continue;
            tried++; Assert.True(e.Go(1)); Wait(e, 20); Assert.Equal(l.TopY, e.Feet.Y, .4f); Assert.True(e.Go(-1)); Wait(e, 20); Assert.Equal(l.Foot.Y, e.Feet.Y, .4f);
        }
        Assert.True(tried > 0);
    }

    [Theory] [MemberData(nameof(Ships))]
    public void WanderingNeverLeavesTheShip(string family, ShipClass cls, ulong seed, string? design)
    {
        var m = Inside(family, cls, seed, design); var e = new Explorer(m); var rng = new Random(5); float yaw = 0;
        var allowed = m.Rooms.Select(r => r.Box.Grow(.2f)).Concat(m.Doors.Select(d => new Box(d.Position - new Vector3(1), d.Position + new Vector3(1, 3, 1)))).Concat(m.Windows.Where(w => w.IsGate).Select(w => w.Tunnel.Grow(.5f))).ToList();
        for (int i = 0; i < 20000; i++)
        {
            if (rng.NextDouble() < .03) yaw = (float)rng.NextDouble() * MathF.Tau; if (rng.NextDouble() < .01) e.Go(rng.Next(2) * 2 - 1);
            e.Walk(new Vector2(MathF.Cos(yaw), MathF.Sin(yaw)) * .11f); e.Advance(1 / 30f); Assert.True(allowed.Any(b => b.Contains(e.Feet + new Vector3(0, .3f, 0))), $"step {i}: outside at {e.Feet}");
        }
    }

    [Fact]
    public void DoorsOpenForWhoeverComesNear()
    {
        var m = Inside("grubb", ShipClass.Freighter, 8, "mothership"); var e = new Explorer(m); var door = m.Doors.First(d => d.HasLeaf && m.Lifts.All(l => l.Room != d.A && l.Room != d.B));
        var leaf = m.Movers.First(v => v.Kind == "door" && v.Rooms[0] == door.A && v.Rooms[1] == door.B); var shut = leaf.Pose(0);
        Wait(e, 1); Assert.Equal(shut, e.PoseOf(leaf)); Assert.True(Reach(e, m, door.Position + door.Normal * .8f) || Reach(e, m, door.Position - door.Normal * .8f)); Wait(e, 1); Assert.Equal(leaf.Pose(1), e.PoseOf(leaf));
    }

    /// <summary>Uses a room's door as the way in, then walks in a straight line. False if furniture is in between.</summary>
    private static bool Reach(Explorer e, InteriorModel m, Vector3 to)
    {
        if (m.RoomAt(to + new Vector3(0, .3f, 0)) is { } r && e.Room != r) e.Visit(r);
        for (int i = 0; i < 4000; i++) { var d = new Vector2(to.X - e.Feet.X, to.Z - e.Feet.Z); if (d.Length() < .4f) return MathF.Abs(e.Feet.Y - to.Y) < .5f; e.Walk(d / d.Length() * .05f); }
        return false;
    }
}
