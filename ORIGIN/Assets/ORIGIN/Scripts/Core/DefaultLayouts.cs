// ORIGIN - built-in layouts. The 3x3x3 "Origin" layout is the real game; the generated
// layouts of other sizes exist only for the cube-size profiling experiment.
using System;
using System.Collections.Generic;

namespace Origin.Core
{
    public static class DefaultLayouts
    {
        /// <summary>Small authoring helper: rooms are addressed by their cell at time 0.</summary>
        public class Builder
        {
            readonly LayoutData data;
            readonly Dictionary<Cell, RoomDef> byCell = new Dictionary<Cell, RoomDef>();

            public Builder(int size) { data = new LayoutData { size = size }; }
            public LayoutData Data => data;

            public RoomDef Room(int x, int y, int z, string name, RoomType type = RoomType.Empty)
            {
                var c = new Cell(x, y, z);
                var r = new RoomDef { id = data.rooms.Count, name = name, type = type, start = c };
                data.rooms.Add(r);
                byCell[c] = r;
                return r;
            }

            public RoomDef At(int x, int y, int z) => byCell[new Cell(x, y, z)];

            static Dir DirBetween(Cell a, Cell b)
            {
                if (a.y != b.y) throw new ArgumentException("Doors connect rooms on the same layer.");
                int dx = b.x - a.x, dz = b.z - a.z;
                if (dx == 1 && dz == 0) return Dir.East;
                if (dx == -1 && dz == 0) return Dir.West;
                if (dx == 0 && dz == 1) return Dir.North;
                if (dx == 0 && dz == -1) return Dir.South;
                throw new ArgumentException($"{a} and {b} are not adjacent.");
            }

            public Builder Door(RoomDef a, RoomDef b, ConnectionType type = ConnectionType.Normal)
            {
                var d = DirBetween(a.start, b.start);
                a.SetLocal(d, type);
                b.SetLocal(DirUtil.Opposite(d), type);
                return this;
            }

            /// <summary>Passable only from a into b.</summary>
            public Builder OneWay(RoomDef from, RoomDef to)
            {
                var d = DirBetween(from.start, to.start);
                from.SetLocal(d, ConnectionType.OneWay);
                to.SetLocal(DirUtil.Opposite(d), ConnectionType.Normal);
                return this;
            }

            public Builder Rhythm(RoomDef a, RoomDef b, int layer)
            {
                Door(a, b, ConnectionType.Rhythm);
                a.rhythmLayer = layer;
                b.rhythmLayer = layer;
                return this;
            }
        }

        public const int Bottom = 0, Middle = 1, Top = 2;

