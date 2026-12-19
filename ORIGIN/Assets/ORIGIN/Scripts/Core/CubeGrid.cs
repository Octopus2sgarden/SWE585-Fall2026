// ORIGIN - the single source of truth for the cube layout.
// A turn is applied here first (index rotation), the world is animated afterwards and then
// snapped to what this grid says. No UnityEngine dependency.
using System;
using System.Collections.Generic;

namespace Origin.Core
{
    public class CubeGrid
    {
        public int Size { get; }
        public LayoutData Layout { get; }
        public IReadOnlyList<RoomDef> Rooms => rooms;

        readonly List<RoomDef> rooms;
        readonly int[,,] cells;        // room id or -1 (core / empty)
        readonly Cell[] position;      // per room id
        readonly int[] orientation;    // per room id, quarter turns clockwise
        public int RotationCount { get; private set; }

        public CubeGrid(LayoutData layout)
        {
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            Size = layout.size;
            rooms = new List<RoomDef>(layout.rooms);
            cells = new int[Size, Size, Size];
            for (int x = 0; x < Size; x++)
                for (int y = 0; y < Size; y++)
                    for (int z = 0; z < Size; z++)
                        cells[x, y, z] = -1;

            position = new Cell[rooms.Count];
            orientation = new int[rooms.Count];
            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                if (r.id != i) throw new InvalidOperationException($"Room ids must be 0..n-1 in order (room '{r.name}' has id {r.id}, expected {i}).");
                var c = r.start;
                if (!InBounds(c)) throw new InvalidOperationException($"Room {i} out of bounds at {c}.");
                if (cells[c.x, c.y, c.z] != -1) throw new InvalidOperationException($"Two rooms share cell {c}.");
                if (layout.IsCore(c)) throw new InvalidOperationException($"Room {i} placed in the core cell.");
                cells[c.x, c.y, c.z] = i;
                position[i] = c;
                orientation[i] = ((r.orientation % 4) + 4) % 4;
            }
        }

        /// <summary>Copy constructor used by the simulator.</summary>
        public CubeGrid(CubeGrid other)
        {
            Layout = other.Layout;
            Size = other.Size;
            rooms = other.rooms;
            cells = (int[,,])other.cells.Clone();
            position = (Cell[])other.position.Clone();
            orientation = (int[])other.orientation.Clone();
            RotationCount = other.RotationCount;
        }

        public bool InBounds(Cell c) => c.x >= 0 && c.y >= 0 && c.z >= 0 && c.x < Size && c.y < Size && c.z < Size;
        public int RoomAt(Cell c) => InBounds(c) ? cells[c.x, c.y, c.z] : -1;
        public int RoomAt(int x, int y, int z) => RoomAt(new Cell(x, y, z));
        public Cell PositionOf(int roomId) => position[roomId];
        public int OrientationOf(int roomId) => orientation[roomId];
        public RoomDef Def(int roomId) => rooms[roomId];

        /// <summary>The room's opening on a WORLD side, taking its orientation into account.</summary>
        public ConnectionType WorldSide(int roomId, Dir world)
        {
            var local = DirUtil.Rotate(world, -orientation[roomId]);
            return rooms[roomId].GetLocal(local);
        }

        /// <summary>World direction that a LOCAL side currently faces.</summary>
        public Dir LocalToWorld(int roomId, Dir local) => DirUtil.Rotate(local, orientation[roomId]);

        public Cell Step(Cell c, Dir world)
        {
            DirUtil.Delta(world, out int dx, out int dz);
            return new Cell(c.x + dx, c.y, c.z + dz);
        }

        public int Neighbor(int roomId, Dir world) => RoomAt(Step(position[roomId], world));

        /// <summary>True if the given world side of the room faces outside the cube.</summary>
        public bool FacesOutside(int roomId, Dir world) => !InBounds(Step(position[roomId], world));

        /// <summary>True if the given world side of the room faces the core machine.</summary>
        public bool FacesCore(int roomId, Dir world)
        {
            var c = Step(position[roomId], world);
            return InBounds(c) && Layout.IsCore(c);
        }

