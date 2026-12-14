using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Stairlight
{
    /// <summary>
    /// Title screen, pause and settings, drawn like the rest of the game's text (IMGUI over the pixel picture).
    /// Pages are a stack: Esc / B goes back one, and only the top page takes input. Arrows, WASD, the d-pad,
    /// the stick and the mouse all move one selection, so something is always selected. Pause stops time and
    /// every sound but the menu's own. The director adds it and says when the title shows.
    /// </summary>
    public class GameMenu : MonoBehaviour
    {
        enum Page { Title, Levels, Pause, Settings, Shift }

        class Row
        {
            public string Text, Value;
            public Action Do;           // Enter / A / click
            public Action<int> Step;    // ← → on a slider or a switch
            public Func<float> Slider;  // 0..1, drawn as a bar the mouse can drag
            public Action<float> SetSlider;
            public bool Enabled = true;
        }

        static GameMenu current;

        /// <summary>A menu is open, or closed this frame: the key that closed it must not reach the player.</summary>
        public static bool BlocksInput => current != null && (current.IsOpen || Time.frameCount == current.closedFrame);

        public bool IsOpen => stack.Count > 0;

        static readonly Color Heading = new(0.85f, 0.82f, 0.75f), Normal = new(0.6f, 0.58f, 0.54f),
                              Selected = new(0.97f, 0.87f, 0.66f), Disabled = new(0.28f, 0.27f, 0.25f),
                              Hint = new(0.42f, 0.41f, 0.38f), Lamp = new(1f, 0.8f, 0.58f);

        GameDirector director;
        readonly List<(Page page, int selected)> stack = new();
        readonly List<Row> rows = new();
        int selected, closedFrame = -1, heldV, heldH;
        float repeatV, repeatH;
        bool frozen, dragging;
        string testing; // headphone check: which side the steps are on now
        AudioSource click, test;
        GUIStyle headingStyle, subStyle, rowStyle, valueStyle, hintStyle;

        Page Top => stack[^1].page;

        public void Setup(GameDirector owner)
        {
            current = this;
            director = owner;
            click = MakeSource();
            test = MakeSource();
        }

        AudioSource MakeSource()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true; // heard while paused
            Mix.Route(src, Bus.Creature); // dry and never ducked: the menu is not in the stairwell
            return src;
        }

        void Start() => Prefs.ApplyVolume(); // the mixer ignores SetFloat during Awake

        void OnDestroy()
        {
            if (current == this) current = null;
            Unfreeze();
        }

#if !UNITY_EDITOR
        void OnApplicationFocus(bool focus)
        {
            if (!focus && !IsOpen && director.CanPause) OpenPause(); // alt-tab: the creature waits too
        }
#endif

        // ---------- opening and closing ----------

        public void ShowTitle()
        {
            stack.Clear();
            Push(Page.Title);
        }

        public void OpenPause()
        {
            frozen = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Mix.SetListenDuck(0f); // the menu's clicks go through the same faders
            stack.Clear();
            Push(Page.Pause);
        }

        public void Close()
        {
            stack.Clear();
            dragging = false;
            closedFrame = Time.frameCount;
            PlayerPrefs.Save();
            Unfreeze();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Unfreeze()
        {
            if (!frozen) return;
            frozen = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Push(Page page)
        {
            if (stack.Count > 0) stack[^1] = (Top, selected);
            stack.Add((page, 0));
            Build();
            selected = NextEnabled(-1, 1);
        }

        void Back()
        {
            if (Top == Page.Title) return;
            if (Top == Page.Settings) PlayerPrefs.Save();
            stack.RemoveAt(stack.Count - 1);
            if (stack.Count == 0) Close();
            else selected = stack[^1].selected;
        }

        static void Quit()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------- pages ----------

        void Build()
        {
            rows.Clear();
            var levels = director.Levels;
            switch (Top)
            {
                case Page.Title:
                    int last = Mathf.Clamp(Prefs.Last, 0, levels.Length - 1);
                    if (last > 0) Add($"Продолжить: {LevelName(last)}", () => director.Begin(last));
                    Add("Новая игра", () => director.Begin(0));
                    if (Prefs.Reached > 1 || Prefs.EndingSeen) Add("Подъезды", () => Push(Page.Levels));
                    if (ShiftOpen) Add("Смена", () => Push(Page.Shift));
                    Add("Настройки", () => Push(Page.Settings));
                    Add("Выход", Quit);
                    break;
                case Page.Levels:
                    for (int i = 0; i < levels.Length; i++)
                    {
                        int n = i;
                        bool open = i < Prefs.Reached;
                        Add(open ? LevelName(i) : $"{i + 1}. · · ·", () => director.Begin(n)).Enabled = open;
                    }
                    if (Prefs.EndingSeen) Add("Утро", director.BeginMorning);
                    Add("Назад", Back);
                    break;
                case Page.Shift:
                    int today = Stairlight.Shift.DailySeed(DateTime.Now);
                    var day = Prefs.DayBest(today);
                    Add($"Смена дня ({Stairlight.Shift.Date(today)})", () => director.BeginShift(true)).Value =
                        day.addresses > 0 || day.tips > 0 ? $"рекорд: {day.addresses} адр. · {day.tips} тг" : "";
                    var best = Prefs.ShiftBest;
                    Add("Случайная смена", () => director.BeginShift(false)).Value =
                        best.addresses > 0 || best.tips > 0 ? $"рекорд: {best.addresses} адр. · {best.tips} тг" : "";
                    Add("Назад", Back);
                    break;
                case Page.Pause:
                    Add("Продолжить", Close);
                    Add("Начать заново", director.Restart);
                    Add("Настройки", () => Push(Page.Settings));
                    Add("Главное меню", director.ToTitle);
                    Add("Выход из игры", Quit);
                    break;
                case Page.Settings:
                    AddSlider("Громкость", () => Prefs.Volume, v => Prefs.Volume = v);
                    AddSlider("Чувствительность обзора", () => Prefs.Look, v => Prefs.Look = v);
                    AddSwitch("Инверсия по вертикали", Prefs.InvertY, () => Prefs.InvertY = !Prefs.InvertY);
                    if (!Application.isEditor) AddSwitch("Полный экран", Screen.fullScreen, ToggleFullScreen);
                    Add("Проверка наушников", () => { if (testing == null) StartCoroutine(TestHeadphones()); })
                        .Value = testing == null ? "" : testing == "left" ? "← шаги слева" : "шаги справа →";
                    Add("Назад", Back);
                    break;
            }
        }

        string LevelName(int i) => $"{i + 1}. {director.Levels[i].Name}";

        /// <summary>«Смена» opens after the morning; in the editor and Development Builds, from the start.</summary>
        static bool ShiftOpen => Prefs.EndingSeen || Debug.isDebugBuild;

        Row Add(string text, Action action)
        {
            var row = new Row { Text = text, Do = action };
            rows.Add(row);
            return row;
        }

        void AddSlider(string text, Func<float> get, Action<float> set) =>
            rows.Add(new Row
            {
                Text = text, Slider = get, SetSlider = set,
                Step = dir => set(Mathf.Round((get() + dir * 0.05f) * 20f) / 20f),
            });

        void AddSwitch(string text, bool on, Action toggle) =>
            rows.Add(new Row { Text = text, Value = on ? "вкл" : "выкл", Do = toggle, Step = _ => toggle() });

        static void ToggleFullScreen()
        {
            if (Screen.fullScreen) Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }

        /// <summary>The game is placed by ear: three steps in the left ear, then three in the right.</summary>
        IEnumerator TestHeadphones()
        {
            foreach (var side in new[] { "left", "right" })
            {
                testing = side;
                test.panStereo = side == "left" ? -1f : 1f;
                for (int i = 0; i < 3; i++)
                {
                    test.PlayOneShot(Sfx.PlayerSteps[i % Sfx.PlayerSteps.Length], 0.9f);
                    yield return new WaitForSecondsRealtime(0.45f);
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            testing = null;
        }

        // ---------- input ----------

        void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (!IsOpen)
            {
                bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
                bool start = pad != null && pad.startButton.wasPressedThisFrame && !director.AwaitsRestart; // there Start means «again»
                if ((esc || start) && director.CanPause) OpenPause();
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Build();
            selected = Mathf.Clamp(selected, 0, rows.Count - 1);
            float now = Time.unscaledTime;

            bool Held(ButtonControl k1, ButtonControl k2, ButtonControl d, bool stick) =>
                (k1 != null && k1.isPressed) || (k2 != null && k2.isPressed) || (d != null && d.isPressed) || stick;
            Vector2 s = pad != null ? pad.leftStick.ReadValue() : Vector2.zero;
            int v = Axis(Held(kb?.downArrowKey, kb?.sKey, pad?.dpad.down, s.y < -0.5f), Held(kb?.upArrowKey, kb?.wKey, pad?.dpad.up, s.y > 0.5f));
            int h = Axis(Held(kb?.leftArrowKey, kb?.aKey, pad?.dpad.left, s.x < -0.5f), Held(kb?.rightArrowKey, kb?.dKey, pad?.dpad.right, s.x > 0.5f));
            if (Repeat(v, ref heldV, ref repeatV, now)) Select(NextEnabled(selected, -v));
            if (Repeat(h, ref heldH, ref repeatH, now) && rows[selected].Step != null)
            {
                rows[selected].Step(h);
                Click(0.25f, 1.25f);
            }

            bool confirm = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                           || pad != null && pad.buttonSouth.wasPressedThisFrame;
            bool back = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)
                        || pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame && Top == Page.Pause);
            if (confirm) Activate(selected);
            else if (back)
            {
                if (Top != Page.Title) Click(0.3f, 0.85f);
                Back();
            }
            else HandleMouse();
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || !IsOpen) return;
            Vector2 p = mouse.position.ReadValue();
            p.y = Screen.height - p.y; // GUI space: top-left origin
            bool moved = mouse.delta.ReadValue().sqrMagnitude > 0f;

            if (dragging)
            {
                if (mouse.leftButton.isPressed) SetFromMouse(selected, p.x);
                else dragging = false;
                return;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                if (!rows[i].Enabled || !RowRect(i).Contains(p)) continue;
                if (moved && i != selected) Select(i);
                if (!mouse.leftButton.wasPressedThisFrame) break;
                selected = i;
                if (rows[i].Slider != null && BarHitRect(i).Contains(p))
                {
                    dragging = true;
                    SetFromMouse(i, p.x);
                }
                else Activate(i);
                break;
            }
        }

        void SetFromMouse(int i, float x)
        {
            var bar = BarRect(i);
            rows[i].SetSlider?.Invoke(Mathf.Round(Mathf.InverseLerp(bar.xMin, bar.xMax, x) * 20f) / 20f);
        }

        void Activate(int i)
        {
            var row = rows[i];
            if (!row.Enabled || row.Do == null) return;
            Click(0.45f, 1f);
            row.Do();
        }

        void Select(int i)
        {
            if (i == selected) return;
            selected = i;
            Click(0.15f, 1.5f);
        }

        void Click(float volume, float pitch)
        {
            click.pitch = pitch;
            click.PlayOneShot(Sfx.ButtonClick, volume * 0.63f); // −4 dB, what the World bus takes off
        }

        int NextEnabled(int from, int dir)
        {
            for (int n = 1; n <= rows.Count; n++)
            {
                int i = ((from + dir * n) % rows.Count + rows.Count) % rows.Count;
                if (rows[i].Enabled) return i;
            }
            return Mathf.Max(0, from);
        }

        static int Axis(bool negative, bool positive) => negative == positive ? 0 : positive ? 1 : -1;

        /// <summary>A direction acts at once, then again after 0.4 s held, then every 0.08 s.</summary>
        static bool Repeat(int dir, ref int held, ref float at, float now)
        {
            if (dir == 0)
            {
                held = 0;
                return false;
            }
            if (dir != held)
            {
                held = dir;
                at = now + 0.4f;
                return true;
            }
            if (now < at) return false;
            at = now + 0.08f;
            return true;
        }

        // ---------- layout and drawing ----------

        static Rect View => PixelScreen.ScreenRect.width > 0f ? PixelScreen.ScreenRect : new Rect(0f, 0f, Screen.width, Screen.height);
        static float Scale => Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        static int RowFont => Mathf.Max(14, Mathf.RoundToInt(24 * Scale)); // the mouse needs it in Update, before any OnGUI
        static float RowHeight => RowFont * 1.75f;

        Rect RowRect(int i)
        {
            var view = View;
            float w = Mathf.Min(view.width * 0.56f, 640f * Scale);
            return new Rect(view.center.x - w * 0.5f, view.y + view.height * 0.4f + i * RowHeight, w, RowHeight);
        }

        Rect BarHitRect(int i)
        {
            var r = RowRect(i);
            return new Rect(r.x + r.width * 0.55f, r.y, r.width * 0.45f, r.height);
        }

        Rect BarRect(int i)
        {
            var r = BarHitRect(i);
            float h = Mathf.Max(2f, 4f * Scale);
            return new Rect(r.x, r.center.y - h * 0.5f, r.width, h);
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            GUI.depth = -10; // over the director's text
            EnsureStyles();
            var view = View;

            GUI.color = new Color(0f, 0f, 0f, frozen ? 0.75f : 0.4f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

            string heading = Top switch
            {
                Page.Title => "Свет в подъезде",
                Page.Levels => "Подъезды",
                Page.Pause => "Пауза",
                Page.Shift => "Смена",
                _ => "Настройки",
            };
            string sub = Top switch
            {
                Page.Title => "Играйте в наушниках",
                Page.Pause => director.PlaceName,
                Page.Shift => "Адрес за адресом, пока не догонит. Чаевые за смену — счёт",
                _ => null,
            };
            float y = view.y + view.height * 0.17f, headingH = headingStyle.fontSize * 1.6f;
            GUI.color = Heading;
            GUI.Label(new Rect(view.x, y, view.width, headingH), heading, headingStyle);
            if (sub != null)
            {
                GUI.color = Normal;
                GUI.Label(new Rect(view.x, y + headingH, view.width, subStyle.fontSize * 1.6f), sub, subStyle);
            }

            for (int i = 0; i < rows.Count; i++) DrawRow(i);

            GUI.color = Hint;
            string hint = Top == Page.Title ? "↑↓ — выбрать     Enter / A — да" : "↑↓ — выбрать     Enter / A — да     Esc / B — назад";
            if (rows.Count > 0 && rows[selected].Step != null) hint = "←→ — изменить     " + hint;
            GUI.Label(new Rect(view.x, view.yMax - hintStyle.fontSize * 3f, view.width, hintStyle.fontSize * 1.6f), hint, hintStyle);
            GUI.color = Color.white;
        }

        void DrawRow(int i)
        {
            var row = rows[i];
            var r = RowRect(i);
            bool on = i == selected;
            float s = Scale;
            if (on)
            {
                GUI.color = new Color(Lamp.r, Lamp.g, Lamp.b, 0.06f);
                GUI.DrawTexture(new Rect(r.x - 30f * s, r.y + 2f * s, r.width + 44f * s, r.height - 4f * s), Texture2D.whiteTexture);
                GUI.color = Lamp; // the light button's LED
                float led = 6f * s;
                GUI.DrawTexture(new Rect(r.x - 18f * s, r.center.y - led * 0.5f, led, led), Texture2D.whiteTexture);
            }
            GUI.color = !row.Enabled ? Disabled : on ? Selected : Normal;
            GUI.Label(r, row.Text, rowStyle);
            if (!string.IsNullOrEmpty(row.Value)) GUI.Label(r, row.Value, valueStyle);
            if (row.Slider != null)
            {
                var bar = BarRect(i);
                GUI.color = new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = on ? Selected : Normal;
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * row.Slider(), bar.height), Texture2D.whiteTexture);
            }
        }

        void EnsureStyles()
        {
            if (headingStyle == null)
            {
                GUIStyle Make(TextAnchor anchor)
                {
                    var style = new GUIStyle(GUI.skin.label) { alignment = anchor, wordWrap = false, clipping = TextClipping.Overflow };
                    style.normal.textColor = Color.white; // tinted by GUI.color
                    return style;
                }
                headingStyle = Make(TextAnchor.MiddleCenter);
                subStyle = Make(TextAnchor.UpperCenter);
                rowStyle = Make(TextAnchor.MiddleLeft);
                valueStyle = Make(TextAnchor.MiddleRight);
                hintStyle = Make(TextAnchor.MiddleCenter);
            }
            float s = Scale;
            headingStyle.fontSize = Mathf.Max(20, Mathf.RoundToInt(40 * s));
            subStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(18 * s));
            rowStyle.fontSize = valueStyle.fontSize = RowFont;
            hintStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(15 * s));
        }
    }
}
