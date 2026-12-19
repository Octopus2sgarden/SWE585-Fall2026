// ORIGIN - the sealed door of the start room. Three empty slots, light leaking underneath.
// Nothing says it is the exit.
using Origin.Audio;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class ExitDoor : MonoBehaviour, IInteractable
    {
        public Transform Panel;
        public Renderer[] Slots;
        public Material SlotEmpty, SlotFilled;
        public Light Leak;
        public GameObject Outside;   // landing and light, shown once the door opens

        bool unlocked, finaleStarted;
        float t;
        /// <summary>0 = closed, 1 = fully open.</summary>
        public float OpenAmount => t;
        Vector3 closedPos;

        bool inited;

        void OnEnable()
        {
            GameEvents.OnFragmentInserted += UpdateSlots;
            GameEvents.OnDoorUnlocked += Unlock;
        }

        void OnDisable()
        {
            GameEvents.OnFragmentInserted -= UpdateSlots;
            GameEvents.OnDoorUnlocked -= Unlock;
        }

        void UpdateSlots(int filled)
        {
            for (int i = 0; i < Slots.Length; i++) Slots[i].sharedMaterial = i < filled ? SlotFilled : SlotEmpty;
            AudioDirector.PlayAt(Sfx.Slot, transform.position, 1f);
        }

        // The third fragment: the room shudders, cubes rain from the ceiling, then the door opens.
        void Unlock()
        {
            if (finaleStarted) return;
            finaleStarted = true;
            StartCoroutine(Finale());
        }

        System.Collections.IEnumerator Finale()
        {
            var room = GetComponentInParent<RoomView>();
            var rot = RotationController.Active;
            if (rot != null)
            {
                rot.Running = false;                       // nothing turns any more
                while (rot.IsRotating) yield return null;  // a turn in progress finishes first
            }
            AudioDirector.PlayAt(Sfx.Rumble, transform.position + Vector3.up * 2f, 1f);
            GameEvents.Message("The room shudders.");
            yield return FallingCubes.ShakeCamera(1.4f, 0.7f);
            var cubes = FallingCubeSettings.EffectiveCount() > 0 ? FallingCubes.Begin(room) : null;
            StartCoroutine(FallingCubes.ShakeCamera(FallingCubes.PourDuration, 0.35f));
            if (cubes != null) yield return cubes.WaitForPour(1.2f);
            Open();
        }

        void Open()
        {
            unlocked = true;
            if (Outside != null) Outside.SetActive(true);
            AudioDirector.PlayAt(Sfx.Unlock, transform.position, 1f);
            GameEvents.Message("The door gives way. Light pours in.");
        }

        void Update()
        {
            if (!inited && Panel != null) { closedPos = Panel.localPosition; inited = true; }
            if (unlocked && t < 1f)
            {
                t = Mathf.MoveTowards(t, 1f, Time.deltaTime * 0.5f);
                if (Panel != null) Panel.localPosition = closedPos + Vector3.up * (CubeMetrics.DoorHeight * 0.98f * (t * t * (3f - 2f * t)));
                if (Leak != null) Leak.intensity = Mathf.Lerp(1.2f, 4f, t);
            }
            if (Leak != null && !unlocked) Leak.intensity = 1.1f + Mathf.Sin(Time.time * 0.9f) * 0.15f;

            // Step through the doorway: the ending begins.
            var p = PlayerController.Active;
            if (unlocked && p != null && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
            {
                var local = transform.InverseTransformPoint(p.transform.position);
                if (local.z > 0.9f && Mathf.Abs(local.x) < 2f) GameManager.Instance.BeginEnding();
            }
        }

        public string Prompt
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm == null || unlocked) return "";
                int carried = gm.KeysCollected - gm.KeysInserted;
                if (carried > 0) return carried == 1 ? "[E] Place the fragment in a slot" : $"[E] Place {carried} fragments in the slots";
                return gm.KeysInserted == 0 ? "[E] Try the door" : "";
            }
        }

        public bool CanInteract => !unlocked && !string.IsNullOrEmpty(Prompt);

        public void Interact(PlayerController player)
        {
            var gm = GameManager.Instance;
            if (gm == null || unlocked) return;
            if (gm.KeysCollected - gm.KeysInserted <= 0)
            {
                AudioDirector.PlayAt(Sfx.Rattle, transform.position, 0.8f);
                GameEvents.Message("Sealed. Three empty slots, shaped like broken pieces of something.");
                return;
            }
            bool open = gm.InsertFragments();
            if (!open) GameEvents.Message($"The slot accepts it. {gm.KeysRequired - gm.KeysInserted} still empty.");
        }
    }
}