        public bool CeilingFacesCore(int roomId)
        {
            var p = position[roomId];
            var c = new Cell(p.x, p.y + 1, p.z);
            return InBounds(c) && Layout.IsCore(c);
        }

        public bool FloorFacesCore(int roomId)
        {
            var p = position[roomId];
            var c = new Cell(p.x, p.y - 1, p.z);
            return InBounds(c) && Layout.IsCore(c);
        }

        public static bool IsDoorway(ConnectionType t) => t == ConnectionType.Normal || t == ConnectionType.Rhythm || t == ConnectionType.OneWay;

        /// <summary>
        /// Can the player walk from room a through its world side d into the neighbour?
        /// rhythmOpen(room) tells whether that room's rhythm doors are currently open.
        /// </summary>
        public bool CanPass(int a, Dir d, Func<int, bool> rhythmOpen)
        {
            int b = Neighbor(a, d);
            if (b < 0) return false;
            var ta = WorldSide(a, d);
            var tb = WorldSide(b, DirUtil.Opposite(d));
            return Passable(ta, a, true, rhythmOpen) && Passable(tb, b, false, rhythmOpen);
        }

        static bool Passable(ConnectionType t, int room, bool leavingThisRoom, Func<int, bool> rhythmOpen)
        {
            switch (t)
            {
                case ConnectionType.Normal: return true;
                case ConnectionType.Rhythm: return rhythmOpen != null && rhythmOpen(room);
                case ConnectionType.OneWay: return leavingThisRoom;
                default: return false;
            }
        }

        /// <summary>Room below, if this room's floor grate lines up with its ceiling grate; else -1.</summary>
        public int AlignedBelow(int upper)
        {
            if (!rooms[upper].floorGrate) return -1;
            var p = position[upper];
            int lower = RoomAt(p.x, p.y - 1, p.z);
            if (lower < 0 || !rooms[lower].ceilingGrate) return -1;
            return lower;
        }

        /// <summary>Room above, if this room's ceiling grate lines up with its floor grate; else -1.</summary>
        public int AlignedAbove(int lower)
        {
            if (!rooms[lower].ceilingGrate) return -1;
            var p = position[lower];
            int upper = RoomAt(p.x, p.y + 1, p.z);
            if (upper < 0 || !rooms[upper].floorGrate) return -1;
            return upper;
        }

        /// <summary>Rotate one horizontal layer by 90 degrees. Returns the ids of the rooms that moved.</summary>
        public List<int> RotateLayer(int layer, bool clockwise)
        {
            if (layer < 0 || layer >= Size) throw new ArgumentOutOfRangeException(nameof(layer));
            var moved = new List<int>();
            var old = new int[Size, Size];
            for (int x = 0; x < Size; x++)
                for (int z = 0; z < Size; z++)
                    old[x, z] = cells[x, layer, z];

            int n = Size - 1;
            for (int x = 0; x < Size; x++)
                for (int z = 0; z < Size; z++)
                {
                    int id = old[x, z];
                    // clockwise seen from above (+90 deg about +Y in Unity): (x,z) -> (z, n-x)
                    int nx = clockwise ? z : n - z;
                    int nz = clockwise ? n - x : x;
                    cells[nx, layer, nz] = id;
                    if (id >= 0)
                    {
                        position[id] = new Cell(nx, layer, nz);
                        orientation[id] = (orientation[id] + (clockwise ? 1 : 3)) % 4;
                        moved.Add(id);
                    }
                }
            RotationCount++;
            return moved;
        }

        public void Apply(RoutineStep s) => RotateLayer(s.layer, s.clockwise);

        /// <summary>Compact state key, used to find the period of a routine.</summary>
        public string StateKey()
        {
            var parts = new string[rooms.Count];
            for (int i = 0; i < rooms.Count; i++)
                parts[i] = $"{position[i].x}{position[i].y}{position[i].z}{orientation[i]}";
            return string.Join("|", parts);
        }

        public int FindRoomOfType(RoomType t)
        {
            for (int i = 0; i < rooms.Count; i++) if (rooms[i].type == t) return i;
            return -1;
        }
    }
}
