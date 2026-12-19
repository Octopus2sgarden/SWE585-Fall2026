// ORIGIN - room dimensions shared by the builder, the player and the culling code.
namespace Origin.World
{
    public static class CubeMetrics
    {
        public const float Pitch = 8f;        // horizontal distance between room centres
        public const float Height = 4.6f;     // vertical distance between layers
        public const float T = 0.2f;          // wall / slab thickness
        public const float DoorWidth = 1.6f;
        public const float DoorHeight = 2.5f;
        public const float Hole = 1.6f;       // grate / hatch opening
        public const float Half = Pitch * 0.5f;
        public const float FloorTop = T;                // local y of the walkable floor
        public const float CeilingBottom = Height - T;  // local y of the ceiling surface
    }
}
