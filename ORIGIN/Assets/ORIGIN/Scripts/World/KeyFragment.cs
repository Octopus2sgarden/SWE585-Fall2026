// ORIGIN - one of the three key fragments. Rotates with its room like everything else.
using Origin.Audio;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class KeyFragment : MonoBehaviour, IInteractable
    {
        public Transform Visual;
        Vector3 basePos;
        bool taken;

        void Start() { if (Visual != null) basePos = Visual.localPosition; }

        void Update()
        {
            if (Visual == null) return;
            Visual.localPosition = basePos + Vector3.up * (Mathf.Sin(Time.time * 1.7f) * 0.08f);
            Visual.Rotate(0f, 40f * Time.deltaTime, 0f, Space.Self);
        }

        public string Prompt => "[E] Take the fragment";
        public bool CanInteract => !taken;

        public void Interact(PlayerController player)
        {
            if (taken) return;
            taken = true;
            AudioDirector.PlayAt(Sfx.Pickup, transform.position, 0.9f);
            GameManager.Instance?.CollectKey();
            var room = GetComponentInParent<RoomView>();
            foreach (var r in GetComponentsInChildren<Renderer>()) room?.RemoveRenderer(r);
            foreach (var l in GetComponentsInChildren<Light>())
            {
                int i = room != null ? room.Lights.IndexOf(l) : -1;
                if (i >= 0) { room.Lights.RemoveAt(i); room.LightBaseIntensity.RemoveAt(i); }
            }
            Destroy(gameObject);
        }
    }
}
