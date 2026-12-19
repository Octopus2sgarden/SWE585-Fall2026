// ORIGIN - first-person player on a CharacterController.
// Technical challenge #2: a CharacterController does not follow a moving parent cleanly, so while a
// layer turns, movement is locked and the player's position and yaw are applied relative to the layer
// pivot each frame (BeginCarry / CarryUpdate / EndCarry). Control returns after the snap.
using Origin.Audio;
using Origin.Game;
using Origin.UI;
using Origin.World;
using UnityEngine;

namespace Origin.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Active { get; private set; }

        public CubeWorld World;
        public Transform Head;
        public Camera Cam;

        public const float PlayerHeight = 1.8f;
        const float EyeHeight = 1.62f;
        const float WalkSpeed = 3.2f, RunSpeed = 5.2f, Gravity = -20f, ClimbSpeed = 1.8f;

        CharacterController cc;
        float yaw, pitch, vy;
        public float LookPitch => pitch;
        public int CurrentRoom { get; private set; } = -1;
        public int PreviousRoom { get; private set; } = -1;
        public bool IsClimbing => ladder != null;
        public bool IsCarried { get; private set; }
        public bool InputEnabled = true;
        /// <summary>0..1, lowers the eyes to the floor for the wake-up intro.</summary>
        public float LieDown;
        public string Prompt { get; private set; } = "";
        public IInteractable Focus { get; private set; }

        Ladder ladder;
        bool toldSealed;
        float carryLastAngle;
        Vector3 carryPivot, carryOffset;
        float stepDistance;
        float bobPhase;
        float shake;
        float fallStartY;
        bool wasGrounded = true;

        public static PlayerController Spawn(CubeWorld world, Camera cam, Vector3 feet, float yaw)
        {
            var go = new GameObject("Player");
            go.transform.position = feet;
            var cc = go.AddComponent<CharacterController>();
            cc.height = PlayerHeight;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, PlayerHeight * 0.5f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            var head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.localPosition = new Vector3(0f, EyeHeight, 0f);
            var p = go.AddComponent<PlayerController>();
            p.World = world;
            p.Head = head;
            p.Cam = cam;
            cam.transform.SetParent(head, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 70f;
            p.yaw = yaw;
            go.AddComponent<ChalkTool>().Player = p;
            return p;
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            Active = this;
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        void OnEnable()
        {
            GameEvents.OnRotationWarning += OnWarning;
            GameEvents.OnRotationStarted += OnStarted;
        }

        void OnDisable()
        {
            GameEvents.OnRotationWarning -= OnWarning;
            GameEvents.OnRotationStarted -= OnStarted;
        }

        void OnWarning(int layer) => shake = Mathf.Max(shake, 0.25f);
        void OnStarted(int layer, bool cw) => shake = Mathf.Max(shake, IsCarried ? 0.9f : 0.5f);

        public void SetLook(float newYaw, float newPitch) { yaw = newYaw; pitch = newPitch; ApplyLook(); }

        // ---------------------------------------------------------------- demo mode
        /// <summary>Driven by the DemoDirector: no input, no physics, position and look are set from script.</summary>
        public bool Scripted { get; private set; }
        public float Yaw => yaw;

        public void SetScripted(bool on)
        {
            Scripted = on;
            if (!on && !IsCarried) cc.enabled = true;
        }

        /// <summary>Place the player kinematically (collisions off). planarSpeed drives head bob and footsteps.</summary>
        public void ScriptPose(Vector3 feet, float newYaw, float newPitch, float planarSpeed)
        {
            if (IsCarried) return;   // a turn owns the position right now
            if (cc.enabled) cc.enabled = false;
            transform.position = feet;
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, -85f, 85f);
            if (planarSpeed > 0.1f)
            {
                stepDistance += planarSpeed * Time.deltaTime;
                bobPhase += planarSpeed * Time.deltaTime * 2.2f;
                if (stepDistance > 2.0f) { stepDistance = 0f; AudioDirector.PlayAt(Sfx.Footstep, transform.position, 0.35f); }
            }
        }

        bool CanAct
        {
            get
            {
                var gm = GameManager.Instance;
                return InputEnabled && gm != null && (gm.State == GameState.Playing || gm.State == GameState.Rotating);
            }
        }

        void Update()
        {
            TrackRoom();
            bool act = CanAct && !Scripted;

            if (act)
            {
                var look = InputAdapter.Look() * Settings.Sensitivity;
                yaw += look.x;
                pitch += Settings.InvertY ? look.y : -look.y;
                pitch = Mathf.Clamp(pitch, -85f, 85f);
            }

            if (IsCarried || Scripted) { ApplyLook(); return; }

            if (IsClimbing) UpdateClimb(act);
            else UpdateWalk(act);

            UpdateFocus(act);
            ApplyLook();
        }

        /// <summary>Wading through the finale's cubes: a CharacterController does not push rigidbodies by itself.</summary>
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.rigidbody;
            if (rb == null || rb.isKinematic || hit.moveDirection.y < -0.3f) return;   // not the ones we stand on
            var dir = new Vector3(hit.moveDirection.x, 0.15f, hit.moveDirection.z);
            if (rb.GetPointVelocity(rb.worldCenterOfMass).sqrMagnitude < 4f)
                rb.AddForceAtPosition(dir * 0.9f, hit.point, ForceMode.VelocityChange);
        }

        void UpdateWalk(bool act)
        {
            Vector2 mv = act ? InputAdapter.Move() : Vector2.zero;
            float speed = act && InputAdapter.Run() ? RunSpeed : WalkSpeed;
            var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var move = (fwd * mv.y + right * mv.x) * speed;

            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy += Gravity * Time.deltaTime;
            move.y = vy;
            cc.Move(move * Time.deltaTime);

            bool grounded = cc.isGrounded;
            if (!grounded && wasGrounded) fallStartY = transform.position.y;
            if (grounded && !wasGrounded && fallStartY - transform.position.y > 2.5f)
            {
                shake = Mathf.Max(shake, 0.6f);
                AudioDirector.PlayAt(Sfx.Land, transform.position, 0.9f);
            }
            wasGrounded = grounded;

            // footsteps and a little head bob
            float planar = new Vector2(move.x, move.z).magnitude;
            if (grounded && planar > 0.1f)
            {
                stepDistance += planar * Time.deltaTime;
                bobPhase += planar * Time.deltaTime * 2.2f;
                if (stepDistance > 2.0f)
                {
                    stepDistance = 0f;
                    AudioDirector.PlayAt(Sfx.Footstep, transform.position, 0.35f);
                }
            }
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 0.6f);
            var s = shake > 0f ? new Vector3(Mathf.PerlinNoise(Time.time * 25f, 1f) - 0.5f, Mathf.PerlinNoise(2f, Time.time * 25f) - 0.5f, 0f) * shake * 1.6f : Vector3.zero;
            if (Head != null)
            {
                Head.localRotation = Quaternion.Euler(pitch + s.y, s.x, 0f);
                Head.localPosition = new Vector3(0f, Mathf.Lerp(EyeHeight, 0.35f, LieDown) + Mathf.Sin(bobPhase * Mathf.PI) * 0.035f, 0f);
            }
        }

        void TrackRoom()
        {
            if (World == null || IsCarried) return;
            int r = World.RoomIdAt(transform.position + Vector3.up * 0.9f);
            if (r != CurrentRoom)
            {
                PreviousRoom = CurrentRoom;
                CurrentRoom = r;
                GameEvents.PlayerRoomChanged(PreviousRoom, CurrentRoom);
            }
        }

        static readonly RaycastHit[] focusHits = new RaycastHit[16];
        const float FocusRange = 3f;

        /// <summary>
        /// The thing under the crosshair. Looks past a solid surface by a small margin, so a note lying on a crate
        /// or a fragment on a pedestal is still found when the ray grazes the crate first. A thin sphere cast
        /// is the fallback when the crosshair is slightly off the object.
        /// </summary>
        IInteractable FindInteractable(Ray ray)
        {
            var it = PickFrom(Physics.RaycastNonAlloc(ray, focusHits, FocusRange, ~0, QueryTriggerInteraction.Collide));
            if (it == null) it = PickFrom(Physics.SphereCastNonAlloc(ray, 0.25f, focusHits, FocusRange, ~0, QueryTriggerInteraction.Collide));
            return it;
        }

        IInteractable PickFrom(int count)
        {
            float solid = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var c = focusHits[i].collider;
                if (c == null || c.isTrigger || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<IInteractable>() != null) continue;
                if (focusHits[i].distance < solid) solid = focusHits[i].distance;
            }
            IInteractable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = focusHits[i];
                if (h.collider == null || h.distance > solid + 0.75f || h.distance >= bestDist) continue;
                var it = h.collider.GetComponentInParent<IInteractable>();
                if (it == null || !it.CanInteract || string.IsNullOrEmpty(it.Prompt)) continue;
                best = it; bestDist = h.distance;
            }
            return best;
        }

        void UpdateFocus(bool act)
        {
            Focus = null;
            Prompt = "";
            if (!act || Cam == null) return;
            var ray = new Ray(Cam.transform.position, Cam.transform.forward);
            var it = FindInteractable(ray);
            if (it != null)
            {
                Focus = it;
                Prompt = it.Prompt;
            }
            if (IsClimbing) Prompt = "[W/S] Climb   [Space] Let go";
            if (Focus != null && InputAdapter.Interact() && Time.frameCount > GameUI.LastNoteCloseFrame + 1) Focus.Interact(this);
        }

        // ---------------------------------------------------------------- climbing

        public void BeginClimb(Ladder l)
        {
            ladder = l;
            toldSealed = false;
            cc.enabled = false;
            vy = 0f;
            var spot = l.ClimbSpotWorld(Mathf.Max(transform.position.y, l.BottomY) + 0.05f);
            transform.position = spot;
            var f = l.Room.transform.forward;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        void EndClimb()
        {
            ladder = null;
            cc.enabled = true;
            vy = 0f;
            wasGrounded = true;
        }

        /// <summary>Called right before a turn: never stay inside a grate while layers move.</summary>
        public void ForceOffLadder()
        {
            if (ladder == null) return;
            var l = ladder;
            transform.position = l.ClimbSpotWorld(l.BottomY + 0.02f);
            EndClimb();
            GameEvents.Message("The ladder shudders and shakes you off.");
        }

        void UpdateClimb(bool act)
        {
            if (act && InputAdapter.LetGo()) { EndClimb(); return; }
            float v = act ? InputAdapter.Move().y * ClimbSpeed : 0f;
            var pos = transform.position;
            float y = pos.y + v * Time.deltaTime;

            if (y <= ladder.BottomY && v < 0f)
            {
                transform.position = ladder.ClimbSpotWorld(ladder.BottomY + 0.02f);
                EndClimb();
                return;
            }

            float closedTop = ladder.Room.transform.position.y + CubeMetrics.CeilingBottom - PlayerHeight - 0.05f;
            if (y >= closedTop - 0.05f && ladder.RoomAboveIfOpen < 0 && v > 0f)
            {
                int upper = World.TryOpenAbove(ladder.Room.Id);
                if (upper < 0 && !toldSealed)
                {
                    toldSealed = true;
                    if (ladder.LeadsNowhere)
                    {
                        AudioDirector.PlayAt(Sfx.Wind, Head.position + Vector3.up, 1f);
                        GameEvents.NoteRead(World.Layout.topLadderNote);
                    }
                    else
                    {
                        AudioDirector.PlayAt(Sfx.Rattle, Head.position + Vector3.up * 0.4f, 0.8f);
                        int lowerId = ladder.Room.Id;
                        string hint = RotationController.Active != null ? RotationController.Active.AlignHint(g => g.AlignedAbove(lowerId) >= 0) : "";
                        GameEvents.Message("The grate above is sealed." + (hint.Length > 0 ? hint : " Nothing lines up overhead."));
                    }
                }
            }

            float top = ladder.TopY(PlayerHeight);
            y = Mathf.Min(y, top);
            transform.position = ladder.ClimbSpotWorld(y);
            if (Mathf.Abs(v) > 0.1f)
            {
                stepDistance += Mathf.Abs(v) * Time.deltaTime;
                if (stepDistance > 0.65f) { stepDistance = 0f; AudioDirector.PlayAt(Sfx.Rung, transform.position + Vector3.up, 0.3f); }
            }

            // Reached the floor of the room above: step off onto it.
            if (ladder.RoomAboveIfOpen >= 0 && y >= top - 0.001f)
            {
                var hole = World.HoleCenterWorld(ladder.Room.Id);
                var dir = ladder.StepOffDirection;
                var target = new Vector3(hole.x, top + 0.02f, hole.z) + dir * 1.35f;
                transform.position = target;
                EndClimb();
            }
        }

        // ---------------------------------------------------------------- carried by a turning layer

        public void BeginCarry(Vector3 pivotWorld)
        {
            IsCarried = true;
            cc.enabled = false;
            carryPivot = pivotWorld;
            carryOffset = transform.position - pivotWorld;
            carryLastAngle = 0f;
            vy = 0f;
        }

        public void CarryUpdate(float angle)
        {
            transform.position = carryPivot + Quaternion.Euler(0f, angle, 0f) * carryOffset;
            yaw += angle - carryLastAngle;
            carryLastAngle = angle;
        }

        public void EndCarry(float finalAngle)
        {
            CarryUpdate(finalAngle);
            IsCarried = false;
            cc.enabled = true;
            TrackRoom();
        }

        public void Teleport(Vector3 feet, float newYaw)
        {
            bool was = cc.enabled;
            cc.enabled = false;
            transform.position = feet;
            yaw = newYaw;
            cc.enabled = was;
            ApplyLook();
        }

        public void AddShake(float amount) => shake = Mathf.Max(shake, amount);
    }
}
