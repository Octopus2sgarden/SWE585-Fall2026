// ORIGIN - global event hub. Systems subscribe here instead of calling each other directly:
// the grid, doors, hatches, audio, lights and UI only react to these events.
using System;

namespace Origin.Game
{
    public enum GameState { MainMenu, Intro, Playing, Rotating, Paused, Ending, End, Benchmark }

    public static class GameEvents
    {
        public static event Action<int> OnRotationWarning;          // layer about to turn
        public static event Action<int, bool> OnRotationStarted;    // layer, clockwise
        public static event Action<int> OnRotationComplete;         // layer that just finished
        public static event Action<int> OnKeyCollected;             // new fragment count
        public static event Action<int> OnFragmentInserted;         // fragments in the exit door
        public static event Action OnDoorUnlocked;                  // exit door opened
        public static event Action<GameState, GameState> OnStateChanged; // from, to
        public static event Action<string> OnNoteRead;              // note text
        public static event Action<string> OnMessage;               // short HUD message
        public static event Action<int, int> OnPlayerRoomChanged;   // from room, to room

        public static void RotationWarning(int layer) => OnRotationWarning?.Invoke(layer);
        public static void RotationStarted(int layer, bool cw) => OnRotationStarted?.Invoke(layer, cw);
        public static void RotationComplete(int layer) => OnRotationComplete?.Invoke(layer);
        public static void KeyCollected(int count) => OnKeyCollected?.Invoke(count);
        public static void FragmentInserted(int count) => OnFragmentInserted?.Invoke(count);
        public static void DoorUnlocked() => OnDoorUnlocked?.Invoke();
        public static void StateChanged(GameState from, GameState to) => OnStateChanged?.Invoke(from, to);
        public static void NoteRead(string text) => OnNoteRead?.Invoke(text);
        public static void Message(string text) => OnMessage?.Invoke(text);
        public static void PlayerRoomChanged(int from, int to) => OnPlayerRoomChanged?.Invoke(from, to);

        /// <summary>Drop every subscriber. Called when the world is rebuilt so destroyed objects never get callbacks.</summary>
        public static void ClearAll()
        {
            OnRotationWarning = null; OnRotationStarted = null; OnRotationComplete = null;
            OnKeyCollected = null; OnFragmentInserted = null; OnDoorUnlocked = null;
            OnStateChanged = null; OnNoteRead = null; OnMessage = null; OnPlayerRoomChanged = null;
        }
    }
}
