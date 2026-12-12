using System.Collections.Generic;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The новостройка's lift. Called from a landing (E at the button by its doors) it comes from wherever the red
    /// display says it is; in the cabin E on a floor's button takes you there, SecondsPerFloor a floor: much faster than
    /// your feet and than the creature. What it costs: the wait (a motion sensor goes dark under someone standing still),
    /// the noise (every bang and every second of the motor a player called makes the creature hurry, as after running),
    /// and the chance to stop between floors for StuckMin–StuckMaxSeconds with the cabin light out, while it climbs the
    /// stairs outside the shaft. The cabin's light is not a lamp: it never holds the creature. The creature does not
    /// use the lift. Inside, the feet stay put while it moves, but you can look round, listen and use the phone.
    /// In the новостройка it also comes by itself once (Level.ScareKind.Lift, <see cref="Visit"/>): to the landing
    /// above the player, open, its light stuttering, nobody in it, and then down to the basement, «П».
    /// </summary>
    public class Lift : MonoBehaviour
    {
        [Tooltip("Секунд на этаж на ходу (ногами ≈ 6,6 с, существо 5 с)")] public float SecondsPerFloor = 1.2f;
        [Tooltip("Разгон и торможение, этажей в секунду за секунду")] public float Acceleration = 1.6f;
        [Tooltip("Сколько секунд двери едут")] public float DoorSeconds = 1f;
        [Tooltip("Сколько двери стоят открытыми, если никто не стоит в проёме")] public float OpenSeconds = 4f;
        [Tooltip("Шанс застрять между этажами за поездку с игроком, если ехать от двух этажей")] [Range(0f, 1f)] public float StuckChance = 0.3f;
        public float StuckMinSeconds = 8f, StuckMaxSeconds = 14f;
        [Tooltip("Сколько секунд существо спешит после каждого грохота лифта, который вызвал игрок")] public float NoiseSeconds = 1.5f;

        /// <summary>The cabin's stop below the first floor: the basement, «П» on the displays.</summary>
        public const int Basement = -1;
        const float LeafTravel = 0.4f, CabinLeafTravel = 0.45f, VisitOpenSeconds = 5f;

        /// <summary>The lift's doors on one landing.</summary>
        public sealed class Landing
        {
            public Transform Left, Right;
            public Renderer[] Digits;
            public LiftCall Call;
        }

        enum State { Idle, Opening, Open, Closing, Moving, Stuck }

        /// <summary>The cabin's floor: 0 is the first floor, −1 the basement; between floors while it moves.</summary>
        public float At { get; private set; }
        /// <summary>The floor it stands at (or is nearest to).</summary>
        public int Stop => Mathf.RoundToInt(At);
        public bool IsMoving => state == State.Moving;
        public bool IsStuck => state == State.Stuck;
        /// <summary>The player rides it: from its start until its doors open again.</summary>
        public bool Carrying => carrying;
        /// <summary>The player stands in the cabin.</summary>
        public bool PlayerInside { get; private set; }
        /// <summary>Doors open (or opening) at its stop.</summary>
        public bool DoorsOpen => state is State.Open or State.Opening;
        /// <summary>Rides with the player in it, and how many of them stopped between floors (telemetry).</summary>
        public int Rides { get; private set; }
        public int Stucks { get; private set; }
        /// <summary>Where it is going now, or null.</summary>
        public int? Target => state is State.Moving or State.Stuck ? target : null;

        Stairwell s;
        Transform cabin, cabinLeft, cabinRight;
        Landing[] landings;
        Renderer[] cabinDigits;
        LiftButton[] buttons;
        Light lamp;
        Renderer plafond;
        Material plafondOn, plafondOff;
        AudioSource motor, sounds;
        Vector3 leftClosed, rightClosed, cabinLeftClosed, cabinRightClosed;
        readonly List<int> queue = new();
        readonly HashSet<int> called = new(); // floors called from their landing: their LED is lit until it gets there
        State state;
        float doors, timer, speed, stuckAt = float.NaN, noiseTimer, flicker, lampLevel = 1f, baseIntensity;
        int target, shown = int.MinValue, chosen = int.MinValue;
        bool noisy, visiting, carrying;
        Vector3 seat; // where the riding player stands, in the cabin's space

        public void Setup(Stairwell building, Transform cabinTransform, Landing[] landingDoors, Transform leftLeaf, Transform rightLeaf,
                          Renderer[] insideDigits, Light cabinLight, Renderer plafondRenderer, Material on, Material off, LiftButton[] panel, int startFloor)
        {
            s = building;
            cabin = cabinTransform;
            landings = landingDoors;
            cabinLeft = leftLeaf;
            cabinRight = rightLeaf;
            cabinDigits = insideDigits;
            lamp = cabinLight;
            baseIntensity = lamp.intensity;
            plafond = plafondRenderer;
            plafondOn = on;
            plafondOff = off;
            buttons = panel;
            foreach (var b in buttons) b.Lift = this;
            foreach (var l in landings) l.Call.Lift = this;
            leftClosed = landings.Length > 0 ? landings[0].Left.localPosition : Vector3.zero;
            rightClosed = landings.Length > 0 ? landings[0].Right.localPosition : Vector3.zero;
            cabinLeftClosed = cabinLeft.localPosition;
            cabinRightClosed = cabinRight.localPosition;

            motor = Sfx.Make3D(cabin.gameObject, 1f, 24f, Bus.World);
            motor.rolloffMode = AudioRolloffMode.Linear;
            motor.clip = Sfx.LiftHum;
            motor.loop = true;
            motor.volume = 0.55f;
            sounds = Sfx.Make3D(cabin.gameObject, 1.5f, 26f, Bus.World);
            sounds.rolloffMode = AudioRolloffMode.Linear;

            At = startFloor;
            Place();
            ShowFloor();
        }

        // ---------- what the buttons ask ----------

        /// <summary>A landing's call: open here if it stands here, else come (after what it was already asked).</summary>
        public void Request(int floor)
        {
            noisy = true;
            if (floor == Stop && state is State.Idle or State.Closing or State.Open or State.Opening)
            {
                if (state is State.Idle or State.Closing) Open();
                else timer = Mathf.Max(timer, OpenSeconds);
                return;
            }
            if (!queue.Contains(floor)) queue.Add(floor);
            called.Add(floor);
        }

        /// <summary>A button in the cabin: that floor before anything else; its own floor opens the doors.</summary>
        public void Go(int floor)
        {
            if (state is State.Moving or State.Stuck) return;
            noisy = true;
            visiting = false;
            if (floor == Stop)
            {
                if (state is State.Idle or State.Closing) Open();
                return;
            }
            queue.Remove(floor);
            queue.Insert(0, floor);
            chosen = floor;
            if (state is State.Open or State.Opening) Close();
        }

        /// <summary>Whether the cabin's button for `floor` would do anything now.</summary>
        public bool CanGo(int floor) => PlayerInside && state is not (State.Moving or State.Stuck)
                                        && (floor != Stop || state is State.Idle or State.Closing);

        /// <summary>A landing's button would do anything now: it is not here with its doors open, and not called already.</summary>
        public bool CanCall(int floor) => !PlayerInside && !called.Contains(floor) && !(floor == Stop && DoorsOpen && state != State.Moving);

        public bool IsCalled(int floor) => called.Contains(floor) || chosen == floor;

        /// <summary>
        /// The scare: it comes to `floor` by itself, opens with its light stuttering, nobody in it, and closes and goes
        /// down to the basement. Not while the player rides it; called off if the player gets in.
        /// </summary>
        public void Visit(int floor)
        {
            if (PlayerInside || state is State.Moving or State.Stuck || floor < 0 || floor >= landings.Length) return;
            visiting = true;
            noisy = false;
            queue.Clear();
            called.Clear();
            if (floor == Stop) Open();
            else queue.Add(floor);
        }

        // ---------- the machine ----------

        void Update()
        {
            var director = GameDirector.Instance;
            var player = director != null ? director.Player : null;
            float dt = Time.deltaTime;
            Vector3 p = player != null ? transform.InverseTransformPoint(player.transform.position) : new Vector3(99f, 0f, 99f); // in the lift's frame
            float floorY = At * s.FloorHeight;
            PlayerInside = p.x > Stairwell.CabinX0 - 0.05f && p.x < Stairwell.CabinX1 + 0.05f && p.z < Stairwell.CabinZ0 + 0.02f
                           && p.z > Stairwell.CabinZ1 - 0.05f && p.y > floorY - 0.4f && p.y < floorY + 1.2f;
            bool inDoorway = p.x > Stairwell.LiftX0 - 0.1f && p.x < Stairwell.LiftX1 + 0.1f && p.z > Stairwell.CabinZ0 - 0.15f && p.z < 0.15f
                             && Mathf.Abs(p.y - floorY) < 0.6f;
            if (PlayerInside && visiting) visiting = false; // they got in: it waits for a button like any lift

            switch (state)
            {
                case State.Idle:
                    if (queue.Count == 0) break;
                    if (queue[0] == Stop)
                    {
                        queue.RemoveAt(0);
                        Arrived(Stop);
                        Open();
                    }
                    else
                    {
                        Depart();
                        Board(player);
                    }
                    break;
                case State.Opening:
                    doors = Mathf.MoveTowards(doors, 1f, dt / DoorSeconds);
                    if (doors >= 1f)
                    {
                        state = State.Open;
                        timer = visiting ? VisitOpenSeconds : OpenSeconds;
                    }
                    break;
                case State.Open:
                    timer -= dt;
                    if (inDoorway) timer = Mathf.Max(timer, 1.2f);
                    if (timer <= 0f) Close();
                    break;
                case State.Closing:
                    if (inDoorway && !PlayerInside) // the doors never close on someone stepping in
                    {
                        Open();
                        break;
                    }
                    doors = Mathf.MoveTowards(doors, 0f, dt / DoorSeconds);
                    if (doors > 0f) break;
                    sounds.pitch = Random.Range(0.95f, 1.05f);
                    sounds.PlayOneShot(Sfx.LiftBang, 0.9f);
                    Noise();
                    state = State.Idle;
                    if (visiting)
                    {
                        visiting = false;
                        queue.Clear();
                        queue.Add(Basement);
                    }
                    break;
                case State.Moving:
                    Move(dt);
                    break;
                case State.Stuck:
                    timer -= dt;
                    if (timer <= 0f) Resume();
                    break;
            }

            if (player != null) player.Riding = carrying;
            Look(dt);
        }

        /// <summary>
        /// The riding player goes exactly where the cabin goes, after their own controller has moved them: a long
        /// frame must not drop them through a floor whose collider has not caught up.
        /// </summary>
        void LateUpdate()
        {
            var director = GameDirector.Instance;
            if (!carrying || director == null || director.Player == null) return;
            director.Player.Pin(cabin.TransformPoint(seat));
        }

        void Board(PlayerController player)
        {
            carrying = player != null && PlayerInside;
            if (!carrying) return;
            seat = cabin.InverseTransformPoint(player.transform.position);
            seat.y = Mathf.Max(seat.y, 0.02f);
        }

        void Alight()
        {
            if (!carrying) return;
            carrying = false;
            Physics.SyncTransforms(); // the cabin's floor is where it shows before the controller moves again
            var director = GameDirector.Instance;
            if (director != null && director.Player != null)
            {
                director.Player.Pin(cabin.TransformPoint(seat));
                director.Player.Riding = false;
            }
        }

        void Open()
        {
            state = State.Opening;
            sounds.pitch = 1f;
            sounds.PlayOneShot(Sfx.LiftDoors, 0.7f);
        }

        void Close()
        {
            state = State.Closing;
            sounds.pitch = 0.95f;
            sounds.PlayOneShot(Sfx.LiftDoors, 0.7f);
        }

        void Depart()
        {
            target = queue[0];
            queue.RemoveAt(0);
            state = State.Moving;
            speed = 0f;
            noiseTimer = 0f;
            stuckAt = float.NaN;
            if (PlayerInside)
            {
                Rides++;
                if (Mathf.Abs(target - At) >= 2f && Random.value < StuckChance)
                    stuckAt = Mathf.Lerp(At, target, Random.Range(0.3f, 0.75f));
            }
            sounds.pitch = 1f;
            sounds.PlayOneShot(Sfx.RelayClick, 0.6f);
            motor.pitch = 1f;
            motor.Play();
        }

        void Move(float dt)
        {
            float remaining = Mathf.Abs(target - At), dir = Mathf.Sign(target - At);
            speed = Mathf.Max(0.08f, Mathf.Min(1f / SecondsPerFloor, Mathf.Sqrt(2f * Acceleration * remaining), speed + Acceleration * dt));
            At += dir * Mathf.Min(remaining, speed * dt);
            bool stuck = !float.IsNaN(stuckAt) && (dir > 0f ? At >= stuckAt : At <= stuckAt);
            if (stuck) At = stuckAt;
            Place();
            motor.pitch = 0.85f + 0.15f * speed * SecondsPerFloor; // winds up and down with the speed

            if ((noiseTimer -= dt) <= 0f)
            {
                noiseTimer = 1f;
                Noise();
            }
            if (stuck) Jam();
            else if (Mathf.Abs(target - At) < 1e-4f)
            {
                At = target;
                Place();
                motor.Stop();
                sounds.pitch = 1f;
                sounds.PlayOneShot(Sfx.LiftStop, 0.7f);
                Arrived(target);
                Alight();
                if (target == Basement) state = State.Idle; // no doors down there
                else Open();
            }
        }

        void Arrived(int floor)
        {
            called.Remove(floor);
            if (chosen == floor) chosen = int.MinValue;
            if (queue.Count == 0 && !visiting) noisy = false;
        }

        /// <summary>Between floors: the brake drops, the motor dies, the cabin goes dark.</summary>
        void Jam()
        {
            state = State.Stuck;
            stuckAt = float.NaN;
            timer = Random.Range(StuckMinSeconds, StuckMaxSeconds);
            Stucks++;
            motor.Stop();
            sounds.pitch = 0.9f;
            sounds.PlayOneShot(Sfx.LiftStop, 1f);
        }

        void Resume()
        {
            state = State.Moving;
            speed = 0f;
            flicker = 0.7f;
            sounds.pitch = 1f;
            sounds.PlayOneShot(Sfx.RelayClick, 0.9f);
            motor.Play();
        }

        /// <summary>A player's call makes it loud: the creature hurries as after running.</summary>
        void Noise()
        {
            if (!noisy || GameDirector.Instance == null) return;
            GameDirector.Instance.OnNoise(NoiseSeconds);
        }

        // ---------- what it looks like ----------

        void Place() => cabin.localPosition = new Vector3(0f, At * s.FloorHeight, 0f);

        void Look(float dt)
        {
            // The doors: the cabin's always, a landing's only where it stands.
            float ease = Mathf.SmoothStep(0f, 1f, doors);
            cabinLeft.localPosition = cabinLeftClosed + Vector3.left * CabinLeafTravel * ease;
            cabinRight.localPosition = cabinRightClosed + Vector3.right * CabinLeafTravel * ease;
            bool atStop = Mathf.Abs(At - Stop) < 1e-3f;
            for (int k = 0; k < landings.Length; k++)
            {
                float open = atStop && k == Stop ? ease : 0f;
                var l = landings[k];
                l.Left.localPosition = new Vector3(leftClosed.x - LeafTravel * open, l.Left.localPosition.y, leftClosed.z);
                l.Right.localPosition = new Vector3(rightClosed.x + LeafTravel * open, l.Right.localPosition.y, rightClosed.z);
                l.Call.Lit = called.Contains(k);
            }
            foreach (var b in buttons) b.Lit = b.Floor == chosen || state is State.Moving or State.Stuck && b.Floor == target && PlayerInside;

            // Its light: out while it is stuck, stuttering when it came by itself, catching again after a jam.
            float level = 1f;
            if (state == State.Stuck) level = 0f;
            else if (flicker > 0f)
            {
                flicker -= dt;
                level = Random.value < 0.5f ? 0.1f : 1f;
            }
            else if (visiting && state is State.Opening or State.Open) level = Random.value < 0.12f ? Random.Range(0f, 0.3f) : 1f;
            if (Mathf.Abs(level - lampLevel) > 0.01f)
            {
                lampLevel = level;
                lamp.intensity = baseIntensity * level;
                plafond.sharedMaterial = level > 0.35f ? plafondOn : plafondOff;
            }
            // Lit only where it can be seen: its light would go through the shaft walls onto the landings it passes.
            lamp.enabled = lampLevel > 0.01f && (doors > 0f || PlayerInside);
            ShowFloor();
        }

        void ShowFloor()
        {
            int floor = Mathf.RoundToInt(At);
            if (floor == shown) return;
            shown = floor;
            string text = floor <= Basement ? "П" : (floor + 1).ToString();
            foreach (var l in landings) ShowOn(l.Digits, text);
            ShowOn(cabinDigits, text);
        }

        static readonly string[] Segments = { "abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg" };

        /// <summary>Right-aligned text on seven-segment slots (<see cref="Stairwell.DigitSlots"/>): digits and «П».</summary>
        public static void ShowOn(Renderer[] slots, string text)
        {
            int count = slots.Length / 7;
            for (int i = 0; i < count; i++)
            {
                int c = i - (count - text.Length);
                string lit = c < 0 ? "" : text[c] == 'П' ? "abcef" : text[c] >= '0' && text[c] <= '9' ? Segments[text[c] - '0'] : "";
                for (int k = 0; k < 7; k++) slots[i * 7 + k].enabled = lit.IndexOf("abcdefg"[k]) >= 0;
            }
        }
    }

    /// <summary>The button by the lift's doors on a landing: calls it here. Its LED stays red until it comes.</summary>
    public class LiftCall : MonoBehaviour, IInteractable
    {
        [System.NonSerialized] public Lift Lift;
        public int Floor { get; private set; }

        Renderer led;
        Material on, off;
        AudioSource src;
        bool lit;

        public bool Lit
        {
            set
            {
                if (value == lit) return;
                lit = value;
                led.sharedMaterial = lit ? on : off;
            }
        }

        public void Setup(int floor, Renderer ledRenderer, Material ledOn, Material ledOff)
        {
            Floor = floor;
            led = ledRenderer;
            on = ledOn;
            off = ledOff;
            src = Sfx.Make3D(gameObject, 0.6f, 12f, Bus.World);
        }

        public bool Usable(PlayerController player) => Lift != null && !LightButton.GlobalDisabled && Lift.CanCall(Floor);

        public void Interact(PlayerController player)
        {
            src.pitch = Random.Range(1.05f, 1.15f);
            src.PlayOneShot(Sfx.ButtonClick, 0.8f);
            Creature.Heard(Sfx.ButtonClick, 0.8f);
            if (Usable(player)) Lift.Request(Floor);
        }
    }

    /// <summary>A floor's button on the cabin's panel. The one you look at glows faintly; the one pressed, until it gets there.</summary>
    public class LiftButton : MonoBehaviour, IInteractable
    {
        [System.NonSerialized] public Lift Lift;
        public int Floor { get; private set; }
        [System.NonSerialized] public bool Lit;

        Renderer face;
        Material off, on, gazed, current;
        AudioSource src;

        public void Setup(int floor, Renderer faceRenderer, Material faceOff, Material faceOn, Material faceGazed)
        {
            Floor = floor;
            face = faceRenderer;
            off = current = faceOff;
            on = faceOn;
            gazed = faceGazed;
            src = Sfx.Make3D(gameObject, 0.4f, 6f, Bus.World);
        }

        public bool Usable(PlayerController player) => Lift != null && !LightButton.GlobalDisabled && Lift.CanGo(Floor);

        public void Interact(PlayerController player)
        {
            src.pitch = Random.Range(1.1f, 1.2f);
            src.PlayOneShot(Sfx.ButtonClick, 0.6f); // stuck, it only clicks
            if (Usable(player)) Lift.Go(Floor);
        }

        void Update()
        {
            var director = GameDirector.Instance;
            bool looked = director != null && director.Player != null && ReferenceEquals(director.Player.Focus, this);
            var want = Lit ? on : looked ? gazed : off;
            if (want == current) return;
            current = want;
            face.sharedMaterial = want;
        }
    }
}
