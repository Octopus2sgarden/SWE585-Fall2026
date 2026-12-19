// ORIGIN - pure C# core (no UnityEngine dependency, unit-testable outside Unity).
using System;
using System.Collections.Generic;

namespace Origin.Core
{
    /// <summary>Horizontal directions, ordered clockwise when seen from above.
    /// North = +Z, East = +X, South = -Z, West = -X. A clockwise quarter turn adds 1.</summary>
    public enum Dir { North = 0, East = 1, South = 2, West = 3 }

    /// <summary>What sits in one wall opening of a room (in the room's local frame).</summary>
    public enum ConnectionType
    {
        Wall = 0,     // solid wall
        Normal = 1,   // always open (if the facing room also has an opening)
        Rhythm = 2,   // opens for a few seconds after a specific layer's turn
        OneWay = 3,   // can be passed only from this room outward
        Exit = 4      // the sealed exit door of the start room (must face outside)
    }

    public enum RoomType { Empty = 0, Note = 1, Key = 2, Start = 3, Puzzle = 4 }

    [Serializable]
    public struct Cell : IEquatable<Cell>
    {
        public int x, y, z;
        public Cell(int x, int y, int z) { this.x = x; this.y = y; this.z = z; }
        public bool Equals(Cell o) => x == o.x && y == o.y && z == o.z;
        public override bool Equals(object obj) => obj is Cell c && Equals(c);
        public override int GetHashCode() => (x * 73856093) ^ (y * 19349663) ^ (z * 83492791);
        public override string ToString() => $"({x},{y},{z})";
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
    }

    /// <summary>Static description of one room. Sides are in the room's LOCAL frame
    /// (orientation 0 = local north faces world north).</summary>
    [Serializable]
    public class RoomDef
    {
        public int id;
        public string name = "";
        public RoomType type = RoomType.Empty;
        public Cell start;              // cell at time 0
        public int orientation;         // quarter turns clockwise at time 0
        public ConnectionType north, east, south, west;
        public bool floorGrate;         // hatch in the floor (drop down)
        public bool ceilingGrate;       // grate in the ceiling
        public bool ladder;             // ladder under the ceiling grate (climb up)
        public int rhythmLayer = -1;    // rhythm doors of this room open after this layer turns

        public ConnectionType GetLocal(Dir d)
        {
            switch (d)
            {
                case Dir.North: return north;
                case Dir.East: return east;
                case Dir.South: return south;
                default: return west;
            }
        }

        public void SetLocal(Dir d, ConnectionType t)
        {
            switch (d)
            {
                case Dir.North: north = t; break;
                case Dir.East: east = t; break;
                case Dir.South: south = t; break;
                default: west = t; break;
            }
        }

        public RoomDef Clone() => (RoomDef)MemberwiseClone();
    }

    [Serializable]
    public struct RoutineStep
    {
        public int layer;       // 0 = bottom
        public bool clockwise;  // seen from above
        public RoutineStep(int layer, bool clockwise) { this.layer = layer; this.clockwise = clockwise; }
        public override string ToString() => $"L{layer}{(clockwise ? "cw" : "ccw")}";
    }

    /// <summary>Everything needed to build a level. Wrapped by the CubeLayout ScriptableObject.</summary>
    [Serializable]
    public class LayoutData
    {
        public int size = 3;
        public float rotationInterval = 18f;
        public float warningLead = 3f;
        public float rotationDuration = 4f;
        public float rhythmOpenSeconds = 14f;
        public int firstStepIndex = 0;
        public List<RoutineStep> routine = new List<RoutineStep>();
        public List<RoomDef> rooms = new List<RoomDef>();
        public List<string> notes = new List<string>();
        public string topLadderNote = "There is no up. Only down.";

        public bool IsCore(Cell c)
        {
            if (size % 2 == 0) return false;
            int m = size / 2;
            return c.x == m && c.y == m && c.z == m;
        }
    }

    public static class DirUtil
    {
        public static readonly Dir[] All = { Dir.North, Dir.East, Dir.South, Dir.West };

        public static Dir Rotate(Dir d, int quarterTurnsCw) => (Dir)((((int)d + quarterTurnsCw) % 4 + 4) % 4);
        public static Dir Opposite(Dir d) => Rotate(d, 2);

        public static void Delta(Dir d, out int dx, out int dz)
        {
            switch (d)
            {
                case Dir.North: dx = 0; dz = 1; break;
                case Dir.East: dx = 1; dz = 0; break;
                case Dir.South: dx = 0; dz = -1; break;
                default: dx = -1; dz = 0; break;
            }
        }
    }
}
