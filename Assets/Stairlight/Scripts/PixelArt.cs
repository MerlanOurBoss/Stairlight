using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// Procedural low-res textures in the PS1 spirit: small, point-filtered, built once at startup from
    /// fixed seeds. Wall textures run at about 32 texels per metre; text uses <see cref="PixelFont"/>.
    /// </summary>
    public static class PixelArt
    {
        static readonly Dictionary<string, Texture2D> Cache = new();

        static readonly Color Ink = new(0.1f, 0.11f, 0.2f);
        static readonly Color Brass = new(0.62f, 0.52f, 0.3f);
        static readonly Color Rust = new(0.34f, 0.17f, 0.08f);

        static Texture2D Cached(string key, Func<Texture2D> build)
        {
            if (!Cache.TryGetValue(key, out var t) || t == null) Cache[key] = t = build();
            return t;
        }

        // ---------- surfaces (tiling, world mapped) ----------

        public static Texture2D Whitewash => Cached("whitewash", () =>
        {
            var c = new Canvas(64, 64, new Color(0.66f, 0.65f, 0.6f), 11);
            c.Noise(16, 0.06f);
            c.Noise(4, 0.035f);
            c.Grain(0.025f);
            for (int i = 0; i < 3; i++) c.Blotch(c.Next(64), c.Next(64), c.Range(6, 12), new Color(0.55f, 0.5f, 0.4f), 0.12f);
            return c.ToTexture("Whitewash"); // no cracks: in a tiling texture they repeat every two metres
        });

        /// <summary>The oil paint up to half the wall, in each building's colour (green in the хрущёвка).</summary>
        public static Texture2D Paint(Color colour) => Cached("paint" + ColorUtility.ToHtmlStringRGB(colour), () =>
        {
            var c = new Canvas(64, 64, colour, 12);
            c.Noise(16, 0.08f);
            c.Grain(0.03f);
            for (int i = 0; i < 4; i++) c.Blotch(c.Next(64), c.Next(64), c.Range(5, 10), colour * 0.6f, 0.2f);
            c.Specks(14, new Color(0.45f, 0.47f, 0.4f), 0.45f); // faint chips, single texels, so they never form a pattern
            return c.ToTexture("Paint");
        });

        /// <summary>Soot licked up the wall from a button somebody burnt with a lighter, dithered out (cutout).</summary>
        public static Texture2D Soot => Cached("soot", () =>
        {
            var c = new Canvas(16, 24, Color.clear, 28);
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 16; x++)
                {
                    float dx = (x + 0.5f - 8f) / 8f, dy = (y + 0.5f - 15f) / 9f; // the plate sits low; the flame went up
                    float k = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy * (dy < 0f ? 0.45f : 1.6f)));
                    if (Dither(x, y, k * 1.6f)) c.Set(x, y, Color.Lerp(new Color(0.16f, 0.14f, 0.12f), new Color(0.03f, 0.025f, 0.02f), k));
                }
            return c.ToTexture("Soot", false);
        });

        public static Texture2D Concrete => Cached("concrete", () =>
        {
            var c = new Canvas(64, 64, new Color(0.36f, 0.35f, 0.33f), 13);
            c.Noise(8, 0.08f);
            c.Noise(3, 0.05f);
            c.Grain(0.05f);
            c.Specks(60, new Color(0.2f, 0.2f, 0.19f), 0.7f);
            return c.ToTexture("Concrete");
        });

        public static Texture2D Steps => Cached("steps", () =>
        {
            var c = new Canvas(32, 32, new Color(0.43f, 0.41f, 0.38f), 14);
            c.Noise(8, 0.07f);
            c.Grain(0.04f);
            c.Specks(30, new Color(0.6f, 0.58f, 0.52f), 0.8f);
            c.Specks(30, new Color(0.25f, 0.24f, 0.22f), 0.8f);
            return c.ToTexture("Steps");
        });

        /// <summary>Metlakh tiles: beige octagons with small brown squares between them, 4×4 per texture.</summary>
        public static Texture2D Tiles => Cached("tiles", () =>
        {
            var c = new Canvas(64, 64, Color.black, 15);
            var beige = new Color(0.62f, 0.53f, 0.4f);
            var brown = new Color(0.4f, 0.17f, 0.11f);
            var grout = new Color(0.22f, 0.2f, 0.17f);
            var shade = new float[16];
            for (int i = 0; i < shade.Length; i++) shade[i] = 1f + (c.Value() * 2f - 1f) * 0.06f;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    int lx = x % 16, ly = y % 16, dx = Mathf.Min(lx, 16 - lx), dy = Mathf.Min(ly, 16 - ly);
                    Color col = dx + dy <= 4 ? brown : (lx == 0 || ly == 0) ? grout : Tint(beige, shade[(y / 16) * 4 + x / 16]);
                    c.Set(x, y, col);
                }
            c.Noise(16, 0.05f);
            c.Grain(0.04f);
            c.Specks(20, new Color(0.3f, 0.27f, 0.22f), 0.5f);
            return c.ToTexture("Tiles");
        });

        public static Texture2D Wood => Cached("wood", () =>
        {
            var c = new Canvas(32, 32, new Color(0.3f, 0.18f, 0.1f), 16);
            for (int y = 0; y < 32; y++)
            {
                float k = 1f + (c.Value() * 2f - 1f) * 0.12f; // grain runs along the rows
                for (int x = 0; x < 32; x++) c.Shade(x, y, k);
            }
            c.Noise(8, 0.05f);
            c.Grain(0.03f);
            return c.ToTexture("Wood");
        });

        public static Texture2D Metal => Cached("metal", () =>
        {
            var c = new Canvas(32, 32, new Color(0.15f, 0.14f, 0.13f), 17);
            c.Noise(8, 0.1f);
            c.Grain(0.05f);
            c.Specks(25, Rust, 0.6f);
            return c.ToTexture("Metal");
        });

        // ---------- objects (mesh UV) ----------

        /// <summary>
        /// A door padded with dermantin: big quilted diamonds that bulge between the stitches (lit from above), a
        /// button where the stitches cross, a row of upholstery nails inside the edge roll, rubbed shiny by the latch.
        /// 37 × 85 for a 0.85 × 1.98 m leaf, diamonds 12 × 16 texels (about 28 × 37 cm); the roll itself is geometry.
        /// </summary>
        public static Texture2D Dermantin(Color color) => Cached("dermantin2" + ColorUtility.ToHtmlStringRGB(color), () =>
        {
            const int w = 37, h = 85, rim = 2;
            const float dw = 12f, dh = 16f, cx = w * 0.5f, cy = h * 0.5f; // a crossing in the middle, on a texel centre
            float slope = Mathf.Sqrt(1f / (dw * dw) + 1f / (dh * dh));   // a, b per texel across a stitch
            var c = new Canvas(w, h, color, ColorUtility.ToHtmlStringRGB(color).GetHashCode());
            var stitch = Tint(color, 0.45f);
            var button = Tint(Brass, 0.9f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (x < rim || x >= w - rim || y < rim || y >= h - rim) { c.Shade(x, y, 0.6f); continue; } // under the roll
                    float px = x + 0.5f - cx, py = y + 0.5f - cy;
                    float a = px / dw + py / dh, b = px / dw - py / dh; // stitches where either is whole
                    float fa = a - Mathf.Floor(a), fb = b - Mathf.Floor(b);
                    float edge = Mathf.Min(Mathf.Min(fa, 1f - fa), Mathf.Min(fb, 1f - fb)); // 0 on a stitch, 0.5 mid-diamond
                    float below = fa - fb; // -1 at a diamond's top corner, +1 at its bottom
                    float ra = Mathf.Round(a), rb = Mathf.Round(b);
                    bool atCrossing = Mathf.Abs(px - dw * (ra + rb) * 0.5f) < 0.5f && Mathf.Abs(py - dh * (ra - rb) * 0.5f) < 0.5f;
                    if (atCrossing) c.Set(x, y, button);
                    else if (edge / slope < 0.55f) c.Set(x, y, stitch);
                    else c.Shade(x, y, 0.66f + 0.62f * Mathf.Sqrt(edge) - 0.14f * below);
                }
            for (int i = rim + 1; i < h - rim - 1; i += 3) { c.Set(rim, i, Brass); c.Set(w - 1 - rim, i, Brass); }
            for (int i = rim + 2; i < w - rim - 1; i += 3) { c.Set(i, rim, Brass); c.Set(i, h - 1 - rim, Brass); }
            c.Grain(0.035f);
            c.Specks(8, Tint(color, 1.6f), 0.3f); // scuffs
            c.Blotch(w - 6, h / 2 + 2, 5, Tint(color, 1.45f), 0.35f); // where hands reach for the handle
            c.Blotch(w / 2, h - 5, 6, Tint(color, 0.6f), 0.3f);      // kicked shut with a boot
            return c.ToTexture("Dermantin", false);
        });

        public static Texture2D Mailboxes => Cached("mailboxes", () =>
        {
            var c = new Canvas(64, 48, new Color(0.07f, 0.07f, 0.08f), 18);
            var paint = new Color(0.32f, 0.38f, 0.45f);
            int n = 1;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++, n++)
                {
                    int x = col * 16, y = row * 16;
                    c.Rect(x + 1, y + 1, 14, 14, Tint(paint, 0.85f + c.Value() * 0.25f));
                    c.Rect(x + 3, y + 3, 10, 1, new Color(0.04f, 0.04f, 0.04f)); // slot
                    c.Text(x + 2, y + 7, n.ToString(), new Color(0.82f, 0.82f, 0.78f));
                    c.Set(x + 13, y + 12, new Color(0.6f, 0.6f, 0.58f)); // lock
                    if (c.Value() < 0.3f) c.Blotch(x + c.Range(3, 13), y + c.Range(9, 15), 3, Rust, 0.6f);
                }
            c.Noise(8, 0.06f);
            c.Grain(0.04f);
            return c.ToTexture("Mailboxes", false);
        });

        public static Texture2D ElectricPanel => Cached("panel", () =>
        {
            var c = new Canvas(32, 48, new Color(0.42f, 0.43f, 0.41f), 19);
            c.Frame(0, 0, 32, 48, new Color(0.2f, 0.2f, 0.2f));
            c.Frame(2, 2, 28, 44, new Color(0.33f, 0.34f, 0.32f));
            for (int r = 0; r < 10; r++) // warning triangle
                for (int x = 16 - r / 2; x <= 16 + r / 2; x++)
                    c.Set(x, 6 + r, r == 9 || x == 16 - r / 2 || x == 16 + r / 2 ? Color.black : new Color(0.88f, 0.72f, 0.1f));
            c.Rect(16, 9, 1, 3, Color.black);
            c.Set(16, 13, Color.black);
            c.Rect(25, 24, 1, 3, Color.black); // keyhole
            for (int y = 27; y < 42; y++) c.Mix(25 + (y % 3 == 0 ? 1 : 0), y, Rust, 0.6f * (42 - y) / 15f);
            c.Noise(8, 0.06f);
            c.Grain(0.04f);
            return c.ToTexture("ElectricPanel", false);
        });

        public static Texture2D Radiator => Cached("radiator", () =>
        {
            var c = new Canvas(64, 32, new Color(0.7f, 0.66f, 0.56f), 20);
            for (int x = 0; x < 64; x++)
            {
                int s = x % 8;
                float k = s == 7 ? 0.3f : s == 0 || s == 6 ? 0.78f : 1.05f; // cast-iron sections
                for (int y = 0; y < 32; y++) c.Shade(x, y, y < 3 || y > 28 ? k * 0.9f : k);
            }
            c.Noise(8, 0.05f);
            c.Grain(0.03f);
            c.Specks(12, new Color(0.3f, 0.28f, 0.25f), 0.7f);
            for (int x = 0; x < 64; x++) c.Mix(x, 31, new Color(0.25f, 0.22f, 0.18f), 0.5f);
            return c.ToTexture("Radiator", false);
        });

        public static Texture2D Doormat(int variant) => Cached("doormat" + variant, () =>
        {
            Color[] colors = { new(0.3f, 0.2f, 0.12f), new(0.32f, 0.1f, 0.08f), new(0.25f, 0.25f, 0.24f) };
            var baseColor = colors[variant % colors.Length];
            var c = new Canvas(32, 24, baseColor, 21 + variant);
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 32; x++)
                    if (y % 3 == 0) c.Shade(x, y, 0.75f);
            c.Frame(0, 0, 32, 24, Tint(baseColor, 0.6f));
            c.Grain(0.12f);
            c.Specks(20, new Color(0.18f, 0.16f, 0.13f), 0.6f);
            return c.ToTexture("Doormat", false);
        });

        /// <summary>Night outside the landing window: the next block across the yard, a few windows still lit.</summary>
        /// <summary>Stairwell glass: dust gathered along the frame and the bottom, dried rain streaks; clear elsewhere (cutout).</summary>
        public static Texture2D WindowGrime => Cached("grime", () =>
        {
            var c = new Canvas(64, 64, Color.clear, 22);
            var dust = new Color(0.24f, 0.23f, 0.21f);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float edge = Mathf.Min(Mathf.Min(x, 63 - x), Mathf.Min(y, 63 - y)) / 5f, bottom = (y - 54) / 9f;
                    float a = Mathf.Max(0.35f - edge, bottom * 0.3f) + (c.Value() - 0.5f) * 0.15f;
                    if (Dither(x, y, a)) c.Set(x, y, Tint(dust, 0.75f + c.Value() * 0.4f));
                }
            for (int i = 0; i < 6; i++)
            {
                int x = c.Range(3, 61), y = c.Range(2, 34), length = c.Range(6, 20);
                for (int k = 0; k < length; k++)
                    if (c.Value() < 0.5f) c.Set(x, y + k, Tint(dust, 0.8f));
            }
            return c.ToTexture("WindowGrime", false);
        });

        // ---------- the yard: unlit, so these colours are what the eye gets at night ----------

        /// <summary>Night over a town: almost black overhead, the dull orange-grey of street lights low down.</summary>
        public static Texture2D NightSky => Cached("sky", () =>
        {
            var c = new Canvas(4, 128, Color.black, 26);
            Color top = new(0.008f, 0.01f, 0.018f), glow = new(0.12f, 0.09f, 0.078f);
            for (int y = 0; y < 128; y++)
                c.Rect(0, y, 4, 1, Color.Lerp(top, glow, Mathf.Exp(-(127 - y) / 127f * 6f)));
            c.Grain(0.04f);
            return c.ToTexture("NightSky", false);
        });

        /// <summary>
        /// A panel block across the yard at night, 8 × 7 px a flat (3.2 × 2.8 m, 2.5 px per metre): dark panels and
        /// seams, balconies on some bays, a few windows lit (lamps behind curtains, televisions, a kitchen tube), and
        /// every sixth bay a stairwell like ours: narrow windows between the storeys, a lamp over the door.
        /// </summary>
        public static Texture2D PanelFacade(int floors, int bays, int seed) => Cached($"facade{floors}_{bays}_{seed}", () =>
        {
            const int bay = 8, storey = 7, parapet = 2, plinth = 3;
            int w = bays * bay, h = parapet + floors * storey + plinth;
            var panel = new Color(0.055f, 0.058f, 0.066f);
            var dark = new Color(0.02f, 0.022f, 0.03f);
            var c = new Canvas(w, h, panel, seed);
            c.Noise(16, 0.12f);
            c.Grain(0.06f);
            c.Rect(0, 0, w, parapet, Tint(panel, 0.75f));
            c.Rect(0, h - plinth, w, plinth, Tint(panel, 0.6f));
            for (int f = 1; f < floors; f++) c.Rect(0, parapet + f * storey, w, 1, Tint(panel, 0.8f));
            for (int b = 1; b < bays; b++) c.Rect(b * bay, parapet, 1, floors * storey, Tint(panel, 0.88f));

            int Top(int floor) => parapet + (floors - 1 - floor) * storey; // floor 0 is the ground floor
            for (int b = 0; b < bays; b++)
            {
                int x = b * bay;
                if (b % 6 == 3)
                {
                    for (int f = 0; f < floors - 1; f++)
                        c.Rect(x + 3, Top(f) - 2, 2, 3, c.Value() < 0.25f ? new Color(0.3f, 0.25f, 0.12f) : dark);
                    int door = h - plinth;
                    c.Rect(x + 2, door - 5, 4, 5, Tint(dark, 0.6f));
                    c.Rect(x + 1, door - 6, 6, 1, Tint(panel, 1.4f)); // the canopy
                    c.Rect(x + 3, door - 7, 2, 1, new Color(0.95f, 0.7f, 0.35f));
                    c.Mix(x + 2, door - 7, new Color(0.5f, 0.35f, 0.15f), 0.6f);
                    c.Mix(x + 5, door - 7, new Color(0.5f, 0.35f, 0.15f), 0.6f);
                    continue;
                }
                bool balconies = c.Value() < 0.3f;
                for (int f = 0; f < floors; f++)
                {
                    float roll = c.Value();
                    bool lit = roll < 0.18f;
                    var glass = roll < 0.13f ? Tint(c.Value() < 0.3f ? new Color(0.6f, 0.34f, 0.16f) : new Color(0.62f, 0.47f, 0.22f), 0.7f + c.Value() * 0.5f)
                              : roll < 0.16f ? new Color(0.16f, 0.22f, 0.36f)
                              : roll < 0.18f ? new Color(0.4f, 0.46f, 0.4f)
                              : Tint(dark, 0.8f + c.Value() * 0.4f);
                    int top = Top(f);
                    c.Rect(x + 2, top + 2, 4, 3, glass);
                    if (lit) c.Rect(x + 3, top + 2, 1, 3, Tint(glass, 0.45f)); // the sash bar
                    if (balconies && f > 0) c.Rect(x + 1, top + 5, 6, 2, Tint(panel, 0.65f));
                }
            }
            return c.ToTexture("PanelFacade", false);
        });

        /// <summary>The yard at 4 px per metre (tiling): bare frozen earth with patches of old snow.</summary>
        public static Texture2D YardGround => Cached("yard", () =>
        {
            var c = new Canvas(64, 64, new Color(0.032f, 0.031f, 0.033f), 24);
            c.Noise(16, 0.25f);
            c.Grain(0.15f);
            var snow = new Color(0.1f, 0.105f, 0.125f);
            for (int i = 0; i < 7; i++)
            {
                int cx = c.Next(64), cy = c.Next(64), r = c.Range(4, 11);
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                        if (Dither(cx + dx, cy + dy, (1f - Mathf.Sqrt(dx * dx + dy * dy) / r) * 1.6f))
                            c.Set(cx + dx, cy + dy, Tint(snow, 0.85f + c.Value() * 0.3f));
            }
            return c.ToTexture("YardGround");
        });

        /// <summary>Where the street lamp lights the ground: earth and old snow gone orange, dithered out at the edge (cutout).</summary>
        public static Texture2D LightPool => Cached("pool", () =>
        {
            var c = new Canvas(64, 64, new Color(0.08f, 0.06f, 0.04f), 25);
            c.Noise(8, 0.3f);
            for (int i = 0; i < 6; i++) c.Blotch(c.Next(64), c.Next(64), c.Range(4, 9), new Color(0.5f, 0.38f, 0.22f), 0.8f);
            c.Grain(0.1f);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float k = Mathf.Clamp01(1f - Vector2.Distance(new(x + 0.5f, y + 0.5f), new(32f, 32f)) / 32f);
                    if (Dither(x, y, k * 1.5f)) c.Shade(x, y, 0.3f + k * k);
                    else c.Set(x, y, Color.clear);
                }
            return c.ToTexture("LightPool", false);
        });

        /// <summary>The haze round a sodium lamp, in dithered steps (cutout).</summary>
        public static Texture2D StreetGlow => Cached("glow", () =>
        {
            var c = new Canvas(32, 32, Color.clear, 27);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float k = Mathf.Clamp01(1f - Vector2.Distance(new(x + 0.5f, y + 0.5f), new(16f, 16f)) / 16f);
                    if (Dither(x, y, k * k * 1.4f))
                        c.Set(x, y, Color.Lerp(new Color(0.3f, 0.17f, 0.07f), new Color(1f, 0.72f, 0.4f), k * k * k));
                }
            return c.ToTexture("StreetGlow", false);
        });

        /// <summary>A bare tree, a black silhouette of forking branches (cutout), 64 × 96 for a card of about 6.5 × 9 m.</summary>
        public static Texture2D BareTree(int seed) => Cached("tree" + seed, () =>
        {
            var c = new Canvas(64, 96, Color.clear, seed);
            var bark = new Color(0.02f, 0.018f, 0.017f);
            void Branch(float x, float y, float angle, float length, float width, int depth)
            {
                float ex = x + Mathf.Sin(angle) * length, ey = y - Mathf.Cos(angle) * length;
                c.Line(x, y, ex, ey, width, bark);
                if (depth == 0) return;
                int n = depth > 4 ? 2 : c.Range(2, 4);
                for (int i = 0; i < n; i++)
                    Branch(ex, ey, angle * 0.5f + (i - (n - 1) * 0.5f) * 0.75f + (c.Value() - 0.5f) * 0.5f,
                           length * (0.66f + c.Value() * 0.15f), width * 0.62f, depth - 1);
            }
            Branch(32f, 95f, (c.Value() - 0.5f) * 0.2f, 22f, 4f, 6);
            return c.ToTexture("BareTree", false);
        });

        static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>Ordered dither: whether a pixel of coverage a (0..1) is on. The PS1 way to fade without blending.</summary>
        static bool Dither(int x, int y, float a) => a > (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

        // ---------- paper and marker ----------

        /// <summary>The house rule from the concept, on the board by the mailboxes.</summary>
        public static Texture2D NoticeDoors => Paper("notice_doors", 31, false, Color.black,
            "ОБЪЯВЛЕНИЕ", "", "НЕ", "ОСТАВЛЯЙТЕ", "ДВЕРИ", "ОТКРЫТЫМИ", "ПОСЛЕ 23:00", "", "ЖЭК-4");

        /// <summary>The lamps that "someone from the ЖЭК" replaced: a question nobody answers.</summary>
        public static Texture2D NoticeLamps => Paper("notice_lamps", 32, false, Ink,
            "УВАЖАЕМЫЕ", "ЖИЛЬЦЫ!", "", "КТО МЕНЯЛ", "ЛАМПЫ", "В ПОДЪЕЗДЕ?", "", "ЖЭК", "НЕ МЕНЯЛ");

        public static Texture2D NoticeGarage => Paper("notice_garage", 33, true, Ink,
            "ПРОДАМ", "ГАРАЖ", "", "НЕДОРОГО");

        public static Texture2D NoteDog => Paper("note_dog", 34, false, Ink, 56, 40, "НЕ", "ЗВОНИТЬ!", "СОБАКА");

        /// <summary>The courier's sticker on a parcel: the flat number over a barcode.</summary>
        public static Texture2D ParcelLabel(int flat) => Cached("label" + flat, () =>
        {
            const int w = 42, h = 18;
            var c = new Canvas(w, h, new Color(0.86f, 0.85f, 0.8f), 40 + flat);
            c.Grain(0.03f);
            string text = "КВ." + flat;
            c.Text((w - PixelFont.Measure(text)) / 2, 2, text, Ink);
            for (int x = 4; x < w - 4; x += 1 + c.Next(2))
                if (c.Next(3) > 0) c.Rect(x, 11, 1, 5, Color.black);
            return c.ToTexture("ParcelLabel", false);
        });

        static Texture2D Paper(string key, int seed, bool tearOffs, Color ink, params string[] lines) =>
            Paper(key, seed, tearOffs, ink, 72, 90, lines);

        static Texture2D Paper(string key, int seed, bool tearOffs, Color ink, int w, int h, params string[] lines) => Cached(key, () =>
        {
            var paper = new Color(0.8f, 0.78f, 0.7f);
            var c = new Canvas(w, h, paper, seed);
            c.Noise(16, 0.05f);
            c.Grain(0.03f);
            c.Blotch(c.Next(w), c.Next(h), 8, new Color(0.7f, 0.62f, 0.42f), 0.3f); // a water stain
            c.Frame(0, 0, w, h, Tint(paper, 0.85f));
            int y = 6;
            foreach (string line in lines)
            {
                c.Text((w - PixelFont.Measure(line)) / 2, y, line, ink, 1, 0.6f); // a worn typewriter
                y += 9;
            }
            if (tearOffs)
                for (int x = 2; x < w - 2; x += 8)
                {
                    c.Rect(x, h - 22, 1, 20, Tint(paper, 0.6f)); // cuts between the strips
                    for (int k = 0; k < 6; k++) c.Rect(x + 3 + (k & 1), h - 19 + k * 3, 2, 1, ink); // a phone number, sideways
                }
            c.Rect(w / 2 - 6, 0, 12, 4, new Color(0.86f, 0.85f, 0.76f)); // tape
            return c.ToTexture("Paper", false);
        });

        /// <summary>Marker on the wall: shaky letters, a bit of dropout, transparent around them.</summary>
        public static Texture2D Graffiti(string text, Color ink) => Cached("graffiti" + text + ColorUtility.ToHtmlStringRGB(ink), () =>
        {
            var c = new Canvas(PixelFont.Measure(text) * 2 + 6, 20, Color.clear, text.GetHashCode());
            c.Text(3, 3, text, ink, 2, 1.5f, 0.12f);
            return c.ToTexture("Graffiti", false);
        });

        static Color Tint(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);

        // ---------- canvas ----------

        /// <summary>A pixel buffer with the origin at the top left; coordinates wrap so textures tile.</summary>
        sealed class Canvas
        {
            readonly int w, h;
            readonly Color[] px;
            readonly System.Random rnd;

            public Canvas(int width, int height, Color fill, int seed)
            {
                w = width;
                h = height;
                px = new Color[w * h];
                rnd = new System.Random(seed);
                for (int i = 0; i < px.Length; i++) px[i] = fill;
            }

            public float Value() => (float)rnd.NextDouble();
            public int Next(int max) => rnd.Next(max);
            public int Range(int min, int max) => rnd.Next(min, max);

            int Index(int x, int y) => ((y % h + h) % h) * w + ((x % w + w) % w);
            public void Set(int x, int y, Color c) => px[Index(x, y)] = c;
            public void Mix(int x, int y, Color c, float a) { int i = Index(x, y); px[i] = Color.Lerp(px[i], c, a); }
            public void Shade(int x, int y, float k) { int i = Index(x, y); px[i] = Tint(px[i], k); }

            public void Rect(int x, int y, int width, int height, Color c)
            {
                for (int j = 0; j < height; j++)
                    for (int i = 0; i < width; i++) Set(x + i, y + j, c);
            }

            public void Frame(int x, int y, int width, int height, Color c)
            {
                Rect(x, y, width, 1, c);
                Rect(x, y + height - 1, width, 1, c);
                Rect(x, y, 1, height, c);
                Rect(x + width - 1, y, 1, height, c);
            }

            /// <summary>Tileable value noise on brightness; cell is the lattice step in pixels.</summary>
            public void Noise(int cell, float amount)
            {
                int cw = Mathf.Max(1, w / cell), ch = Mathf.Max(1, h / cell);
                var lattice = new float[cw * ch];
                for (int i = 0; i < lattice.Length; i++) lattice[i] = Value() * 2f - 1f;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float fx = x / (float)cell, fy = y / (float)cell;
                        int x0 = (int)fx, y0 = (int)fy;
                        float tx = Mathf.SmoothStep(0f, 1f, fx - x0), ty = Mathf.SmoothStep(0f, 1f, fy - y0);
                        float a = lattice[(y0 % ch) * cw + x0 % cw], b = lattice[(y0 % ch) * cw + (x0 + 1) % cw];
                        float c = lattice[((y0 + 1) % ch) * cw + x0 % cw], d = lattice[((y0 + 1) % ch) * cw + (x0 + 1) % cw];
                        Shade(x, y, 1f + Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty) * amount);
                    }
            }

            public void Grain(float amount)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++) Shade(x, y, 1f + (Value() * 2f - 1f) * amount);
            }

            public void Specks(int count, Color c, float alpha)
            {
                for (int i = 0; i < count; i++) Mix(Next(w), Next(h), c, alpha);
            }

            /// <summary>A line `width` pixels thick, clipped at the edges (no wrap): branches.</summary>
            public void Line(float x0, float y0, float x1, float y1, float width, Color c)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2f));
                int r = Mathf.Max(0, Mathf.RoundToInt(width * 0.5f - 0.5f));
                for (int s = 0; s <= steps; s++)
                {
                    int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, s / (float)steps)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, s / (float)steps));
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                            if (x + dx >= 0 && x + dx < w && y + dy >= 0 && y + dy < h) Set(x + dx, y + dy, c);
                }
            }

            public void Blotch(int cx, int cy, int r, Color c, float alpha)
            {
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                        if (d < 1f) Mix(cx + dx, cy + dy, c, alpha * (1f - d));
                    }
            }

            /// <summary>Text in <see cref="PixelFont"/>; scale enlarges pixels, jitter shakes letters, dropout skips ink.</summary>
            public void Text(int x, int y, string text, Color c, int scale = 1, float jitter = 0f, float dropout = 0f)
            {
                foreach (char ch in text)
                {
                    int oy = jitter > 0f ? Mathf.RoundToInt((Value() * 2f - 1f) * jitter) : 0;
                    for (int gy = 0; gy < PixelFont.Height; gy++)
                        for (int gx = 0; gx < PixelFont.Width; gx++)
                        {
                            if (!PixelFont.Ink(ch, gx, gy)) continue;
                            for (int sy = 0; sy < scale; sy++)
                                for (int sx = 0; sx < scale; sx++)
                                    if (dropout <= 0f || Value() > dropout)
                                        Set(x + gx * scale + sx, y + oy + gy * scale + sy, c);
                        }
                    x += PixelFont.Advance * scale;
                }
            }

            public Texture2D ToTexture(string name, bool tile = true)
            {
                var flipped = new Color[px.Length]; // textures start at the bottom row
                for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = name,
                    filterMode = FilterMode.Point,
                    wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                };
                t.SetPixels(flipped);
                t.Apply(false, true);
                return t;
            }
        }
    }
}
