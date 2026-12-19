// ORIGIN - teaches the chalk without a tutorial screen. Playtesters never found the F key, so the start
// room now has a chalk X already drawn on the floor (someone was here before) and a stub of chalk lying
// next to it. Picking it up explains the key; the HUD keeps a small "[F] chalk" reminder until the
// first mark is drawn.
using Origin.Audio;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.World
{
    public class ChalkHint : MonoBehaviour, IInteractable
    {
        public static bool PickedUp { get; private set; }

        /// <summary>Builds the old mark and the chalk stub in the start room, in front of the player's spawn.</summary>
        public static void Build(RoomView room)
        {
            PickedUp = false;
            var t = room.transform;
            var mat = MaterialLibrary.Glow(MaterialLibrary.Chalk, 0.35f);

            // an old X on the floor, slightly smudged (three strokes)
            var mark = new GameObject("OldChalkMark").transform;
            mark.SetParent(t, false);
            mark.localPosition = new Vector3(0f, CubeMetrics.FloorTop + 0.006f, 1.7f);
            mark.localRotation = Quaternion.Euler(90f, 12f, 0f);
            float[] angles = { 42f, -48f, -40f };
            float[] lengths = { 0.5f, 0.5f, 0.22f };
            for (int i = 0; i < 3; i++)
            {
                var bar = RoomBuilder.Box(mark, "Stroke", i == 2 ? new Vector3(0.05f, -0.06f, 0f) : Vector3.zero,
                                          new Vector3(lengths[i], i == 2 ? 0.025f : 0.045f, 0.004f), mat, false);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
            }

            // the chalk stub
            var stub = RoomBuilder.Box(t, "ChalkStub", new Vector3(0.42f, CubeMetrics.FloorTop + 0.02f, 1.9f),
                                       new Vector3(0.09f, 0.035f, 0.035f), MaterialLibrary.Glow(MaterialLibrary.Chalk, 0.6f), false);
            stub.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            var trigger = stub.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(4f, 6f, 6f);   // easy to aim at, in the stub's (tiny) local scale
            stub.AddComponent<ChalkHint>();
        }

        public string Prompt => PickedUp ? "" : "[E] Pick up the chalk";
        public bool CanInteract => !PickedUp;

        public void Interact(PlayerController player)
        {
            if (PickedUp) return;
            PickedUp = true;
            AudioDirector.PlayAt(Sfx.Chalk, transform.position, 0.6f);
            GameEvents.Message("A stub of chalk. [F] or right-click marks a wall or the floor. The marks turn with their room.");
            Destroy(gameObject);   // (culling would switch a merely hidden renderer back on)
        }

        /// <summary>The HUD shows a small reminder until the first mark is drawn.</summary>
        public static bool ShowReminder => PickedUp && ChalkTool.MarksDrawn == 0;
    }
}
