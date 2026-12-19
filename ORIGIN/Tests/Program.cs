using System;
using System.Linq;
using Origin.Core;

static class Program
{
    static int fails = 0;
    static void Check(bool c, string msg) { Console.WriteLine((c ? "PASS " : "FAIL ") + msg); if (!c) fails++; }

    static int Main()
    {
        // 1) rotation maths
        var l = DefaultLayouts.Origin3();
        var g = new CubeGrid(l);
        int start = g.FindRoomOfType(RoomType.Start);
        Check(g.PositionOf(start).Equals(new Cell(0,0,0)), "start room at (0,0,0)");
        g.RotateLayer(0, true);
        Check(g.PositionOf(start).Equals(new Cell(0,0,2)), "clockwise turn moves SW corner to NW corner: " + g.PositionOf(start));
        Check(g.WorldSide(start, Dir.North) == ConnectionType.Exit, "exit wall (local west) faces world north after one cw turn");
        Check(g.FacesOutside(start, Dir.North), "exit still faces outside");
        for (int i = 0; i < 3; i++) g.RotateLayer(0, true);
        Check(g.PositionOf(start).Equals(new Cell(0,0,0)) && g.OrientationOf(start) == 0, "four turns restore the layer");
        g.RotateLayer(1, false); g.RotateLayer(1, true);
        Check(g.StateKey() == new CubeGrid(l).StateKey(), "ccw undoes cw");

        // 2) horizontal adjacency never changes inside a turning layer
        var g2 = new CubeGrid(l);
        bool same = true;
        for (int t = 0; t < 12; t++)
        {
            g2.Apply(l.routine[t % 3]);
            for (int r = 0; r < l.rooms.Count; r++)
                foreach (var d in DirUtil.All)
                {
                    var local = DirUtil.Rotate(d, -g2.OrientationOf(r));
                    int n0 = new CubeGrid(l).Neighbor(r, local);
                    int n1 = g2.Neighbor(r, d);
                    if (n0 != n1) same = false;
                }
        }
        Check(same, "a room keeps its horizontal neighbours (relative to itself) through every turn");

        // 3) exit always on the outside
        var g3 = new CubeGrid(l);
        bool exitOut = true;
        for (int t = 0; t < 12; t++)
        {
            g3.Apply(l.routine[t % 3]);
            foreach (var d in DirUtil.All) if (g3.WorldSide(start, d) == ConnectionType.Exit && !g3.FacesOutside(start, d)) exitOut = false;
        }
        Check(exitOut, "exit door faces outside in every state");

        // 4) solvability
        var rep = Solvability.Check(l);
        Console.WriteLine(rep);
        Check(rep.period == 12, "cycle period is 12");
        Check(rep.Solvable, "Origin3 layout is solvable with no soft locks");

        // 5) generated layouts for profiling build fine
        foreach (int n in new[] { 2, 4, 5 })
        {
            var gl = DefaultLayouts.Generated(n);
            var gg = new CubeGrid(gl);
            int expect = n * n * n - (n % 2 == 1 ? 1 : 0);
            Check(gl.rooms.Count == expect, $"generated {n}^3 has {gl.rooms.Count} rooms");
            for (int t = 0; t < 4 * n; t++) gg.Apply(gl.routine[t % gl.routine.Count]);
            Check(gg.StateKey() == new CubeGrid(gl).StateKey(), $"generated {n}^3 routine cycles back");
        }

        // 6) vertical alignment statistics per state (how often each way up/down exists)
        var states = Solvability.SimulateCycle(l, out var ll);
        for (int k = 0; k < states.Count; k++)
        {
            var s = states[k];
            var downs = Enumerable.Range(0, l.rooms.Count).Where(r => s.AlignedBelow(r) >= 0).Select(r => $"{l.rooms[r].name}->{l.rooms[s.AlignedBelow(r)].name}");
            var ups = Enumerable.Range(0, l.rooms.Count).Where(r => l.rooms[r].ladder && s.AlignedAbove(r) >= 0).Select(r => $"{l.rooms[r].name}^{l.rooms[s.AlignedAbove(r)].name}");
            Console.WriteLine($"state {k,2} (after L{ll[k]}): down[{string.Join(" ", downs)}] up[{string.Join(" ", ups)}]");
        }

        Console.WriteLine(fails == 0 ? "ALL TESTS PASSED" : $"{fails} FAILED");
        return fails == 0 ? 0 : 1;
    }
}
