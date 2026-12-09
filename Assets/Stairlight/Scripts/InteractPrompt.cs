using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The key to press, in a ring over whatever E would use now. Drawn in the picture's own pixels, it breathes
    /// and sends a ring outward a pixel at a time; it fades in when something comes in reach and out when it goes.
    /// Only for what would do something (<see cref="IInteractable.Usable"/>): a locked door or a spent button gets
    /// none. On a gamepad it shows A. In the dark it is only a faint ring: finding the button by feel stays part of
    /// the game; a lamp near it, a match or the phone bring it up. While E is held at a panel the E stands still and
    /// a ring round it fills, clockwise from the top, once per try: full, the try turns up a match or nothing.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class InteractPrompt : MonoBehaviour
    {
        const int Radius = 7;                 // game pixels: the ring is 15 across, the letter 5 × 7 inside
        const int WaveFrom = 8, WaveTo = 12;  // the ring going out
        const int ArcFrom = 9, ArcTo = 10;    // the search's progress: two pixels thick, a pixel clear of the E's ring
        const float Period = 1.3f, FadeIn = 0.12f, FadeOut = 0.25f;
        const float DarkLevel = 0.3f, LightChange = 3f; // brightness with no light near; how fast it follows a lamp, per second
        static readonly Color Ink = new(1f, 0.86f, 0.66f);         // lamp light
        static readonly Color Fill = new(0.03f, 0.025f, 0.02f, 0.6f); // keeps the letter readable over a lit wall

        static Texture2D keyE, keyA;
        static Texture2D[] waves;
        static Vector3[] arc; // x, y: game pixels from the centre (y down); z: how far round from the top, clockwise, 0..1

        PlayerController player;
        Vector3 point;
        float shown, lit = 1f;

        void Awake() => player = GetComponent<PlayerController>();

        /// <summary>Something lights the place: a lamp within a floor of it, or what the player holds.</summary>
        bool InLight(Vector3 at)
        {
            if (player.Carried != null && player.Carried.ShowsSteps) return true; // a match or the phone
            var stairwell = GameDirector.Instance != null ? GameDirector.Instance.Stairwell : null;
            if (stairwell == null) return TimedLamp.AnyLit;
            float floor = stairwell.FloorAt(at.y);
            foreach (var lamp in stairwell.Lamps)
                if (lamp.IsLit && Mathf.Abs(lamp.Floor - floor) < 1f) return true;
            return false;
        }

        bool Wanted => player.Focus != null && player.CanInteract && player.CanMove && !GameMenu.BlocksInput
                       && (GameDirector.Instance == null || GameDirector.Instance.Current == GameDirector.Phase.Playing);

        void Update()
        {
            bool on = Wanted;
            if (Stash.Searched != null) point = Stash.Searched.Anchor;
            else if (on) point = player.FocusPoint; // fading out, it stays where it was
            shown = Mathf.MoveTowards(shown, on ? 1f : 0f, Time.unscaledDeltaTime / (on ? FadeIn : FadeOut));
            lit = Mathf.MoveTowards(lit, InLight(point) ? 1f : DarkLevel, Time.unscaledDeltaTime * LightChange);
        }

        void OnGUI()
        {
            GUI.depth = 5; // over the picture, under the director's fades and texts
            var searched = Stash.Searched;
            if (shown <= 0f && searched == null || GameMenu.BlocksInput || Event.current.type != EventType.Repaint) return;
            var cam = player.Cam;
            Vector3 v = cam.WorldToViewportPoint(point);
            if (v.z <= 0f) return;

            // Centred on a pixel of the picture, at its scale, so the ring sits in the image like everything else.
            var view = PixelScreen.ScreenRect;
            float rows = cam.targetTexture != null ? cam.targetTexture.height : PixelScreen.TargetHeight;
            float px = view.height / rows, cols = view.width / px;
            float cx = view.x + (Mathf.Floor(Mathf.Clamp(v.x, 0f, 0.999f) * cols) + 0.5f) * px;
            float cy = view.y + (Mathf.Floor(Mathf.Clamp(1f - v.y, 0f, 0.999f) * rows) + 0.5f) * px;

            var key = player.UsesGamepad ? (keyA ??= Key('А')) : (keyE ??= Key('Е'));
            if (searched != null)
            {
                Draw(key, cx, cy, px, lit);
                float done = searched.Progress;
                foreach (var p in Arc())
                {
                    GUI.color = new Color(Ink.r, Ink.g, Ink.b, lit * (p.z < done ? 1f : 0.2f)); // the rest of the try, faint
                    GUI.DrawTexture(new Rect(cx + (p.x - 0.5f) * px, cy + (p.y - 0.5f) * px, px, px), Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
                return;
            }

            float t = Time.unscaledTime / Period % 1f;
            int steps = WaveTo - WaveFrom + 1;
            float a = shown * lit;
            Draw(Waves()[Mathf.Min(steps - 1, Mathf.FloorToInt(t * steps))], cx, cy, px, a * (1f - t) * 0.5f);
            float beat = 0.5f + 0.5f * Mathf.Cos(t * 2f * Mathf.PI); // brightest as the ring leaves
            Draw(key, cx, cy, px, a * Mathf.Lerp(0.6f, 1f, beat));
        }

        static Vector3[] Arc()
        {
            if (arc != null) return arc;
            var pixels = new System.Collections.Generic.List<Vector3>();
            for (int y = -ArcTo; y <= ArcTo; y++)
                for (int x = -ArcTo; x <= ArcTo; x++)
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    if (d >= ArcFrom - 0.5f && d < ArcTo + 0.5f)
                        pixels.Add(new Vector3(x, y, Mathf.Repeat(Mathf.Atan2(x, -y) / (2f * Mathf.PI), 1f)));
                }
            return arc = pixels.ToArray();
        }

        static void Draw(Texture2D tex, float cx, float cy, float px, float alpha)
        {
            if (alpha <= 0f) return;
            float half = tex.width * px * 0.5f;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(cx - half, cy - half, half * 2f, half * 2f), tex);
            GUI.color = Color.white;
        }

        /// <summary>The ring with a dark fill and the letter (Cyrillic Е or А: PixelFont's glyphs) in the middle.</summary>
        static Texture2D Key(char letter)
        {
            int n = Radius * 2 + 1;
            var tex = NewTexture(n, "Prompt_" + letter);
            var c = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - Radius) * (x - Radius) + (y - Radius) * (y - Radius));
                    c[y * n + x] = d > Radius + 0.5f ? Color.clear : d > Radius - 0.5f ? Ink : Fill;
                }
            int left = Radius - PixelFont.Width / 2, top = Radius + PixelFont.Height / 2; // texture rows go up
            for (int gy = 0; gy < PixelFont.Height; gy++)
                for (int gx = 0; gx < PixelFont.Width; gx++)
                    if (PixelFont.Ink(letter, gx, gy)) c[(top - gy) * n + left + gx] = Ink;
            tex.SetPixels(c);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>One-pixel rings from WaveFrom to WaveTo, all the same size so they share a centre.</summary>
        static Texture2D[] Waves()
        {
            if (waves != null) return waves;
            int n = WaveTo * 2 + 1;
            waves = new Texture2D[WaveTo - WaveFrom + 1];
            for (int i = 0; i < waves.Length; i++)
            {
                int r = WaveFrom + i;
                var tex = NewTexture(n, "PromptWave_" + r);
                var c = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Mathf.Sqrt((x - WaveTo) * (x - WaveTo) + (y - WaveTo) * (y - WaveTo));
                        c[y * n + x] = Mathf.Abs(d - r) < 0.5f ? Ink : Color.clear;
                    }
                tex.SetPixels(c);
                tex.Apply(false, true);
                waves[i] = tex;
            }
            return waves;
        }

        static Texture2D NewTexture(int size, string name) =>
            new(size, size, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
    }
}
