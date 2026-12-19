// ORIGIN - places a model (prefab or FBX) from the OriginTheme inside a room.
// Models come from anywhere (Asset Store, Sketchfab, Blender), so their size, pivot and physics are
// unknown: this scales them to a target size, stands them on the floor, and makes sure nothing
// falls or drifts away from its room while the layer turns (rigidbodies are made kinematic).
using UnityEngine;

namespace Origin.World
{
    public static class PropUtil
    {
        /// <summary>Spawns a prop standing on the floor at a room-local point.</summary>
        public static GameObject SpawnOnFloor(GameObject prefab, Transform room, Vector3 floorPoint, float yaw, float fitSize) =>
            Spawn(prefab, room, floorPoint, yaw, fitSize, true, false);

        /// <param name="fitSize">Largest side after scaling, in metres; 0 keeps the model's own scale.</param>
        /// <param name="keepColliders">Floor props keep their colliders (they block the player); held items lose them.</param>
        /// <param name="centerOnPoint">true: the model's centre sits on the point; false: its bottom does.</param>
        public static GameObject Spawn(GameObject prefab, Transform parent, Vector3 localPoint, float yaw, float fitSize, bool keepColliders, bool centerOnPoint)
        {
            var go = Object.Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.localPosition = localPoint;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;

            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.useGravity = false; }
            if (!keepColliders)
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);

            if (!LocalBounds(go, parent, out var b)) return go;
            if (fitSize > 0f)
            {
                float largest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (largest > 1e-4f)
                {
                    go.transform.localScale *= fitSize / largest;
                    LocalBounds(go, parent, out b);
                }
            }
            // move it so its bottom (or centre) is exactly on the requested point
            var target = localPoint;
            var anchor = centerOnPoint ? b.center : new Vector3(b.center.x, b.min.y, b.center.z);
            go.transform.localPosition += target - anchor;
            return go;
        }

        /// <summary>Bounds of all renderers of an object, in the parent's local space.</summary>
        public static bool LocalBounds(GameObject go, Transform space, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var wb = r.bounds;
                var c = wb.center; var e = wb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    var p = space.InverseTransformPoint(corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return any;
        }
    }
}
