// ORIGIN - one doorway of one room. Small state machine per opening:
// Locked (nothing usable behind it) / Closed / Opening / Open / Closing.
// It re-resolves which room it opens into from the grid after every turn (OnRotationComplete).
using Origin.Audio;
using Origin.Core;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public enum DoorState { Locked, Closed, Opening, Open, Closing }

    public class DoorPanel : MonoBehaviour
    {
        public RoomView Room;
        public Dir LocalSide;
        public ConnectionType Type;
        public Transform Panel;
        public Renderer Indicator;
        public Material IndicatorOn, IndicatorOff;

        public DoorState State { get; private set; } = DoorState.Closed;
        public int OpensInto { get; private set; } = -1;

        float t;                // 0 = closed, 1 = open
        float rhythmOpenUntil = -1f;
        static float lastRhythmMessage = -100f;
        Vector3 closedPos;
        const float Speed = 1.8f;
        static readonly Vector3 SlideOffset = new Vector3(CubeMetrics.DoorWidth + 0.05f, 0f, 0f);

        bool inited;
        void EnsureInit()
        {
            if (inited || Panel == null) return;
            closedPos = Panel.localPosition;
            inited = true;
        }

        void OnEnable()
        {
            GameEvents.OnRotationComplete += HandleRotationComplete;
        }

        void OnDisable()
        {
            GameEvents.OnRotationComplete -= HandleRotationComplete;
        }

        void Start() => Resolve();

        void HandleRotationComplete(int layer)
        {
            Resolve();
            if (Type == ConnectionType.Rhythm && Room.Def.rhythmLayer == layer)
            {
                rhythmOpenUntil = Time.time + Room.World.Layout.rhythmOpenSeconds;
                AudioDirector.PlayAt(Sfx.RhythmTick, transform.position, 0.6f);
                var p = PlayerController.Active;
                if (Origin.UI.Settings.Assist && OpensInto >= 0 && p != null && p.CurrentRoom == Room.Id && Time.time - lastRhythmMessage > 2f)
                {
                    lastRhythmMessage = Time.time;
                    GameEvents.Message($"Tick. A door with an orange light slides open for {Mathf.RoundToInt(Room.World.Layout.rhythmOpenSeconds)} seconds. Go!");
                }
            }
        }

        /// <summary>Ask the grid what is behind this doorway right now.</summary>
        public void Resolve()
        {
            var grid = Room.World.Grid;
            var world = grid.LocalToWorld(Room.Id, LocalSide);
            int n = grid.Neighbor(Room.Id, world);
            bool usable = n >= 0 && CubeGrid.IsDoorway(grid.WorldSide(n, DirUtil.Opposite(world)));
            OpensInto = usable ? n : -1;
            if (!usable) State = DoorState.Locked;
            else if (State == DoorState.Locked) State = t > 0f ? DoorState.Closing : DoorState.Closed;
        }

        bool WantsOpen()
        {
            if (OpensInto < 0) return false;
            var p = PlayerController.Active;
            switch (Type)
            {
                case ConnectionType.Normal:
                    return true;
                case ConnectionType.Rhythm:
                    return Time.time < rhythmOpenUntil || (t > 0.05f && PlayerInDoorway(p, 0.7f));
                case ConnectionType.OneWay:
                    if (p == null) return false;
                    float dist = Vector3.Distance(p.transform.position, transform.position);
                    if (dist > 3.2f) return false;
                    // Opens from this room only; stays open while the player is still in the doorway.
                    return p.CurrentRoom == Room.Id || (t > 0.05f && PlayerInDoorway(p, 1.1f));
            }
            return false;
        }

        bool PlayerInDoorway(PlayerController p, float depth)
        {
            if (p == null) return false;
            var local = transform.InverseTransformPoint(p.transform.position);
            return Mathf.Abs(local.z) < depth && Mathf.Abs(local.x) < CubeMetrics.DoorWidth * 0.6f;
        }

        void RhythmHint()
        {
            if (Type != ConnectionType.Rhythm || State != DoorState.Closed || OpensInto < 0 || !Origin.UI.Settings.Assist) return;
            if (Time.time - lastRhythmMessage < 10f) return;
            var p = PlayerController.Active;
            if (p == null || p.CurrentRoom != Room.Id) return;
            if (Vector3.Distance(p.transform.position, transform.position) > 2.2f) return;
            lastRhythmMessage = Time.time;
            int layer = Room.Def.rhythmLayer;
            int chimes = Room.World.Grid.Size - layer;
            GameEvents.Message($"An orange light. This door opens right after the {RotationController.LayerName(layer, Room.World.Grid.Size)} layer turns ({chimes} chime{(chimes == 1 ? "" : "s")}).");
        }

        void Update()
        {
            EnsureInit();
            RhythmHint();
            bool want = WantsOpen();
            var before = State;
            switch (State)
            {
                case DoorState.Locked:
                    t = Mathf.MoveTowards(t, 0f, Time.deltaTime * Speed);
                    break;
                case DoorState.Closed:
                    if (want) State = DoorState.Opening;
                    break;
                case DoorState.Opening:
                    t = Mathf.MoveTowards(t, 1f, Time.deltaTime * Speed);
                    if (!want) State = DoorState.Closing;
                    else if (t >= 1f) State = DoorState.Open;
                    break;
                case DoorState.Open:
                    if (!want) State = DoorState.Closing;
                    break;
                case DoorState.Closing:
                    t = Mathf.MoveTowards(t, 0f, Time.deltaTime * Speed);
                    if (want) State = DoorState.Opening;
                    else if (t <= 0f) State = DoorState.Closed;
                    break;
            }
            if (before != State && (State == DoorState.Opening || State == DoorState.Closing) && Room.Visible && Type != ConnectionType.Normal)
                AudioDirector.PlayAt(Sfx.DoorSlide, transform.position, 0.5f);

            if (Panel != null)
            {
                float e = t * t * (3f - 2f * t);
                Panel.localPosition = closedPos + SlideOffset * e;
            }
            if (Indicator != null)
            {
                var m = (State == DoorState.Open || State == DoorState.Opening) ? IndicatorOn : IndicatorOff;
                if (Indicator.sharedMaterial != m) Indicator.sharedMaterial = m;
            }
        }

        /// <summary>Normal doors start open so the very first frame is not a wall of closed doors.</summary>
        public void SnapOpenIfNormal()
        {
            EnsureInit();
            Resolve();
            if (Type == ConnectionType.Normal && OpensInto >= 0)
            {
                t = 1f; State = DoorState.Open;
                if (Panel != null) Panel.localPosition = closedPos + SlideOffset;
            }
        }
    }
}
