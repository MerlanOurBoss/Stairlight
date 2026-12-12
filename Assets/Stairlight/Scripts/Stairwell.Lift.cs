using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stairlight
{
    /// <summary>
    /// The новостройка's floors (Level.Elevator). The landing keeps its two side flats; where the others have their
    /// back wall, it has a partition with a doorway in the middle, and behind it the lift hall: the lift on the left
    /// as you come in from the stairs, the third flat straight ahead, the floor's number on the right.
    /// The lift: its shaft behind the hall's side wall, from the basement to the roof. On every floor a steel portal
    /// with two sliding leaves, a red floor display over it and the call button beside it; in the cabin a panel with a
    /// button per floor, a display over the doors and a plafond. What it does: <see cref="Lift"/>. All of it is built
    /// in the lift's own frame (<see cref="InLiftFrame"/>): x along its wall toward the stairs, +z out into the hall.
    /// </summary>
    public partial class Stairwell
    {
        /// <summary>The door slot (see Doors) the lift takes on every floor: three flats are left.</summary>
        const int LiftSlot = 0;
        /// <summary>The lift hall: the partition's thickness, the hall's depth behind it, the doorway's half width and height.</summary>
        const float HallWall = 0.25f, HallDepth = 1.7f, HallOpenHalf = 0.55f, HallOpenTop = 2.1f;
        const float HallLampShare = 0.5f, HallLampRange = 4.5f; // of the landing lamp's intensity

        float HallX0 => Width * 0.5f - HallOpenHalf;
        float HallX1 => Width * 0.5f + HallOpenHalf;
        /// <summary>The lift frame's x = 0 in stairwell z: its doors stand in the middle of the hall's side wall.</summary>
        float LiftZ => HallZ - LiftCX;

        /// <summary>The doorway in the hall's side wall, the lift frame's x, and its height above the floor.</summary>
        public const float LiftX0 = 0.24f, LiftX1 = 1f, LiftTop = 2f;
        public const float LiftCX = (LiftX0 + LiftX1) * 0.5f;
        /// <summary>The cabin's inside, the lift frame's x and z (z is negative: behind the hall's wall).</summary>
        public const float CabinX0 = 0.17f, CabinX1 = 1.07f, CabinZ0 = -0.22f, CabinZ1 = -1.43f;
        const float ShaftX0 = 0.1f, ShaftX1 = 1.14f, ShaftZ1 = -1.5f;
        const float LeafHalf = 0.2f; // each landing leaf is 0.4 m: they meet with a 2 cm overlap

        static readonly Color LiftPaint = new(0.5f, 0.48f, 0.42f);
        static readonly Color DisplayRed = new(1f, 0.16f, 0.06f);
        static readonly Color Laminate = new(0.42f, 0.33f, 0.22f);
        static readonly Color Linoleum = new(0.17f, 0.14f, 0.11f);
        static readonly Color PanelLabel = new(0.8f, 0.78f, 0.7f);

        readonly List<Lift.Landing> liftLandings = new();

        /// <summary>Stands `t` in the lift's frame: in the hall's left wall as you come from the stairs, +z out of it.</summary>
        void InLiftFrame(Transform t)
        {
            t.localPosition = new(Width, 0f, LiftZ);
            t.localRotation = Quaternion.LookRotation(Vector3.left);
        }

        /// <summary>
        /// The side and back walls of a house with a lift hall, as colliders: the hall's doorway in the partition and
        /// the lift's in the side wall, on every floor. The partition also throws a shadow (the skin does not), so the
        /// landing's lamp reaches the hall, and the hall's the landing, through the doorway only.
        /// </summary>
        void HallWalls(Transform root, float bottom, float top)
        {
            float t = Wall, w = Width, h = top - bottom, cy = (top + bottom) * 0.5f, z0 = BackZ - t, z1 = Depth + t;
            Box("Wall_Left", root, new(-t / 2, cy, (z0 + z1) / 2), new(t, h, z1 - z0), null);
            Box("Wall_Back", root, new(w / 2, cy, BackZ - t / 2), new(w, h, t), null);

            float door0 = LiftZ + LiftX0, door1 = LiftZ + LiftX1;
            Box("Wall_Right", root, new(w + t / 2, cy, (z0 + door0) / 2), new(t, h, door0 - z0), null);
            Box("Wall_Right", root, new(w + t / 2, cy, (door1 + z1) / 2), new(t, h, z1 - door1), null);
            foreach (var (y0, y1) in Between(bottom, top, LiftTop))
                Box("Wall_Right_Lift", root, new(w + t / 2, (y0 + y1) / 2, HallZ), new(t, y1 - y0, door1 - door0), null);

            void Partition(float x0, float x1, float y0, float y1, float shade0, float shade1)
            {
                Box("Wall_Hall", root, new((x0 + x1) / 2, (y0 + y1) / 2, -HallWall / 2), new(x1 - x0, y1 - y0, HallWall), null);
                // Well inside the wall, clear of the skin on it and of the skin's backstop.
                Box("Wall_Hall_Shadow", root, new((shade0 + shade1) / 2, (y0 + y1) / 2 + 0.01f, -HallWall / 2), new(shade1 - shade0, y1 - y0 - 0.02f, HallWall - 0.13f), concrete, false)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            Partition(0f, HallX0, bottom, top, -t, HallX0 - 0.03f);
            Partition(HallX1, w, bottom, top, HallX1 + 0.03f, w + t);
            foreach (var (y0, y1) in Between(bottom, top, HallOpenTop)) Partition(HallX0, HallX1, y0, y1, HallX0 - 0.04f, HallX1 + 0.04f);
        }

        /// <summary>The solid heights of a wall from bottom to top with a doorway `opening` high on every floor.</summary>
        IEnumerable<(float from, float to)> Between(float bottom, float top, float opening)
        {
            float y = bottom;
            for (int k = 0; k <= Floors; k++)
            {
                float to = k < Floors ? k * FloorHeight : top;
                if (to - y > 1e-3f) yield return (y, to);
                y = to + opening;
            }
        }

        /// <summary>The skin of the partition and of the lift hall's four walls, over the same bands as the landings.</summary>
        void HallSkin(MeshParts m, MeshParts back, List<Band> landings, float bottom, float top)
        {
            float w = Width, x0 = HallX0, x1 = HallX1, door0 = LiftZ + LiftX0, door1 = LiftZ + LiftX1;
            List<Vector2> Doorways(float height)
            {
                var holes = new List<Vector2>();
                for (int k = 0; k < Floors; k++) holes.Add(new(k * FloorHeight, k * FloorHeight + height));
                return holes;
            }
            var openings = Doorways(HallOpenTop);

            foreach (bool inside in new[] { false, true }) // the partition from the landing (down to the basement too), then from the hall
            {
                Vector3 origin = new(0f, 0f, inside ? -HallWall : 0f), normal = inside ? Vector3.back : Vector3.forward;
                float from = inside ? 0f : bottom;
                SkinStretch(m, back, origin, Vector3.right, normal, 0f, x0, landings, from, top);
                SkinStretch(m, back, origin, Vector3.right, normal, x0, x1, landings, from, top, openings);
                SkinStretch(m, back, origin, Vector3.right, normal, x1, w, landings, from, top);
            }
            // The doorway's own sides and top: there is wall only where the doorways are, so the rest is the hole.
            var solid = new List<Vector2>();
            foreach (var (y0, y1) in Between(bottom, top, HallOpenTop)) solid.Add(new(y0, y1));
            SkinStretch(m, back, new(x0, 0f, 0f), Vector3.forward, Vector3.right, -HallWall, 0f, landings, bottom, top, solid);
            SkinStretch(m, back, new(x1, 0f, 0f), Vector3.forward, Vector3.left, -HallWall, 0f, landings, bottom, top, solid);
            foreach (var hole in openings)
                m.Quad(SkinWhite, new(x0, hole.y, -HallWall), new(x1, hole.y, -HallWall), new(x1, hole.y, 0f), new(x0, hole.y, 0f), Vector3.down);

            SkinStretch(m, back, new(0f, 0f, BackZ), Vector3.right, Vector3.forward, 0f, w, landings, 0f, top);            // the flat's wall
            SkinStretch(m, back, Vector3.zero, Vector3.forward, Vector3.right, BackZ, -HallWall, landings, 0f, top);       // the number's
            SkinStretch(m, back, new(w, 0f, 0f), Vector3.forward, Vector3.left, BackZ, door0, landings, 0f, top);          // the lift's
            SkinStretch(m, back, new(w, 0f, 0f), Vector3.forward, Vector3.left, door0, door1, landings, 0f, top, Doorways(LiftTop));
            SkinStretch(m, back, new(w, 0f, 0f), Vector3.forward, Vector3.left, door1, -HallWall, landings, 0f, top);
        }

        /// <summary>
        /// The light of the lift hall or the corridor: a flat plafond on its ceiling, on the landing lamp's relay (one
        /// light a floor, as the creature counts them). Not a bulb, so nobody tries to tap it: a burnt floor is brought back at the lamp.
        /// </summary>
        void HallLight(Transform parent, TimedLamp lamp, float y0)
        {
            float ceiling = y0 + FloorHeight - Slab;
            var plafond = Box("Hall_Plafond", parent, new(Width / 2, ceiling - 0.02f, HallZ), new(0.5f, 0.04f, 0.5f), Lit(BulbOffColor), false, false);
            var light = new GameObject("Hall_Light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = new(Width / 2, ceiling - 0.25f, HallZ);
            light.type = LightType.Point;
            light.range = HallLampRange;
            light.color = LampColor;
            light.shadows = LightShadows.Soft;
            light.shadowNearPlane = 0.1f;
            // A small room: the low tier will do. Only the halls in sight are lit (Update), so they fit the atlas beside two lamps.
            if (Application.isPlaying)
                light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                    UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
            lamp.AddHall(light, plafond.GetComponent<Renderer>(), LampIntensity * HallLampShare);
        }

        /// <summary>
        /// The lift's doors on floor k: the steel portal round the opening, two leaves just inside it, a sill over
        /// the wall's thickness, the display over the portal and the call button on the side of the stairs.
        /// </summary>
        void LiftLanding(Transform parent, int k, float y0)
        {
            var root = Group($"Lift_Doors_{k + 1}", parent);
            InLiftFrame(root);
            var steel = Lit(DoorSteel);
            var paint = Mat(PixelArt.Metal, 0f, Scale(LiftPaint, 2.2f));
            float jamb = 0.07f, depth = 0.016f, z = depth / 2;
            Box("Portal", root, new(LiftX0 - jamb / 2, y0 + (LiftTop + jamb) / 2, z), new(jamb, LiftTop + jamb, depth), steel, false, false);
            Box("Portal", root, new(LiftX1 + jamb / 2, y0 + (LiftTop + jamb) / 2, z), new(jamb, LiftTop + jamb, depth), steel, false, false);
            Box("Portal", root, new(LiftCX, y0 + LiftTop + jamb / 2, z), new(LiftX1 - LiftX0 + jamb * 2, jamb, depth), steel, false, false);
            Box("Sill", root, new(LiftCX, y0 - 0.01f, -Wall / 2), new(LiftX1 - LiftX0, 0.02f, Wall), steel, true, false);
            // The wall's thickness inside the opening, so the leaves never show the void round them.
            // Behind the leaves' plane only: the leaves slide past it into the wall.
            float rz = -(0.05f + Wall) / 2, rd = Wall - 0.05f;
            Box("Reveal", root, new(LiftX0 + 0.005f, y0 + LiftTop / 2, rz), new(0.01f, LiftTop, rd), concrete, false, false);
            Box("Reveal", root, new(LiftX1 - 0.005f, y0 + LiftTop / 2, rz), new(0.01f, LiftTop, rd), concrete, false, false);
            Box("Reveal", root, new(LiftCX, y0 + LiftTop - 0.005f, rz), new(LiftX1 - LiftX0, 0.01f, rd), concrete, false, false);

            var left = Box("Leaf", root, new(LiftCX - LeafHalf + 0.01f, y0 + LiftTop / 2, -0.03f), new(LeafHalf * 2, LiftTop - 0.01f, 0.03f), paint);
            var right = Box("Leaf", root, new(LiftCX + LeafHalf - 0.01f, y0 + LiftTop / 2, -0.03f), new(LeafHalf * 2, LiftTop - 0.01f, 0.03f), paint);

            // The display: a black window over the portal, two red digits behind it.
            Box("Display", root, new(LiftCX, y0 + 2.22f, 0.008f), new(0.15f, 0.09f, 0.016f), Lit(ButtonBlack), false, false);
            var digits = Group("Display_Digits", root);
            digits.localPosition = new(LiftCX, y0 + 2.22f, 0.018f);
            digits.localRotation = Quaternion.LookRotation(Vector3.back);
            var segments = DigitSlots(digits, 2, 0.055f, 0.028f, 0.008f, Unlit(DisplayRed));

            // The call button: a steel plate, a black push, a red LED over it.
            var call = Group("Lift_Call", root);
            call.localPosition = new(LiftX1 + 0.17f, y0 + 1.1f, 0f);
            Box("Plate", call, new(0f, 0f, 0.008f), new(0.07f, 0.12f, 0.016f), steel, false, false);
            Shape(PrimitiveType.Cylinder, call, new(0f, -0.015f, 0.02f), new(0.036f, 0.006f, 0.036f), Lit(ButtonBlack))
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            var led = Box("Led", call, new(0f, 0.035f, 0.018f), new(0.012f, 0.012f, 0.004f), Lit(LedDead), false, false);
            var trigger = call.gameObject.AddComponent<BoxCollider>(); // easy to find in the dark, like the light buttons
            trigger.isTrigger = true;
            trigger.center = new(0f, 0f, 0.12f);
            trigger.size = new(0.24f, 0.3f, 0.24f);
            var button = call.gameObject.AddComponent<LiftCall>();
            button.Setup(k, led.GetComponent<Renderer>(), Unlit(DisplayRed), Lit(LedDead));

            liftLandings.Add(new Lift.Landing { Left = left, Right = right, Digits = segments, Call = button });
        }

        /// <summary>The shaft behind the hall's side wall and the cabin in it, at a floor of `r`'s choosing in the upper half.</summary>
        Lift BuildLift(System.Random r)
        {
            var root = Group("Lift", transform);
            InLiftFrame(root);
            float bottom = -FloorHeight - 0.4f, top = Floors * FloorHeight, h = top - bottom, cy = (top + bottom) / 2;
            float zc = (-Wall + ShaftZ1) / 2, zd = -Wall - ShaftZ1;
            Box("Shaft_Wall", root, new(ShaftX0 - 0.05f, cy, zc), new(0.1f, h, zd), concrete);
            Box("Shaft_Wall", root, new(ShaftX1 + 0.05f, cy, zc), new(0.1f, h, zd), concrete);
            Box("Shaft_Wall", root, new(LiftCX, cy, ShaftZ1 - 0.05f), new(ShaftX1 - ShaftX0 + 0.2f, h, 0.1f), concrete);
            Box("Shaft_Pit", root, new(LiftCX, bottom - 0.1f, zc), new(ShaftX1 - ShaftX0, 0.2f, zd), concrete);
            Box("Shaft_Top", root, new(LiftCX, top + 0.1f, zc), new(ShaftX1 - ShaftX0, 0.2f, zd), concrete);

            // The cabin: its own origin on its floor; x and z are the lift frame's, so a stop at floor f puts it at y = f·FloorHeight.
            var cabin = Group("Lift_Cabin", root);
            float czc = (CabinZ0 + CabinZ1) / 2, czd = CabinZ0 - CabinZ1, cw = CabinX1 - CabinX0, height = 2.2f;
            Box("Floor", cabin, new(LiftCX, -0.05f, (-Wall + ShaftZ1) / 2), new(ShaftX1 - ShaftX0 - 0.04f, 0.1f, zd - 0.04f), Mat(PixelArt.Concrete, 0f, Scale(Linoleum, 3f)), true, false);
            Box("Ceiling", cabin, new(LiftCX, height + 0.03f, czc), new(cw + 0.1f, 0.06f, czd + 0.06f), Lit(new Color(0.55f, 0.55f, 0.52f)));
            var laminate = Mat(PixelArt.Wood, 0f, Scale(Laminate, 2.4f));
            Box("Wall", cabin, new(CabinX0 - 0.025f, height / 2, czc), new(0.05f, height, czd), laminate);
            Box("Wall", cabin, new(CabinX1 + 0.025f, height / 2, czc), new(0.05f, height, czd), laminate);
            Box("Wall", cabin, new(LiftCX, height / 2, CabinZ1 - 0.025f), new(cw, height, 0.05f), laminate);
            var paint = Mat(PixelArt.Metal, 0f, Scale(LiftPaint, 2.2f));
            Box("Lintel", cabin, new(LiftCX, (LiftTop + height) / 2, CabinZ0 + 0.005f), new(cw, height - LiftTop, 0.03f), paint, false, false);
            float leaf = cw / 2 + 0.005f;
            var cabinLeft = Box("Cabin_Leaf", cabin, new(LiftCX - leaf / 2, LiftTop / 2, CabinZ0 + 0.005f), new(leaf, LiftTop, 0.03f), paint);
            var cabinRight = Box("Cabin_Leaf", cabin, new(LiftCX + leaf / 2, LiftTop / 2, CabinZ0 + 0.005f), new(leaf, LiftTop, 0.03f), paint);

            // The display over the doors, read from inside.
            Box("Display", cabin, new(LiftCX, 2.1f, CabinZ0 - 0.012f), new(0.13f, 0.08f, 0.008f), Lit(ButtonBlack), false, false);
            var inside = Group("Display_Digits", cabin);
            inside.localPosition = new(LiftCX, 2.1f, CabinZ0 - 0.0175f);
            inside.localRotation = Quaternion.LookRotation(Vector3.forward);
            var insideDigits = DigitSlots(inside, 2, 0.05f, 0.026f, 0.007f, Unlit(DisplayRed));

            // The panel on the right wall by the doors: two columns, the number to the left of its button, the first floor low.
            float px = CabinX1 - 0.004f;
            Box("Panel", cabin, new(px, 1.18f, -0.475f), new(0.008f, 0.6f, 0.31f), Lit(DoorSteel), false, false);
            var faceOff = Lit(new Color(0.16f, 0.16f, 0.16f));
            var buttons = new LiftButton[Floors];
            for (int f = 0; f < Floors; f++)
            {
                int row = f / 2, col = f % 2;
                float y = 0.96f + row * 0.065f, zb = col == 0 ? -0.43f : -0.58f;
                var b = Group($"Button_{f + 1}", cabin);
                b.localPosition = new(px - 0.006f, y, zb);
                Box("Ring", b, Vector3.zero, new(0.008f, 0.042f, 0.042f), Lit(ButtonBlack), false, false);
                var face = Box("Face", b, new(-0.005f, 0f, 0f), new(0.004f, 0.03f, 0.03f), faceOff, false, false);
                var trigger = b.gameObject.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new(0.08f, 0.05f, 0.055f);
                trigger.center = new(-0.03f, 0f, 0f);
                buttons[f] = b.gameObject.AddComponent<LiftButton>();
                buttons[f].Setup(f, face.GetComponent<Renderer>(), faceOff, Unlit(new Color(1f, 0.62f, 0.25f)), Unlit(new Color(0.5f, 0.3f, 0.12f)));
                var label = Group("Label", cabin);
                label.localPosition = new(px - 0.005f, y, zb + 0.06f);
                label.localRotation = Quaternion.LookRotation(Vector3.right);
                SevenSeg(label, (f + 1).ToString(), 0.03f, 0.016f, 0.005f, Lit(PanelLabel));
            }

            // Somebody's warning on the back wall, at eye height.
            var warning = PixelArt.Graffiti("НЕ ЕЗДИ НОЧЬЮ", MarkerBlack);
            Decal("Graffiti", cabin, new(LiftCX + 0.08f, 1.5f, CabinZ1 + 0.002f), Vector3.back, new Vector2(warning.width, warning.height) / 210f,
                  Mat(warning, 0f, null, false, 0.5f, DecalBias, true, false), -4f);

            var plafond = Box("Plafond", cabin, new(LiftCX, height - 0.006f, czc), new(0.34f, 0.012f, 0.34f), Unlit(BulbOnColor), false, false);
            var lamp = new GameObject("Cabin_Light").AddComponent<Light>();
            lamp.transform.SetParent(cabin, false);
            lamp.transform.localPosition = new(LiftCX, height - 0.12f, czc);
            lamp.type = LightType.Point;
            lamp.color = new(0.86f, 0.92f, 1f);
            lamp.range = 2.8f;
            lamp.intensity = 1.6f;
            lamp.shadows = LightShadows.None;

            var lift = root.gameObject.AddComponent<Lift>();
            lift.Setup(this, cabin, liftLandings.ToArray(), cabinLeft, cabinRight, insideDigits, lamp, plafond.GetComponent<Renderer>(),
                       Unlit(BulbOnColor), Lit(BulbOffColor), buttons, r.Next(Mathf.Max(1, Floors / 2), Floors));
            return lift;
        }

        /// <summary>
        /// Seven-segment digits whose segments are switched on and off (<see cref="Lift.ShowOn"/>): `count` digits,
        /// segments a–g of each in order, all off. The parent's +x is the reader's right, as in SevenSeg.
        /// </summary>
        Renderer[] DigitSlots(Transform parent, int count, float h, float w, float s, Material m)
        {
            const float depth = 0.004f;
            float pitch = w * 1.4f, x0 = -(count - 1) * pitch * 0.5f;
            var segments = new Renderer[count * 7];
            for (int i = 0; i < count; i++)
                for (int k = 0; k < 7; k++)
                {
                    Vector3 pos, size;
                    switch ("abcdefg"[k])
                    {
                        case 'a': pos = new(0f, h / 2 - s / 2, 0f); size = new(w, s, depth); break;
                        case 'b': pos = new(w / 2 - s / 2, h / 4, 0f); size = new(s, h / 2, depth); break;
                        case 'c': pos = new(w / 2 - s / 2, -h / 4, 0f); size = new(s, h / 2, depth); break;
                        case 'd': pos = new(0f, -h / 2 + s / 2, 0f); size = new(w, s, depth); break;
                        case 'e': pos = new(-w / 2 + s / 2, -h / 4, 0f); size = new(s, h / 2, depth); break;
                        case 'f': pos = new(-w / 2 + s / 2, h / 4, 0f); size = new(s, h / 2, depth); break;
                        default: pos = Vector3.zero; size = new(w, s, depth); break;
                    }
                    pos.x += x0 + i * pitch;
                    var r = Box("Seg", parent, pos, size, m, false, false).GetComponent<Renderer>();
                    r.enabled = false;
                    segments[i * 7 + k] = r;
                }
            return segments;
        }
    }
}
