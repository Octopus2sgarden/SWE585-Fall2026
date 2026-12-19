// ORIGIN - "Watch demo": a hands-free, about 90 second tour of the real game, made for screen recording.
// It plays the actual systems (rotation routine, chimes, carrying, notes, ladder, fragments, rhythm door,
// exit and ending); only the player is driven by script. Turns are triggered on cue through the
// RotationController (the normal timer is parked), and short cuts (fade, teleport) keep it deterministic.
// Every step checks the live grid first, so a scene is skipped rather than broken if something differs.
using System.Collections;
using Origin.Audio;
using Origin.Core;
using Origin.Player;
using Origin.UI;
using Origin.World;
using UnityEngine;

namespace Origin.Game
{
    public class DemoDirector : MonoBehaviour
    {
        public static DemoDirector Instance { get; private set; }
        public static bool Running { get; private set; }

        const float WalkSpeed = 2.4f;
        Coroutine routine;

        GameBootstrap Boot => GameBootstrap.Instance;
        CubeWorld World => Boot.World;
        RotationController Rot => Boot.Rotation;
        GameManager Gm => GameManager.Instance;
        GameUI Ui => GameUI.Instance;
        PlayerController P => PlayerController.Active;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) { Instance = null; Running = false; } }

        public void Play()
        {
            if (Running) return;
            routine = StartCoroutine(Run());
        }

        void Update()
        {
            // the user went back to the menu (or restarted): stop driving
            if (Running && Gm != null && Gm.State == GameState.MainMenu && routine != null && started)
                Stop();
        }

        bool started;

        void Stop()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            Running = false;
            started = false;
            if (P != null) P.SetScripted(false);
        }

        IEnumerator Run()
        {
            Running = true;
            started = false;
            Boot.StartGame();
            // StartGame fades and rebuilds the world; wait for the wake-up to begin
            while (Gm.State != GameState.Intro) yield return null;
            started = true;
            Ui.ShowTitle("You wake up in a small room. There is no door handle.", 4.5f);
            while (Gm.State != GameState.Playing) yield return null;

            var p = P;
            if (p == null || World == null) { Stop(); yield break; }
            p.SetScripted(true);
            Rot.EarlyFirstTurn = false;
            Rot.IntervalOverride = 100000f;   // turns only on cue
            Rot.RestartTimer();

            yield return SceneFirstTurn();
            yield return SceneWalkNotePainting();
            yield return SceneLadder();
            yield return SceneCarriedTurnFragmentRhythm();
            yield return SceneExit();

            // the ending runs by itself; hold on the end screen for a moment
            float t = 0f;
            while (Gm.State != GameState.End && t < 40f) { t += Time.deltaTime; yield return null; }
            yield return new WaitForSeconds(6f);
            Running = false;
            started = false;
            routine = null;
        }

        // ------------------------------------------------------------------ scenes

        IEnumerator SceneFirstTurn()
        {
            var start = Room(World.StartRoom);
            if (start == null) yield break;
            yield return Wait(0.6f);
            // look up through the ceiling grate
            var up = start.transform.TransformPoint(new Vector3(0f, CubeMetrics.Height, 0f));
            yield return LookAt(up, 1.6f);
            Ui.ShowTitle("Every 18 seconds one layer of the cube turns. Chimes warn which one.", 6f);
            yield return TurnNow();
            yield return Wait(0.6f);
            yield return LookFlat(1.0f);
        }

        IEnumerator SceneWalkNotePainting()
        {
            int start = World.StartRoom;
            int south = Find("B-South"), southEast = Find("B-SouthEast");
            if (start < 0 || south < 0 || southEast < 0) yield break;
            yield return WalkThroughDoor(start, south);
            yield return WalkThroughDoor(south, southEast);

            var room = Room(southEast);
            var note = room.GetComponentInChildren<NotePickup>();
            if (note != null)
            {
                var np = note.transform.position;
                var toCentre = room.transform.position - np; toCentre.y = 0f;
                var stand = np + toCentre.normalized * 1.3f;
                yield return WalkTo(Floor(stand, room));
                yield return LookAt(np, 0.9f);
                Ui.ShowTitle("Notes tell the story, always in the same order.", 5f);
                note.Interact(P);
                yield return Wait(4.5f);
                Ui.CloseNoteFromScript();
                yield return Wait(0.4f);
            }
            var pic = FindChild(room.transform, "Picture");
            if (pic != null)
            {
                Ui.ShowTitle("Every room has its own painting: a landmark in a moving maze.", 3.8f);
                yield return LookAt(pic.position, 1.2f);
                yield return Wait(2.2f);
            }
        }

        IEnumerator SceneLadder()
        {
            int lower = Find("B-SouthEast");
            if (lower < 0) yield break;
            var room = Room(lower);
            var ladder = room.Ladder;
            if (ladder == null || World.Grid.AlignedAbove(lower) < 0) yield break;

            var spot = ladder.ClimbSpotWorld(ladder.BottomY);
            yield return WalkTo(spot);
            var fwd = ladder.StepOffDirection;
            float faceYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            yield return LookTo(faceYaw, -55f, 1.0f);
            Ui.ShowTitle("Ladders and floor hatches only work when the grates line up.", 5f);
            int upper = World.TryOpenAbove(lower);
            if (upper < 0) yield break;
            yield return Wait(0.6f);

            float y0 = ladder.BottomY, y1 = ladder.TopY(PlayerController.PlayerHeight);
            float y = y0, rung = 0f;
            while (y < y1)
            {
                float dy = 1.5f * Time.deltaTime;
                y = Mathf.Min(y1, y + dy);
                rung += dy;
                if (rung > 0.65f) { rung = 0f; AudioDirector.PlayAt(Sfx.Rung, P.transform.position + Vector3.up, 0.3f); }
                float pitch = Mathf.Lerp(-55f, -10f, (y - y0) / Mathf.Max(0.01f, y1 - y0));
                P.ScriptPose(ladder.ClimbSpotWorld(y), faceYaw, pitch, 0f);
                yield return null;
            }
            var off = ladder.ClimbSpotWorld(y1) + fwd * 1.4f;
            yield return WalkTo(off);
            yield return LookFlat(0.6f);
            yield return Pan(70f, 2.2f);   // a look around the middle layer
        }

        IEnumerator SceneCarriedTurnFragmentRhythm()
        {
            // the key room in the layer that turns next: the player is carried with it
            int layer = Rot.NextStep.layer;
            int keyRoom = -1;
            for (int i = 0; i < World.Rooms.Length; i++)
                if (World.Rooms[i].Layer == layer && World.Grid.Def(i).type == RoomType.Key) { keyRoom = i; break; }
            if (keyRoom < 0) yield break;
            var room = Room(keyRoom);

            yield return Cut(() =>
            {
                var feet = room.transform.TransformPoint(new Vector3(-1.4f, CubeMetrics.FloorTop + 0.02f, 0.6f));
                var ped = room.transform.TransformPoint(new Vector3(2f, 1.2f, -2f));
                var d = ped - feet;
                P.ScriptPose(feet, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 8f, 0f);
            });
            Ui.ShowTitle("When your own layer turns, the room carries you with it.", 7f);
            yield return Wait(0.8f);
            yield return TurnNow();
            yield return Wait(0.5f);

            var key = room.GetComponentInChildren<KeyFragment>();
            if (key != null)
            {
                var kp = key.transform.position;
                var toCentre = room.transform.position - kp; toCentre.y = 0f;
                yield return WalkTo(Floor(kp + toCentre.normalized * 1.1f, room));
                yield return LookAt(kp, 0.7f);
                Ui.ShowTitle("Three key fragments are hidden in the cube.", 3.5f);
                key.Interact(P);
                yield return Wait(1.6f);
            }

            // the rhythm door of this room opened when its layer finished turning
            DoorPanel rhythm = null;
            foreach (var d in room.Doors)
                if (d.Type == ConnectionType.Rhythm && d.OpensInto >= 0 && room.Def.rhythmLayer == layer) { rhythm = d; break; }
            if (rhythm == null) yield break;
            Ui.ShowTitle("Orange doors open only for a short time, right after their layer turns.", 5f);
            yield return LookAt(rhythm.transform.position + Vector3.up * 1.4f, 0.8f);
            yield return WalkThroughDoor(keyRoom, rhythm.OpensInto);
            yield return Wait(0.5f);
        }

        IEnumerator SceneExit()
        {
            var start = Room(World.StartRoom);
            var exit = start != null ? start.Exit : null;
            if (exit == null) yield break;
            var frame = exit.transform;

            yield return Cut(() =>
            {
                var feet = Floor(frame.TransformPoint(new Vector3(0.2f, 0f, -2.8f)), start);
                var d = frame.position - feet;
                P.ScriptPose(feet, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 5f, 0f);
                while (Gm.KeysCollected < Gm.KeysRequired) Gm.CollectKey();   // the other two, found off camera
            });
            Ui.ShowTitle("\"The way out is where you began.\"", 4.5f);
            yield return WalkTo(Floor(frame.TransformPoint(new Vector3(0f, 0f, -1.2f)), start));
            yield return LookAt(frame.TransformPoint(new Vector3(0f, 1.45f, 0f)), 0.8f);
            exit.Interact(P);
            // the finale: shake, cube rain, then the door slides up
            float waited = 0f;
            while (exit.OpenAmount < 0.9f && waited < 15f) { waited += Time.deltaTime; yield return null; }
            yield return Wait(0.6f);
            yield return LookFlat(0.5f);
            // walk out: the exit door notices and starts the ending (silhouette, pull back to the cube)
            var outside = Floor(frame.TransformPoint(new Vector3(0f, 0f, 1.6f)), start);
            yield return WalkTo(outside);
            Ui.ShowTitle("", 0f);
        }

        // ------------------------------------------------------------------ helpers

        RoomView Room(int id) => id >= 0 && World != null && id < World.Rooms.Length ? World.Rooms[id] : null;

        int Find(string name)
        {
            for (int i = 0; i < World.Rooms.Length; i++)
                if (World.Grid.Def(i).name == name) return i;
            return -1;
        }

        static Transform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name == name) return t;
            return null;
        }

        static Vector3 Floor(Vector3 p, RoomView room)
        {
            p.y = room.transform.position.y + CubeMetrics.FloorTop + 0.02f;
            return p;
        }

        bool PlayerGone => P == null || Gm.State == GameState.Ending || Gm.State == GameState.End;

        IEnumerator Wait(float s)
        {
            float t = 0f;
            while (t < s) { t += Time.deltaTime; yield return null; }
        }

        /// <summary>Warn (chimes) and turn the next layer of the routine now; returns after the turn.</summary>
        IEnumerator TurnNow()
        {
            int before = Rot.TurnsDone;
            Rot.ForceNextTurn();
            while (Rot.TurnsDone == before || Rot.IsRotating) yield return null;
        }

        IEnumerator Cut(System.Action place)
        {
            Ui.FadeToBlack(0.45f);
            yield return new WaitForSeconds(0.55f);
            place();
            yield return null;
            Ui.FadeTo(0f, 0.7f);
            yield return new WaitForSeconds(0.5f);
        }

        IEnumerator WalkThroughDoor(int from, int to)
        {
            DoorPanel door = null;
            foreach (var d in Room(from).Doors) if (d.OpensInto == to) { door = d; break; }
            if (door == null) yield break;
            var a = Room(from);
            var b = Room(to);
            var dir = b.transform.position - a.transform.position; dir.y = 0f; dir.Normalize();
            var dp = Floor(door.transform.position, a);
            yield return WalkTo(dp - dir * 1.3f);
            yield return WalkTo(dp + dir * 1.3f);
            yield return WalkTo(Floor(b.transform.position - dir * 0.8f, b));
        }

        IEnumerator WalkTo(Vector3 target)
        {
            while (!PlayerGone)
            {
                if (P.IsCarried) { yield return null; continue; }
                var pos = P.transform.position;
                var d = target - pos; d.y = 0f;
                float dist = d.magnitude;
                if (dist < 0.05f) break;
                float wantYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float yaw = Mathf.MoveTowardsAngle(P.Yaw, wantYaw, 220f * Time.deltaTime);
                float turnFactor = Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(yaw, wantYaw)) / 90f);
                float step = Mathf.Min(dist, WalkSpeed * turnFactor * Time.deltaTime);
                var next = pos + d / dist * step;
                next.y = Mathf.MoveTowards(pos.y, target.y, 3f * Time.deltaTime);
                float pitch = Mathf.MoveTowards(P.LookPitch, 4f, 60f * Time.deltaTime);
                P.ScriptPose(next, yaw, pitch, step / Mathf.Max(0.0001f, Time.deltaTime));
                yield return null;
            }
        }

        IEnumerator LookAt(Vector3 point, float seconds)
        {
            if (PlayerGone) yield break;
            var eye = P.Head != null ? P.Head.position : P.transform.position + Vector3.up * 1.6f;
            var d = point - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            yield return LookTo(yaw, pitch, seconds);
        }

        IEnumerator LookFlat(float seconds)
        {
            if (PlayerGone) yield break;
            yield return LookTo(P.Yaw, 0f, seconds);
        }

        IEnumerator LookTo(float yaw, float pitch, float seconds)
        {
            if (PlayerGone) yield break;
            float y0 = P.Yaw, p0 = P.LookPitch, t = 0f;
            while (t < 1f && !PlayerGone)
            {
                t += Time.deltaTime / Mathf.Max(0.01f, seconds);
                float e = Mathf.SmoothStep(0f, 1f, t);
                P.ScriptPose(P.transform.position, Mathf.LerpAngle(y0, yaw, e), Mathf.Lerp(p0, pitch, e), 0f);
                yield return null;
            }
        }

        IEnumerator Pan(float degrees, float seconds)
        {
            if (PlayerGone) yield break;
            yield return LookTo(P.Yaw + degrees, P.LookPitch, seconds * 0.5f);
            yield return LookTo(P.Yaw - degrees, P.LookPitch, seconds * 0.5f);
        }
    }
}
