using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stairlight
{
    /// <summary>
    /// What the windows look out on: a yard at night, a five-storey block across it and a nine-storey one behind,
    /// a sodium lamp on a concrete pole, bare trees, the porch canopy under the first window. All of it unlit and
    /// outside the fog, the way the PS1 painted its backdrops: it reads at 25–45 m and no lamp inside can touch it.
    /// The street lamp shines in through every window as a shadowed spot light, so the frame (and, low down, the
    /// branches of the tree in between) lie across the landing and the stairs.
    /// </summary>
    public partial class Stairwell
    {
        const float GroundY = -0.6f;          // the yard, a few steps below the first landing
        const float FacadePixelsPerMetre = 2.5f; // PixelArt.PanelFacade

        static readonly Color Sodium = new(1f, 0.6f, 0.26f);
        static readonly Color PoleTint = new(0.32f, 0.32f, 0.33f);
        static readonly Color BulbGlow = new(1f, 0.82f, 0.55f);
        static readonly Color CanopySnow = new(0.24f, 0.2f, 0.15f); // old snow under an orange lamp

        static Mesh cardMesh, farMesh, poolMesh;
        readonly List<Vector3> windowCentres = new();

        /// <summary>A point in the yard: x along the house, y up from the first landing, metres out from the front wall.</summary>
        Vector3 Out(float x, float y, float fromWall) => new(x, y, Depth + Wall + fromWall);

        /// <summary>A material for the yard: unlit, no fog.</summary>
        Material Outside(Texture tex, float tiling = 0f, Color? tint = null, float cutoff = 0f, float bias = 0f) =>
            Mat(tex, tiling, tint, true, cutoff, bias, false);

        void BuildYard()
        {
            var yard = Group("Yard", transform);
            float cx = Width / 2;

            Box("Ground", yard, Out(cx, GroundY - 0.1f, 30f), new(140f, 0.2f, 60f), Outside(PixelArt.YardGround, 1f / 16f), false, false);
            Facade(yard, PixelArt.PanelFacade(5, 19, 41), Out(cx + 4f, GroundY, 26f));
            Facade(yard, PixelArt.PanelFacade(9, 22, 42), Out(cx - 12f, GroundY, 44f));
            var sky = Shape(PrimitiveType.Quad, yard, Out(cx, GroundY + 50f, 49f), new(220f, 120f, 1f), Outside(PixelArt.NightSky));
            sky.name = "Sky";
            Cut(sky, ref farMesh, 8, 3, 1);

            // The porch canopy right under the first window, with the snow nobody clears.
            Box("Canopy", yard, Out(cx, 1.7f, 0.7f), new(2.6f, 0.12f, 1.4f), Outside(PixelArt.Concrete, WallTiling, PoleTint), false, false);
            Box("Canopy_Snow", yard, Out(cx, 1.78f, 0.68f), new(2.5f, 0.04f, 1.3f), Outside(null, 0f, CanopySnow), false, false);

            // Almost in front of the windows: the light falls on the mid landings, where the climb looks at it.
            var bulb = StreetLamp(yard, Out(cx + 1.8f, GroundY, 7f), 8f);
            StreetLamp(yard, Out(-13f, GroundY, 20f), 7.5f);
            Tree(yard, Out(cx - 0.6f, GroundY, 3.6f), new(6.5f, 8f), 51); // between the lamp and the lower windows
            Tree(yard, Out(-5.5f, GroundY, 12f), new(7f, 9.5f), 52);
            Tree(yard, Out(11f, GroundY, 17f), new(6f, 8f), 53);

            FrontWallShadow(yard);
            foreach (var window in windowCentres) LightThrough(yard, bulb, window);
        }

        /// <summary>A block's front across the yard, standing on groundCentre.</summary>
        void Facade(Transform parent, Texture2D tex, Vector3 groundCentre)
        {
            var size = new Vector3(tex.width / FacadePixelsPerMetre, tex.height / FacadePixelsPerMetre, 1f);
            var t = Shape(PrimitiveType.Quad, parent, groundCentre + Vector3.up * (size.y * 0.5f), size, Outside(tex));
            t.name = "Facade";
            Cut(t, ref farMesh, 8, 3, 1);
        }

        /// <summary>A sodium lamp on a concrete pole with its arm toward the house, the haze round it and its pool on the ground. Returns the bulb.</summary>
        Vector3 StreetLamp(Transform parent, Vector3 foot, float height)
        {
            var pole = Outside(PixelArt.Concrete, WallTiling, PoleTint);
            Box("Lamp_Pole", parent, foot + Vector3.up * (height * 0.5f), new(0.2f, height, 0.2f), pole, false, false);
            Vector3 top = foot + Vector3.up * (height - 0.15f), head = top + Vector3.back * 0.9f;
            Box("Lamp_Arm", parent, (top + head) * 0.5f, new(0.08f, 0.08f, 0.9f), pole, false, false);
            Box("Lamp_Head", parent, head + Vector3.down * 0.05f, new(0.35f, 0.12f, 0.6f), Outside(null, 0f, new Color(0.04f, 0.04f, 0.045f)), false, false);
            Vector3 bulb = head + Vector3.down * 0.14f;
            Box("Lamp_Bulb", parent, bulb, new(0.22f, 0.05f, 0.4f), Outside(null, 0f, BulbGlow), false, false);
            Shape(PrimitiveType.Quad, parent, bulb + Vector3.forward * 0.25f, new(2.6f, 2.6f, 1f), Outside(PixelArt.StreetGlow, 0f, null, 0.5f))
                .name = "Lamp_Glow";
            var pool = Decal("Lamp_Pool", parent, new(bulb.x, GroundY + 0.03f, bulb.z), Vector3.down, new(9f, 9f),
                             Outside(PixelArt.LightPool, 0f, null, 0.5f, DecalBias), 0f, Vector3.forward);
            Cut(pool, ref poolMesh, 4, 4, 1);
            return bulb;
        }

        /// <summary>A bare tree on a two-sided card facing the house: it shows from the windows and casts its branches inside.</summary>
        void Tree(Transform parent, Vector3 foot, Vector2 size, int seed)
        {
            if (cardMesh == null)
            {
                var m = new MeshParts(1);
                Vector3 a = new(-0.5f, -0.5f, 0f), b = new(0.5f, -0.5f, 0f), c = new(0.5f, 0.5f, 0f), d = new(-0.5f, 0.5f, 0f);
                m.Grid(0, a, b, c, d, Vector3.back, 2, 4);
                m.Grid(0, a, b, c, d, Vector3.forward, 2, 4); // the lamp is behind it: this side casts the shadow
                cardMesh = m.ToMesh("Card");
            }
            var go = new GameObject("Tree", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = foot + Vector3.up * (size.y * 0.5f);
            go.transform.localScale = new(size.x, size.y, 1f);
            go.GetComponent<MeshFilter>().sharedMesh = cardMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = Outside(PixelArt.BareTree(seed), 0f, null, 0.5f);
        }

        /// <summary>
        /// The front wall as a shadow caster with holes for the windows (the visible skin casts none), so the street
        /// light gets in through the windows only. It keeps to the outer part of the wall, clear of the skin.
        /// </summary>
        void FrontWallShadow(Transform parent)
        {
            float z = Depth + Wall * 0.625f, thick = Wall * 0.75f;
            float bottom = -FloorHeight - Slab, top = Floors * FloorHeight;
            float x0 = Width / 2 - WindowHalfWidth, x1 = Width / 2 + WindowHalfWidth;
            void Piece(float xa, float xb, float ya, float yb)
            {
                if (yb - ya < 1e-3f) return;
                Box("FrontWall_Shadow", parent, new((xa + xb) * 0.5f, (ya + yb) * 0.5f, z), new(xb - xa, yb - ya, thick), concrete, false)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            Piece(-Wall, x0, bottom, top);
            Piece(x1, Width + Wall, bottom, top);
            float y = bottom;
            for (int k = 0; k < Floors - 1; k++)
            {
                float yMid = k * FloorHeight + FloorHeight * 0.5f;
                Piece(x0, x1, y, yMid + WindowBottom);
                y = yMid + WindowTop;
            }
            Piece(x0, x1, y, top);
        }

        /// <summary>
        /// The street lamp's light through one window: a spot from the bulb just wide enough for the opening, with
        /// soft shadows. A street lamp shines down, so windows above it get less.
        /// </summary>
        void LightThrough(Transform parent, Vector3 bulb, Vector3 window)
        {
            var go = new GameObject("StreetLight_Window");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bulb;
            go.transform.localRotation = Quaternion.LookRotation(window - bulb);
            float distance = Vector3.Distance(bulb, window), above = Mathf.Clamp01((window.y - bulb.y) / 3f);

            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = Sodium;
            light.intensity = StreetLampIntensity * Mathf.Lerp(1f, 0.3f, above);
            light.range = distance + 9f;
            light.spotAngle = 2f * Mathf.Atan((WindowHalfWidth * 1.42f + 0.25f) / distance) * Mathf.Rad2Deg; // the wall's shadow cuts the rest
            light.innerSpotAngle = light.spotAngle * 0.9f;
            light.shadows = LightShadows.Soft;
            light.shadowNearPlane = 0.5f;
            windowLights.Add((light, Mathf.FloorToInt(window.y / FloorHeight)));
            // A narrow cone: the low tier is still under a centimetre per texel at the window. URP takes it in Play only.
            if (Application.isPlaying)
                light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                    UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
        }
    }
}
