// ORIGIN - a floor hatch (drop down) or a ceiling grate. It can only open when the
// room above/below has the matching grate lined up; CubeWorld opens both halves together.
using Origin.Audio;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class GrateHatch : MonoBehaviour, IInteractable
    {
        public enum Kind { Floor, Ceiling }
        public enum HatchState { Closed, Opening, Open, Closing }

        public RoomView Room;
        public Kind Where;
        public Transform Panel;
        public HatchState State { get; private set; } = HatchState.Closed;

        float t;
        Vector3 closedPos;
        static readonly Vector3 Slide = new Vector3(CubeMetrics.Hole + 0.1f, 0f, 0f);

        bool inited;
        void EnsureInit()
        {
            if (inited || Panel == null) return;
            closedPos = Panel.localPosition;
            inited = true;
        }

        public bool IsOpen => State == HatchState.Open || State == HatchState.Opening;

        public void SetOpen(bool open)
        {
            if (open && (State == HatchState.Closed || State == HatchState.Closing)) { State = HatchState.Opening; Sound(); }
            if (!open && (State == HatchState.Open || State == HatchState.Opening)) { State = HatchState.Closing; Sound(); }
        }

        void Sound()
        {
            if (Room.Visible) AudioDirector.PlayAt(Sfx.Clank, transform.position, 0.7f);
        }

        void Update()
        {
            EnsureInit();
            switch (State)
            {
                case HatchState.Opening:
                    t = Mathf.MoveTowards(t, 1f, Time.deltaTime * 2.5f);
                    if (t >= 1f) State = HatchState.Open;
                    break;
                case HatchState.Closing:
                    t = Mathf.MoveTowards(t, 0f, Time.deltaTime * 2.5f);
                    if (t <= 0f) State = HatchState.Closed;
                    break;
            }
            if (Panel != null) Panel.localPosition = closedPos + Slide * (t * t * (3f - 2f * t));
        }

        // Only the floor hatch is used directly. Ceiling grates are opened from the ladder.
        public string Prompt => Where == Kind.Floor ? (IsOpen ? "" : "[E] Pull the hatch release") : "";
        public bool CanInteract => Where == Kind.Floor && !IsOpen;

        public void Interact(PlayerController player)
        {
            if (Where != Kind.Floor) return;
            if (!Room.World.TryOpenBelow(Room.Id))
            {
                AudioDirector.PlayAt(Sfx.Rattle, transform.position, 0.8f);
                int upperId = Room.Id;
                var rc = Game.RotationController.Active;
                string hint = rc != null ? rc.AlignHint(g => g.AlignedBelow(upperId) >= 0) : "";
                Game.GameEvents.Message("The hatch rattles but holds." + (hint.Length > 0 ? hint : " Nothing lines up below."));
            }
        }
    }
}
