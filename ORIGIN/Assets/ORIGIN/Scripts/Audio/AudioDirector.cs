// ORIGIN - plays sounds in reaction to game events. Holds no game logic.
// Chimes before each turn: 1 for the top layer, 2 for the middle, 3 for the bottom.
using System;
using Origin.Game;
using Origin.World;
using UnityEngine;

namespace Origin.Audio
{
    public class AudioDirector : MonoBehaviour
    {
        public static AudioDirector Instance { get; private set; }
        public static event Action<string> Caption;

        public CubeWorld World;
        AudioSource[] pool;
        int next;
        AudioSource rumble;
        AudioSource chime;   // 2D: the turn warning must be heard everywhere in the cube

        void Awake()
        {
            Instance = this;
            pool = new AudioSource[20];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 1.5f;
                s.maxDistance = 30f;
                pool[i] = s;
            }
            var rg = new GameObject("Rumble");
            rg.transform.SetParent(transform, false);
            rumble = rg.AddComponent<AudioSource>();
            rumble.playOnAwake = false;
            rumble.spatialBlend = 0.6f;
            rumble.minDistance = 4f;
            rumble.maxDistance = 40f;

            var cg = new GameObject("Chime");
            cg.transform.SetParent(transform, false);
            chime = cg.AddComponent<AudioSource>();
            chime.playOnAwake = false;
            chime.spatialBlend = 0f;
            chime.volume = 1f;
            chime.priority = 0;        // never stolen by footsteps or wind
            chime.dopplerLevel = 0f;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Subscribe()
        {
            GameEvents.OnRotationWarning += OnWarning;
            GameEvents.OnRotationStarted += OnStarted;
        }

        public static void PlayAt(Sfx s, Vector3 pos, float volume, float pitch = 1f)
        {
            if (Instance == null) return;
            Instance.Play(s, pos, volume, pitch);
        }

        void Play(Sfx s, Vector3 pos, float volume, float pitch)
        {
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.transform.position = pos;
            src.pitch = pitch * UnityEngine.Random.Range(0.96f, 1.04f);
            src.spatialBlend = 1f;
            src.PlayOneShot(ProceduralAudio.Get(s), volume);
        }

        void OnWarning(int layer)
        {
            if (World == null) return;
            int count = World.Grid.Size - layer;            // top = 1 chime ... bottom = N chimes
            StartCoroutine(Chimes(count));
            Caption?.Invoke(count == 1 ? "a single chime" : $"{count} chimes");
        }

        System.Collections.IEnumerator Chimes(int count)
        {
            // Used to be a 3D sound at the core: too quiet in the outer rooms. Now a 2D source at full volume.
            var clip = ProceduralAudio.Get(Sfx.Chime);
            for (int i = 0; i < count; i++)
            {
                chime.pitch = 1f;
                var gm = GameManager.Instance;
                bool outside = gm != null && (gm.State == GameState.MainMenu || gm.State == GameState.End);
                chime.PlayOneShot(clip, outside ? 0.4f : 1f);   // softer in the menu orbit / ending
                yield return new WaitForSeconds(0.6f);
            }
        }

        void OnStarted(int layer, bool cw)
        {
            if (World == null) return;
            rumble.transform.position = World.LayerPivots[layer].position + Vector3.up * 2f;
            rumble.clip = ProceduralAudio.Get(Sfx.Rumble);
            rumble.volume = 0.9f;
            rumble.Play();
            Caption?.Invoke("the walls grind");
        }

        /// <summary>A looping 3D source attached to a transform (melody, whisper, wind).</summary>
        public static AudioSource Loop(Transform parent, Vector3 localPos, Sfx s, float volume, float minD, float maxD)
        {
            var go = new GameObject("Loop " + s);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = ProceduralAudio.Get(s);
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minD;
            src.maxDistance = maxD;
            src.volume = volume;
            src.dopplerLevel = 0f;
            src.Play();
            return src;
        }
    }
}
