// ORIGIN - one place for input. Works with the new Input System package (default in Unity 6)
// and with the legacy Input Manager, depending on Player Settings > Active Input Handling.
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Origin.Player
{
    public static class InputAdapter
    {
#if ENABLE_INPUT_SYSTEM
        static Keyboard K => Keyboard.current;
        static Mouse M => Mouse.current;
        static bool Held(Key k) => K != null && K[k].isPressed;
        static bool Down(Key k) => K != null && K[k].wasPressedThisFrame;

        public static Vector2 Move()
        {
            float x = (Held(Key.D) || Held(Key.RightArrow) ? 1f : 0f) - (Held(Key.A) || Held(Key.LeftArrow) ? 1f : 0f);
            float y = (Held(Key.W) || Held(Key.UpArrow) ? 1f : 0f) - (Held(Key.S) || Held(Key.DownArrow) ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
        // Mouse delta in pixels, scaled to roughly match the legacy "Mouse X/Y" axes.
        public static Vector2 Look() => M != null ? M.delta.ReadValue() * 0.1f : Vector2.zero;
        public static bool Run() => Held(Key.LeftShift);
        public static bool Interact() => Down(Key.E) || (M != null && M.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked);
        public static bool Chalk() => Down(Key.F) || (M != null && M.rightButton.wasPressedThisFrame);
        public static bool LetGo() => Down(Key.Space);
        public static bool Pause() => Down(Key.Escape) || Down(Key.P);
        public static bool DebugMenu() => Down(Key.F1);
        public static bool FpsOverlay() => Down(Key.F2);
        public static bool AnyKey() => (K != null && K.anyKey.wasPressedThisFrame) || (M != null && M.leftButton.wasPressedThisFrame);
#else
        public static Vector2 Move()
        {
            float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float y = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }
        public static Vector2 Look() => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        public static bool Run() => Input.GetKey(KeyCode.LeftShift);
        public static bool Interact() => Input.GetKeyDown(KeyCode.E) || (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked);
        public static bool Chalk() => Input.GetKeyDown(KeyCode.F) || Input.GetMouseButtonDown(1);
        public static bool LetGo() => Input.GetKeyDown(KeyCode.Space);
        public static bool Pause() => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
        public static bool DebugMenu() => Input.GetKeyDown(KeyCode.F1);
        public static bool FpsOverlay() => Input.GetKeyDown(KeyCode.F2);
        public static bool AnyKey() => Input.anyKeyDown;
#endif
    }
}
