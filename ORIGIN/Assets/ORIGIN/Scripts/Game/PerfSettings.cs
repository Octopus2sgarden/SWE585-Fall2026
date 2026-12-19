// ORIGIN - the three profiling parameters (plus the collider mode for the rotation-spike test).
// Set from the debug menu (F1) or by the benchmark runner; the world is rebuilt to apply them.
namespace Origin.Game
{
    public static class PerfSettings
    {
        /// <summary>Cube edge length in rooms. Test parameter only: the game itself is always 3.</summary>
        public static int CubeSize = 3;
        /// <summary>Real-time shadowed lights per room: 0, 1 or 2.</summary>
        public static int ShadowedLightsPerRoom = 1;
        /// <summary>Room-based visibility culling (current room + neighbours only).</summary>
        public static bool VisibilityCulling = true;
        /// <summary>Each layer carries a kinematic Rigidbody so its colliders move as one compound body.</summary>
        public static bool KinematicLayers = true;

        public static string Describe() =>
            $"size={CubeSize} shadows={ShadowedLightsPerRoom} culling={(VisibilityCulling ? "on" : "off")} colliders={(KinematicLayers ? "kinematic" : "static")}";

        public static void ResetToGameDefaults()
        {
            CubeSize = 3; ShadowedLightsPerRoom = 1; VisibilityCulling = true; KinematicLayers = true;
        }
    }
}
