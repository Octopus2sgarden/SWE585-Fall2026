// ORIGIN - chalk marks. Marks are parented to the room they are drawn in, so they rotate with it:
// the player's own way to keep track of rooms that all look alike.
using System.Collections.Generic;
using Origin.Audio;
using Origin.Game;
using Origin.World;
using UnityEngine;

namespace Origin.Player
{
    public class ChalkTool : MonoBehaviour
    {
        public PlayerController Player;
        public const int MaxMarks = 80;
        readonly Queue<GameObject> marks = new Queue<GameObject>();
        public static int MarksDrawn { get; private set; }

        void Start() => MarksDrawn = 0;

        void Update()
        {
            var gm = GameManager.Instance;
            if (Player == null || Player.Cam == null || gm == null) return;
            if (gm.State != GameState.Playing && gm.State != GameState.Rotating) return;
            if (!InputAdapter.Chalk() || Player.IsClimbing || Player.IsCarried) return;

            var ray = new Ray(Player.Cam.transform.position, Player.Cam.transform.forward);
            if (!Physics.Raycast(ray, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return;
            var room = hit.collider.GetComponentInParent<RoomView>();
            bool moving = hit.collider.name == "DoorPanel" || hit.collider.name == "ExitPanel" || hit.collider.GetComponentInParent<GrateHatch>() != null;
            if (room == null || moving)
            {
                GameEvents.Message("The chalk won't stick to that.");
                return;
            }
            Draw(room, hit.point, hit.normal);
        }

        void Draw(RoomView room, Vector3 point, Vector3 normal)
        {
            var mark = new GameObject("ChalkMark");
            mark.transform.SetParent(room.transform, false);
            mark.transform.position = point + normal * 0.012f;
            // keep the X upright on walls and aligned with the view on floors/ceilings
            var up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Player.transform.forward : Vector3.up;
            mark.transform.rotation = Quaternion.LookRotation(-normal, up);
            var mat = MaterialLibrary.Glow(MaterialLibrary.Chalk, 0.35f);
            for (int i = 0; i < 2; i++)
            {
                var bar = RoomBuilder.Box(mark.transform, "Stroke", Vector3.zero, new Vector3(0.34f, 0.04f, 0.004f), mat, false);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 42f : -48f);
                room.AddRenderer(bar.GetComponent<Renderer>());
            }
            marks.Enqueue(mark);
            MarksDrawn++;
            AudioDirector.PlayAt(Sfx.Chalk, point, 0.5f);
            while (marks.Count > MaxMarks)
            {
                var old = marks.Dequeue();
                if (old == null) continue;
                var oldRoom = old.GetComponentInParent<RoomView>();
                foreach (var r in old.GetComponentsInChildren<Renderer>()) oldRoom?.RemoveRenderer(r);
                Destroy(old);
            }
        }
    }
}
