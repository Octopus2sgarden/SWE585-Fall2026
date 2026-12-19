// ORIGIN - the player's body for the ending shot only. During play the player has no body
// (first person); when the exit opens, this dark figure walks out of the doorway into the light,
// lit from behind so it reads as a silhouette and throws a long shadow onto the walkway outside.
// Everything is parented to the exit door frame, so it turns with the start room afterwards.
using UnityEngine;
using static Origin.World.CubeMetrics;

namespace Origin.World
{
    public class EndingFigure : MonoBehaviour
    {
        Transform legL, legR, armL, armR, body;
        float targetZ, speed = 0.75f, phase;
        public bool Walking { get; private set; }

        public static EndingFigure Build(Transform exitFrame, float startX, float startZ)
        {
            var dark = MaterialLibrary.Lit(new Color(0.035f, 0.035f, 0.04f), 0.1f);

            // long pale walkway: something for the shadow to fall on
            var walk = RoomBuilder.Box(exitFrame, "ShadowWalkway", new Vector3(0f, T * 0.5f - 0.005f, T * 0.5f + 3.2f + 5f), new Vector3(3.2f, T, 10f),
                MaterialLibrary.Lit(new Color(0.62f, 0.6f, 0.56f), 0.1f), false);
            walk.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // warm light from inside the room, behind the figure, casting its shadow outward
            var lg = new GameObject("EndingBacklight");
            lg.transform.SetParent(exitFrame, false);
            lg.transform.localPosition = new Vector3(0f, T + 2.35f, -2.8f);
            lg.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.9f, 0.72f);
            l.intensity = 9f;
            l.range = 22f;
            l.spotAngle = 75f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 1f;

            var root = new GameObject("PlayerFigure");
            root.transform.SetParent(exitFrame, false);
            root.transform.localPosition = new Vector3(startX, T, startZ);
            root.transform.localRotation = Quaternion.identity;   // facing outward (+z of the frame)
            var f = root.AddComponent<EndingFigure>();
            f.targetZ = startZ;

            f.body = new GameObject("Body").transform;
            f.body.SetParent(root.transform, false);
            Part(f.body, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.18f, 0f), new Vector3(0.42f, 0.36f, 0.26f), dark);
            Part(f.body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.64f, 0f), new Vector3(0.23f, 0.26f, 0.24f), dark);
            f.legL = Limb(f.body, "LegL", new Vector3(-0.1f, 0.86f, 0f), 0.86f, 0.15f, dark);
            f.legR = Limb(f.body, "LegR", new Vector3(0.1f, 0.86f, 0f), 0.86f, 0.15f, dark);
            f.armL = Limb(f.body, "ArmL", new Vector3(-0.27f, 1.44f, 0f), 0.66f, 0.1f, dark);
            f.armR = Limb(f.body, "ArmR", new Vector3(0.27f, 1.44f, 0f), 0.66f, 0.1f, dark);
            return f;
        }

        static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>A limb hanging from a pivot (hip or shoulder) so it can swing.</summary>
        static Transform Limb(Transform parent, string name, Vector3 pivot, float length, float width, Material mat)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = pivot;
            Part(p, PrimitiveType.Capsule, name + "Mesh", new Vector3(0f, -length * 0.5f, 0f), new Vector3(width, length * 0.5f, width), mat);
            return p;
        }

        public void WalkTo(float z, float metersPerSecond)
        {
            targetZ = z;
            speed = metersPerSecond;
            Walking = true;
        }

        void Update()
        {
            var lp = transform.localPosition;
            if (Walking)
            {
                lp.z = Mathf.MoveTowards(lp.z, targetZ, speed * Time.deltaTime);
                lp.x = Mathf.MoveTowards(lp.x, 0f, speed * 0.5f * Time.deltaTime);
                transform.localPosition = lp;
                phase += Time.deltaTime * speed * 5.5f;
                if (Mathf.Abs(lp.z - targetZ) < 0.001f) Walking = false;
            }
            else phase = Mathf.MoveTowards(phase, Mathf.Round(phase / Mathf.PI) * Mathf.PI, Time.deltaTime * 4f);

            float s = Mathf.Sin(phase);
            legL.localRotation = Quaternion.Euler(28f * s, 0f, 0f);
            legR.localRotation = Quaternion.Euler(-28f * s, 0f, 0f);
            armL.localRotation = Quaternion.Euler(-22f * s, 0f, 4f);
            armR.localRotation = Quaternion.Euler(22f * s, 0f, -4f);
            body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(phase)) * 0.03f, 0f);
        }
    }
}
