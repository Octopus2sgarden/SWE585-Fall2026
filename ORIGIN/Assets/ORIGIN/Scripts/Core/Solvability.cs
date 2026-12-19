// ORIGIN - simulates the full rotation cycle and checks that the layout can be solved.
// Used by the editor menu (ORIGIN > Check Solvability) and by the offline tests.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Origin.Core
{
    public class SolvabilityReport
    {
        public int period;                       // rotations until the cube is back to its start state
        public bool allKeysReachable;
        public List<int> unreachableKeys = new List<int>();
        public List<int> roomsNeverReachingStart = new List<int>();
        public int softLockNodes;                // (room, time) states reachable from the start that can never return
        public List<string> solution = new List<string>();
        public int solutionRotationsWaited = -1; // rotations the shortest full run has to wait through
        public bool Solvable => allKeysReachable && roomsNeverReachingStart.Count == 0 && softLockNodes == 0 && solutionRotationsWaited >= 0;

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Solvable: {Solvable}");
            sb.AppendLine($"Cycle period: {period} rotations");
            sb.AppendLine($"All keys reachable from start: {allKeysReachable}" + (unreachableKeys.Count > 0 ? $" (missing rooms {string.Join(",", unreachableKeys)})" : ""));
            sb.AppendLine($"Rooms that can never reach the start room: {(roomsNeverReachingStart.Count == 0 ? "none" : string.Join(",", roomsNeverReachingStart))}");
            sb.AppendLine($"Soft-lock states reachable from start: {softLockNodes}");
            sb.AppendLine($"Shortest full run waits through {solutionRotationsWaited} rotations, {solution.Count} moves:");
            foreach (var s in solution) sb.AppendLine("  " + s);
            return sb.ToString();
        }
    }

    public static class Solvability
    {
        struct Edge { public int to; public string label; public bool wait; }

        public static List<CubeGrid> SimulateCycle(LayoutData layout, out int[] lastLayer)
        {
            var states = new List<CubeGrid>();
            var layers = new List<int>();
            var g = new CubeGrid(layout);
            string initial = g.StateKey();
            int L = layout.routine.Count;
            if (L == 0) throw new InvalidOperationException("Routine is empty.");
            states.Add(new CubeGrid(g));
            layers.Add(-1);
            int step = layout.firstStepIndex % L;
            for (int k = 1; k <= L * 64; k++)
            {
                var s = layout.routine[step];
                g.Apply(s);
                step = (step + 1) % L;
                if (g.StateKey() == initial && step == layout.firstStepIndex % L)
                {
                    layers[0] = s.layer; // the turn that leads back into state 0
                    lastLayer = layers.ToArray();
                    return states;
                }
                states.Add(new CubeGrid(g));
                layers.Add(s.layer);
            }
            throw new InvalidOperationException("Routine does not return to its start state within 64 cycles.");
        }

        public static SolvabilityReport Check(LayoutData layout)
        {
            var rep = new SolvabilityReport();
            var states = SimulateCycle(layout, out int[] lastLayer);
            int P = states.Count;
            int R = layout.rooms.Count;
            rep.period = P;
            int Node(int room, int k) => k * R + room;
            int N = P * R;

            var adj = new List<Edge>[N];
            var radj = new List<int>[N];
            for (int i = 0; i < N; i++) { adj[i] = new List<Edge>(); radj[i] = new List<int>(); }

            void Add(int a, int b, string label, bool wait = false)
            {
                adj[a].Add(new Edge { to = b, label = label, wait = wait });
                radj[b].Add(a);
            }

            for (int k = 0; k < P; k++)
            {
                var g = states[k];
                int ll = lastLayer[k];
                Func<int, bool> rhythm = room => layout.rooms[room].rhythmLayer >= 0 && layout.rooms[room].rhythmLayer == ll;
                for (int r = 0; r < R; r++)
                {
                    int a = Node(r, k);
                    Add(a, Node(r, (k + 1) % P), "wait for the next turn", true);
                    foreach (var d in DirUtil.All)
                        if (g.CanPass(r, d, rhythm))
                        {
                            int b = g.Neighbor(r, d);
                            string how = g.WorldSide(r, d) == ConnectionType.Rhythm || g.WorldSide(b, DirUtil.Opposite(d)) == ConnectionType.Rhythm ? "rhythm door" :
                                         g.WorldSide(r, d) == ConnectionType.OneWay ? "one-way door" : "door";
                            Add(a, Node(b, k), $"{how} {d} to {Name(layout, b)}");
                        }
                    int below = g.AlignedBelow(r);
                    if (below >= 0) Add(a, Node(below, k), $"drop through hatch to {Name(layout, below)}");
                    int above = g.AlignedAbove(r);
                    if (above >= 0 && layout.rooms[r].ladder) Add(a, Node(above, k), $"climb ladder to {Name(layout, above)}");
                }
            }

            int start = layout.rooms.FindIndex(x => x.type == RoomType.Start);
            if (start < 0) throw new InvalidOperationException("Layout has no start room.");

            // forward reachability from (start, 0)
            var fwd = Bfs(N, Node(start, 0), n => adj[n].Select(e => e.to));
            var keys = layout.rooms.Where(x => x.type == RoomType.Key).Select(x => x.id).ToList();
            foreach (var key in keys)
                if (!Enumerable.Range(0, P).Any(k => fwd[Node(key, k)])) rep.unreachableKeys.Add(key);
            rep.allKeysReachable = rep.unreachableKeys.Count == 0;

            // backward reachability to the start room at any time
            var back = new bool[N];
            var q = new Queue<int>();
            for (int k = 0; k < P; k++) { back[Node(start, k)] = true; q.Enqueue(Node(start, k)); }
            while (q.Count > 0)
            {
                int n = q.Dequeue();
                foreach (var p in radj[n]) if (!back[p]) { back[p] = true; q.Enqueue(p); }
            }
            for (int r = 0; r < R; r++)
                if (!Enumerable.Range(0, P).Any(k => back[Node(r, k)])) rep.roomsNeverReachingStart.Add(r);
            for (int i = 0; i < N; i++) if (fwd[i] && !back[i]) rep.softLockNodes++;

            // full run: start -> all keys -> start, shortest in number of rotations waited (0-1 BFS)
            SolveFullRun(layout, adj, P, R, start, keys, rep);
            return rep;
        }

        static void SolveFullRun(LayoutData layout, List<Edge>[] adj, int P, int R, int start, List<int> keys, SolvabilityReport rep)
        {
            int K = keys.Count;
            int full = (1 << K) - 1;
            int Node(int room, int k) => k * R + room;
            int S = P * R * (1 << K);
            var dist = new int[S];
            var prev = new int[S];
            var prevLabel = new string[S];
            for (int i = 0; i < S; i++) { dist[i] = int.MaxValue; prev[i] = -1; }
            int Encode(int node, int mask) => node * (1 << K) + mask;
            int MaskFor(int room, int mask)
            {
                int idx = keys.IndexOf(room);
                return idx >= 0 ? mask | (1 << idx) : mask;
            }

            var dq = new LinkedList<int>();
            int s0 = Encode(Node(start, 0), 0);
            dist[s0] = 0; dq.AddFirst(s0);
            int goal = -1;
            while (dq.Count > 0)
            {
                int cur = dq.First.Value; dq.RemoveFirst();
                int node = cur >> K, mask = cur & full;
                int room = node % R;
                if (mask == full && room == start) { goal = cur; break; }
                foreach (var e in adj[node])
                {
                    int toRoom = e.to % R;
                    int nm = MaskFor(toRoom, mask);
                    int nxt = Encode(e.to, nm);
                    int w = e.wait ? 1 : 0;
                    if (dist[cur] + w < dist[nxt])
                    {
                        dist[nxt] = dist[cur] + w;
                        prev[nxt] = cur;
                        prevLabel[nxt] = e.label + (nm != mask ? "  [key fragment]" : "");
                        if (w == 0) dq.AddFirst(nxt); else dq.AddLast(nxt);
                    }
                }
            }
            if (goal < 0) return;
            rep.solutionRotationsWaited = dist[goal];
            var path = new List<string>();
            int c = goal;
            while (prev[c] >= 0) { path.Add(prevLabel[c]); c = prev[c]; }
            path.Reverse();
            // compress consecutive waits
            var compact = new List<string>();
            int waits = 0;
            foreach (var p in path)
            {
                if (p.StartsWith("wait")) { waits++; continue; }
                if (waits > 0) { compact.Add($"wait for {waits} turn(s)"); waits = 0; }
                compact.Add(p);
            }
            if (waits > 0) compact.Add($"wait for {waits} turn(s)");
            compact.Add("insert the 3 fragments and open the exit");
            rep.solution = compact;
        }

        static bool[] Bfs(int n, int src, Func<int, IEnumerable<int>> next)
        {
            var seen = new bool[n];
            var q = new Queue<int>();
            seen[src] = true; q.Enqueue(src);
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                foreach (var x in next(c)) if (!seen[x]) { seen[x] = true; q.Enqueue(x); }
            }
            return seen;
        }

        static string Name(LayoutData l, int id) => string.IsNullOrEmpty(l.rooms[id].name) ? $"room {id}" : l.rooms[id].name;
    }
}
