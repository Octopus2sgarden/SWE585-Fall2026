// ORIGIN - data-driven level: routine, interval, hatch/ladder layout, door types and key positions.
// A new layout needs no code changes: create one with Assets > Create > ORIGIN > Cube Layout
// (or ORIGIN > Create Default Layout Asset) and assign it to the GameBootstrap.
using Origin.Core;
using UnityEngine;

namespace Origin.Game
{
    [CreateAssetMenu(menuName = "ORIGIN/Cube Layout", fileName = "CubeLayout")]
    public class CubeLayout : ScriptableObject
    {
        public LayoutData data = DefaultLayouts.Origin3();

        [ContextMenu("Reset to the designed Origin layout")]
        void ResetToDefault() => data = DefaultLayouts.Origin3();
    }
}
