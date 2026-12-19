// ORIGIN - game state (Intro, Playing, Rotating, Ending ...), key count and win check.
// Singleton + finite state machine. Transitions are validated in one place.
using UnityEngine;

namespace Origin.Game
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; } = GameState.MainMenu;
        public int KeysCollected { get; private set; }
        public int KeysInserted { get; private set; }
        public int KeysRequired { get; private set; } = 3;
        public float PlayTime { get; private set; }
        public int RotationsSeen { get; private set; }
        GameState stateBeforePause;
        bool layerTurning;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetRun(int keysRequired)
        {
            KeysCollected = 0; KeysInserted = 0; PlayTime = 0f; RotationsSeen = 0;
            KeysRequired = keysRequired;
        }

        public void Subscribe()
        {
            layerTurning = false;
            GameEvents.OnRotationStarted += (l, cw) => { layerTurning = true; if (State == GameState.Playing) SetState(GameState.Rotating); };
            GameEvents.OnRotationComplete += l => { layerTurning = false; RotationsSeen++; if (State == GameState.Rotating) SetState(GameState.Playing); };
        }

        void Update()
        {
            if (State == GameState.Playing || State == GameState.Rotating) PlayTime += Time.deltaTime;
        }

        public bool IsPlayable => State == GameState.Playing || State == GameState.Rotating || State == GameState.Intro;

        static bool Allowed(GameState from, GameState to)
        {
            if (to == GameState.MainMenu || to == GameState.Benchmark) return true;
            switch (from)
            {
                case GameState.MainMenu: return to == GameState.Intro;
                case GameState.Intro: return to == GameState.Playing || to == GameState.Paused;
                case GameState.Playing: return to == GameState.Rotating || to == GameState.Paused || to == GameState.Ending;
                case GameState.Rotating: return to == GameState.Playing || to == GameState.Paused;
                case GameState.Paused: return true;
                case GameState.Ending: return to == GameState.End;
                case GameState.End: return to == GameState.Intro;
                case GameState.Benchmark: return false;
            }
            return false;
        }

        public bool SetState(GameState to)
        {
            if (to == State) return true;
            if (!Allowed(State, to))
            {
                Debug.LogWarning($"[ORIGIN] Ignored state change {State} -> {to}");
                return false;
            }
            var from = State;
            State = to;
            Time.timeScale = to == GameState.Paused ? 0f : 1f;
            GameEvents.StateChanged(from, to);
            return true;
        }

        public void Pause()
        {
            if (State != GameState.Playing && State != GameState.Rotating && State != GameState.Intro) return;
            stateBeforePause = State;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            var to = stateBeforePause;
            if (to == GameState.Rotating && !layerTurning) to = GameState.Playing;
            if (to == GameState.Playing && layerTurning) to = GameState.Rotating;
            SetState(to);
        }

        public void CollectKey()
        {
            KeysCollected++;
            GameEvents.KeyCollected(KeysCollected);
            GameEvents.Message(KeysCollected < KeysRequired
                ? $"A fragment. It hums faintly. ({KeysCollected}/{KeysRequired})"
                : "The last fragment. Something below is calling for it.");
        }

        /// <summary>Insert every carried fragment into the exit door. Returns true when the door unlocks.</summary>
        public bool InsertFragments()
        {
            int carried = KeysCollected - KeysInserted;
            if (carried <= 0) return false;
            KeysInserted += carried;
            GameEvents.FragmentInserted(KeysInserted);
            if (KeysInserted >= KeysRequired)
            {
                GameEvents.DoorUnlocked();
                return true;
            }
            return false;
        }

        public void BeginEnding()
        {
            if (State == GameState.Paused) Resume();
            SetState(GameState.Ending);
        }
    }
}
