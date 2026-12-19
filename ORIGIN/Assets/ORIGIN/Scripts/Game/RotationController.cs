// ORIGIN - runs the rotation routine. Every interval one horizontal layer turns 90 degrees.
// Order of work for one turn (technical challenge #1):
//   1. warning (chimes + flicker), vertical passages close
//   2. the turn is applied to the CubeGrid first (index rotation = source of truth)
//   3. the layer pivot is animated in the world, carrying the player if they stand in that layer
//   4. transforms snap to the grid, OnRotationComplete -> doors/hatches re-resolve connectivity
using System;
using System.Collections;
using Origin.Core;
using Origin.Player;
using Origin.World;
using UnityEngine;

namespace Origin.Game
{
    public class RotationController : MonoBehaviour
    {
        public CubeWorld World;
        public bool Running;
        /// <summary>Benchmark / menu override of the interval in seconds (negative = use the layout).</summary>
        public float IntervalOverride = -1f;
        /// <summary>The first turn comes early once the player looks up through the start-room grate.</summary>
        public bool EarlyFirstTurn = true;

        int stepIndex;
        float timer;
        bool warned;
        public bool IsRotating { get; private set; }
        public int TurnsDone { get; private set; }
        public float TimeToNextTurn => timer;
        public static RotationController Active { get; private set; }
        public RoutineStep NextStep => World.Layout.routine[stepIndex];
        float Interval => IntervalOverride > 0f ? IntervalOverride : World.Layout.rotationInterval;
        float WarningLead => Mathf.Min(World.Layout.warningLead, Interval * 0.5f);
        float Duration => Mathf.Min(World.Layout.rotationDuration, Interval * 0.6f);

        public void Begin()
        {
            stepIndex = World.Layout.routine.Count > 0 ? World.Layout.firstStepIndex % World.Layout.routine.Count : 0;
            timer = Interval;
            warned = false;
            TurnsDone = 0;
            Running = World.Layout.routine.Count > 0;
            Active = this;
        }

        void OnDestroy() { if (Active == this) Active = null; }

        public static string LayerName(int layer, int size)
        {
            if (layer == size - 1) return "top";
            if (layer == 0) return "bottom";
            return "middle";
        }

        /// <summary>
        /// Simulates the coming turns on a copy of the grid (same idea as Solvability) and finds the first
        /// turn after which <paramref name="ok"/> holds. Seconds are counted until that turn has finished.
        /// </summary>
        public bool Predict(Func<CubeGrid, bool> ok, out int turns, out int layer, out float seconds)
        {
            turns = -1; layer = -1; seconds = 0f;
            var routine = World.Layout.routine;
            if (!Running || IsRotating || routine.Count == 0) return false;
            var g = new CubeGrid(World.Grid);
            int idx = stepIndex;
            seconds = Mathf.Max(0f, timer) + Duration;
            for (int n = 1; n <= routine.Count * 4; n++)
            {
                var s = routine[idx];
                g.RotateLayer(s.layer, s.clockwise);
                idx = (idx + 1) % routine.Count;
                if (n > 1) seconds += Interval + Duration;
                if (ok(g)) { turns = n; layer = s.layer; return true; }
            }
            return false;
        }

        /// <summary>Hint text for a sealed hatch or grate (empty when hints are off).</summary>
        public string AlignHint(Func<CubeGrid, bool> ok)
        {
            if (!Origin.UI.Settings.Assist || !Running) return "";
            if (IsRotating) return " Wait until the turn is over.";
            if (!Predict(ok, out int turns, out int layer, out float seconds))
                return " It never lines up from here. Find another way.";
            int chimes = World.Grid.Size - layer;
            string when = turns == 1 ? "after the next turn" : $"after {turns} turns";
            string chimeText = chimes == 1 ? "1 chime" : $"{chimes} chimes";
            return $" It lines up {when} ({LayerName(layer, World.Grid.Size)} layer, {chimeText}), in about {Mathf.CeilToInt(seconds)} s.";
        }

        void Update()
        {
            if (!Running || IsRotating || World == null) return;
            var gm = GameManager.Instance;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.Benchmark && gm.State != GameState.MainMenu && gm.State != GameState.End) return;

            if (EarlyFirstTurn && TurnsDone == 0 && !warned) CheckEarlyFirstTurn();

            timer -= Time.deltaTime;
            if (!warned && timer <= WarningLead)
            {
                warned = true;
                World.CloseAllVertical();
                GameEvents.RotationWarning(NextStep.layer);
            }
            if (timer <= 0f) StartCoroutine(Turn(NextStep));
        }

        /// <summary>Start the countdown again from the (possibly overridden) interval.</summary>
        public void RestartTimer()
        {
            if (IsRotating) return;
            timer = Interval;
            warned = false;
        }

        /// <summary>Debug: skip the wait and warn/turn right away.</summary>
        public void ForceNextTurn()
        {
            if (!Running || IsRotating) return;
            if (timer > WarningLead + 0.1f) timer = WarningLead + 0.1f;
        }

        void CheckEarlyFirstTurn()
        {
            var p = PlayerController.Active;
            if (p == null || GameManager.Instance == null || GameManager.Instance.PlayTime < 5f) return;
            if (p.CurrentRoom != World.StartRoom) return;
            if (p.LookPitch < -35f && timer > WarningLead + 0.6f) timer = WarningLead + 0.6f; // looking up
        }

        IEnumerator Turn(RoutineStep step)
        {
            IsRotating = true;
            var player = PlayerController.Active;
            bool carry = false;
            if (player != null)
            {
                if (player.IsClimbing) player.ForceOffLadder();
                int room = player.CurrentRoom;
                carry = room >= 0 && World.Rooms[room].Layer == step.layer;
            }

            World.Grid.RotateLayer(step.layer, step.clockwise);   // grid first
            GameEvents.RotationStarted(step.layer, step.clockwise);

            var pivot = World.LayerPivots[step.layer];
            var pivotWorld = pivot.position;
            if (carry) player.BeginCarry(pivotWorld);

            float sign = step.clockwise ? 1f : -1f;
            float dur = Duration;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                u = u * u * (3f - 2f * u);
                float angle = 90f * sign * u;
                pivot.localRotation = Quaternion.Euler(0f, angle, 0f);
                if (carry) player.CarryUpdate(angle);
                yield return null;
            }

            World.SnapLayer(step.layer);                         // world matches the grid exactly
            if (carry) player.EndCarry(90f * sign);

            stepIndex = (stepIndex + 1) % World.Layout.routine.Count;
            timer = Interval;
            warned = false;
            TurnsDone++;
            IsRotating = false;
            GameEvents.RotationComplete(step.layer);
        }
    }
}
