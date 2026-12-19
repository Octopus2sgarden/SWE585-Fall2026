// ORIGIN - the scene side of one room. Holds no game rules: it caches what the culling,
// lighting and rotation systems need to touch, and the room's openings.
using System.Collections.Generic;
using Origin.Core;
using UnityEngine;

namespace Origin.World
{
    public class RoomView : MonoBehaviour
    {
        public int Id;
        public RoomDef Def;
        public int Layer;
        public CubeWorld World;

        public readonly List<Light> Lights = new List<Light>();
        public readonly List<float> LightBaseIntensity = new List<float>();
        public readonly List<DoorPanel> Doors = new List<DoorPanel>();
        public GrateHatch FloorHatch;
        public GrateHatch CeilingGrate;
        public Ladder Ladder;
        public ExitDoor Exit;

        readonly List<Renderer> renderers = new List<Renderer>();
        bool visible = true;
        float lightScale = 1f;
        public bool Visible => visible;

        public void CacheRenderers()
        {
            renderers.Clear();
            GetComponentsInChildren(true, renderers);
        }

        /// <summary>Chalk marks register here so culling hides them with their room.</summary>
        public void AddRenderer(Renderer r)
        {
            renderers.Add(r);
            r.enabled = visible;
        }

        public void RemoveRenderer(Renderer r) => renderers.Remove(r);

        public void AddLight(Light l)
        {
            Lights.Add(l);
            LightBaseIntensity.Add(l.intensity);
        }

        public void SetVisible(bool v)
        {
            if (v == visible) return;
            visible = v;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].enabled = v;
            for (int i = 0; i < Lights.Count; i++)
                Lights[i].enabled = v;
        }

        /// <summary>Scales every light in the room (used for the pre-rotation flicker).</summary>
        public void SetLightScale(float s)
        {
            if (Mathf.Approximately(s, lightScale)) return;
            lightScale = s;
            for (int i = 0; i < Lights.Count; i++)
                Lights[i].intensity = LightBaseIntensity[i] * s;
        }

        public Vector3 FloorCenter => transform.TransformPoint(new Vector3(0f, CubeMetrics.FloorTop, 0f));
    }
}