        /// <summary>The designed 26-room level.</summary>
        public static LayoutData Origin3()
        {
            var b = new Builder(3);
            var d = b.Data;
            d.rotationInterval = 18f;   // was 30: less waiting for a grate to line up
            d.warningLead = 3f;
            d.rotationDuration = 4f;
            d.rhythmOpenSeconds = 14f;  // was 8: easier to reach the rhythm doors
            // top clockwise, middle counter-clockwise, bottom clockwise, repeat.
            d.routine.Add(new RoutineStep(Top, true));
            d.routine.Add(new RoutineStep(Middle, false));
            d.routine.Add(new RoutineStep(Bottom, true));
            // The first turn is the middle layer: the player, still in the start room, sees the room
            // above slide away through the ceiling grate (a horizontal neighbour always turns WITH you).
            d.firstStepIndex = 1;

            // ---------- bottom layer (dim red) ----------
            var start = b.Room(0, 0, 0, "Start", RoomType.Start);
            var b10 = b.Room(1, 0, 0, "B-South");
            var b20 = b.Room(2, 0, 0, "B-SouthEast", RoomType.Note);
            var b01 = b.Room(0, 0, 1, "B-West", RoomType.Note);
            var b11 = b.Room(1, 0, 1, "B-Center");
            var b21 = b.Room(2, 0, 1, "B-East");
            var b02 = b.Room(0, 0, 2, "B-NorthWest");
            var b12 = b.Room(1, 0, 2, "B-North");
            var b22 = b.Room(2, 0, 2, "B-NorthEast", RoomType.Key);

            start.west = ConnectionType.Exit;          // sealed door with 3 slots, light under it
            start.ceilingGrate = true;                 // look up: the first turn happens up there
            b.Door(start, b10).Door(start, b01);
            b.Door(b10, b20).Door(b10, b11);
            b.Door(b20, b21);
            b.Door(b01, b02);
            b.Rhythm(b21, b22, Bottom);                // opens after the bottom layer's own turn
            b.OneWay(b22, b12);                        // the key room lets you out, not back in
            b.Door(b12, b02).Door(b12, b11);
            b20.ceilingGrate = true; b20.ladder = true; // first way up
            b02.ceilingGrate = true;                    // a way back down from the middle
            b21.ceilingGrate = true;

            // ---------- middle layer (yellow), core in the centre ----------
            var m00 = b.Room(0, 1, 0, "M-SouthWest");
            var m10 = b.Room(1, 1, 0, "M-South", RoomType.Note);
            var m20 = b.Room(2, 1, 0, "M-SouthEast");
            var m01 = b.Room(0, 1, 1, "M-West");
            var m21 = b.Room(2, 1, 1, "M-East", RoomType.Note);
            var m02 = b.Room(0, 1, 2, "M-NorthWest", RoomType.Key);
            var m12 = b.Room(1, 1, 2, "M-North");
            var m22 = b.Room(2, 1, 2, "M-NorthEast");

            b.Door(m00, m10).Door(m10, m20).Door(m20, m21).Door(m21, m22);
            b.Door(m00, m01);
            b.OneWay(m01, m02);
            b.Door(m02, m12);
            b.Rhythm(m12, m22, Middle);
            m00.floorGrate = true;                      // seen from the start room
            m20.floorGrate = true;
            m02.floorGrate = true;
            m22.floorGrate = true;
            m10.floorGrate = true;
            m21.ceilingGrate = true; m21.ladder = true; // way up to the top
            m00.ceilingGrate = true;

            // ---------- top layer (cold white) ----------
            var t00 = b.Room(0, 2, 0, "T-SouthWest");
            var t10 = b.Room(1, 2, 0, "T-South", RoomType.Note);
            var t20 = b.Room(2, 2, 0, "T-SouthEast");
            var t01 = b.Room(0, 2, 1, "T-West", RoomType.Note);
            var t11 = b.Room(1, 2, 1, "T-Center");
            var t21 = b.Room(2, 2, 1, "T-East");
            var t02 = b.Room(0, 2, 2, "T-NorthWest", RoomType.Key);
            var t12 = b.Room(1, 2, 2, "T-North");
            var t22 = b.Room(2, 2, 2, "T-NorthEast");

            b.Door(t00, t10).Door(t00, t01).Door(t10, t11).Door(t10, t20);
            b.Door(t01, t02).Door(t11, t21).Door(t21, t22).Door(t22, t12).Door(t12, t02);
            t11.ceilingGrate = true; t11.ladder = true; // the ladder to nowhere
            t21.floorGrate = true;
            t20.floorGrate = true;
            t02.floorGrate = true;                      // drop down with the last fragment
            t00.floorGrate = true;

            d.notes.Add("The walls hum. Every few breaths, something turns. Listen, and wait for the grates to line up.");
            d.notes.Add("Count the chimes. One is the sky. Two is the middle. Three is the ground.");
            d.notes.Add("White above, yellow between, red below. The light tells you the floor.");
            d.notes.Add("Count the painted walls. Three is a corner. Two is an edge. One is a face.");
            d.notes.Add("Everything turns back. Four turns and a floor returns. Twelve and all of it does.");
            d.notes.Add("The way out is where you began.");
            return d;
        }

        /// <summary>
        /// Generated cube of any size for the cube-size profiling experiment (2^3 .. 5^3).
        /// Every horizontal neighbour pair gets a normal door, grates are scattered, one start room.
        /// </summary>
        public static LayoutData Generated(int size, int seed = 585)
        {
            if (size == 3) return Origin3();
            var rng = new Random(seed);
            var b = new Builder(size);
            var d = b.Data;
            for (int y = 0; y < size; y++)
                d.routine.Add(new RoutineStep(size - 1 - y, y % 2 == 0));
            var probe = new LayoutData { size = size };
            for (int y = 0; y < size; y++)
                for (int z = 0; z < size; z++)
                    for (int x = 0; x < size; x++)
                    {
                        if (probe.IsCore(new Cell(x, y, z))) continue;
                        var type = (x == 0 && y == 0 && z == 0) ? RoomType.Start : RoomType.Empty;
                        var r = b.Room(x, y, z, $"R{x}{y}{z}", type);
                        if (type == RoomType.Start) r.west = ConnectionType.Exit;
                        r.floorGrate = y > 0 && rng.NextDouble() < 0.35;
                        r.ceilingGrate = y < size - 1 && rng.NextDouble() < 0.35;
                        r.ladder = r.ceilingGrate && rng.NextDouble() < 0.5;
                    }
            foreach (var r in d.rooms)
            {
                var c = r.start;
                foreach (var dir in new[] { Dir.East, Dir.North })
                {
                    DirUtil.Delta(dir, out int dx, out int dz);
                    var n = new Cell(c.x + dx, c.y, c.z + dz);
                    if (n.x >= size || n.z >= size || probe.IsCore(n)) continue;
                    b.Door(r, b.At(n.x, n.y, n.z));
                }
            }
            return d;
        }
    }
}
