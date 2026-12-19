// ORIGIN - all menus and the HUD, drawn with IMGUI (no prefabs or canvases needed).
// Main menu, pause, settings, note reader, end screen, captions and the fade overlay.
using Origin.Audio;
using Origin.Game;
using Origin.Player;
using UnityEngine;

namespace Origin.UI
{
    public class GameUI : MonoBehaviour
    {
        public static GameUI Instance { get; private set; }

        enum Panel { None, Settings }
        Panel panel = Panel.None;

        string message; float messageUntil;
        string caption; float captionUntil;
        string note; bool noteOpen; float noteOpenedAt;
        float controlsUntil;
        float fade = 1f, fadeTarget = 0f, fadeSpeed = 0.8f;
        float endShownAt = -1f;
        int keys;

        Texture2D white;
        GUIStyle title, subtitle, button, body, prompt, noteStyle, small, captionStyle, heading, hudLeft, hudRight, messageStyle, demoTitle;
        bool stylesReady;
        float scale = 1f;
        float VW => Screen.width / scale;
        float VH => Screen.height / scale;

        void Awake()
        {
            Instance = this;
            white = Texture2D.whiteTexture;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Subscribe()
        {
            GameEvents.OnMessage += m => { message = m; messageUntil = Time.unscaledTime + (m.Length > 60 ? 7f : 4.5f); };
            GameEvents.OnNoteRead += OpenNote;
            GameEvents.OnKeyCollected += k => keys = k;
            GameEvents.OnStateChanged += OnState;
            AudioDirector.Caption -= OnCaption;
            AudioDirector.Caption += OnCaption;
        }

        void OnCaption(string c)
        {
            if (!Settings.Captions) return;
            caption = "[ " + c + " ]";
            captionUntil = Time.unscaledTime + 2.8f;
        }

        void OnState(GameState from, GameState to)
        {
            if (to == GameState.Intro) { controlsUntil = Time.unscaledTime + 10f; keys = 0; endShownAt = -1f; }
            if (to == GameState.End) endShownAt = Time.unscaledTime;
        }

        public void FadeFromBlack(float seconds) { fade = 1f; fadeTarget = 0f; fadeSpeed = 1f / Mathf.Max(0.01f, seconds); }
        public void FadeToBlack(float seconds) { fadeTarget = 1f; fadeSpeed = 1f / Mathf.Max(0.01f, seconds); }
        public void FadeTo(float target, float seconds) { fadeTarget = target; fadeSpeed = 1f / Mathf.Max(0.01f, seconds); }
        public bool NoteOpen => noteOpen;

        void OpenNote(string text)
        {
            note = text;
            noteOpen = true;
            noteOpenedAt = Time.unscaledTime;
            if (PlayerController.Active != null) PlayerController.Active.InputEnabled = false;
        }

        public static int LastNoteCloseFrame = -10;

        public void CloseNoteFromScript() { if (noteOpen) CloseNote(); }

        string title2; float titleFrom = -100f, titleUntil = -100f;
        /// <summary>Short caption for the demo video, fades in and out.</summary>
        public void ShowTitle(string text, float seconds) { title2 = text; titleFrom = Time.unscaledTime; titleUntil = Time.unscaledTime + seconds; }

        void DrawTitle()
        {
            float now = Time.unscaledTime;
            if (now > titleUntil || string.IsNullOrEmpty(title2)) return;
            float a = Mathf.Clamp01((now - titleFrom) / 0.6f) * Mathf.Clamp01((titleUntil - now) / 0.8f);
            var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, a);
            Rect(new Rect(0, VH * 0.1f, VW, 70), new Color(0f, 0f, 0f, 0.35f * a));
            GUI.Label(new Rect(0, VH * 0.1f, VW, 70), title2, demoTitle);
            GUI.color = old;
        }

        void CloseNote()
        {
            noteOpen = false;
            LastNoteCloseFrame = Time.frameCount;
            if (PlayerController.Active != null) PlayerController.Active.InputEnabled = true;
        }

        void Update()
        {
            fade = Mathf.MoveTowards(fade, fadeTarget, Time.unscaledDeltaTime * fadeSpeed);
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (noteOpen && Time.unscaledTime - noteOpenedAt > 0.25f && (InputAdapter.Interact() || InputAdapter.Pause() || InputAdapter.LetGo()))
            {
                CloseNote();
                return;
            }

            if (InputAdapter.Pause() && !noteOpen)
            {
                if (gm.State == GameState.Paused) { if (panel == Panel.Settings) panel = Panel.None; else gm.Resume(); }
                else if (gm.IsPlayable) { gm.Pause(); panel = Panel.None; }
            }

            bool wantLock = gm.IsPlayable && !noteOpen && !Profiling.DebugMenu.IsOpen;
            Cursor.lockState = wantLock ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !wantLock;
        }

