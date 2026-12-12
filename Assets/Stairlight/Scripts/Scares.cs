using System.Linq;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// The one unexplained thing of a подъезд (Level.Scare), placed by the director after the building is up (the
    /// editor preview stays clean). Every one of them stays out of the creature's business: no sound of it, no
    /// light that holds it, nothing that tells where it is. They happen once, and only while the attempt is on.
    /// </summary>
    public abstract class Scare : MonoBehaviour
    {
        protected const int IgnoreRaycastLayer = 2;

        protected GameDirector director;
        protected Stairwell s;
        protected PlayerController player;
        protected System.Random rnd;

        protected bool Playing => director != null && director.Current == GameDirector.Phase.Playing;
        protected float PlayerFloor => s.FloorAt(player.transform.position.y);

        /// <summary>A landing lamp switched on by a button or a sensor (the director passes it on).</summary>
        public virtual void OnLight(int floor, int floorPresses) { }

        /// <summary>The scare of `kind` in this building, or null when the building has no place for it.</summary>
        public static Scare Place(GameDirector director, Level.ScareKind kind, int seed)
        {
            var s = director.Stairwell;
            Scare scare = kind switch
            {
                Level.ScareKind.Silhouette => New<SilhouetteScare>(s),
                Level.ScareKind.Peephole => New<PeepholeScare>(s),
                Level.ScareKind.Smoker => New<SmokerScare>(s),
                Level.ScareKind.Lift => s.Lift != null ? New<LiftVisitScare>(s) : null,
                Level.ScareKind.Doppelganger => New<DoppelgangerScare>(s),
                _ => null,
            };
            if (scare == null) return null;
            scare.director = director;
            scare.s = s;
            scare.player = director.Player;
            scare.rnd = new System.Random(seed * 53 + 31);
            if (scare.Setup()) return scare;
            Destroy(scare.gameObject);
            return null;
        }

        static T New<T>(Stairwell s) where T : Scare
        {
            var go = new GameObject(typeof(T).Name);
            go.transform.SetParent(s.transform, false);
            return go.AddComponent<T>();
        }

        /// <summary>Finds its place; false when this building has none.</summary>
        protected abstract bool Setup();

        /// <summary>On the screen (not behind a wall: the walls are not checked, the frame is).</summary>
        protected bool InFrame(Vector3 p, float margin = 0.1f)
        {
            var v = player.Cam.WorldToViewportPoint(p);
            return v.z > 0f && v.x > -margin && v.x < 1f + margin && v.y > -margin && v.y < 1f + margin;
        }

        /// <summary>Seen: in the frame and nothing solid in between.</summary>
        protected bool Seen(Vector3 p) =>
            InFrame(p, 0f) && !Physics.Linecast(player.Cam.transform.position, p, ~(1 << IgnoreRaycastLayer), QueryTriggerInteraction.Ignore);

        protected float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    /// <summary>Хрущёвка: at the first light on SilhouetteFloor, a tall black shadow by the chute a landing above (<see cref="Silhouette"/>).</summary>
    public class SilhouetteScare : Scare
    {
        Silhouette silhouette;
        int floor;
        bool shown;

        protected override bool Setup()
        {
            floor = Mathf.Min(director.SilhouetteFloor - 1, s.Floors - 2);
            if (floor < 1) return false;
            silhouette = Silhouette.Build(s);
            silhouette.transform.SetParent(transform, true);
            return true;
        }

        public override void OnLight(int lit, int floorPresses)
        {
            if (shown || lit != floor || floorPresses != 1) return;
            shown = true;
            silhouette.Show(s.ChuteSpot(floor), s.transform.rotation * Quaternion.LookRotation(Vector3.back), s.Lamps[floor], player);
        }
    }

    /// <summary>
    /// Панелька: a lit flat's peephole on the way up. Come close and it goes dark, with the tick of its cover from
    /// inside: someone is looking. Go on up, and behind your back the door opens a crack on a dark hall, the light
    /// under it gone. Come back to it and it is pulled shut from inside.
    /// </summary>
    public class PeepholeScare : Scare
    {
        const float Near = 2f, Gone = 3.2f, Back = 2.4f;

        enum Step { Lit, Watching, Ajar, Shut }

        ApartmentDoor door;
        Renderer lens;
        int floor;
        Step step;
        float away;

        protected override bool Setup()
        {
            var doors = s.QuietLitDoors.Where(d => s.FloorOf(d.Number) is var k && k >= 1 && k <= s.Floors - 2).ToList();
            if (doors.Count == 0) return false;
            door = doors[rnd.Next(doors.Count)];
            floor = s.FloorOf(door.Number);
            lens = Stairwell.PeepholeOf(door);
            return lens != null;
        }

        void Update()
        {
            if (!Playing || step == Step.Shut) return;
            Vector3 at = door.transform.position;
            float pf = PlayerFloor, distance = Flat(player.transform.position, at);
            bool here = Mathf.Abs(pf - floor) < 0.35f;
            switch (step)
            {
                case Step.Lit:
                    if (here && distance < Near)
                    {
                        lens.sharedMaterial = s.PeepholeShut;
                        door.Play(Sfx.PeepholeCover, 0.8f, Random.Range(0.95f, 1.05f));
                        step = Step.Watching;
                    }
                    break;
                case Step.Watching:
                    // Gone up the flight, a while, and not looking: the door is found open, never seen opening.
                    away = !here || distance > Gone ? away + Time.deltaTime : 0f;
                    if (away > 1.5f && pf > floor + 0.2f && !InFrame(at + Vector3.up)) Open();
                    break;
                case Step.Ajar:
                    if (here && distance < Back)
                    {
                        door.CloseFromInside();
                        step = Step.Shut;
                    }
                    break;
            }
        }

        void Open()
        {
            step = Step.Ajar;
            var gap = door.transform.Find("LightGap");
            if (gap != null) gap.gameObject.SetActive(false); // nobody's light in there now
            door.Ajar(7f, 2.5f);
        }
    }

    /// <summary>
    /// Общага: on a dark mid landing someone stands at the window with a cigarette, back to the stairs: a dark
    /// shape and an ember that breathes. One cough. Gone with the light, or when you come close, in no time at all;
    /// the butt is left smouldering on the sill.
    /// </summary>
    public class SmokerScare : Scare
    {
        const float VanishDistance = 2.6f, CoughDistance = 6f, ButtSeconds = 40f;

        Transform figure, ember;
        Light glow;
        AudioSource voice;
        int k;
        bool shown, gone, coughed;
        float shownFor, buttLeft;

        protected override bool Setup()
        {
            if (s.Floors < 4) return false;
            k = rnd.Next(Mathf.Max(1, s.Floors / 3), Mathf.Max(2, s.Floors * 2 / 3));
            k = Mathf.Clamp(k, 1, s.Floors - 2);
            float yMid = k * s.FloorHeight + s.FloorHeight * 0.5f, depth = s.LandingDepth + 2.4f + s.MidDepth;
            var root = new GameObject("Smoker").transform;
            root.SetParent(transform, false);
            root.localPosition = new(s.Width * 0.5f + 0.28f, yMid, depth - 0.42f);
            root.localRotation = Quaternion.Euler(0f, 8f, 0f); // facing the window, a little aside
            figure = Build(root, s.Lit(new Color(0.03f, 0.03f, 0.035f)), s.Lit(new Color(0.06f, 0.05f, 0.045f)));

            // The cigarette in the right hand, held out over the sill.
            ember = Stairwell.Shape(PrimitiveType.Sphere, root, new(0.3f, 1.06f, 0.2f), Vector3.one * 0.014f, s.Unlit(new Color(1f, 0.4f, 0.1f)));
            glow = new GameObject("Ember").AddComponent<Light>();
            glow.transform.SetParent(ember, false);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.45f, 0.15f);
            glow.range = 1.1f;
            glow.shadows = LightShadows.None;
            var mouth = new GameObject("Voice");
            mouth.transform.SetParent(figure, false);
            mouth.transform.localPosition = new(0f, 1.6f, 0f);
            voice = Sfx.Make3D(mouth, 1f, 14f, Bus.World);
            root.gameObject.SetActive(false);
            return true;
        }

        static Transform Build(Transform root, Material coat, Material skin)
        {
            var body = new GameObject("Figure").transform;
            body.SetParent(root, false);
            Stairwell.Shape(PrimitiveType.Cube, body, new(-0.08f, 0.42f, 0f), new(0.14f, 0.84f, 0.16f), coat, true);  // legs
            Stairwell.Shape(PrimitiveType.Cube, body, new(0.08f, 0.42f, 0.02f), new(0.14f, 0.84f, 0.16f), coat, true);
            Stairwell.Shape(PrimitiveType.Capsule, body, new(0f, 1.12f, 0f), new(0.44f, 0.45f, 0.26f), coat, true);  // a coat, shoulders hunched
            Stairwell.Shape(PrimitiveType.Sphere, body, new(0f, 1.56f, 0.03f), new(0.2f, 0.24f, 0.22f), skin, true); // the head, bowed
            Stairwell.Shape(PrimitiveType.Sphere, body, new(0f, 1.64f, 0.01f), new(0.22f, 0.12f, 0.23f), coat, true); // a knitted hat
            var arm = Stairwell.Shape(PrimitiveType.Capsule, body, new(-0.25f, 1.08f, 0.02f), new(0.09f, 0.28f, 0.09f), coat, true); // left, hanging
            arm.localRotation = Quaternion.Euler(0f, 0f, -6f);
            var upper = Stairwell.Shape(PrimitiveType.Capsule, body, new(0.25f, 1.15f, 0.04f), new(0.09f, 0.18f, 0.09f), coat, true); // right, bent
            upper.localRotation = Quaternion.Euler(-20f, 0f, 8f);
            var fore = Stairwell.Shape(PrimitiveType.Capsule, body, new(0.28f, 1.04f, 0.13f), new(0.08f, 0.14f, 0.08f), coat, true);
            fore.localRotation = Quaternion.Euler(-75f, 0f, 0f);
            return body;
        }

        bool Dark => !s.Lamps[k].IsLit && !s.Lamps[k + 1].IsLit;

        void Update()
        {
            if (buttLeft > 0f) // what is left on the sill: the ember dies down
            {
                buttLeft -= Time.deltaTime;
                float a = Mathf.Clamp01(buttLeft / ButtSeconds);
                glow.intensity = (0.05f + 0.06f * Mathf.PerlinNoise(Time.time * 0.7f, 0.3f)) * a;
                if (buttLeft <= 0f) ember.parent.gameObject.SetActive(false);
                return;
            }
            if (gone || !Playing) return;
            float pf = PlayerFloor;
            Vector3 head = figure.position + Vector3.up * 1.5f;
            if (!shown)
            {
                // Comes in the dark, before the player is up on landing k, where it shows over the flight; never in sight.
                if (Dark && pf > k - 0.55f && pf < k - 0.05f && !InFrame(head, 0.25f))
                {
                    shown = true;
                    figure.parent.gameObject.SetActive(true);
                }
                return;
            }

            shownFor += Time.deltaTime;
            glow.intensity = 0.08f + 0.22f * Mathf.Pow(Mathf.PerlinNoise(Time.time * 0.45f, 0f), 2f); // drags on it now and then
            float distance = Vector3.Distance(player.Cam.transform.position, head);
            if (!coughed && shownFor > 1.5f && distance < CoughDistance)
            {
                coughed = true;
                voice.PlayOneShot(Sfx.Coughs[rnd.Next(Sfx.Coughs.Length)], 0.55f);
            }
            if (!Dark || distance < VanishDistance) Vanish(true);
            else if (pf < k - 1.2f || pf > k + 0.9f) Vanish(false); // left behind: nobody saw where it went either
        }

        void Vanish(bool leaveButt)
        {
            gone = true;
            figure.gameObject.SetActive(false);
            voice.Stop();
            if (!leaveButt)
            {
                ember.parent.gameObject.SetActive(false);
                return;
            }
            // Dropped on the sill, still burning.
            ember.localPosition = new(0.22f, 0.815f, 0.3f);
            buttLeft = ButtSeconds;
        }
    }

    /// <summary>
    /// Новостройка: at the first light on a floor high enough, the lift comes by itself to the landing above. Its
    /// doors open on an empty cabin with its light stuttering, stand open, close, and it goes down to the basement.
    /// Nobody called it. It makes no noise the creature cares about (<see cref="Lift.Visit"/>).
    /// </summary>
    public class LiftVisitScare : Scare
    {
        int from;
        bool done;

        protected override bool Setup()
        {
            from = Mathf.Clamp(5, 2, s.Floors - 3);
            return s.Floors >= 5;
        }

        public override void OnLight(int floor, int floorPresses)
        {
            if (done || floorPresses != 1 || floor < from || floor + 1 >= s.Floors) return;
            var lift = s.Lift;
            if (lift.PlayerInside || lift.IsMoving || lift.IsStuck || lift.Target.HasValue) return; // busy: maybe at the next floor
            done = true;
            lift.Visit(floor + 1);
        }
    }

    /// <summary>
    /// Свой дом: on a floor in the middle, a door that is yours: your dermantin, your number, your light in the
    /// peephole and round the leaf. It is locked; try it and, after a moment, three slow knocks from inside. Once you
    /// have been to it and turned away, or gone on up, it is somebody else's door again.
    /// </summary>
    public class DoppelgangerScare : Scare
    {
        const float Visited = 2.5f;

        ApartmentDoor door;
        int floor;
        bool dressed, close, knocked;

        protected override bool Setup()
        {
            int middle = s.Floors / 2;
            // Near the middle; in the home door's place on its floor; without a bell if there is a choice.
            var doors = s.PlainDoors.OrderBy(d => Mathf.Abs(s.FloorOf(d.Number) - middle) * 4 + (s.SlotOf(d.Number) == s.HomeSlot ? 0 : 1)
                                                  + (d.transform.Find("Bell") != null ? 2 : 0))
                                    .ToList();
            if (doors.Count == 0) return false;
            door = doors[0];
            floor = s.FloorOf(door.Number);
            if (floor < 1 || floor >= s.Floors - 1) return false;
            s.Disguise(door);
            dressed = true;
            door.Tried += OnTried;
            return true;
        }

        void OnTried()
        {
            if (!dressed || knocked) return;
            knocked = true;
            StartCoroutine(Knock());
        }

        System.Collections.IEnumerator Knock()
        {
            yield return new WaitForSeconds(Random.Range(1.1f, 1.6f));
            door.Play(Sfx.KnockInside, 0.9f);
        }

        void Update()
        {
            if (!dressed || !Playing) return;
            Vector3 at = door.transform.position + Vector3.up * 1.2f;
            float pf = PlayerFloor;
            if (Mathf.Abs(pf - floor) < 0.35f && Flat(player.transform.position, at) < Visited) close = true;
            bool behind = !InFrame(at, 0.2f);
            if ((close && behind && Flat(player.transform.position, at) > 1.2f) || pf > floor + 0.75f)
            {
                if (InFrame(at, 0.2f) && Seen(at)) return; // never while you look at it
                dressed = false;
                door.Tried -= OnTried;
                s.Undisguise(door);
            }
        }
    }
}
