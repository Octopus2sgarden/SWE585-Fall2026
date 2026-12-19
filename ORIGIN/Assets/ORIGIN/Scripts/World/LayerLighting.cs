// ORIGIN - "when will something move?": only the lights of the layer about to turn flicker
// during the warning, and dim slightly while it turns. Listens to events, holds no game logic.
using Origin.Game;
using UnityEngine;

namespace Origin.World
{
    public class LayerLighting : MonoBehaviour
    {
        public CubeWorld World;
        int flickerLayer = -1;
        int turningLayer = -1;
        float flickerUntil;

        void OnEnable()
        {
            GameEvents.OnRotationWarning += OnWarning;
            GameEvents.OnRotationStarted += OnStarted;
            GameEvents.OnRotationComplete += OnComplete;
        }

        void OnDisable()
        {
            GameEvents.OnRotationWarning -= OnWarning;
            GameEvents.OnRotationStarted -= OnStarted;
            GameEvents.OnRotationComplete -= OnComplete;
        }

        void OnWarning(int layer) { flickerLayer = layer; flickerUntil = Time.time + World.Layout.warningLead; }
        void OnStarted(int layer, bool cw) { flickerLayer = -1; turningLayer = layer; }
        void OnComplete(int layer) { turningLayer = -1; Restore(layer); }

        void Restore(int layer)
        {
            foreach (var r in World.Rooms) if (r.Layer == layer) r.SetLightScale(1f);
        }

        void Update()
        {
            if (World == null) return;
            if (flickerLayer >= 0)
            {
                if (Time.time > flickerUntil) { Restore(flickerLayer); flickerLayer = -1; }
                else
                {
                    // irregular flicker: mostly on, short drops
                    float n = Mathf.PerlinNoise(Time.time * 14f, flickerLayer * 3.1f);
                    float s = n < 0.35f ? 0.15f : (n < 0.5f ? 0.6f : 1f);
                    foreach (var r in World.Rooms) if (r.Layer == flickerLayer) r.SetLightScale(s);
                }
            }
            if (turningLayer >= 0)
            {
                float s = 0.7f + 0.1f * Mathf.Sin(Time.time * 20f);
                foreach (var r in World.Rooms) if (r.Layer == turningLayer) r.SetLightScale(s);
            }
        }
    }
}