        void BuildStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            title = new GUIStyle(GUI.skin.label) { fontSize = 120, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            title.normal.textColor = new Color(0.92f, 0.9f, 0.85f);
            subtitle = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            subtitle.normal.textColor = new Color(0.7f, 0.68f, 0.62f);
            heading = new GUIStyle(GUI.skin.label) { fontSize = 44, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            heading.normal.textColor = new Color(0.92f, 0.9f, 0.85f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 28, alignment = TextAnchor.MiddleCenter, fixedHeight = 0 };
            button.normal.textColor = new Color(0.85f, 0.83f, 0.78f);
            button.hover.textColor = Color.white;
            body = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            body.normal.textColor = new Color(0.85f, 0.83f, 0.78f);
            prompt = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            prompt.normal.textColor = new Color(0.95f, 0.93f, 0.88f);
            captionStyle = new GUIStyle(prompt) { fontSize = 22, fontStyle = FontStyle.Italic };
            captionStyle.normal.textColor = new Color(0.75f, 0.85f, 0.95f);
            noteStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Italic };
            noteStyle.normal.textColor = new Color(0.18f, 0.14f, 0.1f);
            small = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            small.normal.textColor = new Color(0.6f, 0.58f, 0.54f);
            hudLeft = new GUIStyle(small) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            hudLeft.normal.textColor = new Color(0.85f, 0.83f, 0.78f, 0.9f);
            hudRight = new GUIStyle(hudLeft) { alignment = TextAnchor.MiddleRight };
            messageStyle = new GUIStyle(prompt) { wordWrap = true };
            demoTitle = new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            demoTitle.normal.textColor = new Color(0.95f, 0.93f, 0.88f);
        }

        void Rect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void OnGUI()
        {
            BuildStyles();
            scale = Mathf.Max(0.5f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            var gm = GameManager.Instance;
            if (gm == null) return;

            switch (gm.State)
            {
                case GameState.MainMenu: DrawMainMenu(); break;
                case GameState.Intro:
                case GameState.Playing:
                case GameState.Rotating: DrawHud(gm); break;
                case GameState.Paused: DrawHud(gm); DrawPause(gm); break;
                case GameState.End: DrawEnd(gm); break;
            }

            if (noteOpen) DrawNote();
            DrawTitle();
            if (fade > 0.001f) Rect(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, fade));
        }

        bool Button(Rect r, string label)
        {
            Rect(r, new Color(0f, 0f, 0f, 0.35f));
            return GUI.Button(r, label, button);
        }

        void DrawMainMenu()
        {
            if (panel == Panel.Settings) { DrawSettings(); return; }
            float cx = VW * 0.5f;
            GUI.Label(new Rect(cx - 500, VH * 0.18f, 1000, 160), "O R I G I N", title);
            GUI.Label(new Rect(cx - 500, VH * 0.18f + 150, 1000, 40), "the way out is a matter of time", subtitle);
            float y = VH * 0.52f;
            if (Button(new Rect(cx - 170, y, 340, 62), "Wake up")) GameBootstrap.Instance.StartGame();
            if (Button(new Rect(cx - 170, y + 78, 340, 62), "Watch demo")) DemoDirector.Instance?.Play();
            if (Button(new Rect(cx - 170, y + 156, 340, 62), "Settings")) panel = Panel.Settings;
            if (Button(new Rect(cx - 170, y + 234, 340, 62), "Quit")) Quit();
            GUI.Label(new Rect(cx - 500, VH - 90, 1000, 30), "SWE 585 Term Project  ·  F1 profiling menu  ·  headphones recommended", small);
        }

        float carriedFade;

