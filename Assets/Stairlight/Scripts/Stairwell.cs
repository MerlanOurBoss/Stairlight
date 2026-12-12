using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Stairlight
{
    /// <summary>
    /// Builds the хрущёвка stairwell from primitives with PS1-style pixel textures, and maps "floor" values to positions.
    /// Floor 0 is the ground landing (1-й этаж). Each floor: landing (doors, button, lamp) →
    /// flight A on the right → mid landing with a window → flight B on the left → next landing.
    /// The gap between the flights runs down to the basement, where the creature starts. Below the ground landing,
    /// five steps under flight B lead down to the тамбур and the street door; the basement pit is beside them, under flight A.
    /// <see cref="Building"/> (the level) sets the paint and the lamps and what is wrong with the place: rubbish on
    /// the flights, burnt buttons, burnt lamps, motion sensors instead of buttons, bells, the neighbour's keyed door.
    /// With a lift (Level.Elevator) the back wall is a partition with a doorway, the lift hall behind it (Stairwell.Lift.cs);
    /// in the общага (Level.Corridor) the landing runs on into a corridor with rooms (Stairwell.Corridor.cs).
    /// </summary>
    public partial class Stairwell : MonoBehaviour
    {
        [Tooltip("Уровень: что в этом подъезде")] public Level Building = new();

        [Header("Размеры, м")]
        public int Floors = 5;
        public float FloorHeight = 2.8f;
        public float Width = 2.9f;
        public float FlightWidth = 1.3f;
        public float LandingDepth = 1.6f;
        public float FlightRun = 2.4f;
        public float MidDepth = 1.4f;
        public int StepsPerFlight = 8;
        public float Slab = 0.2f;
        public float Wall = 0.2f;

        [Header("Свет")]
        public float LampIntensity = 3f;
        public float LampRange = 7.5f;
        public Color LampColor = new(1f, 0.8f, 0.58f);
        public float WindowIntensity = 0.35f;
        [Tooltip("Фонарь во дворе: яркость света, что падает через окна")] public float StreetLampIntensity = 80f;

        public readonly List<TimedLamp> Lamps = new();
        public readonly List<LightButton> Buttons = new();
        public readonly List<Stash> Stashes = new();
        /// <summary>Burnt buttons and lamps a hand can bring back.</summary>
        public readonly List<Repair> Repairs = new();
        public readonly List<Grate> Grates = new();
        /// <summary>Parcels for flats on the way up, from the bottom.</summary>
        public readonly List<Order> Orders = new();
        public ApartmentDoor HomeDoor { get; private set; }
        /// <summary>The neighbour's door the player has keys to, or null.</summary>
        public ApartmentDoor KeyDoor { get; private set; }
        /// <summary>Every flat's door, from the bottom; a door's floor is FloorOf(Number).</summary>
        public readonly List<ApartmentDoor> AllDoors = new();
        /// <summary>The lift (Level.Elevator), or null.</summary>
        public Lift Lift { get; private set; }
        /// <summary>Doors with somebody home (light under them) and no sound behind them: no parcel, no TV, dog or quarrel.</summary>
        public IEnumerable<ApartmentDoor> QuietLitDoors => occupied.Select(o => o.door).Where(d => !sounding.Contains(d));

        public Vector3 SpawnPosition => transform.TransformPoint(new Vector3(Width * 0.5f, 0.05f, LandingDepth * 0.7f));
        /// <summary>Facing the back wall with the button, or the way into the lift hall; in the corridor, half turned to the button.</summary>
        public float SpawnYaw => Dorm ? 125f : 180f;

        float Depth => LandingDepth + FlightRun + MidDepth;
        float GapMin => FlightWidth;
        float GapMax => Width - FlightWidth;
        float FlightAX => (GapMax + Width) * 0.5f;
        float FlightBX => FlightWidth * 0.5f;
        float ZA0 => LandingDepth;
        float ZA1 => LandingDepth + FlightRun;
        float ChuteX => Width - 0.2f;  // garbage chute in the front right corner of the mid landings
        float ChuteZ => Depth - 0.2f;
        const int EntrySteps = 5;      // from the тамбур up to the ground landing, the same steps as the flights
        float EntryY => -EntrySteps * FloorHeight * 0.5f / StepsPerFlight;
        float EntryZ => ZA0 + EntrySteps * FlightRun / StepsPerFlight;

        readonly List<(ApartmentDoor door, int floor)> occupied = new();
        readonly HashSet<ApartmentDoor> sounding = new();
        readonly List<(Light light, int floor)> windowLights = new();
        HashSet<int> brokenButtons = new(), burntLamps = new();
        int keyFloor = -1, keySlot;
        bool keyWorse;
        readonly Dictionary<int, bool[]> stashTries = new(); // mid landing above floor k → does each try find a match
        readonly HashSet<int> grateFloors = new();             // mid landings with a gate at the foot of the flight up
        readonly Dictionary<int, (int slot, int seed)> orderSlots = new(); // floor → which door has a parcel, and its resident's seed
        System.Random fixRolls;                                // how many tries each dead light takes
        System.Random names, doorLooks;                        // whose name is on the wall; locks and hinges on the doors

        static readonly Color FramePaint = new(0.68f, 0.66f, 0.6f);
        static readonly Color PaintLine = new(0.2f, 0.09f, 0.06f);
        static readonly Color RadiatorPaint = new(0.6f, 0.56f, 0.47f);
        static readonly Color Brass = new(0.6f, 0.5f, 0.25f);
        static readonly Color PaintDark = new(0.08f, 0.07f, 0.07f);
        static readonly Color ButtonBlack = new(0.03f, 0.03f, 0.03f);
        static readonly Color LedOrange = new(1f, 0.42f, 0.05f);
        static readonly Color LedDead = new(0.12f, 0.07f, 0.04f);
        static readonly Color MeltedPlastic = new(0.05f, 0.035f, 0.025f);
        static readonly Color BulbSoot = new(0.05f, 0.045f, 0.04f);
        static readonly Color SensorWhite = new(0.75f, 0.74f, 0.7f);
        static readonly Color SensorRed = new(1f, 0.1f, 0.05f);
        static readonly Color BellIvory = new(0.62f, 0.6f, 0.52f);
        static readonly Color[] Glass = { new(0.1f, 0.24f, 0.12f), new(0.24f, 0.14f, 0.05f), new(0.3f, 0.32f, 0.3f) };
        static readonly Color BagBlack = new(0.035f, 0.035f, 0.04f);
        static readonly Color BulbOnColor = new(1f, 0.92f, 0.75f);
        static readonly Color BulbOffColor = new(0.25f, 0.24f, 0.22f);
        static readonly Color DoorGapGlow = new(0.32f, 0.22f, 0.1f);
        static readonly Color HallGlow = new(0.42f, 0.3f, 0.16f);
        static readonly Color HomeDoorColor = new(0.45f, 0.1f, 0.08f);
        static readonly Color HomeGlow = new(1f, 0.72f, 0.4f);        // the flat behind the last door, seen round its leaf
        static readonly Color HomeGlowLight = new(1f, 0.7f, 0.42f);
        const float HomeGlowIntensity = 1.2f;
        static readonly Color DoorSteel = new(0.42f, 0.42f, 0.4f);
        static readonly Color PlateAluminium = new(0.55f, 0.56f, 0.55f);
        static readonly Color PeepholeDark = new(0.05f, 0.06f, 0.07f);
        // A flat's door: the leaf stands in front of the wall, the casing round a slightly bigger opening.
        const float LeafWidth = 0.85f, LeafHeight = 1.98f, LeafBottom = 0.015f, LeafThickness = 0.06f;
        const float OpeningHalf = 0.445f, OpeningTop = 2.02f, CasingWidth = 0.08f;
        static readonly Color ChuteTint = new(0.8f, 0.76f, 0.7f);
        static readonly Color MarkerBlue = new(0.1f, 0.12f, 0.3f);
        static readonly Color MarkerBlack = new(0.04f, 0.04f, 0.05f);
        static readonly Color MarkerRed = new(0.5f, 0.05f, 0.04f);
        static readonly Color EntranceSteel = new(2.3f, 1.55f, 1.25f); // brown hammer paint over the metal texture
        static readonly Color StreetGlow = new(0.5f, 0.27f, 0.08f);    // the yard's sodium lamp under the street door
        static readonly Color Cardboard = new(0.36f, 0.27f, 0.17f);
        static readonly Color[] DoorColors =
        {
            new(0.3f, 0.12f, 0.09f), new(0.22f, 0.16f, 0.12f), new(0.18f, 0.18f, 0.2f), new(0.35f, 0.24f, 0.14f),
        };

        static readonly string[] Segments =
            { "abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg" };

        /// <summary>Everyday marker on the flight walls. The last flight gets its own line.</summary>
        static readonly string[] Graffiti = { "ЗДЕСЬ БЫЛ ВАСЯ", "СВЕТА+ДИМА", "ЖЭК - ВОРЫ", "КИНО", "ТАНЯ ИЗ 7 КВ", "ЛЁХА 1994" };
        /// <summary>Somebody's name and a word about her, starred out: drawn twice as often as any line above.</summary>
        static readonly string[] GirlNames =
            { "КАТЯ", "ЛЕНА", "НАСТЯ", "ОЛЯ", "ЮЛЯ", "МАША", "ДАША", "ИРА", "НАТАША", "АЛЁНА", "ВИКА", "КРИСТИНА", "ОКСАНА", "ЖЕНЯ" };
        const string GirlGraffitiWord = "***ХА";
        const string LastFlightGraffiti = "НЕ БЕГИ";

        // Surfaces
        const float WallTiling = 0.5f, TileTiling = 1.25f, StepTiling = 1f, TrimTiling = 2f;
        // Only things hung on a surface get a depth bias; surfaces never overlap each other.
        const float DecalBias = -3f;
        const float PaintHeight = 1.5f, PaintLineWidth = 0.025f, BasementTop = -0.5f, TileThickness = 0.03f;
        const float WindowHalfWidth = 0.55f, WindowBottom = 0.8f, WindowTop = 1.9f, WindowRecess = 0.1f;
        Material whitewash, concrete, tiles, steps, greenPaint, paintLine, wood, metal;

        Material baseMat;
        readonly Dictionary<(Texture tex, float tiling, Color tint, bool unlit, float cutoff, float bias, bool fog, bool affine), Material> mats = new();

        // ---------- queries ----------

        /// <summary>Continuous floor index of a world height: 0 = ground landing, 0.5 = first mid landing.</summary>
        public float FloorAt(float worldY) => (worldY - transform.position.y) / FloorHeight;

        /// <summary>A point on the climbing path (about chest height) for a continuous floor value.</summary>
        public Vector3 PathPoint(float floor)
        {
            int k = Mathf.FloorToInt(floor);
            float u = floor - k, y0 = k * FloorHeight, half = FloorHeight * 0.5f;
            Vector3 p;
            if (u < 0.5f)
            {
                float a = u / 0.5f;
                p = new Vector3(FlightAX, y0 + a * half + 1f, Mathf.Lerp(ZA0, ZA1, a));
            }
            else
            {
                float b = (u - 0.5f) / 0.5f;
                p = new Vector3(FlightBX, y0 + half + b * half + 1f, Mathf.Lerp(ZA1, ZA0, b));
            }
            return transform.TransformPoint(p);
        }

        /// <summary>
        /// Where a hand would grip the inner handrail beside PathPoint(floor), fingers hanging over the
        /// stairwell gap (so it shows to someone looking down). False off the flights.
        /// </summary>
        public bool RailGrip(float floor, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            int k = Mathf.FloorToInt(floor);
            if (k < 0 || k >= Floors - 1) return false;
            float u = floor - k, y0 = k * FloorHeight, half = FloorHeight * 0.5f;
            Vector3 p, gapSide, railDir;
            if (u < 0.5f)
            {
                float a = u / 0.5f;
                p = new Vector3(GapMax, y0 + a * half, Mathf.Lerp(ZA0, ZA1, a));
                gapSide = Vector3.left;
                railDir = new Vector3(0f, half, FlightRun).normalized;
            }
            else
            {
                float b = (u - 0.5f) / 0.5f;
                p = new Vector3(GapMin, y0 + half + b * half, Mathf.Lerp(ZA1, ZA0, b));
                gapSide = Vector3.right;
                railDir = new Vector3(0f, half, -FlightRun).normalized;
            }
            p.y += 0.92f; // handrail axis
            position = transform.TransformPoint(p);
            rotation = transform.rotation * Quaternion.LookRotation(gapSide, Vector3.Cross(gapSide, railDir));
            return true;
        }

        /// <summary>A spot by the garbage chute on the mid landing above floor k (0-based).</summary>
        public Vector3 ChuteSpot(int k) =>
            transform.TransformPoint(new Vector3(Width - 0.95f, k * FloorHeight + FloorHeight * 0.5f, Depth - 0.4f));

        /// <summary>The electrical panel on the mid landing nearest a continuous floor value: where the breaker clacks.</summary>
        public Vector3 PanelSpot(float floor)
        {
            int k = Mathf.Clamp(Mathf.RoundToInt(floor - 0.5f), 0, Mathf.Max(0, Floors - 2));
            return transform.TransformPoint(new Vector3(0.05f, k * FloorHeight + FloorHeight * 0.5f + 1.4f, (ZA1 + Depth) / 2 - 0.05f));
        }

        // ---------- building ----------

        public void Build(float[] lightDurations, int seed)
        {
            baseMat = Resources.Load<Material>("PS1_Lit");
            if (baseMat == null) baseMat = new Material(Shader.Find("Stairlight/PS1 Lit"));
            whitewash = Mat(PixelArt.Whitewash, WallTiling);
            concrete = Mat(PixelArt.Concrete, WallTiling);
            tiles = Mat(PixelArt.Tiles, TileTiling);
            steps = Mat(PixelArt.Steps, StepTiling);
            Building ??= new Level();
            LampColor = Building.LampColor;
            greenPaint = Mat(PixelArt.Paint(Building.Paint), WallTiling);
            paintLine = Lit(PaintLine);
            wood = Mat(PixelArt.Wood, TrimTiling);
            metal = Mat(PixelArt.Metal, TrimTiling);

            var rnd = new System.Random(seed);
            // The level's troubles draw from their own sequence, so a level without them keeps the same layout.
            var trouble = new System.Random(seed * 31 + 7);
            brokenButtons = PickFloors(trouble, Building.BrokenButtons, null);
            burntLamps = PickFloors(trouble, Building.BurntLamps, brokenButtons);
            if (Building.NeighbourKeys && Floors >= 4)
            {
                keyFloor = trouble.Next(Mathf.Max(1, Floors / 3), Mathf.Max(2, Floors * 2 / 3));
                keySlot = trouble.Next(DoorsPerFloor);
                keyWorse = trouble.NextDouble() < 0.35;
                if (Building.Elevator && keySlot == LiftSlot) keySlot = 2; // after the rolls: nothing else moves
            }
            // Open panels: their own sequence too, so adding them moves nothing else. Never the first mid landing
            // (mailboxes there) and there is none above the top floor.
            stashTries.Clear();
            if (Building.Stashes > 0)
            {
                var r = new System.Random(seed * 17 + 3);
                foreach (int k in Enumerable.Range(1, Mathf.Max(0, Floors - 2)).OrderBy(_ => r.Next()).Take(Building.Stashes).ToList())
                    stashTries[k] = Stash.TryChances.Select(chance => r.NextDouble() < chance).ToArray();
            }
            // Gates: never next to each other (two in a row is one gate twice), never the first mid landing.
            grateFloors.Clear();
            if (Building.Grates > 0)
            {
                var r = new System.Random(seed * 13 + 5);
                foreach (int k in Enumerable.Range(1, Mathf.Max(0, Floors - 2)).OrderBy(_ => r.Next()).ToList())
                    if (grateFloors.Count < Building.Grates && !grateFloors.Contains(k - 1) && !grateFloors.Contains(k + 1))
                        grateFloors.Add(k);
            }
            // Parcels: one door per floor at most, never the ground floor or the top, never the keyed flat.
            orderSlots.Clear();
            if (Building.Orders > 0)
            {
                var r = new System.Random(seed * 37 + 13);
                foreach (int k in Enumerable.Range(1, Mathf.Max(0, Floors - 2)).OrderBy(_ => r.Next()).Take(Building.Orders).ToList())
                {
                    int slot = r.Next(DoorsPerFloor);
                    while (k == keyFloor && slot == keySlot || Building.Elevator && slot == LiftSlot) slot = (slot + 1) % DoorsPerFloor;
                    orderSlots[k] = (slot, r.Next());
                }
            }
            fixRolls = new System.Random(seed * 29 + 11);
            names = new System.Random(seed * 41 + 19);   // their own sequences: they move nothing else
            doorLooks = new System.Random(seed * 43 + 23);
            BuildShell();
            for (int k = 0; k < Floors; k++) BuildFloor(k, rnd, trouble, lightDurations);
            Neighbours(rnd);
            BuildYard();
            if (Building.Elevator) Lift = BuildLift(new System.Random(seed * 47 + 29));

            // Floors 1–3: only sounds from below. Water drips in the basement, under the open pit.
            var drips = SoundSpot.Create(transform, transform.TransformPoint(new Vector3((GapMin + Width) * 0.5f, -FloorHeight + 0.1f, (ZA0 + ZA1) * 0.5f)),
                                         "Basement_Drips", 11f, 0.45f, null, Sfx.Drips, 1.2f, 3.5f);
            drips.gameObject.AddComponent<AudioReverbFilter>().reverbPreset = AudioReverbPreset.StoneCorridor;
        }

        /// <summary>
        /// Floors (never the first or the top) for a trouble that leaves a landing dark: `fraction` of them, no two
        /// next to each other or to one in `avoid`, so there is never more than one dark landing in a row.
        /// </summary>
        HashSet<int> PickFloors(System.Random r, float fraction, HashSet<int> avoid)
        {
            var picked = new HashSet<int>();
            int want = Mathf.RoundToInt(fraction * Floors);
            if (want <= 0) return picked;
            bool Near(HashSet<int> set, int k) => set != null && (set.Contains(k - 1) || set.Contains(k) || set.Contains(k + 1));
            foreach (int k in Enumerable.Range(1, Floors - 2).OrderBy(_ => r.Next()).ToList())
            {
                if (picked.Count >= want) break;
                if (!Near(picked, k) && !Near(avoid, k)) picked.Add(k);
            }
            return picked;
        }

        /// <summary>Only the window lights near the player are on: each casts shadows, and the fog hides the rest.</summary>
        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float f = FloorAt(cam.transform.position.y);
            foreach (var (light, floor) in windowLights) light.enabled = Mathf.Abs(floor + 0.5f - f) < 3f && !dawn;
            // A lift hall or a corridor shows to eyes from its floor up to halfway along the flight to the next one.
            foreach (var lamp in Lamps) lamp.HallNear = f > lamp.Floor - 0.05f && f < lamp.Floor + 1.4f;
        }

        /// <summary>
        /// "Жизнь за дверями": a TV, a dog and a quarrel behind lit doors, spread over floors.
        /// The only sounds in the game allowed to mislead; the creature's never do.
        /// </summary>
        void Neighbours(System.Random rnd)
        {
            var pool = new List<(ApartmentDoor door, int floor)>(occupied);
            var usedFloors = new HashSet<int>();
            int placed = 0;
            while (pool.Count > 0 && placed < 3)
            {
                int i = rnd.Next(pool.Count);
                var (door, floor) = pool[i];
                pool.RemoveAt(i);
                if (!usedFloors.Add(floor) && pool.Count >= 3 - placed) continue; // one per floor while there is choice
                sounding.Add(door);
                var t = door.transform;
                Vector3 behind = t.position + Vector3.up * 1.2f + t.forward * 0.3f; // local +z points into the flat
                switch (placed++)
                {
                    case 0: SoundSpot.Create(transform, behind, "Neighbour_TV", 6f, 0.3f, Sfx.TvLoop); break;
                    case 1:
                        SoundSpot.Create(transform, behind, "Neighbour_Dog", 8f, 0.8f, null, Sfx.DogBarks, 12f, 30f);
                        Paper("Note_Dog", t.Find("Hinge"), new(0.425f, 1.27f, -0.034f), Vector3.forward, PixelArt.NoteDog, (float)rnd.NextDouble() * 6f - 3f);
                        break;
                    default: SoundSpot.Create(transform, behind, "Neighbour_Quarrel", 7f, 0.55f, null, Sfx.Quarrels, 18f, 40f); break;
                }
            }
        }

        void BuildShell()
        {
            var root = Group("Shell", transform);
            float bottom = -FloorHeight - Slab, top = Floors * FloorHeight;
            float h = top - bottom, cy = (top + bottom) * 0.5f;
            float d = Depth, w = Width, t = Wall;
            // The walls only collide; what you see is the skin, whitewash and paint in a single layer.
            if (Building.Elevator) HallWalls(root, bottom, top);
            else
            {
                float zc = (BackZ + d) / 2, length = d - BackZ + 2 * t;
                Box("Wall_Left", root, new(-t / 2, cy, zc), new(t, h, length), null);
                Box("Wall_Right", root, new(w + t / 2, cy, zc), new(t, h, length), null);
                Box("Wall_Back", root, new(w / 2, cy, BackZ - t / 2), new(w, h, t), null);
            }
            Box("Wall_Front", root, new(w / 2, cy, d + t / 2), new(w, h, t), null);
            BuildSkin(root, bottom, top);
            Box("Roof", root, new(w / 2, top - Slab / 2, (BackZ + d) / 2), new(w, Slab, d - BackZ), concrete);
            Box("Basement_Floor", root, new(w / 2, -FloorHeight - Slab / 2, d / 2), new(w, Slab, d), concrete);
            Box("Chute", root, new(ChuteX, cy, ChuteZ), new(0.36f, h, 0.36f), Mat(PixelArt.Concrete, WallTiling, ChuteTint));
            // Heating riser beside the windows, through every slab.
            Box("Riser", root, new(w / 2 - 0.62f, cy, d - 0.05f), new(0.035f, h, 0.035f), Lit(RadiatorPaint), false, false);
        }

        void BuildFloor(int k, System.Random rnd, System.Random trouble, float[] durations)
        {
            float y0 = k * FloorHeight, yMid = y0 + FloorHeight * 0.5f, yNext = y0 + FloorHeight;
            bool top = k == Floors - 1;
            var root = Group($"Floor_{k + 1}", transform);

            SlabWithTiles("Landing", root, y0, BackZ, LandingDepth); // the lift hall's or the corridor's floor too

            if (!top)
            {
                Flight("Flight_A", root, FlightAX, ZA0, y0, ZA1, yMid);
                Flight("Flight_B", root, FlightBX, ZA1, yMid, ZA0, yNext);
                SlabWithTiles("MidLanding", root, yMid, ZA1, Depth);
                Window(root, yMid, rnd);
                Box("ChuteHatch", root, new(ChuteX, yMid + 0.85f, ChuteZ - 0.195f), new(0.28f, 0.26f, 0.03f), metal, false);
                MidLandingWalls(root, k, yMid, rnd);
                if (grateFloors.Contains(k)) BuildGrate(root, k, yMid);
                FlightGraffiti(root, k, y0, yMid, yNext, rnd);
                Rail(root, new(GapMax, y0, ZA0), new(GapMax, yMid, ZA1));
                Rail(root, new(GapMin, yMid, ZA1), new(GapMin, yNext, ZA0));
                Rail(root, new(GapMin, yMid, ZA1), new(GapMax, yMid, ZA1));
                if (Building.Trash)
                {
                    if (trouble.NextDouble() < 0.45) Litter(root, FlightAX, ZA0, y0, ZA1, yMid, trouble);
                    if (trouble.NextDouble() < 0.45) Litter(root, FlightBX, ZA1, yMid, ZA0, yNext, trouble);
                }
            }

            if (!top) Rail(root, new(GapMin, y0, ZA0), new(GapMax, y0, ZA0)); // across the gap (on the ground floor, over the pit)
            else Rail(root, new(GapMin, y0, ZA0), new(Width, y0, ZA0));       // top floor: nothing above
            if (k == 0) Entrance(root);

            var lamp = Lamp(root, k, y0, burntLamps.Contains(k));
            if (BackZ < 0f) HallLight(root, lamp, y0);
            if (lamp.Burnt) Repairs.Add(lamp.MakeRepairable(Repair.Roll(fixRolls), durations[0]));
            if (Building.MotionSensors) Sensor(root, k, y0, lamp);
            else Button(root, k, y0, lamp, durations, brokenButtons.Contains(k));
            FloorNumber(root, k, y0);
            Doors(root, k, y0, rnd);
        }

        /// <summary>
        /// A floor slab: whitewashed underneath, a layer of tiles on top (side by side, not over each other). Wall to
        /// wall unless x1 is given.
        /// </summary>
        void SlabWithTiles(string name, Transform parent, float y, float z0, float z1, float x0 = 0f, float? x1 = null)
        {
            float zc = (z0 + z1) * 0.5f, depth = z1 - z0, xe = x1 ?? Width, xc = (x0 + xe) * 0.5f, width = xe - x0;
            Box(name, parent, new(xc, y - (Slab + TileThickness) * 0.5f, zc), new(width, Slab - TileThickness, depth), whitewash);
            Box(name + "_Tiles", parent, new(xc, y - TileThickness * 0.5f, zc), new(width, TileThickness, depth), tiles, true, false);
        }

        /// <summary>
        /// The way in: steps down from the ground landing under flight B to the тамбур under the first mid landing,
        /// the street door in the front wall below the window and the porch canopy. The basement pit stays under
        /// flight A, behind a rail.
        /// </summary>
        void Entrance(Transform parent)
        {
            var root = Group("Entrance", parent);
            float y = EntryY;
            Flight("Entrance_Steps", root, FlightBX, EntryZ, y, ZA0, 0f, EntrySteps);
            SlabWithTiles("Tambour", root, y, EntryZ, ZA1, 0f, GapMin);
            SlabWithTiles("Tambour", root, y, ZA1, Depth);
            Rail(root, new(GapMin, 0f, ZA0), new(GapMin, y, EntryZ));
            Rail(root, new(GapMin, y, EntryZ), new(GapMin, y, ZA1));
            Rail(root, new(GapMin, y, ZA1), new(Width, y, ZA1));
            StreetDoor(root, new(Width / 2, y, Depth));
        }

        /// <summary>
        /// The steel door with an intercom, seen from inside: brown paint, a closer, the magnetic lock and its wire,
        /// the exit button by the latch. It stays shut. The yard's sodium light lies on the floor under it, so it
        /// shows in the dark the way the flats' doors do; somebody put down cardboard against the snow.
        /// </summary>
        void StreetDoor(Transform parent, Vector3 wallPoint)
        {
            var t = Group("StreetDoor", parent);
            t.localPosition = wallPoint; // local axes as the stairwell's: +z into the front wall, +x to the right from inside
            const float w = 0.96f, h = 1.95f;
            var paint = Mat(PixelArt.Metal, TrimTiling, EntranceSteel);
            var steel = Lit(new Color(0.42f, 0.42f, 0.4f));

            Box("Leaf", t, new(0f, h / 2 + 0.01f, -0.03f), new(w, h - 0.02f, 0.05f), paint, false);
            Box("Frame", t, new(0f, h + 0.03f, -0.02f), new(w + 0.12f, 0.06f, 0.04f), metal, false, false);
            Box("Jamb", t, new(-w / 2 - 0.03f, h / 2, -0.02f), new(0.06f, h + 0.06f, 0.04f), metal, false, false);
            Box("Jamb", t, new(w / 2 + 0.03f, h / 2, -0.02f), new(0.06f, h + 0.06f, 0.04f), metal, false, false);

            // Two pressed panels on the leaf, three hinge knuckles on the frame, the lock cylinder over the handle.
            var ribs = Mat(PixelArt.Metal, TrimTiling, Scale(EntranceSteel, 1.35f)); // the paint worn thin on the edges
            PressedPanel(t, 0.52f, ribs);
            PressedPanel(t, 1.4f, ribs);
            foreach (float y in new[] { 0.3f, 1f, 1.7f })
                Shape(PrimitiveType.Cylinder, t, new(-w / 2 - 0.004f, y, -0.05f), new(0.026f, 0.06f, 0.026f), steel);
            Shape(PrimitiveType.Cylinder, t, new(w / 2 - 0.1f, 1.32f, -0.057f), new(0.045f, 0.003f, 0.045f), steel)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box("Keyhole", t, new(w / 2 - 0.1f, 1.32f, -0.0605f), new(0.006f, 0.022f, 0.002f), Mat(null, 0f, ButtonBlack, false, 0f, DecalBias), false, false);

            // A pull bar on two posts by the latch.
            Box("Handle", t, new(w / 2 - 0.1f, 1f, -0.1f), new(0.025f, 0.32f, 0.025f), steel, false, false);
            Box("Handle_Post", t, new(w / 2 - 0.1f, 0.88f, -0.075f), new(0.02f, 0.02f, 0.045f), steel, false, false);
            Box("Handle_Post", t, new(w / 2 - 0.1f, 1.12f, -0.075f), new(0.02f, 0.02f, 0.045f), steel, false, false);

            // The closer on the hinge side: its body on the leaf, the folded arm up to the frame.
            Box("Closer", t, new(-w / 2 + 0.2f, h - 0.08f, -0.085f), new(0.28f, 0.065f, 0.06f), steel, false, false);
            Vector3 spindle = new(-w / 2 + 0.3f, h - 0.04f, -0.12f), elbow = new(-w / 2 + 0.1f, h + 0.02f, -0.16f), shoe = new(-w / 2 + 0.26f, h + 0.04f, -0.05f);
            Beam("Closer_Arm", t, spindle, elbow, 0.025f, 0.015f, metal, false);
            Beam("Closer_Arm", t, elbow, shoe, 0.025f, 0.015f, metal, false);

            // The magnetic lock under the frame by the latch, its plate on the leaf, a wire up to the ceiling.
            Box("Maglock", t, new(w / 2 - 0.17f, h + 0.01f, -0.075f), new(0.26f, 0.05f, 0.06f), steel, false, false);
            Box("Maglock_Plate", t, new(w / 2 - 0.17f, h - 0.035f, -0.065f), new(0.2f, 0.035f, 0.015f), metal, false, false);
            float ceiling = FloorHeight * 0.5f - Slab - wallPoint.y;
            Box("Maglock_Wire", t, new(w / 2 + 0.1f, (h + ceiling) * 0.5f, -0.006f), new(0.012f, ceiling - h, 0.012f), Lit(BagBlack), false, false);

            // The exit button on the wall by the latch.
            Box("ExitButton", t, new(w / 2 + 0.22f, 1.2f, -0.012f), new(0.07f, 0.11f, 0.024f), Lit(BellIvory), false, false);
            Shape(PrimitiveType.Cylinder, t, new(w / 2 + 0.22f, 1.21f, -0.027f), new(0.04f, 0.004f, 0.04f), Lit(new Color(0.08f, 0.22f, 0.1f)))
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            ExitDoor = t; // the button and the handle: at night they do nothing, in the morning they let you out (StreetExit)

            Box("StreetLight", t, new(0f, 0.003f, -0.07f), new(w - 0.1f, 0.004f, 0.12f), Unlit(StreetGlow), false, false);
            var spill = new GameObject("StreetSpill").AddComponent<Light>(); // what comes in under it, faint, on the floor and the leaf
            spill.transform.SetParent(t, false);
            spill.transform.localPosition = new(0f, 0.15f, -0.45f);
            spill.type = LightType.Point;
            spill.color = Sodium;
            spill.range = 1.7f;
            spill.intensity = 0.4f;
            spill.shadows = LightShadows.None;
            Box("Cardboard", t, new(-0.06f, 0.006f, -0.56f), new(0.74f, 0.012f, 0.52f), Mat(null, 0f, Cardboard, false, 0f, DecalBias), false, false)
                .localRotation = Quaternion.Euler(0f, 7f, 0f);
        }

        /// <summary>A raised frame pressed into the street door's leaf, 0.64 × 0.76 m, centred at height y.</summary>
        void PressedPanel(Transform t, float y, Material paint)
        {
            const float hw = 0.32f, hh = 0.38f, rib = 0.03f, z = -0.059f, depth = 0.008f;
            Box("Panel", t, new(-hw + rib / 2, y, z), new(rib, hh * 2, depth), paint, false, false);
            Box("Panel", t, new(hw - rib / 2, y, z), new(rib, hh * 2, depth), paint, false, false);
            Box("Panel", t, new(0f, y + hh - rib / 2, z), new(hw * 2 - rib * 2, rib, depth), paint, false, false);
            Box("Panel", t, new(0f, y - hh + rib / 2, z), new(hw * 2 - rib * 2, rib, depth), paint, false, false);
        }

        /// <summary>
        /// A flight from (z0, y0) to (z1, y1): an invisible ramp to walk on, and one mesh to look at with
        /// treads and risers on top of the slab and the side under every step, so no faces lie inside others.
        /// </summary>
        void Flight(string name, Transform parent, float x, float z0, float y0, float z1, float y1, int stepCount = 0)
        {
            Vector3 a = new(x, y0, z0), b = new(x, y1, z1);
            Vector3 dir = b - a;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            const float thick = 0.18f;
            var ramp = Box(name + "_Ramp", parent, (a + b) * 0.5f + rot * Vector3.down * (thick * 0.5f), new(FlightWidth, thick, dir.magnitude), null);
            ramp.localRotation = rot;

            int n = stepCount > 0 ? stepCount : StepsPerFlight;
            float rise = (y1 - y0) / n, tread = (z1 - z0) / n, sag = thick * dir.magnitude / Mathf.Abs(z1 - z0);
            float xL = x - FlightWidth / 2, xR = x + FlightWidth / 2;
            bool wallOnRight = x > Width / 2;
            float xIn = wallOnRight ? xL : xR; // the side over the stairwell gap; the other one touches the wall
            Vector3 toGap = wallOnRight ? Vector3.left : Vector3.right, back = new(0f, 0f, -Mathf.Sign(tread));
            var m = new MeshParts(2);
            for (int i = 0; i < n; i++)
            {
                float zi = z0 + tread * i, yi = y0 + rise * i, zt = zi + tread, yt = yi + rise;
                m.Quad(0, new(xL, yi, zi), new(xR, yi, zi), new(xR, yt, zi), new(xL, yt, zi), back);        // riser
                m.Quad(0, new(xL, yt, zi), new(xR, yt, zi), new(xR, yt, zt), new(xL, yt, zt), Vector3.up);  // tread
                m.Quad(1, new(xIn, yi - sag, zi), new(xIn, yt - sag, zt), new(xIn, yt, zt), new(xIn, yt, zi), toGap);
            }
            m.Quad(1, new(xL, y0 - sag, z0), new(xR, y0 - sag, z0), new(xR, y1 - sag, z1), new(xL, y1 - sag, z1), rot * Vector3.down);
            m.Build(name, parent, new[] { steps, whitewash }, true);
        }

        /// <summary>Handrail with balusters plus an invisible blocker, from a to b (floor level).</summary>
        void Rail(Transform parent, Vector3 a, Vector3 b)
        {
            Vector3 up = Vector3.up * 0.92f;
            Beam("Handrail", parent, a + up, b + up, 0.06f, 0.045f, wood, false);
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.3f));
            for (int i = 0; i < n; i++)
            {
                var p = Vector3.Lerp(a, b, (i + 0.5f) / n);
                Box("Baluster", parent, p + Vector3.up * 0.46f, new(0.02f, 0.92f, 0.02f), metal, false, false);
            }
            // Invisible blocker made of vertical slices, so a sloped rail never leans over a landing.
            int slices = Mathf.Approximately(a.y, b.y) ? 1 : StepsPerFlight;
            for (int i = 0; i < slices; i++)
            {
                Vector3 s0 = Vector3.Lerp(a, b, i / (float)slices), s1 = Vector3.Lerp(a, b, (i + 1) / (float)slices);
                float low = Mathf.Min(s0.y, s1.y) - 0.2f, high = Mathf.Max(s0.y, s1.y) + 1.1f;
                Vector3 flat = new(s1.x - s0.x, 0f, s1.z - s0.z);
                var t = Box("RailBlocker", parent, new((s0.x + s1.x) * 0.5f, (low + high) * 0.5f, (s0.z + s1.z) * 0.5f),
                    new(0.04f, high - low, flat.magnitude), null, true, false);
                t.localRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }
        }

        TimedLamp Lamp(Transform parent, int k, float y0, bool burnt)
        {
            var go = new GameObject($"Lamp_{k + 1}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new(Width / 2, y0 + FloorHeight - Slab - 0.22f, LandingDepth * 0.55f);
            Box("Holder", go.transform, new(0f, 0.11f, 0f), new(0.05f, 0.2f, 0.05f), metal, false, false);

            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Bulb";
            bulb.transform.SetParent(go.transform, false);
            bulb.transform.localScale = Vector3.one * 0.1f;
            DestroyImmediate(bulb.GetComponent<Collider>());
            var bulbRenderer = bulb.GetComponent<MeshRenderer>();
            bulbRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = LampRange;
            light.color = LampColor;
            light.shadows = LightShadows.Soft;
            light.shadowNearPlane = 0.1f;
            // 6 cube faces at medium tier: two lamps on at once still fit the 2048 shadow atlas.
            // URP lets scripts set the tier only in Play; the editor preview keeps the default.
            if (Application.isPlaying)
                light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                    UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;

            var lamp = go.AddComponent<TimedLamp>();
            lamp.Setup(k, light, bulbRenderer, Unlit(BulbOnColor), Lit(burnt ? BulbSoot : BulbOffColor), LampIntensity, burnt);
            Lamps.Add(lamp);
            return lamp;
        }

        void Button(Transform parent, int k, float y0, TimedLamp lamp, float[] durations, bool broken)
        {
            var go = new GameObject($"Button_{k + 1}");
            go.transform.SetParent(parent, false);
            var (wall, outward) = SwitchWall(y0);
            go.transform.localPosition = wall + Vector3.up * 1.15f;
            go.transform.localRotation = Quaternion.LookRotation(outward);
            Box("Plate", go.transform, new(0f, 0f, 0.012f), new(0.08f, 0.11f, 0.024f), Lit(broken ? MeltedPlastic : ButtonBlack), false, false);
            var key = Box("Key", go.transform, new(0f, -0.012f, 0.028f), new(0.045f, 0.045f, 0.012f), Lit(new Color(0.07f, 0.07f, 0.07f)), false, false);
            var led = Box("Led", go.transform, new(0f, 0.038f, 0.026f), new(0.02f, 0.02f, 0.006f), broken ? Lit(LedDead) : Unlit(LedOrange), false, false);
            if (broken) // somebody held a lighter to it: the key sags, soot runs up the wall
            {
                key.localRotation = Quaternion.Euler(8f, 0f, 14f);
                Decal("Soot", go.transform, new(0f, 0.06f, 0.002f), Vector3.back, new(0.16f, 0.24f), Mat(PixelArt.Soot, 0f, null, false, 0.5f, DecalBias));
            }

            var trigger = go.AddComponent<BoxCollider>(); // generous, so it can be found in the dark
            trigger.isTrigger = true;
            trigger.center = new(0f, 0f, 0.12f);
            trigger.size = new(0.4f, 0.4f, 0.24f);

            var button = go.AddComponent<LightButton>();
            button.Setup(lamp, durations, broken, led.GetComponent<MeshRenderer>(), Unlit(LedOrange), Lit(LedDead));
            if (broken) Repairs.Add(button.MakeRepairable(Repair.Roll(fixRolls)));
            Buttons.Add(button);
        }

        /// <summary>
        /// The новостройка has no buttons: a sensor on the landing ceiling, its red LED blinking at whoever moves
        /// below. Its zone takes in the landing and the top and bottom steps of the flights.
        /// </summary>
        void Sensor(Transform parent, int k, float y0, TimedLamp lamp)
        {
            Transform Dome(float z, out Renderer led)
            {
                var dome = Group($"Sensor_{k + 1}", parent);
                dome.localPosition = new(Width / 2 + 0.45f, y0 + FloorHeight - Slab, z);
                // A grey base so it reads against a lit ceiling, the white dome, the LED low on its side.
                Shape(PrimitiveType.Cylinder, dome, new(0f, -0.004f, 0f), new(0.19f, 0.004f, 0.19f), Lit(new Color(0.22f, 0.22f, 0.22f)));
                Shape(PrimitiveType.Sphere, dome, new(0f, -0.008f, 0f), new(0.14f, 0.1f, 0.14f), Lit(SensorWhite));
                led = Shape(PrimitiveType.Cube, dome, new(0f, -0.04f, 0.045f), new(0.02f, 0.01f, 0.02f), Lit(LedDead)).GetComponent<Renderer>();
                return dome;
            }
            var landing = Dome(LandingDepth * 0.4f, out var landingLed);
            var leds = new List<Renderer> { landingLed };
            if (BackZ < 0f)
            {
                Dome(HallZ, out var hallLed);
                leds.Add(hallLed);
            }
            float z0 = BackZ, z1 = LandingDepth + 0.5f;
            landing.gameObject.AddComponent<MotionSensor>().Setup(lamp, transform, new Bounds(new(Width / 2, y0 + 0.2f, (z0 + z1) / 2), new(Width, 1.6f, z1 - z0)),
                                                                  leds.ToArray(), Unlit(SensorRed), Lit(LedDead));
        }

        /// <summary>
        /// Rubbish on one step of a flight from (z0, y0) to (z1, y1): bottles, a can, a bag, to one side, so there
        /// is room to pass if you can see it. Never on the first or last two steps.
        /// </summary>
        void Litter(Transform parent, float x, float z0, float y0, float z1, float y1, System.Random r)
        {
            int n = StepsPerFlight, i = r.Next(2, n - 2);
            float rise = (y1 - y0) / n, tread = (z1 - z0) / n;
            float top = y0 + rise * (i + 1), z = z0 + tread * (i + 0.5f);
            float xc = x + (r.NextDouble() < 0.5 ? -0.3f : 0.3f);
            var go = new GameObject("Trash");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new(xc, top, z);
            go.transform.localRotation = Quaternion.Euler(0f, (float)r.NextDouble() * 360f, 0f);
            var t = go.transform;

            void Bottle(Vector3 at, float yaw, Color glass) =>
                Shape(PrimitiveType.Cylinder, t, at + Vector3.up * 0.035f, new(0.07f, 0.13f, 0.07f), Lit(glass), true)
                    .localRotation = Quaternion.Euler(0f, yaw, 90f); // lying on its side
            bool can = false;
            switch (r.Next(3))
            {
                case 0: // two or three empties
                    int count = 2 + r.Next(2);
                    for (int b = 0; b < count; b++)
                        Bottle(new((b - 1) * 0.09f, 0f, (float)r.NextDouble() * 0.08f - 0.04f), (float)r.NextDouble() * 50f - 25f, Glass[r.Next(Glass.Length)]);
                    break;
                case 1: // a bag nobody carried down, bottles inside
                    Shape(PrimitiveType.Cube, t, new(0f, 0.11f, 0f), new(0.34f, 0.22f, 0.26f), Lit(BagBlack), true).localRotation = Quaternion.Euler(0f, 12f, 4f);
                    Shape(PrimitiveType.Cube, t, new(0.03f, 0.26f, 0f), new(0.18f, 0.1f, 0.16f), Lit(BagBlack), true).localRotation = Quaternion.Euler(0f, -20f, 8f);
                    Shape(PrimitiveType.Cube, t, new(0.04f, 0.33f, 0f), new(0.05f, 0.06f, 0.05f), Lit(BagBlack), true);
                    break;
                default: // a can and a bottle
                    Shape(PrimitiveType.Cylinder, t, new(0.08f, 0.06f, 0f), new(0.066f, 0.06f, 0.066f), Mat(PixelArt.Metal, TrimTiling, new Color(1.8f, 1.7f, 1.5f)), true);
                    Bottle(new(-0.07f, 0f, 0.02f), (float)r.NextDouble() * 60f - 30f, Glass[r.Next(Glass.Length)]);
                    can = true;
                    break;
            }
            // Feet inside this box touch it: the rubbish plus a little of the boot, not the whole capsule.
            var zone = new Bounds(new(xc, top, z), new(0.64f, 1.2f, Mathf.Abs(tread) + 0.3f));
            go.AddComponent<Trash>().Setup(transform, zone, can);
        }

        void FloorNumber(Transform parent, int k, float y0)
        {
            void Stencil(Vector3 wall, Vector3 outward)
            {
                var t = Group("FloorNumber", parent);
                t.localPosition = wall + Vector3.up * 1.9f + outward * 0.008f;
                t.localRotation = Quaternion.LookRotation(-outward);
                SevenSeg(t, (k + 1).ToString(), 0.34f, 0.2f, 0.045f, Mat(null, 0f, PaintDark, false, 0f, DecalBias)); // stencil paint
            }
            var (at, normal) = SwitchWall(y0); // over the light button
            Stencil(at, normal);
            if (Building.Elevator) Stencil(new(0f, y0, HallZ), Vector3.right);     // across from the lift's doors
            else if (Dorm) Stencil(new(Width / 2, y0, BackZ), Vector3.forward);    // at the corridor's end
        }

        void Doors(Transform parent, int k, float y0, System.Random rnd)
        {
            var slots = DoorSlots(y0);
            for (int i = 0; i < slots.Length; i++)
            {
                if (Building.Elevator && i == LiftSlot)
                {
                    LiftLanding(parent, k, y0);
                    continue;
                }
                bool home = k == Floors - 1 && i == HomeSlot;
                int? order = orderSlots.TryGetValue(k, out var o) && o.slot == i ? o.seed : null;
                Door(parent, slots[i].pos, slots[i].normal, k * DoorsPerFloor + i + 1, home, k == keyFloor && i == keySlot, rnd, order);
            }
        }

        void Door(Transform parent, Vector3 wallPoint, Vector3 inward, int number, bool home, bool keyed, System.Random rnd,
                  int? orderSeed = null)
        {
            var go = new GameObject(home ? $"Door_{number}_HOME" : $"Door_{number}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = wallPoint;
            go.transform.localRotation = Quaternion.LookRotation(-inward); // local +z points into the wall

            var hinge = Group("Hinge", go.transform);
            hinge.localPosition = new(-LeafWidth / 2, 0f, -LeafThickness / 2);
            var color = home ? HomeDoorColor : DoorColors[rnd.Next(DoorColors.Length)];
            Cut(Box("Leaf", hinge, new(LeafWidth / 2, LeafBottom + LeafHeight / 2, 0f), new(LeafWidth, LeafHeight, LeafThickness),
                    Mat(PixelArt.Dermantin(color))), ref leafMesh, 3, 6, 1);
            Casing(go.transform);
            // 12–48 cm from the wall, clear of the light under the door; small enough that the two mats in a
            // corner (back-wall door and side-wall door) keep 5 cm apart instead of overlapping and flickering.
            bool doormat = home || rnd.NextDouble() < 0.6;
            if (doormat)
                Cut(Box("Doormat", go.transform, new(0f, 0.007f, -0.3f), new(0.54f, 0.014f, 0.36f),
                    Mat(PixelArt.Doormat(rnd.Next(3)), 0f, null, false, 0f, DecalBias), false, false), ref doormatMesh, 3, 1, 2);

            bool ordered = orderSeed.HasValue;
            bool someoneHome = !home && rnd.NextDouble() < 0.5 && !keyed; // the neighbour who gave you the keys is away
            someoneHome |= ordered; // they are waiting for the parcel (after the roll, so the layout stays the same)
            if (someoneHome) // light leaks under the door
                Box("LightGap", go.transform, new(0f, 0.003f, -0.06f), new(0.7f, 0.004f, 0.1f), Unlit(DoorGapGlow), false, false);
            // A lit flat shows in the peephole too; the last door of the night glows all round.
            var lens = home ? Mat(null, 0f, HomeGlow, true, 0f, DecalBias)
                     : someoneHome ? Mat(null, 0f, DoorGapGlow, true, 0f, DecalBias)
                     : Mat(null, 0f, PeepholeDark, false, 0f, DecalBias);
            Fittings(hinge, color, number, lens);
            // The opening behind the leaf, seen in the gap round it: dark, or the flat's light at the last door.
            Decal("Opening", go.transform, new(0f, OpeningTop / 2, -0.002f), Vector3.forward, new(OpeningHalf * 2, OpeningTop),
                  home ? Mat(null, 0f, HomeGlow, true, 0f, DecalBias) : Mat(null, 0f, PaintDark, false, 0f, DecalBias));
            if (home) HomeLight(go.transform);

            var door = go.AddComponent<ApartmentDoor>();
            door.Setup(hinge, home, number);
            AllDoors.Add(door);
            if (home) HomeDoor = door;
            if (keyed)
            {
                door.Keyed = true;
                door.Worse = keyWorse;
                KeyDoor = door;
            }
            if ((Building.Doorbells || ordered) && !home)
            {
                // The bell push on the wall by the latch side, with a trigger big enough to find in the dark.
                var bell = Box("Bell", go.transform, new(0.58f, 1.45f, -0.013f), new(0.05f, 0.07f, 0.026f), Lit(BellIvory), false, false);
                Box("Bell_Push", go.transform, new(0.58f, 1.455f, -0.029f), new(0.022f, 0.022f, 0.008f), Lit(ButtonBlack), false, false);
                var trigger = bell.gameObject.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new(3f, 2.2f, 4f); // 15 × 15 × 10 cm
                bell.gameObject.AddComponent<DoorBell>().Door = door;
            }
            if (ordered)
            {
                // The hall behind, lit: shown only while the door is open outward on its chain.
                var hall = Box("Hall", go.transform, new(0f, 1f, -0.012f), new(0.82f, 1.96f, 0.002f),
                               Mat(null, 0f, HallGlow, true, 0f, DecalBias), false, false).gameObject; // over the wall skin, like a decal
                hall.SetActive(false);
                var spill = new GameObject("HallLight").AddComponent<Light>();
                spill.transform.SetParent(go.transform, false);
                spill.transform.localPosition = new(0.45f, 1.1f, -0.12f); // at the gap on the latch side, not in front of the leaf
                spill.type = LightType.Point;
                spill.color = new(1f, 0.76f, 0.48f);
                spill.range = 2.6f;
                spill.shadows = LightShadows.None;
                spill.enabled = false;
                // Left at the door: on the mat by the hinge, clear of the leaf when it opens on the chain.
                var onMat = HeldParcel.Build(this, go.transform, number);
                onMat.localPosition = new(-0.2f, doormat ? 0.014f : 0f, -0.36f);
                onMat.localRotation = Quaternion.Euler(0f, 84f, 0f);
                onMat.gameObject.SetActive(false);
                var order = go.AddComponent<Order>();
                order.Setup(door, FloorOf(number), new System.Random(orderSeed.Value), spill, hall, onMat.gameObject);
                Orders.Add(order);
            }
            else if (someoneHome) occupied.Add((door, FloorOf(number))); // the TV, the dog and the quarrel stay off a parcel's door
        }

        /// <summary>
        /// The wooden наличник round a flat's door: a plank on each side and over the top, with a bead along the
        /// opening. It stands 2 cm off the leaf, so the gap round the leaf shows what is behind it.
        /// </summary>
        void Casing(Transform t)
        {
            const float plank = CasingWidth, z = -0.01f, depth = 0.02f, bead = 0.016f;
            float side = OpeningHalf + plank / 2, height = OpeningTop + plank;
            Box("Casing", t, new(-side, height / 2, z), new(plank, height, depth), wood, false, false);
            Box("Casing", t, new(side, height / 2, z), new(plank, height, depth), wood, false, false);
            Box("Casing", t, new(0f, OpeningTop + plank / 2, z), new(OpeningHalf * 2, plank, depth), wood, false, false);
            var beadWood = Mat(PixelArt.Wood, TrimTiling, new Color(0.7f, 0.66f, 0.62f)); // darker: the varnish gathered in the groove
            float bz = -depth - 0.004f;
            Box("Casing_Bead", t, new(-OpeningHalf - bead / 2, OpeningTop / 2, bz / 2), new(bead, OpeningTop, -bz), beadWood, false, false);
            Box("Casing_Bead", t, new(OpeningHalf + bead / 2, OpeningTop / 2, bz / 2), new(bead, OpeningTop, -bz), beadWood, false, false);
            Box("Casing_Bead", t, new(0f, OpeningTop + bead / 2, bz / 2), new(OpeningHalf * 2 + bead * 2, bead, -bz), beadWood, false, false);
        }

        /// <summary>
        /// What is on a leaf (hinge space: x from the hinge edge, z = 0 its middle): the padded roll round the edge,
        /// two hinge knuckles, the peephole, the number plate, a handle on its plate with the keyhole and, on most
        /// doors, a second lock above. Brass or steel, lever or knob: drawn from their own sequence.
        /// </summary>
        void Fittings(Transform hinge, Color color, int number, Material lens)
        {
            var r = doorLooks;
            const float w = LeafWidth, front = -LeafThickness / 2, roll = 0.04f, rollDepth = 0.016f;
            float y0 = LeafBottom, y1 = LeafBottom + LeafHeight, cy = (y0 + y1) / 2, rz = front - rollDepth / 2;
            var padding = Lit(Scale(color, 0.85f));
            Box("Roll", hinge, new(roll / 2, cy, rz), new(roll, LeafHeight, rollDepth), padding, false, false);
            Box("Roll", hinge, new(w - roll / 2, cy, rz), new(roll, LeafHeight, rollDepth), padding, false, false);
            Box("Roll", hinge, new(w / 2, y1 - roll / 2, rz), new(w - 2 * roll, roll, rollDepth), padding, false, false);
            Box("Roll", hinge, new(w / 2, y0 + roll / 2, rz), new(w - 2 * roll, roll, rollDepth), padding, false, false);

            var steel = Lit(DoorSteel);
            foreach (float y in new[] { y0 + 0.28f, y1 - 0.28f })
                Shape(PrimitiveType.Cylinder, hinge, new(-0.006f, y, front + 0.012f), new(0.022f, 0.05f, 0.022f), steel); // knuckles in the gap

            var fitting = r.NextDouble() < 0.55 ? Mat(null, 0f, Brass, false, 0f, DecalBias) : Mat(null, 0f, DoorSteel, false, 0f, DecalBias);
            var slot = Mat(null, 0f, ButtonBlack, false, 0f, DecalBias);
            Shape(PrimitiveType.Cylinder, hinge, new(w / 2, 1.5f, front - 0.003f), new(0.036f, 0.003f, 0.036f), fitting)
                .localRotation = Quaternion.Euler(90f, 0f, 0f); // peephole ring
            var glass = Shape(PrimitiveType.Cylinder, hinge, new(w / 2, 1.5f, front - 0.0045f), new(0.015f, 0.003f, 0.015f), lens);
            glass.localRotation = Quaternion.Euler(90f, 0f, 0f);
            glass.name = "Peephole";

            // The number on a small plate over the peephole, dark figures on brass or aluminium.
            string digits = number.ToString();
            const float dh = 0.05f, dw = 0.028f;
            var plate = Group("Number", hinge);
            plate.localPosition = new(w / 2, 1.66f, front);
            Box("Plate", plate, new(0f, 0f, -0.003f), new((digits.Length - 1) * dw * 1.4f + dw + 0.032f, dh + 0.028f, 0.006f),
                Mat(null, 0f, r.NextDouble() < 0.5 ? Brass : PlateAluminium, false, 0f, DecalBias), false, false);
            var figures = Group("Figures", plate);
            figures.localPosition = new(0f, 0f, -0.0065f);
            SevenSeg(figures, digits, dh, dw, 0.007f, Mat(null, 0f, PaintDark, false, 0f, DecalBias));

            // The handle on the latch side, the keyhole under it; most doors have a second lock higher up.
            float hx = w - 0.075f, hy = 1f;
            Box("Handle_Plate", hinge, new(hx, hy, front - 0.004f), new(0.045f, 0.22f, 0.008f), fitting, false, false);
            Box("Keyhole", hinge, new(hx, hy - 0.06f, front - 0.0085f), new(0.008f, 0.022f, 0.002f), slot, false, false);
            if (r.NextDouble() < 0.3) // a round knob
            {
                Shape(PrimitiveType.Cylinder, hinge, new(hx, hy + 0.04f, front - 0.022f), new(0.022f, 0.015f, 0.022f), fitting)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
                Shape(PrimitiveType.Sphere, hinge, new(hx, hy + 0.04f, front - 0.05f), new(0.055f, 0.055f, 0.04f), fitting);
            }
            else // a lever, pointing back to the hinge
            {
                Box("Handle_Neck", hinge, new(hx, hy + 0.04f, front - 0.025f), new(0.02f, 0.02f, 0.034f), fitting, false, false);
                Box("Handle", hinge, new(hx - 0.045f, hy + 0.04f, front - 0.046f), new(0.115f, 0.022f, 0.018f), fitting, false, false)
                    .localRotation = Quaternion.Euler(0f, 0f, -4f); // tired spring: it droops a little
            }
            if (r.NextDouble() < 0.7)
            {
                Shape(PrimitiveType.Cylinder, hinge, new(hx, hy + 0.32f, front - 0.003f), new(0.04f, 0.003f, 0.04f), fitting)
                    .localRotation = Quaternion.Euler(90f, 0f, 0f);
                Box("Keyhole", hinge, new(hx, hy + 0.32f, front - 0.0065f), new(0.005f, 0.018f, 0.002f), slot, false, false);
            }
        }

        /// <summary>
        /// The last door of the night: a warm light from the flat on the landing in front of it, breathing slowly
        /// (<see cref="DoorGlow"/>). Not a lamp: it never holds the creature.
        /// </summary>
        void HomeLight(Transform t)
        {
            Box("LightGap", t, new(0f, 0.003f, -0.065f), new(0.82f, 0.004f, 0.11f), Mat(null, 0f, Scale(HomeGlow, 0.8f), true), false, false);
            var glow = new GameObject("HomeGlow").AddComponent<Light>();
            glow.transform.SetParent(t, false);
            glow.transform.localPosition = new(0f, 0.3f, -0.6f); // low: a pool on the tiles, the leaf lit from below
            glow.type = LightType.Point;
            glow.color = HomeGlowLight;
            glow.range = 2.8f;
            glow.intensity = HomeGlowIntensity;
            glow.shadows = LightShadows.None;
            t.gameObject.AddComponent<DoorGlow>().Setup(glow);
        }

        static Color Scale(Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>
        /// A window set into the wall: dirty glass at the back of a niche (the yard shows through it), the frame,
        /// whose bars the street lamp throws inside, the sill, a radiator under it.
        /// </summary>
        void Window(Transform parent, float yMid, System.Random rnd)
        {
            float d = Depth, cx = Width / 2, glassZ = d + WindowRecess;
            float y0 = yMid + WindowBottom, y1 = yMid + WindowTop, cy = (y0 + y1) * 0.5f, h = y1 - y0, w = WindowHalfWidth * 2f;
            windowCentres.Add(new(cx, cy, glassZ));
            Cut(Decal("Window", parent, new(cx, cy, glassZ), Vector3.forward, new(w, h), Mat(PixelArt.WindowGrime, 0f, null, false, 0.5f)),
                ref windowMesh, 4, 4, 1);
            Decal("Window_Reveal", parent, new(cx - WindowHalfWidth, cy, d + WindowRecess * 0.5f), Vector3.left, new(WindowRecess, h), whitewash);
            Decal("Window_Reveal", parent, new(cx + WindowHalfWidth, cy, d + WindowRecess * 0.5f), Vector3.right, new(WindowRecess, h), whitewash);
            Decal("Window_Reveal", parent, new(cx, y1, d + WindowRecess * 0.5f), Vector3.up, new(w, WindowRecess), whitewash, 0f, Vector3.forward);

            var frame = Lit(FramePaint);
            float fz = glassZ - 0.015f; // bars stand just in front of the glass
            Box("Window_Frame", parent, new(cx - WindowHalfWidth + 0.025f, cy, fz), new(0.05f, h, 0.03f), frame, false);
            Box("Window_Frame", parent, new(cx + WindowHalfWidth - 0.025f, cy, fz), new(0.05f, h, 0.03f), frame, false);
            Box("Window_Frame", parent, new(cx, y1 - 0.025f, fz), new(w - 0.1f, 0.05f, 0.03f), frame, false);
            Box("Window_Frame", parent, new(cx, y0 + 0.025f, fz), new(w - 0.1f, 0.05f, 0.03f), frame, false);
            Box("Window_FrameV", parent, new(cx, cy, fz), new(0.04f, h - 0.1f, 0.03f), frame, false);
            Box("Window_FrameH", parent, new(cx, yMid + 1.6f, fz), new(w - 0.1f, 0.04f, 0.03f), frame, false);
            Box("Sill", parent, new(cx, yMid + 0.78f, d - 0.03f), new(1.25f, 0.05f, 0.26f), frame, false);
            if (rnd.NextDouble() < 0.5) // a tin can for an ashtray
                Stairwell.Shape(PrimitiveType.Cylinder, parent, new(cx + (float)rnd.NextDouble() * 0.8f - 0.4f, yMid + 0.855f, d - 0.1f),
                    new(0.075f, 0.05f, 0.075f), Mat(PixelArt.Metal, TrimTiling, new Color(2.2f, 2.1f, 1.9f)));

            // Cast-iron radiator under the sill, fed from the riser on the left.
            float ry = yMid + 0.42f;
            var paint = Lit(RadiatorPaint);
            Block("Radiator", parent, new(cx, ry, d - 0.07f), new(0.9f, 0.5f, 0.09f), Vector3.forward, Mat(PixelArt.Radiator), paint);
            Box("Radiator_Pipe", parent, new(cx - 0.535f, ry + 0.18f, d - 0.05f), new(0.17f, 0.03f, 0.03f), paint, false, false);
            Box("Radiator_Pipe", parent, new(cx - 0.535f, ry - 0.18f, d - 0.05f), new(0.17f, 0.03f, 0.03f), paint, false, false);

            var go = new GameObject("WindowLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new(cx, yMid + 1.3f, d - 0.5f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 2.6f;
            light.intensity = WindowIntensity;
            light.color = new(0.5f, 0.6f, 0.85f);
            light.shadows = LightShadows.None;
        }

        // ---------- wall skin ----------

        /// <summary>
        /// Green paint on one stretch of wall, between two straight lines: the bottom goes lo0 → lo1 and
        /// the top hi0 → hi1 from the stretch's start to its end ("зелёная краска до половины стены").
        /// </summary>
        readonly struct Band
        {
            public readonly float Lo0, Lo1, Hi0, Hi1;
            Band(float lo0, float lo1, float hi0, float hi1) { Lo0 = lo0; Lo1 = lo1; Hi0 = hi0; Hi1 = hi1; }
            /// <summary>On a landing: from the floor up to 1.5 m.</summary>
            public static Band Flat(float floorY) => new(floorY, floorY, floorY + PaintHeight, floorY + PaintHeight);
            /// <summary>Along a flight: from 0.5 m below the stair line to 1.5 m above it.</summary>
            public static Band Along(float line0, float line1) => new(line0 - 0.5f, line1 - 0.5f, line0 + PaintHeight, line1 + PaintHeight);
            /// <summary>The part of the band from t0 to t1 of its stretch (0 = start, 1 = end).</summary>
            public Band Part(float t0, float t1) =>
                new(Mathf.Lerp(Lo0, Lo1, t0), Mathf.Lerp(Lo0, Lo1, t1), Mathf.Lerp(Hi0, Hi1, t0), Mathf.Lerp(Hi0, Hi1, t1));
        }

        const int SkinWhite = 0, SkinPaint = 1, SkinLine = 2, SkinConcrete = 3;
        const float BackstopDepth = 0.03f, BackstopBias = 4f;

        /// <summary>
        /// The visible inside of the four walls as one mesh: bare concrete in the basement, then whitewash,
        /// paint and a dark line on its top edge, stretch by stretch, so no surface lies over another.
        /// Where stretches meet, snapped vertices leave pixel cracks; a copy of the skin a little deeper in
        /// the wall, pushed back in depth, fills them with the same colours instead of black.
        /// </summary>
        void BuildSkin(Transform root, float bottom, float top)
        {
            float half = FloorHeight * 0.5f;
            var landings = new List<Band>();
            var mids = new List<Band>();
            var flightsA = new List<Band>();
            var flightsB = new List<Band>();
            var windows = new List<Vector2>();
            for (int k = 0; k < Floors; k++)
            {
                float y0 = k * FloorHeight;
                landings.Add(Band.Flat(y0));
                if (k == Floors - 1) continue;
                mids.Add(Band.Flat(y0 + half));
                flightsA.Add(Band.Along(y0, y0 + half));                // up along the right wall towards the window
                flightsB.Add(Band.Along(y0 + FloorHeight, y0 + half));  // up along the left wall back to the doors
                windows.Add(new(y0 + half + WindowBottom, y0 + half + WindowTop));
            }

            // The тамбур under the first mid landing and the steps down to it along the left wall, painted too.
            var hall = Band.Flat(EntryY);
            float te = (EntryZ - ZA0) / (ZA1 - ZA0);
            var hallMids = mids.Prepend(hall).ToList();
            var stepsDown = flightsB.Select(b => b.Part(0f, te)).Prepend(Band.Along(0f, EntryY)).ToList();
            var hallB = flightsB.Select(b => b.Part(te, 1f)).Prepend(hall).ToList();

            var m = new MeshParts(4);
            var back = new MeshParts(4);
            float w = Width, d = Depth, wx0 = w / 2 - WindowHalfWidth, wx1 = w / 2 + WindowHalfWidth;
            if (Building.Elevator) HallSkin(m, back, landings, bottom, top);
            else if (Dorm) CorridorSkin(m, back, landings, bottom, top);
            else SkinStretch(m, back, Vector3.zero, Vector3.right, Vector3.forward, 0f, w, landings, bottom, top);           // back wall, doors
            SkinStretch(m, back, new(0f, 0f, d), Vector3.right, Vector3.back, 0f, wx0, hallMids, bottom, top);               // front wall, windows
            SkinStretch(m, back, new(0f, 0f, d), Vector3.right, Vector3.back, wx0, wx1, hallMids, bottom, top, windows);
            SkinStretch(m, back, new(0f, 0f, d), Vector3.right, Vector3.back, wx1, w, hallMids, bottom, top);
            SkinStretch(m, back, Vector3.zero, Vector3.forward, Vector3.right, 0f, ZA0, landings, bottom, top);              // left wall
            SkinStretch(m, back, Vector3.zero, Vector3.forward, Vector3.right, ZA0, EntryZ, stepsDown, bottom, top);
            SkinStretch(m, back, Vector3.zero, Vector3.forward, Vector3.right, EntryZ, ZA1, hallB, bottom, top);
            SkinStretch(m, back, Vector3.zero, Vector3.forward, Vector3.right, ZA1, d, hallMids, bottom, top);
            SkinStretch(m, back, new(w, 0f, 0f), Vector3.forward, Vector3.left, 0f, ZA0, landings, bottom, top);            // right wall
            SkinStretch(m, back, new(w, 0f, 0f), Vector3.forward, Vector3.left, ZA0, ZA1, flightsA, bottom, top);
            SkinStretch(m, back, new(w, 0f, 0f), Vector3.forward, Vector3.left, ZA1, d, hallMids, bottom, top);
            m.Build("Skin", root, new[] { whitewash, greenPaint, paintLine, concrete }, false);
            back.Build("Skin_Backstop", root, new[]
            {
                Mat(PixelArt.Whitewash, WallTiling, null, false, 0f, BackstopBias), Mat(PixelArt.Paint(Building.Paint), WallTiling, null, false, 0f, BackstopBias),
                Mat(null, 0f, PaintLine, false, 0f, BackstopBias), Mat(PixelArt.Concrete, WallTiling, null, false, 0f, BackstopBias),
            }, false);
        }

        /// <summary>
        /// One stretch of wall from u0 to u1 along `along`, bottom to top. Bands go bottom-up and must
        /// not overlap. Holes (y ranges, for windows) are cut where every boundary is level.
        /// </summary>
        static void SkinStretch(MeshParts m, MeshParts back, Vector3 origin, Vector3 along, Vector3 normal, float u0, float u1,
                                List<Band> bands, float bottom, float top, List<Vector2> holes = null)
        {
            void Piece(int sub, float b0, float b1, float t0, float t1)
            {
                if (holes == null || b0 != b1 || t0 != t1) { Quad(sub, b0, b1, t0, t1); return; }
                float y = b0;
                foreach (var hole in holes)
                {
                    if (hole.y <= y || hole.x >= t0) continue;
                    if (hole.x > y) Quad(sub, y, y, hole.x, hole.x);
                    y = hole.y;
                }
                if (t0 > y) Quad(sub, y, y, t0, t0);
            }

            void Quad(int sub, float b0, float b1, float t0, float t1)
            {
                if (t0 - b0 < 1e-4f && t1 - b1 < 1e-4f) return;
                Vector3 a = origin + along * u0 + Vector3.up * b0, b = origin + along * u1 + Vector3.up * b1;
                Vector3 c = origin + along * u1 + Vector3.up * t1, d = origin + along * u0 + Vector3.up * t0;
                m.Quad(sub, a, b, c, d, normal);
                Vector3 deeper = -normal * BackstopDepth;
                back.Quad(sub, a + deeper, b + deeper, c + deeper, d + deeper, normal);
            }

            // Bare concrete up to the basement's top, or to the first band where it starts lower (the тамбур).
            float p0 = Mathf.Min(BasementTop, bands[0].Lo0), p1 = Mathf.Min(BasementTop, bands[0].Lo1);
            Piece(SkinConcrete, bottom, bottom, p0, p1);
            foreach (var b in bands)
            {
                Piece(SkinWhite, p0, p1, b.Lo0, b.Lo1);
                Piece(SkinPaint, b.Lo0, b.Lo1, b.Hi0 - PaintLineWidth, b.Hi1 - PaintLineWidth);
                Piece(SkinLine, b.Hi0 - PaintLineWidth, b.Hi1 - PaintLineWidth, b.Hi0, b.Hi1);
                p0 = b.Hi0;
                p1 = b.Hi1;
            }
            Piece(SkinWhite, p0, p1, top, top);
        }

        /// <summary>
        /// The walls of a mid landing: mailboxes and the house notices on the first one (лор: the ЖЭК
        /// did not change the lamps), an electrical panel on the others.
        /// </summary>
        void MidLandingWalls(Transform p, int k, float yMid, System.Random rnd)
        {
            float zc = (ZA1 + Depth) / 2 - 0.05f;
            if (k == 0)
            {
                Block("Mailboxes", p, new(0.06f, yMid + 1.25f, zc), new(0.64f, 0.48f, 0.12f), Vector3.left,
                      Mat(PixelArt.Mailboxes), Lit(new Color(0.2f, 0.24f, 0.28f)));

                float x = Width - 0.008f;
                Paper("Notice_Doors", p, new(x, yMid + 1.42f, ZA1 + 0.22f), Vector3.right, PixelArt.NoticeDoors, (float)rnd.NextDouble() * 4f - 2f);
                Paper("Notice_Lamps", p, new(x, yMid + 1.36f, ZA1 + 0.56f), Vector3.right, PixelArt.NoticeLamps, (float)rnd.NextDouble() * 6f - 3f);
                Paper("Notice_Garage", p, new(x, yMid + 1.48f, ZA1 + 0.88f), Vector3.right, PixelArt.NoticeGarage, (float)rnd.NextDouble() * 6f - 3f);
            }
            else if (stashTries.TryGetValue(k, out var tries)) OpenPanel(p, k, new(0.1f, yMid + 1.4f, zc), tries);
            else
            {
                Block("ElectricPanel", p, new(0.05f, yMid + 1.4f, zc), new(0.4f, 0.6f, 0.1f), Vector3.left,
                      Mat(PixelArt.ElectricPanel), Lit(new Color(0.3f, 0.31f, 0.29f)));
            }
        }

        /// <summary>
        /// The same panel with its door hanging open: dark inside, the meter, two plug fuses, wires, and on the
        /// bottom a red matchbox. `front` is the middle of its front face (on the left wall).
        /// </summary>
        void OpenPanel(Transform p, int k, Vector3 front, bool[] tries)
        {
            var t = Group("ElectricPanel_Open", p);
            t.localPosition = front;
            var steel = Lit(new Color(0.3f, 0.31f, 0.29f));
            Block("Box", t, new(-0.05f, 0f, 0f), new(0.4f, 0.6f, 0.1f), Vector3.left, Lit(new Color(0.06f, 0.06f, 0.055f)), steel);
            Box("Meter", t, new(0.006f, 0.13f, 0.05f), new(0.012f, 0.13f, 0.11f), Lit(new Color(0.48f, 0.47f, 0.43f)), false, false);
            Box("Meter_Dial", t, new(0.013f, 0.15f, 0.05f), new(0.004f, 0.035f, 0.075f), Lit(new Color(0.1f, 0.1f, 0.1f)), false, false);
            for (int i = 0; i < 2; i++) // пробки: ceramic fuses, the plug end out
            {
                float z = -0.12f + i * 0.07f;
                Shape(PrimitiveType.Cylinder, t, new(0.012f, -0.04f, z), new(0.045f, 0.012f, 0.045f), Lit(new Color(0.78f, 0.76f, 0.7f)))
                    .localRotation = Quaternion.Euler(0f, 0f, 90f);
                Shape(PrimitiveType.Cylinder, t, new(0.026f, -0.04f, z), new(0.028f, 0.004f, 0.028f), Lit(new Color(0.08f, 0.08f, 0.08f)))
                    .localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            Box("Wire", t, new(0.004f, -0.13f, -0.02f), new(0.008f, 0.012f, 0.3f), Lit(new Color(0.05f, 0.05f, 0.05f)), false, false)
                .localRotation = Quaternion.Euler(25f, 0f, 0f);
            var box = Box("Matchbox", t, new(0.02f, -0.27f, 0.09f), new(0.036f, 0.016f, 0.052f), Lit(new Color(0.55f, 0.15f, 0.07f)), false, false);

            var hinge = Group("Hinge", t); // on the window side, so the door opens toward the stairs up
            hinge.localPosition = new(0f, 0f, 0.2f);
            Box("Door", hinge, new(0.008f, 0f, -0.2f), new(0.016f, 0.6f, 0.4f), Mat(PixelArt.ElectricPanel), false, false);

            var trigger = t.gameObject.AddComponent<BoxCollider>(); // easy to reach into, even in the dark
            trigger.isTrigger = true;
            trigger.center = new(0.12f, -0.05f, 0f);
            trigger.size = new(0.3f, 0.8f, 0.6f);
            var stash = t.gameObject.AddComponent<Stash>();
            stash.Setup(k, tries, hinge, box.gameObject);
            Stashes.Add(stash);
        }

        /// <summary>
        /// A sliding lattice gate at the foot of the flight up from a mid landing, folded against the wall, its track
        /// overhead: <see cref="Grate"/>. On the landing side of the first step, so it never cuts into the stairs.
        /// </summary>
        void BuildGrate(Transform p, int k, float yMid)
        {
            var t = Group("Grate", p);
            t.localPosition = new(0f, yMid, ZA1 + 0.04f);
            var iron = Lit(new Color(0.12f, 0.13f, 0.12f));
            Box("Track", t, new(Grate.Width * 0.5f, Grate.Height + 0.03f, 0f), new(Grate.Width, 0.04f, 0.05f), iron, false, false);
            var bars = new Transform[Grate.BarCount];
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = Group("Upright", t);
                Box("Bar", bars[i], new(0f, Grate.Height * 0.5f, 0f), new(0.02f, Grate.Height, 0.02f), iron, false, false);
                Box("Knuckle", bars[i], new(0f, Grate.Height * 0.5f, 0f), new(0.035f, 0.05f, 0.03f), iron, false, false);
            }
            Box("Handle", bars[^1], new(0f, 1.05f, -0.04f), new(0.03f, 0.18f, 0.03f), iron, false, false);
            var gate = t.gameObject.AddComponent<Grate>();
            gate.Setup(k, bars);
            Grates.Add(gate);
        }

        /// <summary>Marker on some flight walls, about a hand's height above the steps; the last flight says НЕ БЕГИ.</summary>
        void FlightGraffiti(Transform p, int k, float y0, float yMid, float yNext, System.Random rnd)
        {
            for (int flight = 0; flight < 2; flight++)
            {
                bool last = k == Floors - 2 && flight == 1;
                if (!last && rnd.NextDouble() < 0.45) continue;
                int line = last ? -1 : rnd.Next(Graffiti.Length + 2); // the two past the end: a girl's name
                string text = last ? LastFlightGraffiti
                    : line < Graffiti.Length ? Graffiti[line]
                    : GirlNames[names.Next(GirlNames.Length)] + " " + GirlGraffitiWord;
                var ink = last ? MarkerRed : rnd.NextDouble() < 0.5 ? MarkerBlue : MarkerBlack;
                float f = 0.3f + (float)rnd.NextDouble() * 0.4f, texelsPerMetre = last ? 80f : 110f;
                bool a = flight == 0;
                float z = a ? Mathf.Lerp(ZA0, ZA1, f) : Mathf.Lerp(ZA1, ZA0, f);
                float y = (a ? Mathf.Lerp(y0, yMid, f) : Mathf.Lerp(yMid, yNext, f)) + 1.15f + (float)rnd.NextDouble() * 0.3f;
                var tex = PixelArt.Graffiti(text, ink);
                Decal("Graffiti", p, new(a ? Width - 0.01f : 0.01f, y, z), a ? Vector3.right : Vector3.left,
                      new Vector2(tex.width, tex.height) / texelsPerMetre, Mat(tex, 0f, null, false, 0.5f, DecalBias, true, false),
                      (float)rnd.NextDouble() * 10f - 5f); // not affine: seen along the wall, it would swell as you come up to it
            }
        }

        /// <summary>A sheet of paper taped to a wall or a door, about 240 texels per metre.</summary>
        void Paper(string name, Transform parent, Vector3 pos, Vector3 intoWall, Texture2D tex, float roll) =>
            Decal(name, parent, pos, intoWall, new Vector2(tex.width, tex.height) / 240f, Mat(tex, 0f, null, false, 0f, DecalBias), roll);

        /// <summary>
        /// A textured quad flat on a surface; intoWall points into the surface (parent space), up is the
        /// quad's up (needed when the surface is a floor or a ceiling).
        /// </summary>
        static Transform Decal(string name, Transform parent, Vector3 pos, Vector3 intoWall, Vector2 size, Material mat,
                               float roll = 0f, Vector3? up = null)
        {
            var t = Shape(PrimitiveType.Quad, parent, pos, new Vector3(size.x, size.y, 1f), mat);
            t.name = name;
            t.localRotation = Quaternion.LookRotation(intoWall, up ?? Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            return t;
        }

        static Mesh blockMesh, leafMesh, doormatMesh, windowMesh;

        /// <summary>
        /// Swaps the mesh of a cube or quad primitive for the same shape cut into cells (GridMesh), built
        /// once and shared by everything with that look.
        /// </summary>
        static void Cut(Transform primitive, ref Mesh cached, int nx, int ny, int nz)
        {
            var filter = primitive.GetComponent<MeshFilter>();
            if (cached == null) cached = GridMesh(filter.sharedMesh, nx, ny, nz, primitive.name);
            filter.sharedMesh = cached;
        }

        /// <summary>
        /// Unity's unit cube or quad, same UVs, with each face cut into cells: nx × ny × nz along x, y, z. Affine
        /// mapping bends a texture along the diagonal of a big triangle seen up close; small cells keep the
        /// bend small. Neighbouring faces share the cuts on their common edges, so snapped vertices leave no cracks.
        /// </summary>
        static Mesh GridMesh(Mesh primitive, int nx, int ny, int nz, string name)
        {
            Vector3[] v = primitive.vertices, n = primitive.normals;
            Vector2[] uv = primitive.uv;
            int Cells(Vector3 edge) => Mathf.Abs(edge.x) > 0.5f ? nx : Mathf.Abs(edge.y) > 0.5f ? ny : nz;
            var m = new MeshParts(1);
            foreach (var face in Enumerable.Range(0, v.Length).GroupBy(i => n[i]))
            {
                Vector3 Corner(float u, float w) => v[face.First(i => uv[i] == new Vector2(u, w))];
                Vector3 a = Corner(0f, 0f), b = Corner(1f, 0f), c = Corner(1f, 1f), d = Corner(0f, 1f);
                m.Grid(0, a, b, c, d, face.Key, Cells(b - a), Cells(d - a));
            }
            return m.ToMesh(name);
        }

        /// <summary>
        /// A box against a wall whose front (the face toward the room) shows a texture by mesh UV while
        /// the other faces are plain: mailboxes, panels, radiators. size is width, height, depth.
        /// </summary>
        static Transform Block(string name, Transform parent, Vector3 center, Vector3 size, Vector3 intoWall, Material front, Material sides)
        {
            if (blockMesh == null)
            {
                var m = new MeshParts(2);
                Vector3 x = Vector3.right * 0.5f, y = Vector3.up * 0.5f, z = Vector3.forward * 0.5f;
                m.Quad(0, -x - y - z, x - y - z, x + y - z, -x + y - z, Vector3.back); // front, uv upright
                m.Quad(1, -x - y + z, x - y + z, x + y + z, -x + y + z, Vector3.forward);
                m.Quad(1, -x - y - z, -x - y + z, -x + y + z, -x + y - z, Vector3.left);
                m.Quad(1, x - y - z, x - y + z, x + y + z, x + y - z, Vector3.right);
                m.Quad(1, -x + y - z, x + y - z, x + y + z, -x + y + z, Vector3.up);
                m.Quad(1, -x - y - z, x - y - z, x - y + z, -x - y + z, Vector3.down);
                blockMesh = m.ToMesh("Block");
            }
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = center;
            t.localRotation = Quaternion.LookRotation(intoWall);
            t.localScale = size;
            go.GetComponent<MeshFilter>().sharedMesh = blockMesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { front, sides };
            r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        /// <summary>Seven-segment digits made of thin boxes; parent's +x is the reader's right.</summary>
        void SevenSeg(Transform parent, string text, float h, float w, float s, Material m)
        {
            const float depth = 0.004f;
            float pitch = w * 1.4f, x0 = -(text.Length - 1) * pitch * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                int digit = text[i] - '0';
                if (digit < 0 || digit > 9) continue;
                float cx = x0 + i * pitch;
                foreach (char c in Segments[digit])
                {
                    Vector3 pos, size;
                    switch (c)
                    {
                        case 'a': pos = new(0f, h / 2 - s / 2, 0f); size = new(w, s, depth); break;
                        case 'b': pos = new(w / 2 - s / 2, h / 4, 0f); size = new(s, h / 2, depth); break;
                        case 'c': pos = new(w / 2 - s / 2, -h / 4, 0f); size = new(s, h / 2, depth); break;
                        case 'd': pos = new(0f, -h / 2 + s / 2, 0f); size = new(w, s, depth); break;
                        case 'e': pos = new(-w / 2 + s / 2, -h / 4, 0f); size = new(s, h / 2, depth); break;
                        case 'f': pos = new(-w / 2 + s / 2, h / 4, 0f); size = new(s, h / 2, depth); break;
                        default: pos = Vector3.zero; size = new(w, s, depth); break;
                    }
                    pos.x += cx;
                    Box("Seg", parent, pos, size, m, false, false);
                }
            }
        }

        // ---------- primitives ----------

        Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        Transform Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, bool collider = true, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = center;
            t.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            else r.enabled = false;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (!collider) DestroyImmediate(go.GetComponent<Collider>()); // immediate: no stray colliders on the first frame
            return t;
        }

        /// <summary>A box stretched from a to b (local z along the beam).</summary>
        Transform Beam(string name, Transform parent, Vector3 a, Vector3 b, float width, float height, Material mat, bool collider)
        {
            var t = Box(name, parent, (a + b) * 0.5f, new(width, height, Vector3.Distance(a, b)), mat, collider, mat != null);
            t.localRotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            return t;
        }

        /// <summary>A collider-free primitive for figures and props.</summary>
        public static Transform Shape(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Material mat, bool shadows = false)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        /// <summary>
        /// A PS1 material, shared by everything with the same look. tiling &gt; 0 maps the texture by world
        /// position (repeats per metre, for boxes of any size); 0 uses the mesh UV with affine warp, unless
        /// affine is false (writing that must stay readable up close).
        /// </summary>
        public Material Mat(Texture tex, float tiling = 0f, Color? tint = null, bool unlit = false, float cutoff = 0f, float bias = 0f,
                            bool fog = true, bool affine = true)
        {
            if (tex == null) tex = Texture2D.whiteTexture;
            var key = (tex, tiling, tint ?? Color.white, unlit, cutoff, bias, fog, affine);
            if (!mats.TryGetValue(key, out var m))
            {
                m = new Material(baseMat) { name = $"PS1_{tex.name}_{ColorUtility.ToHtmlStringRGB(key.Item3)}" };
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", key.Item3);
                m.SetFloat("_Tiling", tiling);
                m.SetFloat("_Affine", affine ? 1f : 0f);
                m.SetFloat("_Unlit", unlit ? 1f : 0f);
                m.SetFloat("_Cutoff", cutoff);
                m.SetFloat("_ZBias", bias);
                m.SetFloat("_Fog", fog ? 1f : 0f);
                mats[key] = m;
            }
            return m;
        }

        public Material Lit(Color c) => Mat(null, 0f, c);

        /// <summary>Collects quads into submeshes and makes a renderer of them.</summary>
        sealed class MeshParts
        {
            readonly List<Vector3> verts = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int>[] tris;

            public MeshParts(int submeshes)
            {
                tris = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) tris[i] = new List<int>();
            }

            /// <summary>
            /// Quad a-b-c-d (in order around its edge) facing `normal`; uv runs a(0,0) b(1,0) c(1,1) d(0,1),
            /// or over `uv` (a at its min, c at its max).
            /// </summary>
            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Rect? uv = null)
            {
                var r = uv ?? new Rect(0f, 0f, 1f, 1f);
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new(r.xMin, r.yMin)); uvs.Add(new(r.xMax, r.yMin)); uvs.Add(new(r.xMax, r.yMax)); uvs.Add(new(r.xMin, r.yMax));
                for (int k = 0; k < 4; k++) normals.Add(normal);
                var t = tris[sub];
                Vector3 face = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a); // also right if one half is degenerate
                if (Vector3.Dot(face, normal) >= 0f) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            /// <summary>Quad a-b-c-d cut into nu × nv cells (nu along a→b), uv 0..1 over the whole quad as in Quad.</summary>
            public void Grid(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int nu, int nv)
            {
                Vector3 P(int x, int y) => Vector3.Lerp(Vector3.Lerp(a, b, x / (float)nu), Vector3.Lerp(d, c, x / (float)nu), y / (float)nv);
                for (int y = 0; y < nv; y++)
                    for (int x = 0; x < nu; x++)
                        Quad(sub, P(x, y), P(x + 1, y), P(x + 1, y + 1), P(x, y + 1), normal,
                             Rect.MinMaxRect(x / (float)nu, y / (float)nv, (x + 1) / (float)nu, (y + 1) / (float)nv));
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = tris.Length;
                for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }

            public Transform Build(string name, Transform parent, Material[] materials, bool shadows)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = ToMesh(name);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go.transform;
            }
        }
        public Material Unlit(Color c) => Mat(null, 0f, c, true);
    }
}
