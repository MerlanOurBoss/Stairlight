using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Stairlight
{
    /// <summary>
    /// Balance bot: climbs the stairwell through the real player controller, presses each floor's
    /// button once and walks home, so the time per floor and the light left over can be measured
    /// without a person. Walk never stops, Listen holds RMB on every mid landing, Run runs, Smart
    /// listens like Listen but runs whenever it is dark. Greedy walks and does every task on the way (an open
    /// panel, a dead light, a gate) for the same GreedyTries tries without listening (a fixed habit); Careful
    /// listens before it starts and before every try in the dark, and goes on only while the creature is far
    /// enough. The pair measures what listening is worth. Parcels are a must for all: every bot rings at each
    /// parcel's door; Greedy always waits for the hand-over (the tip), Careful waits while the creature is far
    /// enough for the resident's steps still to come and the floor up after, the rest leave it on the mat at once.
    /// Only ThresholdDrops parcels may go on a mat: past that, every bot waits for the hand-over. The rest spend it
    /// on the first door; Careful keeps it for a resident it cannot afford to wait for.
    /// The creature plays for real; the attempt goes to playtest.csv like any other.
    /// </summary>
    public class PlaytestBot : MonoBehaviour
    {
        public enum Profile { Walk, Listen, Run, Smart, Greedy, Careful }

        /// <summary>Set before a scene load to have the next attempt played by the bot.</summary>
        public static Profile? NextRun;

        /// <summary>Log every reached waypoint with the time it took (to find spots where the player snags).</summary>
        public static bool Verbose;

        public Profile Mode;
        [Tooltip("Сколько слушать на каждой средней площадке (профиль Listen)")] public float ListenAtMid = 3f;
        [Tooltip("Пауза перед нажатием кнопки — как у человека, который ищет её глазами")] public float ReactionSeconds = 0.3f;
        [Tooltip("Careful: сколько слушать у щитка")] public float CarefulListen = 1f;
        [Tooltip("Careful: запас, секунд хода существа, сверх попытки и пути до следующего света")] public float CarefulSpare = 1.5f;
        [Tooltip("Greedy: сколько попыток в каждой задаче (щиток, починка), не слушая")] public int GreedyTries = 4;

        enum Kind { Walk, Press, Listen, Search, Fix, Latch, Deliver, Home }

        readonly struct Step
        {
            public readonly Kind Kind;
            public readonly Vector2 Target; // stairwell-local x, z
            public readonly int Floor;
            public Step(Kind kind, Vector2 target = default, int floor = 0) { Kind = kind; Target = target; Floor = floor; }
        }

        readonly Queue<Step> plan = new();
        GameDirector director;
        Stairwell s;
        PlayerController player;
        float timer, stuckTimer, stepStarted;
        Vector3 stuckFrom;
        bool searchListen; // Careful at a task: listening now, before the next try
        int triesAtStart, triesSeen;

        bool Greed => Mode == Profile.Greedy || Mode == Profile.Careful;

        /// <summary>F8: human → walk → listen → run → smart → greedy → careful → human, restarting each time.</summary>
        public static void RestartWithNext(PlaytestBot current)
        {
            NextRun = current == null ? Profile.Walk : current.Mode == Profile.Careful ? (Profile?)null : current.Mode + 1;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void Start()
        {
            director = GetComponent<GameDirector>();
            s = director.Stairwell;
            player = director.Player;

            float ax = (s.Width - s.FlightWidth + s.Width) * 0.5f, bx = s.FlightWidth * 0.5f;
            float za0 = s.LandingDepth, za1 = s.LandingDepth + s.FlightRun;
            plan.Enqueue(new Step(Kind.Press, default, 0)); // the spawn faces the first button
            for (int k = 0; k < s.Floors - 1; k++)
            {
                plan.Enqueue(new Step(Kind.Walk, new(ax, za0 - 0.3f)));
                plan.Enqueue(new Step(Kind.Walk, new(ax, za1 + 0.45f)));
                if (Mode == Profile.Listen || Mode == Profile.Smart) plan.Enqueue(new Step(Kind.Listen));
                plan.Enqueue(new Step(Kind.Walk, new(bx, za1 + 0.45f)));
                if (Greed) plan.Enqueue(new Step(Kind.Search, default, k)); // the panel is on this wall
                if (Greed && s.Grates.Exists(g => g.Floor == k))
                {
                    plan.Enqueue(new Step(Kind.Walk, new(bx, za1 - 0.6f))); // up past it, then turn round
                    plan.Enqueue(new Step(Kind.Latch, default, k));
                }
                plan.Enqueue(new Step(Kind.Walk, new(bx, za0 - 0.3f)));
                plan.Enqueue(new Step(Kind.Walk, new(s.Width * 0.5f - 0.3f, 0.9f)));
                plan.Enqueue(new Step(Kind.Press, default, k + 1));
                if (Greed) plan.Enqueue(new Step(Kind.Fix, default, k + 1)); // a burnt button or lamp here
                var order = s.Orders.Find(o => o.Floor == k + 1);
                if (order != null)
                {
                    plan.Enqueue(new Step(Kind.Walk, DoorFront(order.Door)));
                    plan.Enqueue(new Step(Kind.Deliver, default, k + 1));
                    if (InHall(order.Door)) plan.Enqueue(new Step(Kind.Walk, new(s.Width * 0.5f, 0.5f))); // back out to the landing
                }
            }
            plan.Enqueue(new Step(Kind.Walk, DoorFront(s.HomeDoor)));
            plan.Enqueue(new Step(Kind.Home));
            searchListen = false;
            Debug.Log($"[Stairlight] Bot: {Mode}");
        }

        void OnDestroy()
        {
            if (player == null) return;
            player.BotMove = null;
            player.BotRun = player.BotListen = player.BotInteract = false;
        }

        void Update()
        {
            if (director.Current != GameDirector.Phase.Playing || plan.Count == 0)
            {
                player.BotMove = Vector2.zero;
                player.BotRun = player.BotListen = player.BotInteract = false;
                return;
            }

            var step = plan.Peek();
            switch (step.Kind)
            {
                case Kind.Walk:
                    Vector3 local = s.transform.InverseTransformPoint(player.transform.position);
                    Vector2 d = step.Target - new Vector2(local.x, local.z);
                    if (d.magnitude < 0.3f)
                    {
                        Next();
                        return;
                    }
                    Vector3 dir = s.transform.TransformDirection(new Vector3(d.x, 0f, d.y));
                    player.SetLook(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 15f);
                    player.BotMove = Vector2.up;
                    player.BotRun = Mode == Profile.Run || (Mode == Profile.Smart && !TimedLamp.AnyLit);
                    if (player.IsTripped) stuckTimer = 0f; // getting up is not being stuck
                    else CheckStuck();
                    break;

                case Kind.Press:
                    var target = s.Buttons.Find(b => b.Floor == step.Floor);
                    if (target == null || target.Broken) // a sensor floor, or a burnt button: keep walking
                    {
                        Next();
                        return;
                    }
                    Hold();
                    Vector3 toButton = target.transform.position - player.Cam.transform.position;
                    player.SetLook(Mathf.Atan2(toButton.x, toButton.z) * Mathf.Rad2Deg,
                                   -Mathf.Atan2(toButton.y, new Vector2(toButton.x, toButton.z).magnitude) * Mathf.Rad2Deg);
                    if ((timer += Time.deltaTime) < ReactionSeconds) return;
                    target.Interact(player);
                    Next();
                    break;

                case Kind.Listen:
                    Hold();
                    player.BotListen = true;
                    if ((timer += Time.deltaTime) < ListenAtMid) return;
                    player.BotListen = false;
                    Next();
                    break;

                case Kind.Search:
                    Work(s.Stashes.Find(x => x.Floor == step.Floor));
                    break;

                case Kind.Fix:
                    Work(s.Repairs.Find(x => x.Floor == step.Floor && x.IsBroken));
                    break;

                case Kind.Latch:
                    Work(s.Grates.Find(x => x.Floor == step.Floor));
                    break;

                case Kind.Deliver:
                    Deliver(s.Orders.Find(o => o.Floor == step.Floor));
                    break;

                case Kind.Home:
                    Hold();
                    s.HomeDoor.Interact(player);
                    Next();
                    break;
            }
        }

        /// <summary>A door past the landing: in the lift hall behind its partition, or down the corridor.</summary>
        bool InHall(ApartmentDoor door) => s.transform.InverseTransformPoint(door.transform.position).z < -0.5f;

        /// <summary>Where to stand for a door on a floor landing: 0.8 m out from it, into the landing (stairwell x, z).</summary>
        Vector2 DoorFront(ApartmentDoor door)
        {
            Vector3 p = s.transform.InverseTransformPoint(door.transform.position);
            Vector3 stand = p - s.transform.InverseTransformDirection(door.transform.forward) * 0.8f; // local +z points into the flat
            return new Vector2(stand.x, stand.z);
        }

        /// <summary>
        /// A parcel's door: ring, then wait for the hand-over or leave it on the mat (see the class notes). If the
        /// resident found nobody, the bot rings again once the door is shut.
        /// </summary>
        void Deliver(Order order)
        {
            if (order == null || order.Delivered)
            {
                Next();
                return;
            }
            Hold();
            Vector3 to = order.Door.transform.position + Vector3.up * 1.5f - player.Cam.transform.position;
            player.SetLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
            if (order.Status == Order.State.Waiting)
            {
                if ((timer += Time.deltaTime) >= ReactionSeconds) order.Press();
                return;
            }
            if (order.Status != Order.State.Coming || !order.CanPress) return; // no mat left: the hand-over it is
            bool wait = Mode == Profile.Greedy || Mode == Profile.Careful && !WaitTooLong(order);
            if (!wait) order.Press(); // on the mat
        }

        /// <summary>
        /// Careful at a parcel's door: the resident's steps say how long until the door opens; after it the way out is
        /// a floor up to the next light. Wait only while that still leaves CarefulSpare.
        /// </summary>
        bool WaitTooLong(Order order)
        {
            float spf = director.Level.CreatureSecondsPerFloor;
            float lit = 0f;
            foreach (var lamp in TimedLamp.All) if (lamp.IsLit) lit = Mathf.Max(lit, lamp.Remaining);
            float ahead = (director.Creature.Distance - director.Creature.CanGain) * spf + lit;
            float exit = director.Level.MotionSensors ? SensorFloor : WalkFloor;
            return ahead - order.OpensIn < exit + CarefulSpare;
        }

        /// <summary>
        /// A task held with E (an open panel, a dead light, a gate). Greedy holds it for GreedyTries tries. Careful
        /// starts and goes on only while the creature is far enough to finish the try and reach the next light
        /// (<see cref="TooClose"/>). Walking up, at a dead light or a gate it hears it all along; in a panel the
        /// rustle covers it, so after every try in the dark it lets go and listens for CarefulListen. The bot reads
        /// the true distance: as if hearing were perfect.
        /// </summary>
        void Work(IHoldTask task)
        {
            if (task == null || !task.Available || Mode == Profile.Greedy && triesSeen >= GreedyTries)
            {
                Next();
                return;
            }
            Hold();
            Vector3 to = task.Point - player.Cam.transform.position;
            player.SetLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);

            if (searchListen)
            {
                player.BotInteract = false;
                player.BotListen = true;
                if ((timer += Time.deltaTime) < CarefulListen) return;
                player.BotListen = false;
                timer = 0f;
                searchListen = false;
                if (TooClose(task))
                {
                    Next(); // too close: the rest stays in there
                    return;
                }
            }
            else if (Mode == Profile.Careful && (!player.BotInteract && triesSeen == 0 || !(task is Stash) && !TimedLamp.AnyLit)
                     && TooClose(task))
            {
                Next(); // heard it on the way up, or while working
                return;
            }
            if (!player.BotInteract)
            {
                if (triesSeen == 0) triesAtStart = task.TriesDone;
                player.BotInteract = true;
                task.Begin(player);
            }
            int tried = task.TriesDone - triesAtStart;
            if (tried > triesSeen)
            {
                triesSeen = tried;
                if (Mode == Profile.Careful && task is Stash)
                {
                    if (!TimedLamp.AnyLit) searchListen = true; // the rustle hid it: let go, listen
                    else if (TooClose(task)) Next();             // still lit: it stands where it was, no need to listen
                }
            }
        }

        /// <summary>
        /// Careful's rule, in seconds of the creature's climb to where the bot stands (`ahead`; light still burning
        /// anywhere adds to it, it stands while it lasts). One more try costs the try; what is left must cover the
        /// way out plus CarefulSpare. At a dead light the bot walks the whole floor on anyway, try or no try, so
        /// only what the creature gains on a walker over that floor counts (a sensor lights sooner, at the top of
        /// the flight); when even that is out of reach, the light is the only way out and it keeps at it. From a
        /// panel the way out is the half floor up to the next button, counted as if the bot stood still (counting
        /// its own climb let it dig on until the creature was under a floor away, and it died on the flight); if
        /// that button is burnt (its LED is dark, seen from the landing), walking the dead floor beyond comes on
        /// top. Behind a latched gate the way out no longer matters.
        /// </summary>
        bool TooClose(IHoldTask task)
        {
            float spf = director.Level.CreatureSecondsPerFloor;
            float tryTime = task is Stash stash ? stash.SearchSeconds : task is Repair repair ? repair.TrySeconds
                          : task is Grate gate ? gate.LatchSeconds : 2f;
            float floor = director.Level.MotionSensors ? SensorFloor : WalkFloor;
            float walkOn = floor * Mathf.Max(0f, 1f - spf / WalkFloor); // what it gains on a walker over a dead floor
            float exit = task is Grate ? 0f
                       : task is Repair ? walkOn
                       : WalkFloor * 0.5f + (task is Stash panel && s.Buttons.Exists(b => b.Floor == panel.Floor + 1 && b.Broken) ? walkOn : 0f);
            float lit = 0f;
            foreach (var lamp in TimedLamp.All) if (lamp.IsLit) lit = Mathf.Max(lit, lamp.Remaining);
            // A perfect listener hears its gait: just after a lunge it has nothing left to gain on its average pace;
            // stopped to sniff, it is behind and the lunge is still to come.
            float ahead = (director.Creature.Distance - director.Creature.CanGain) * spf + lit;
            if (task is Repair && ahead < exit) return false; // it would catch you on the way: fix it or nothing
            return ahead - tryTime < exit + CarefulSpare;
        }

        const float WalkFloor = 6.6f;   // seconds a walker takes from button to button
        const float SensorFloor = 5f;   // from a landing into the next sensor's zone, at the top of the flight

        void Hold()
        {
            player.BotMove = Vector2.zero;
            player.BotRun = false;
        }

        void Next()
        {
            var done = plan.Dequeue();
            if (Verbose)
                Debug.Log($"[Stairlight] Bot {done.Kind} {done.Target} floor {s.FloorAt(player.transform.position.y):0.00}: " +
                          $"{Time.time - stepStarted:0.00} s");
            stepStarted = Time.time;
            timer = 0f;
            stuckTimer = 0f;
            player.BotInteract = player.BotListen = false;
            searchListen = false;
            triesSeen = 0;
        }

        void CheckStuck()
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer < 2f) return;
            if (Vector3.Distance(stuckFrom, player.transform.position) < 0.1f)
            {
                Debug.LogWarning($"[Stairlight] Bot stuck at {player.transform.position}, giving up.");
                plan.Clear();
            }
            stuckFrom = player.transform.position;
            stuckTimer = 0f;
        }
    }
}