        /// <summary>
        /// While the player's own layer turns they are carried and cannot walk. A dark vignette and one quiet
        /// line make that pause read as part of the world, not as a frozen game. No hint about which layer.
        /// </summary>
        void DrawCarried(PlayerController p)
        {
            bool carried = p != null && p.IsCarried;
            carriedFade = Mathf.MoveTowards(carriedFade, carried ? 1f : 0f, Time.unscaledDeltaTime * (carried ? 2.5f : 1.2f));
            if (carriedFade <= 0.001f) return;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3f);
            const int steps = 10;
            for (int i = 0; i < steps; i++)
            {
                float k = 1f - i / (float)steps;          // outer bands darkest
                float a = 0.11f * k * carriedFade * pulse;
                float bx = VW * 0.018f * (i + 1), by = VH * 0.02f * (i + 1);
                var c = new Color(0f, 0f, 0f, a);
                Rect(new Rect(0, 0, VW, by), c);
                Rect(new Rect(0, VH - by, VW, by), c);
                Rect(new Rect(0, by, bx, VH - 2f * by), c);
                Rect(new Rect(VW - bx, by, bx, VH - 2f * by), c);
            }
            var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.75f * carriedFade);
            GUI.Label(new Rect(VW * 0.5f - 400, VH * 0.2f, 800, 40), "Something is moving. Hold still.", captionStyle);
            GUI.color = old;
        }

        void DrawHud(GameManager gm)
        {
            var p = PlayerController.Active;
            float cx = VW * 0.5f, cy = VH * 0.5f;
            if (!noteOpen && gm.State != GameState.Paused)
            {
                // crosshair
                Rect(new Rect(cx - 2, cy - 2, 4, 4), new Color(1f, 1f, 1f, p != null && p.Focus != null ? 0.95f : 0.45f));
                if (p != null && !string.IsNullOrEmpty(p.Prompt))
                {
                    Rect(new Rect(cx - 260, cy + 60, 520, 40), new Color(0f, 0f, 0f, 0.4f));
                    GUI.Label(new Rect(cx - 260, cy + 60, 520, 40), p.Prompt, prompt);
                }
            }

            DrawCarried(p);

            if (Time.unscaledTime < messageUntil && !string.IsNullOrEmpty(message))
            {
                float a = Mathf.Clamp01((messageUntil - Time.unscaledTime) / 0.8f);
                var old = GUI.color; GUI.color = new Color(1, 1, 1, a);
                GUI.Label(new Rect(cx - 600, VH * 0.70f, 1200, 80), message, messageStyle);
                GUI.color = old;
            }
            if (Time.unscaledTime < captionUntil && !string.IsNullOrEmpty(caption))
                GUI.Label(new Rect(cx - 400, VH * 0.86f, 800, 36), caption, captionStyle);

            if (Time.unscaledTime < controlsUntil && !DemoDirector.Running)
            {
                float a = Mathf.Clamp01((controlsUntil - Time.unscaledTime) / 2f);
                var old = GUI.color; GUI.color = new Color(1, 1, 1, a * 0.8f);
                GUI.Label(new Rect(40, VH - 70, 1100, 30), "WASD move   ·   Shift run   ·   E use   ·   F chalk   ·   Esc pause", small);
                GUI.color = old;
            }
            else if (Origin.World.ChalkHint.ShowReminder && !DemoDirector.Running)
            {
                var old = GUI.color; GUI.color = new Color(1, 1, 1, 0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 2f));
                GUI.Label(new Rect(40, VH - 70, 1100, 30), "[F] or right-click: chalk mark", small);
                GUI.color = old;
            }

            // fragments: always shown so the goal is clear from the start (0/3)
            {
                for (int i = 0; i < gm.KeysRequired; i++)
                {
                    var r = new Rect(40 + i * 34, 40, 22, 22);
                    bool have = i < gm.KeysCollected;
                    var m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45f, r.center * scale);
                    Rect(r, have ? new Color(0.4f, 0.9f, 1f, 0.9f) : new Color(1f, 1f, 1f, 0.18f));
                    GUI.matrix = m;
                }
                GUI.Label(new Rect(40 + gm.KeysRequired * 34 + 6, 32, 300, 36), $"{gm.KeysCollected}/{gm.KeysRequired} fragments", hudLeft);
            }

            // assist: when the next layer turns
            var rc = RotationController.Active;
            if (Settings.Assist && !DemoDirector.Running && rc != null && rc.Running && rc.World != null && (gm.State == GameState.Playing || gm.State == GameState.Rotating))
            {
                int size = rc.World.Grid.Size;
                string text = rc.IsRotating
                    ? "The cube is turning..."
                    : $"Next turn: {RotationController.LayerName(rc.NextStep.layer, size)} layer in {Mathf.CeilToInt(Mathf.Max(0f, rc.TimeToNextTurn))} s";
                GUI.Label(new Rect(VW - 560, 32, 520, 36), text, hudRight);
            }
        }

        void DrawNote()
        {
            float w = 760, h = 420;
            var r = new Rect((VW - w) * 0.5f, (VH - h) * 0.5f, w, h);
            Rect(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.55f));
            Rect(r, new Color(0.86f, 0.82f, 0.7f, 0.97f));
            GUI.Label(new Rect(r.x + 60, r.y + 40, w - 120, h - 120), note, noteStyle);
            GUI.Label(new Rect(r.x, r.yMax - 60, w, 30), "[E] put it back", small);
        }

        void DrawPause(GameManager gm)
        {
            Rect(new Rect(0, 0, VW, VH), new Color(0f, 0f, 0f, 0.6f));
            if (panel == Panel.Settings) { DrawSettings(); return; }
            float cx = VW * 0.5f, y = VH * 0.3f;
            GUI.Label(new Rect(cx - 300, y, 600, 60), "Paused", heading);
            y += 110;
            if (Button(new Rect(cx - 170, y, 340, 58), "Resume")) gm.Resume();
            if (Button(new Rect(cx - 170, y + 72, 340, 58), "Settings")) panel = Panel.Settings;
            if (Button(new Rect(cx - 170, y + 144, 340, 58), "Restart")) GameBootstrap.Instance.StartGame();
            if (Button(new Rect(cx - 170, y + 216, 340, 58), "Main menu")) GameBootstrap.Instance.ReturnToMenu();
            if (Button(new Rect(cx - 170, y + 288, 340, 58), "Quit")) Quit();
        }

        void DrawSettings()
        {
            float cx = VW * 0.5f, y = VH * 0.25f;
            Rect(new Rect(cx - 380, y - 30, 760, 520), new Color(0f, 0f, 0f, 0.7f));
            GUI.Label(new Rect(cx - 300, y, 600, 60), "Settings", heading);
            y += 100;
            GUI.Label(new Rect(cx - 340, y, 300, 34), $"Mouse sensitivity  {Settings.Sensitivity:0.0}", prompt);
            Settings.Sensitivity = GUI.HorizontalSlider(new Rect(cx + 20, y + 12, 300, 20), Settings.Sensitivity, 0.3f, 6f);
            y += 60;
            GUI.Label(new Rect(cx - 340, y, 300, 34), $"Volume  {Mathf.RoundToInt(Settings.Volume * 100)}%", prompt);
            Settings.Volume = GUI.HorizontalSlider(new Rect(cx + 20, y + 12, 300, 20), Settings.Volume, 0f, 1f);
            AudioListener.volume = Settings.Volume;
            y += 60;
            Settings.InvertY = GUI.Toggle(new Rect(cx - 200, y, 400, 34), Settings.InvertY, "  Invert mouse Y", prompt);
            y += 50;
            Settings.Captions = GUI.Toggle(new Rect(cx - 200, y, 400, 34), Settings.Captions, "  Sound captions (chimes, grinding)", prompt);
            y += 50;
            Settings.Assist = GUI.Toggle(new Rect(cx - 200, y, 400, 34), Settings.Assist, "  Puzzle hints (turn timer, grate hints)", prompt);
            y += 70;
            if (Button(new Rect(cx - 170, y, 340, 58), "Back")) { Settings.Save(); panel = Panel.None; }
        }

        void DrawEnd(GameManager gm)
        {
            float t = endShownAt < 0 ? 0 : Time.unscaledTime - endShownAt;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01(t / 2f));
            float cx = VW * 0.5f;
            GUI.Label(new Rect(cx - 500, VH * 0.14f, 1000, 140), "O R I G I N", title);
            GUI.Label(new Rect(cx - 500, VH * 0.14f + 130, 1000, 40), "The way out was where you began.", subtitle);
            int secs = Mathf.FloorToInt(gm.PlayTime);
            string stats = $"Time inside: {secs / 60}:{secs % 60:00}     Turns witnessed: {gm.RotationsSeen}     Chalk marks: {ChalkTool.MarksDrawn}     Notes read: {(NoteManager.Instance != null ? NoteManager.Instance.ReadCount : 0)}";
            GUI.Label(new Rect(cx - 600, VH * 0.62f, 1200, 40), stats, body);
            GUI.color = old;
            if (t > 2.5f)
            {
                if (Button(new Rect(cx - 360, VH * 0.74f, 340, 58), "Wake up again")) GameBootstrap.Instance.StartGame();
                if (Button(new Rect(cx + 20, VH * 0.74f, 340, 58), "Main menu")) GameBootstrap.Instance.ReturnToMenu();
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
