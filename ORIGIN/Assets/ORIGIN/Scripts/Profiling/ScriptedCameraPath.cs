// ORIGIN - deterministic fly-through used for every profiling run, so each configuration sees
// the same rooms for the same amount of time. Visits room cells layer by layer in a snake order.
using System.Collections.Generic;
using Origin.Core;
using Origin.World;
using UnityEngine;

namespace Origin.Profiling
{
    public class ScriptedCameraPath : MonoBehaviour
    {
        public Transform Target;
        public float Speed = 2.6f;
        readonly List<Vector3> points = new List<Vector3>();
        float distance;

        public void Build(CubeWorld world)
        {
            points.Clear();
            int n = world.Grid.Size;
            for (int y = 0; y < n; y++)
                for (int zi = 0; zi < n; zi++)
                {
                    int z = y % 2 == 0 ? zi : n - 1 - zi;
                    for (int xi = 0; xi < n; xi++)
                    {
                        int x = zi % 2 == 0 ? xi : n - 1 - xi;
                        var c = new Cell(x, y, z);
                        if (world.Layout.IsCore(c)) continue;
                        var local = world.CellLocal(c) + new Vector3(0f, y * CubeMetrics.Height + 1.7f, 0f);
                        points.Add(world.transform.TransformPoint(local));
                    }
                }
            distance = 0f;
            Apply(0f);
        }

        void Update()
        {
            if (points.Count < 2 || Target == null) return;
            distance += Speed * Time.deltaTime;
            Apply(distance);
        }

        void Apply(float d)
        {
            if (points.Count < 2 || Target == null) return;
            // walk along the polyline (looping back to the start)
            float total = 0f;
            for (int i = 0; i < points.Count; i++) total += Vector3.Distance(points[i], points[(i + 1) % points.Count]);
            d %= total;
            for (int i = 0; i < points.Count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                float seg = Vector3.Distance(a, b);
                if (d <= seg)
                {
                    float u = seg > 0f ? d / seg : 0f;
                    Target.position = Vector3.Lerp(a, b, u);
                    var dir = b - a; dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    // look along the path with a slow deterministic sweep so walls and doors are in view
                    float sweep = Mathf.Sin(d * 0.35f) * 50f;
                    Target.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Sin(d * 0.21f) * 12f, sweep, 0f);
                    return;
                }
                d -= seg;
            }
        }
    }
}
