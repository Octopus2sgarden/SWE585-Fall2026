// ORIGIN - room-based visibility culling (profiling parameter #3).
// Only the observer's room, its horizontal neighbours (plus the next room in a straight line
// through two open doorways) and the rooms lined up through grates stay rendered and lit.
using System.Collections.Generic;
using Origin.Core;
using Origin.Game;
using UnityEngine;

namespace Origin.World
{
    public class VisibilityCuller : MonoBehaviour
    {
        public CubeWorld World;
        public Transform Observer;
        public bool ForceAllVisible;   // menu / ending shots from outside the cube

        readonly HashSet<int> visible = new HashSet<int>();
        int lastRoom = int.MinValue;
        bool lastEnabled;
        float nextRefresh;

        public int VisibleCount { get; private set; }

        bool turning;

        void OnEnable()
        {
            GameEvents.OnRotationComplete += OnComplete;
            GameEvents.OnRotationWarning += Dirty;
            GameEvents.OnRotationStarted += OnStarted;
        }

        void OnDisable()
        {
            GameEvents.OnRotationComplete -= OnComplete;
            GameEvents.OnRotationWarning -= Dirty;
            GameEvents.OnRotationStarted -= OnStarted;
        }

        void Dirty(int _) => lastRoom = int.MinValue;
        void OnComplete(int _) { turning = false; lastRoom = int.MinValue; }

        /// <summary>
        /// During a turn the grid is already rotated while the world is still animating, so a
        /// position -> room lookup would be wrong. Freeze the set computed before the turn and add
        /// the rooms that slide past our grates (the whole turning layer, if we can see into it).
        /// </summary>
        void OnStarted(int layer, bool cw)
        {
            turning = true;
            if (!PerfSettings.VisibilityCulling || ForceAllVisible || lastRoom < 0 || World == null) return;
            var def = World.Grid.Def(lastRoom);
            int my = World.Rooms[lastRoom].Layer;
            bool seeUp = def.ceilingGrate || World.Grid.CeilingFacesCore(lastRoom);
            bool seeDown = def.floorGrate || World.Grid.FloorFacesCore(lastRoom);
            int extraA = -1, extraB = -1;
            if (layer == my + 1 && seeUp) extraA = layer;
            if (layer == my - 1 && seeDown) extraA = layer;
            if (layer == my) { if (seeUp) extraA = my + 1; if (seeDown) extraB = my - 1; }
            foreach (var r in World.Rooms)
                if (r.Layer == extraA || r.Layer == extraB) visible.Add(r.Id);
            foreach (var r in World.Rooms) r.SetVisible(visible.Contains(r.Id));
            VisibleCount = visible.Count;
        }

        void LateUpdate()
        {
            if (World == null || Observer == null || World.Grid == null || World.Rooms == null) return;
            bool enabledNow = PerfSettings.VisibilityCulling && !ForceAllVisible;
            if (!enabledNow)
            {
                if (lastEnabled || lastRoom != -2)
                {
                    foreach (var r in World.Rooms) r.SetVisible(true);
                    VisibleCount = World.Rooms.Length;
                    lastRoom = -2;
                }
                lastEnabled = false;
                return;
            }
            lastEnabled = true;

            if (turning) return;
            int room = World.RoomIdAt(Observer.position);
            if (room == lastRoom && Time.time < nextRefresh) return;
            lastRoom = room;
            nextRefresh = Time.time + 0.25f;   // grates can open at any time; refresh a few times a second

            visible.Clear();
            if (room < 0)
            {
                // outside the cube or inside the core: show everything near the observer
                foreach (var r in World.Rooms) visible.Add(r.Id);
            }
            else Collect(room);

            foreach (var r in World.Rooms) r.SetVisible(visible.Contains(r.Id));
            VisibleCount = visible.Count;
        }

        void Collect(int room)
        {
            var g = World.Grid;
            visible.Add(room);
            foreach (var d in DirUtil.All)
            {
                int n = g.Neighbor(room, d);
                if (n < 0) continue;
                visible.Add(n);
                // straight line of sight through two doorways
                if (CubeGrid.IsDoorway(g.WorldSide(room, d)) && CubeGrid.IsDoorway(g.WorldSide(n, DirUtil.Opposite(d))) &&
                    CubeGrid.IsDoorway(g.WorldSide(n, d)))
                {
                    int n2 = g.Neighbor(n, d);
                    if (n2 >= 0) visible.Add(n2);
                }
            }
            int above = g.AlignedAbove(room);
            if (above >= 0) visible.Add(above);
            int below = g.AlignedBelow(room);
            if (below >= 0) visible.Add(below);
            // Grates are see-through even when the rooms do not line up for passage.
            var c = g.PositionOf(room);
            if (g.Def(room).ceilingGrate) { int up = g.RoomAt(c.x, c.y + 1, c.z); if (up >= 0) visible.Add(up); }
            if (g.Def(room).floorGrate) { int dn = g.RoomAt(c.x, c.y - 1, c.z); if (dn >= 0) visible.Add(dn); }
        }
    }
}
