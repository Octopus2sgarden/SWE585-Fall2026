// ORIGIN - the machine in the centre of the cube that drives the rotations.
// Seen through the grills of the rooms around it. Speeds up before every turn.
using System.Collections.Generic;
using Origin.Audio;
using Origin.Game;
using UnityEngine;

namespace Origin.World
{
    public class CoreMachine : MonoBehaviour
    {
        struct Gear { public Transform t; public Vector3 axis; public float speed; }
        readonly List<Gear> gears = new List<Gear>();
        float speedMul = 1f, targetMul = 1f;
        Light glow;
        public AudioSource Hum { get; private set; }

        public static CoreMachine Build(Transform parent, Vector3 floorLocal)
        {
            var go = new GameObject("Core Machine");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = floorLocal + new Vector3(0f, CubeMetrics.Height * 0.5f, 0f);
            var core = go.AddComponent<CoreMachine>();
            core.Construct();
            return core;
        }

        void Construct()
        {
            var brass = MaterialLibrary.ForSurface(SurfaceKind.Brass);
            var iron = MaterialLibrary.Lit(new Color(0.25f, 0.24f, 0.23f), 0.5f, 0.9f);
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = "Shaft";
            shaft.transform.SetParent(transform, false);
            shaft.transform.localScale = new Vector3(0.5f, CubeMetrics.Height * 0.5f, 0.5f);
            shaft.GetComponent<Renderer>().sharedMaterial = iron;
            Destroy(shaft.GetComponent<Collider>());

            // four big gears facing the four grilled walls, one above and one below
            AddGear(new Vector3(0f, 0f, -2.2f), Quaternion.Euler(90f, 0f, 0f), 2.6f, brass, 20f);
            AddGear(new Vector3(0f, 0f, 2.2f), Quaternion.Euler(90f, 0f, 0f), 2.6f, iron, -20f);
            AddGear(new Vector3(-2.2f, 0.3f, 0f), Quaternion.Euler(0f, 0f, 90f), 2.2f, iron, 26f);
            AddGear(new Vector3(2.2f, -0.3f, 0f), Quaternion.Euler(0f, 0f, 90f), 2.2f, brass, -26f);
            AddGear(new Vector3(0.6f, 1.6f, 0.4f), Quaternion.identity, 3f, brass, 14f);
            AddGear(new Vector3(-0.6f, -1.6f, -0.4f), Quaternion.identity, 3f, iron, -14f);

            var lg = new GameObject("CoreGlow");
            lg.transform.SetParent(transform, false);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.55f, 0.2f);
            glow.range = 7f;
            glow.intensity = 1.6f;
            glow.shadows = LightShadows.None;

            Hum = gameObject.AddComponent<AudioSource>();
            Hum.clip = ProceduralAudio.Get(Sfx.CoreHum);
            Hum.loop = true;
            Hum.spatialBlend = 1f;
            Hum.rolloffMode = AudioRolloffMode.Linear;
            Hum.minDistance = 3f;
            Hum.maxDistance = 22f;
            Hum.volume = 0.45f;
            Hum.Play();
        }

        void AddGear(Vector3 pos, Quaternion rot, float diameter, Material mat, float speed)
        {
            var root = new GameObject("Gear").transform;
            root.SetParent(transform, false);
            root.localPosition = pos;
            root.localRotation = rot;
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.transform.SetParent(root, false);
            disc.transform.localScale = new Vector3(diameter, 0.08f, diameter);
            disc.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(disc.GetComponent<Collider>());
            int teeth = Mathf.RoundToInt(diameter * 6f);
            for (int i = 0; i < teeth; i++)
            {
                float a = i * Mathf.PI * 2f / teeth;
                var tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tooth.transform.SetParent(root, false);
                tooth.transform.localPosition = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (diameter * 0.5f + 0.06f);
                tooth.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                tooth.transform.localScale = new Vector3(0.18f, 0.12f, 0.14f);
                tooth.GetComponent<Renderer>().sharedMaterial = mat;
                Destroy(tooth.GetComponent<Collider>());
            }
            gears.Add(new Gear { t = root, axis = Vector3.up, speed = speed });
        }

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

        void OnWarning(int layer) => targetMul = 4f;
        void OnStarted(int layer, bool cw) => targetMul = 6f;
        void OnComplete(int layer) => targetMul = 1f;

        void Update()
        {
            speedMul = Mathf.MoveTowards(speedMul, targetMul, Time.deltaTime * 3f);
            foreach (var g in gears) g.t.Rotate(g.axis, g.speed * speedMul * Time.deltaTime, Space.Self);
            if (glow != null) glow.intensity = 1.4f + 0.25f * speedMul + Mathf.Sin(Time.time * 7f) * 0.05f * speedMul;
            if (Hum != null) Hum.pitch = 0.8f + 0.1f * speedMul;
        }
    }
}
