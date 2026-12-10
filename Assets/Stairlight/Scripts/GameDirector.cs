using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Stairlight
{
    /// <summary>
    /// Entry point of the prototype. Put it on an empty object in an empty scene: it builds
    /// the stairwell of the current level, spawns the player and the creature and runs one attempt
    /// (intro → climb → caught or home). ` (Ё) toggles the debug overlay. At the end R reloads the scene:
    /// the same подъезд after being caught, the next one after «Дома.», the first after the last.
    /// Playtest: every attempt is written to playtest.csv; F6 turns on the question "on which floor
    /// is it?" after 2 s of listening; F8 restarts with the bot (walk → listen → run → off).
    /// </summary>
    public class GameDirector : MonoBehaviour
    {
        public static GameDirector Instance { get; private set; }

        [Header("Уровни")]
        [Tooltip("Главное меню при запуске. Выключите, чтобы Play сразу начинал StartLevel")]
        public bool ShowTitle = true;
        [Tooltip("С какого подъезда начинать без главного меню (1 — Хрущёвка); превью в редакторе показывает его же")] [Min(1)]
        public int StartLevel = 1;
        [Tooltip("Подъезды по порядку: этажи, скорость существа, предметы, беды")]
        public Level[] Levels = Level.Defaults();
        [Tooltip("Шанс, что сосед разозлится на звонок: накричит, и существо не отвлечётся")] [Range(0f, 1f)]
        public float AngryNeighbourChance = 0.35f;
        [Tooltip("Сколько можно просидеть у соседа")] public float HideSeconds = 15f;

        [Header("Подъезд")]
        [Tooltip("Где стартует существо: 0 = 1-й этаж, -1 = подвал")] public float CreatureStartFloor = -1f;
        [Tooltip("Сколько горит свет при 1-м, 2-м, 3-м нажатии одной кнопки; дальше кнопка не срабатывает")]
        public float[] LightDurations = { 10f, 7f, 4f };
        public float IntroSeconds = 3.5f;
        [Tooltip("0 — новая раскладка на каждую попытку")] public int Seed;
        [Tooltip("На каком этаже при первом свете виден силуэт у мусоропровода (этажом выше)")]
        public int SilhouetteFloor = 4;
        [Tooltip("С какой дистанции, в этажах, у игрока учащаются дыхание и шаги")]
        public float FearDistance = 1.6f;

        [Header("Игрок")]
        public float WalkSpeed = 1.4f;
        public float RunSpeed = 2.45f;
        [Tooltip("Сколько секунд света съедает каждый шаг бегом: топот трясёт реле")]
        public float RunStepLightCost = 0.5f;
        [Tooltip("Шанс споткнуться на каждом шаге бегом в темноте")] public float DarkRunTripChance = 0.12f;
        [Tooltip("Сколько секунд встаёшь после падения (концепт: −2 с)")] public float TripSeconds = 2f;
        [Tooltip("Сколько шагов бегом на свету выдерживает автомат на щитке; бегом ≈ 2,7 шага в секунду")]
        public float BreakerTripSteps = 9f;
        [Tooltip("Как быстро проводка остывает, шагов в секунду, пока не бежишь на свету")]
        public float BreakerCoolPerSecond = 2f;
        [Tooltip("Сколько секунд после выбитых пробок свет не включить")] public float BreakerOutSeconds = 4f;
        [Tooltip("Во сколько раз быстрее существо, пока выбиты пробки")] public float BlackoutRush = 2.5f;
        [Tooltip("Секунд на одну попытку в открытом щитке (их четыре, шансы найти спичку 60/45/30/20%)")] public float StashSearchSeconds = 3f;
        [Tooltip("Секунд на одну попытку расковырять сожжённую кнопку (удача — 45%)")] public float RepairTrySeconds = 1.5f;
        [Tooltip("Секунд на один стук по перегоревшей лампе (удача — 45%): постучать быстрее, чем ковырять оплавленный контакт")]
        public float BulbTapSeconds = 1f;
        [Tooltip("Сколько секунд задвигать решётку")] public float GrateLatchSeconds = 2.5f;
        [Tooltip("Сколько секунд своей темноты существо ломает запертую решётку: у каждой решётки своё время, от")] public float GrateBreakMinSeconds = 10f;
        [Tooltip("...и до")] public float GrateBreakMaxSeconds = 15f;
        public float MouseSensitivity = 0.08f;

        [Tooltip("Сколько посылок за подъезд можно оставить у порога, не дождавшись жильца; остальные — только в руки")]
        public int ThresholdDrops = 1;

        [Header("Ларёк")]
        [Tooltip("Чаевые копятся в кошельке от попытки к попытке; на экране конца попытки 1 — купить спичку за столько тенге")]
        public int MatchPrice = 1000;
        [Tooltip("2 — купить заряд телефона за столько тенге (в подъездах с фонариком)")] public int ChargePrice = 1000;
        [Tooltip("Сколько секунд фонарика в одном заряде")] public float ChargeSeconds = 10f;

        [Header("Свет и картинка")]
        [Tooltip("Вертикальное разрешение картинки (PS1: 240–360)")] public int PixelHeight = 360;
        [Tooltip("Сетка, к которой прилипают вершины, по вертикали; 0 — без дрожания")] public float VertexSnap = 180f;
        public float LampIntensity = 3f;
        [Tooltip("Фонарь во дворе: яркость света, что падает через окна")] public float StreetLampIntensity = 80f;
        public Color Ambient = new(0.018f, 0.02f, 0.026f);
        public float FogDensity = 0.11f;

        [Header("Плейтест")]
        [Tooltip("Спрашивать «на каком этаже оно?» после 2 с прислушивания (F6 в игре)")]
        public bool AskCreatureFloor;
        [Tooltip("Сколько раз за попытку спрашивать")] public int MaxFloorQuestions = 3;
        [Tooltip("Не чаще, чем раз в столько секунд")] public float FloorQuestionCooldown = 20f;

        public enum Phase { Title, Intro, Playing, Caught, Home }
        public Phase Current { get; private set; }

        public Stairwell Stairwell { get; private set; }
        public PlayerController Player { get; private set; }
        public Creature Creature { get; private set; }
        public int LevelIndex { get; private set; }
        public Level Level => Levels[LevelIndex];
        bool LastLevel => LevelIndex == Levels.Length - 1;

        /// <summary>The level being played; a scene reload (R, F8) keeps it until the director moves on.</summary>
        static int? playing;
        /// <summary>The next load opens on the title: at launch and after «Главное меню».</summary>
        static bool atTitle = true;

        // Home: the door swings, black, slam; then the landing through the peephole, where the light comes on by itself.
        const float CaughtTextAt = 5f, SlamAt = 1.3f, PeepholeAt = 2.2f, LampByItselfAt = 4.4f, HomeTextAt = 8.5f;

        AudioSource ambience, inside;
        Items items;
        Breaker breaker;
        GameMenu menu;
        Silhouette silhouette;
        LensDistortion lens;
        Texture2D peepholeMask;
        float phaseTime, runTime, darkTime, lastMargin = -1f, introSeconds, overlay;
        int presses, seedUsed, noises, rings, hides;
        bool showDebug, silhouetteShown, peephole, hiding;
        // The kiosk: what this attempt took from the stock, given back unused when it ends. Bots keep out of the wallet.
        int boughtMatches, thresholdsUsed;
        float boughtCharge;
        bool botRun, stockReturned;

        // Playtest telemetry
        static bool? askOverride; // F6 survives restarts
        readonly List<float> margins = new(), floorTimes = new();
        readonly List<string> answers = new();
        float lastFirstPressAt, listenTime, runningTime, minDistance = float.MaxValue, questionCooldown, noticeUntil;
        float rummageTime, rummageDark, lastRummageAt = -100f;
        int listens, rightAnswers, stashListens;
        bool asking, wasListening, logged;
        string notice;
        GUIStyle titleStyle, textStyle, hudStyle, debugStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() // Play starts from the title (or StartLevel) even without a domain reload
        {
            playing = null;
            atTitle = true;
        }

        void Awake()
        {
            Instance = this;
            if (Levels == null || Levels.Length == 0) Levels = Level.Defaults();
            bool bot = botRun = PlaytestBot.NextRun != null;
            bool title = ShowTitle && atTitle && !bot; // behind the title stands the подъезд «Продолжить» would open
            atTitle = false;
            LevelIndex = Mathf.Clamp(title ? Prefs.Last : playing ?? StartLevel - 1, 0, Levels.Length - 1);
            playing = LevelIndex;
            introSeconds = IntroSeconds + (LevelIndex > 0 ? 1.5f : 0f); // the later ones have more to read
            LightButton.GlobalDisabled = false;
            Mix.Init();
            Mix.SetListenDuck(0f); // exposed params outlive the scene: reset after a restart
            Sfx.Init();
            SetupRendering();

            seedUsed = Seed != 0 ? Seed : Random.Range(1, int.MaxValue);
            Stairwell = BuildStairwell(seedUsed, null, Level);
            foreach (var stash in Stairwell.Stashes) stash.SearchSeconds = StashSearchSeconds;
            foreach (var repair in Stairwell.Repairs)
                repair.TrySeconds = repair.GetComponent<TimedLamp>() != null ? BulbTapSeconds : RepairTrySeconds;
            foreach (var gate in Stairwell.Grates)
            {
                gate.LatchSeconds = GrateLatchSeconds;
                gate.HoldSeconds = Random.Range(GrateBreakMinSeconds, Mathf.Max(GrateBreakMinSeconds, GrateBreakMaxSeconds));
            }
            silhouette = Silhouette.Build(Stairwell);

            var playerGo = new GameObject("Player");
            playerGo.transform.position = Stairwell.SpawnPosition;
            Player = playerGo.AddComponent<PlayerController>();
            Player.WalkSpeed = WalkSpeed;
            Player.RunSpeed = RunSpeed;
            Player.RunStepLightCost = RunStepLightCost;
            Player.DarkRunTripChance = DarkRunTripChance;
            Player.TripSeconds = TripSeconds;
            Player.MouseSensitivity = MouseSensitivity;
            Player.Init(Stairwell.SpawnYaw);
            Player.CanMove = false;
            items = playerGo.AddComponent<Items>();
            items.Setup(Stairwell, Level.Matches, Level.PhoneSeconds, Stairwell.KeyDoor != null ? Stairwell.KeyDoor.Number : 0);
            TakeStock();
            breaker = new GameObject("Breaker").AddComponent<Breaker>();
            breaker.Setup(Stairwell, Player, BreakerTripSteps, BreakerCoolPerSecond, BreakerOutSeconds);

            Creature = new GameObject("Creature").AddComponent<Creature>();
            Creature.Init(Stairwell, Player, CreatureStartFloor, Level.CreatureSecondsPerFloor);
            Creature.Mimic = Level.Mimic;
            Creature.BlackoutSpeedMultiplier = BlackoutRush;

            ambience = gameObject.AddComponent<AudioSource>();
            ambience.clip = Sfx.RoomTone;
            ambience.loop = true;
            ambience.spatialBlend = 0f;
            ambience.volume = 0.35f;
            Mix.Route(ambience, Bus.Ambience);
            ambience.Play();

            menu = gameObject.AddComponent<GameMenu>();
            menu.Setup(this);
            if (title)
            {
                SetPhase(Phase.Title);
                menu.ShowTitle();
            }
            else
            {
                SetPhase(Phase.Intro);
                if (!bot) Prefs.Started(LevelIndex);
            }
            if (PlaytestBot.NextRun is PlaytestBot.Profile profile)
            {
                PlaytestBot.NextRun = null;
                gameObject.AddComponent<PlaytestBot>().Mode = profile;
            }
        }

        void OnDestroy()
        {
            ReturnStock(); // left mid-attempt (menu, restart, quit): what was bought and not used is not lost
            if (Instance == this) Instance = null;
            if (asking) Time.timeScale = 1f;
        }

        bool AskOn => askOverride ?? AskCreatureFloor;

#if UNITY_EDITOR
        /// <summary>Settings changed in the editor (inspector, undo, scene load): the editor preview rebuilds.</summary>
        public static event System.Action Validated;
        void OnValidate() => Validated?.Invoke();
#endif

        /// <summary>The level the editor preview shows: StartLevel.</summary>
        public Level PreviewLevel => Levels != null && Levels.Length > 0 ? Levels[Mathf.Clamp(StartLevel - 1, 0, Levels.Length - 1)] : new Level();

        /// <summary>The building of a level (StartLevel's by default) with this director's settings; the editor preview uses it too.</summary>
        public Stairwell BuildStairwell(int seed, Transform parent = null, Level level = null)
        {
            level ??= PreviewLevel;
            var stairwell = new GameObject("Stairwell").AddComponent<Stairwell>();
            stairwell.transform.SetParent(parent, false);
            stairwell.Building = level;
            stairwell.Floors = level.Floors;
            stairwell.LampIntensity = LampIntensity;
            stairwell.StreetLampIntensity = StreetLampIntensity;
            stairwell.Build(LightDurations, seed);
            return stairwell;
        }

        /// <summary>Ambient, fog, vertex snapping and the post-processing volume; the editor preview uses it too.</summary>
        public Volume SetupRendering()
        {
            PixelScreen.TargetHeight = PixelHeight;
            Shader.SetGlobalFloat("_PS1Snap", VertexSnap * 0.5f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(Ambient);
            RenderSettings.ambientProbe = sh;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogColor = Color.black;

            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.38f;
            vignette.smoothness.value = 0.45f;
            vignette.color.value = Color.black;
            var grain = profile.Add<FilmGrain>(true);
            grain.type.value = FilmGrainLookup.Medium3;
            grain.intensity.value = 0.45f;
            grain.response.value = 0.75f;
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.value = -25f;
            color.contrast.value = 8f;
            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.value = TonemappingMode.Neutral;
            lens = profile.Add<LensDistortion>(true); // the peephole's fish-eye; inactive at 0
            lens.intensity.value = 0f;
            volume.sharedProfile = profile;
            return volume;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            phaseTime += dt;
            if (GameMenu.BlocksInput) return; // the title or the pause has the keys
            var kb = Keyboard.current;
            if (kb != null && Debug.isDebugBuild) // playtest tools: the editor and Development Builds only
            {
                if (kb.backquoteKey.wasPressedThisFrame) showDebug = !showDebug;
                if (kb.f6Key.wasPressedThisFrame)
                {
                    askOverride = !AskOn;
                    Notify(AskOn ? "Вопрос «на каком этаже оно?»: включён" : "Вопрос «на каком этаже оно?»: выключен");
                }
                if (kb.f8Key.wasPressedThisFrame) PlaytestBot.RestartWithNext(GetComponent<PlaytestBot>());
            }
            if (asking)
            {
                ReadAnswer(kb);
                return;
            }

            Mix.SetListenDuck(Player.ListenFocus * 1.5f); // full −14 dB after 2 s of listening

            // Closer than FearDistance floors, the player's breathing and steps speed up. Frozen at the end.
            float fear = Mathf.Clamp01((FearDistance - Creature.Distance) / (FearDistance - 0.4f));
            Player.Fear = Current == Phase.Playing ? Mathf.MoveTowards(Player.Fear, fear, dt * 0.35f) : 0f;

            switch (Current)
            {
                case Phase.Intro:
                    if (phaseTime >= introSeconds)
                    {
                        Player.CanMove = true;
                        Creature.Active = true;
                        SetPhase(Phase.Playing);
                    }
                    break;
                case Phase.Playing:
                    runTime += dt;
                    if (!TimedLamp.AnyLit) darkTime += dt;
                    Track(dt);
                    break;
                case Phase.Caught:
                case Phase.Home:
                    if (AwaitsRestart && !botRun)
                    {
                        var pad = Gamepad.current;
                        if (kb != null && kb.digit1Key.wasPressedThisFrame || pad != null && pad.buttonWest.wasPressedThisFrame) Buy(true);
                        if (kb != null && kb.digit2Key.wasPressedThisFrame || pad != null && pad.buttonNorth.wasPressedThisFrame) Buy(false);
                    }
                    bool restart = (kb != null && kb.rKey.wasPressedThisFrame)
                                   || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
                    if (AwaitsRestart && restart)
                    {
                        if (Current == Phase.Home) playing = (LevelIndex + 1) % Levels.Length; // the next подъезд
                        Reload();
                    }
                    break;
            }
        }

        // ---------- menu ----------

        /// <summary>Parcels this attempt may still leave on a mat without the resident.</summary>
        public int ThresholdsLeft => Mathf.Max(0, ThresholdDrops - thresholdsUsed);

        /// <summary>The pause menu may open: not on the title, not while the playtest question waits for a digit.</summary>
        public bool CanPause => Current != Phase.Title && !asking;

        /// <summary>The end text is up: R / Start mean «again» (or «next»), not pause.</summary>
        public bool AwaitsRestart => (Current == Phase.Caught && phaseTime > CaughtTextAt) || (Current == Phase.Home && phaseTime > HomeTextAt);

        /// <summary>From the title: play this подъезд. The one already standing behind the menu starts at once.</summary>
        public void Begin(int level)
        {
            if (Current == Phase.Title && level == LevelIndex)
            {
                menu.Close();
                SetPhase(Phase.Intro);
                Prefs.Started(LevelIndex);
                return;
            }
            playing = level;
            Reload();
        }

        /// <summary>The same подъезд from the start, new layout.</summary>
        public void Restart() => Reload();

        public void ToTitle()
        {
            atTitle = true;
            Reload();
        }

        static void Reload() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

        void SetPhase(Phase phase)
        {
            Current = phase;
            phaseTime = 0f;
        }

        // ---------- events ----------

        /// <summary>A landing lamp switched on by its button or its motion sensor; `presses` counts them on that floor.</summary>
        public void OnLightSwitched(int floor, int floorPresses)
        {
            presses++;
            Creature.Wake(); // the click and the light reach the basement
            // Threat escalation: at the first light on this floor something stands by the chute above.
            int k = Mathf.Min(SilhouetteFloor - 1, Stairwell.Floors - 2);
            if (!silhouetteShown && k >= 1 && floor == k && floorPresses == 1)
            {
                silhouetteShown = true;
                silhouette.Show(Stairwell.ChuteSpot(k), Stairwell.transform.rotation * Quaternion.LookRotation(Vector3.back),
                                Stairwell.Lamps[k], Player);
            }

            if (floorPresses != 1) return;
            if (floor > 0)
            {
                // How much light was still left behind when the player reached this floor's button:
                // the "10 seconds is almost enough" margin the design is tuned around.
                var below = Stairwell.Lamps[floor - 1];
                lastMargin = below.IsLit ? below.Remaining : 0f;
                margins.Add(lastMargin);
                floorTimes.Add(runTime - lastFirstPressAt);
            }
            lastFirstPressAt = runTime;
        }

        /// <summary>The player made a noise it hears (a match, rubbish, a bell): it hurries, by default as after running.</summary>
        public void OnNoise(float seconds = 0f)
        {
            if (Current != Phase.Playing) return;
            noises++;
            Creature.Alert(seconds > 0f ? seconds : Creature.NoiseMemory);
        }

        /// <summary>
        /// A neighbour's bell, first ring: it is noise, and it turns the creature back a floor. Unless the neighbour
        /// gets angry: fists on the door and shouting, which undoes the distraction and is louder still.
        /// </summary>
        public void OnDoorbell(ApartmentDoor door)
        {
            if (Current != Phase.Playing) return;
            rings++;
            OnNoise();
            Creature.Retreat(1f);
            if (Random.value < AngryNeighbourChance) StartCoroutine(AngryNeighbour(door));
        }

        IEnumerator AngryNeighbour(ApartmentDoor door)
        {
            yield return new WaitForSeconds(Random.Range(1.2f, 2f));
            if (Current != Phase.Playing) yield break;
            door.Shout();
            Creature.Retreat(-1f);
            OnNoise(6f);
        }

        /// <summary>A parcel went: into a hand (the tip), onto the mat, or nowhere (nobody at the door when it opened).</summary>
        public void OnOrder(Order order)
        {
            if (order.Status == Order.State.Handed)
            {
                items.AddTenge(order.TipTenge);
                if (!botRun) Prefs.AddTenge(order.TipTenge); // the wallet keeps it, whatever happens next
                order.Tip(items, Level);
            }
            else
            {
                if (order.Status == Order.State.Left) thresholdsUsed++;
                items.Remind();
            }
        }

        /// <summary>The player came up to a parcel's door: the HUD line says which flats are still waiting.</summary>
        public void OnNearOrder() => items.Remind();

        /// <summary>The line above the level's own intro: the courier's last order, and the parcels on the way.</summary>
        string Briefing()
        {
            int home = Stairwell.HomeDoor != null ? Stairwell.HomeDoor.Number : 0;
            string s = LastLevel
                ? $"Последний заказ смены — кв. {home}, {Stairwell.Floors}-й этаж.\nВы ничего не заказывали." // the level's intro says whose flat it is
                : $"Ночная смена. Последний заказ — кв. {home}, {Stairwell.Floors}-й этаж.";
            if (!string.IsNullOrEmpty(Level.Comment)) s += $"\nКомментарий: «{Level.Comment}»";
            if (Stairwell.Orders.Count > 0)
                s += "\nСначала — по пути: " + Flats(Stairwell.Orders) +
                     (ThresholdDrops <= 0 ? "\nВсе — лично в руки."
                      : $"\nБез жильца, у порога, можно оставить {ThresholdDrops} {Plural(ThresholdDrops, "посылку", "посылки", "посылок")}, остальные — в руки.");
            return s;
        }

        static string Plural(int n, string one, string few, string many) =>
            n % 10 == 1 && n % 100 != 11 ? one : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 10 || n % 100 >= 20) ? few : many;

        static string Flats(IEnumerable<Order> orders) => string.Join(", ", orders.Select(o => $"кв. {o.Number} ({o.Floor + 1} эт.)"));

        /// <summary>The neighbour's keys at his door: once per level, HideSeconds behind it.</summary>
        public void OnHide(ApartmentDoor door)
        {
            if (Current != Phase.Playing || hiding) return;
            StartCoroutine(Hide(door));
        }

        /// <summary>
        /// In through the neighbour's door and the landing through his peephole. The creature comes no closer than
        /// two floors below, and goes back down to there. If something is in the flat, a floorboard, a breath at
        /// your neck, and you are back out on the landing with a slam it hears.
        /// </summary>
        IEnumerator Hide(ApartmentDoor door)
        {
            hiding = true;
            hides++;
            items.UseKeys();
            items.Douse();
            Player.CanMove = false;
            Player.CanInteract = false;
            Creature.KeepAway(Stairwell.FloorAt(door.transform.position.y));
            door.Unlock();
            yield return FadeTo(1f, 1.3f);
            door.Slam(0.25f); // shut behind you, carefully
            LookThroughPeephole(door);
            yield return FadeTo(0f, 0.6f);

            float hidden = 0f, worseAt = door.Worse ? Random.Range(4f, 6.5f) : float.MaxValue;
            while (hidden < HideSeconds && hidden < worseAt)
            {
                hidden += Time.deltaTime;
                yield return null;
            }
            bool fled = hidden >= worseAt;
            if (fled)
            {
                if (inside == null)
                {
                    var go = new GameObject("InsideTheFlat");
                    inside = Sfx.Make3D(go, 1f, 10f, Bus.World);
                }
                inside.transform.position = door.transform.position + door.transform.forward * 1.6f + Vector3.up * 1.5f; // behind you, in the flat
                inside.PlayOneShot(Sfx.Creaks[1], 0.9f);
                yield return new WaitForSeconds(1.3f);
                inside.transform.position = door.transform.position + door.transform.forward * 0.5f + Vector3.up * 1.6f;
                inside.PlayOneShot(Sfx.Breath, 1f);
                yield return new WaitForSeconds(0.8f);
                overlay = 1f; // out, now
            }
            else yield return FadeTo(1f, 0.5f);

            peephole = false;
            lens.intensity.value = 0f;
            lens.scale.value = 1f;
            Player.enabled = true;
            Vector3 outward = -door.transform.forward;
            Player.PlaceAt(door.transform.position + outward * 0.75f + Vector3.up * 0.05f, Quaternion.LookRotation(outward).eulerAngles.y);
            door.Slam(fled ? 1f : 0.3f);
            if (fled)
            {
                Creature.Heard(Sfx.DoorSlam, 1f);
                OnNoise(5f);
            }
            Creature.Release();
            Player.CanMove = Current == Phase.Playing;
            Player.CanInteract = Current == Phase.Playing;
            hiding = false;
            yield return FadeTo(0f, fled ? 0.15f : 0.5f);
        }

        IEnumerator FadeTo(float target, float seconds)
        {
            float from = overlay;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                overlay = Mathf.Lerp(from, target, t / seconds);
                yield return null;
            }
            overlay = target;
        }

        public void OnCaught()
        {
            if (Current != Phase.Playing || hiding) return;
            SetPhase(Phase.Caught);
            ReturnStock();
            items.Douse();
            LightButton.GlobalDisabled = true;
            foreach (var lamp in TimedLamp.All) lamp.TurnOff();
            Player.CanMove = false;
            Creature.Finale();
            Debug.Log("[Stairlight] Caught. " + Stats().Replace('\n', ' '));
            LogAttempt("догнало");
        }

        public void OnReachedHome(ApartmentDoor door)
        {
            if (Current != Phase.Playing) return;
            var left = Stairwell.Orders.Where(o => !o.Delivered).ToList();
            if (left.Count > 0)
            {
                // The last customer opens only for the courier who did the whole round.
                Notify("Сначала посылки: " + Flats(left));
                items.Remind();
                return;
            }
            SetPhase(Phase.Home);
            ReturnStock();
            items.Douse();
            Player.CanMove = false;
            Player.CanInteract = false;
            Creature.Active = false;
            door.Open();
            if (!LastLevel) Notify("— Заходите, быстро."); // the last customer was waiting at the door and knows why
            StartCoroutine(HomeSequence(door));
            if (!BotPlaying) Prefs.Finished(LevelIndex, Levels.Length);
            Debug.Log("[Stairlight] Home. " + Stats().Replace('\n', ' '));
            LogAttempt("дома");
        }

        // ---------- playtest ----------

        void Track(float dt)
        {
            if (Player.IsListening)
            {
                listenTime += dt;
                if (!wasListening) listens++;
                if (!wasListening && runTime - lastRummageAt < 4f) stashListens++; // let go of a panel to listen
            }
            wasListening = Player.IsListening;
            if (Player.IsRummaging)
            {
                rummageTime += dt;
                if (!TimedLamp.AnyLit) rummageDark += dt;
                lastRummageAt = runTime;
            }
            if (Player.IsRunning) runningTime += dt;
            minDistance = Mathf.Min(minDistance, Creature.Distance);

            questionCooldown -= dt;
            if (AskOn && !BotPlaying && Player.ListenSeconds >= 2f && questionCooldown <= 0f && answers.Count < MaxFloorQuestions)
            {
                asking = true;
                Time.timeScale = 0f; // the world waits; the sound it was making keeps ringing
            }
        }

        bool BotPlaying => GetComponent<PlaytestBot>() != null;

        static readonly Key[] Digits =
            { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        static readonly Key[] NumpadDigits =
            { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

        /// <summary>
        /// Floors as players name them: 0 = basement, 1–5. Between two landings either is right.
        /// </summary>
        void ReadAnswer(Keyboard kb)
        {
            if (kb == null) return;
            int guess = -1;
            for (int n = 0; n < Digits.Length; n++)
                if (kb[Digits[n]].wasPressedThisFrame || kb[NumpadDigits[n]].wasPressedThisFrame) guess = n;
            if (guess < 0) return;

            float named = Creature.Floor + 1f, playerNamed = Stairwell.FloorAt(Player.transform.position.y) + 1f;
            bool right = guess == Mathf.FloorToInt(named) || guess == Mathf.CeilToInt(named);
            if (right) rightAnswers++;
            answers.Add(string.Format(CultureInfo.InvariantCulture, "{0}→{1:0.0}{2}(игрок {3:0.0})", guess, named, right ? "✓" : "✗", playerNamed));
            asking = false;
            questionCooldown = FloorQuestionCooldown;
            Time.timeScale = 1f;
        }

        void LogAttempt(string outcome)
        {
            if (logged) return;
            logged = true;
            var bot = GetComponent<PlaytestBot>();
            string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            string List(IEnumerable<float> v) => string.Join(" ", v.Select(F));
            string row = string.Join(";",
                System.DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                bot != null ? "бот: " + bot.Mode : "человек",
                outcome, F(runTime), F(darkTime), presses.ToString(),
                List(floorTimes), List(margins), margins.Count > 0 ? F(margins.Average()) : "",
                minDistance < float.MaxValue ? F(minDistance) : "", listens.ToString(), F(listenTime), F(runningTime), Player.Trips.ToString(),
                rightAnswers.ToString(), answers.Count.ToString(), string.Join(" ", answers),
                List(LightDurations), F(Level.CreatureSecondsPerFloor), F(RunStepLightCost), seedUsed.ToString(),
                $"{LevelIndex + 1} {Level.Name}", noises.ToString(), rings.ToString(), hides.ToString(),
                items.Matches.ToString(), F(items.PhoneCharge), breaker.Trips.ToString(),
                items.Found.ToString(), F(rummageTime), F(rummageDark), stashListens.ToString(),
                Stairwell.Repairs.Count(r => !r.IsBroken).ToString(), F(Stairwell.Repairs.Sum(r => r.WorkSeconds)),
                Stairwell.Grates.Count(g => g.WasLatched).ToString(), F(Stairwell.Grates.Sum(g => g.Held)),
                Stairwell.Orders.Count.ToString(), Stairwell.Orders.Count(o => o.Status == Order.State.Handed).ToString(),
                Stairwell.Orders.Count(o => o.Status == Order.State.Left).ToString(),
                Stairwell.Orders.Sum(o => o.Misses).ToString(), items.Tenge.ToString(),
                F(Stairwell.Orders.Sum(o => o.Waited)), F(Stairwell.Orders.Sum(o => o.WaitedDark)),
                string.Join(" ", Stairwell.Orders.Select(o => F(o.AnswerSeconds))),
                Creature.Rushes.ToString(), Creature.Pauses.ToString(),
                botRun ? "" : Prefs.Wallet.ToString(), boughtMatches.ToString(), F(boughtCharge));
            PlaytestLog.Append(row);
            Debug.Log($"[Stairlight] Playtest: {row}\n→ {PlaytestLog.FilePath}");
        }

        // ---------- the kiosk ----------

        /// <summary>What the kiosk sold for this attempt goes into the pockets; charge waits for a подъезд with a phone.</summary>
        void TakeStock()
        {
            if (botRun) return;
            boughtMatches = Prefs.StockMatches;
            boughtCharge = Level.PhoneSeconds > 0f ? Prefs.StockCharge : 0f;
            if (boughtMatches > 0) items.AddMatches(boughtMatches, false);
            if (boughtCharge > 0f) items.AddCharge(boughtCharge);
            Prefs.SetStock(0, Prefs.StockCharge - boughtCharge);
        }

        /// <summary>The attempt is over: bought matches and charge it did not use go back to the stock.</summary>
        void ReturnStock()
        {
            if (botRun || stockReturned || (object)items == null) return;
            stockReturned = true;
            int matches = Mathf.Min(boughtMatches, items.Matches);
            float charge = Mathf.Min(boughtCharge, items.PhoneCharge);
            if (matches > 0 || charge > 0f) Prefs.SetStock(Prefs.StockMatches + matches, Prefs.StockCharge + charge);
        }

        void Buy(bool match)
        {
            if (Prefs.Buy(match ? MatchPrice : ChargePrice, match ? 1 : 0, match ? 0f : ChargeSeconds))
                Notify(match ? "Куплена спичка" : $"Куплен заряд: +{ChargeSeconds:0} с фонарика");
            else Notify("Не хватает чаевых");
        }

        /// <summary>The end screen's kiosk lines: the wallet, the prices, what waits for the next attempt.</summary>
        string Kiosk()
        {
            if (botRun) return "";
            string s = $"\n\nКошелёк: {Prefs.Wallet} тг.   Ларёк: 1 — спичка ({MatchPrice} тг)   2 — заряд фонарика +{ChargeSeconds:0} с ({ChargePrice} тг)";
            if (Prefs.StockMatches > 0 || Prefs.StockCharge > 0f)
                s += $"\nНа следующую попытку: спичек {Prefs.StockMatches}, заряд {Prefs.StockCharge:0} с";
            return s;
        }

        void Notify(string text)
        {
            notice = text;
            noticeUntil = Time.unscaledTime + 2.5f;
        }

        IEnumerator HomeSequence(ApartmentDoor door)
        {
            yield return new WaitForSeconds(SlamAt);
            door.Slam();
            foreach (var lamp in TimedLamp.All) lamp.TurnOff(true); // the landing goes dark behind the door
            yield return new WaitForSeconds(PeepholeAt - SlamAt);
            LookThroughPeephole(door);
            yield return new WaitForSeconds(LampByItselfAt - PeepholeAt);
            // Nobody pressed it.
            Stairwell.Lamps[Stairwell.Lamps.Count - 1].TurnOn(10f);
        }

        void LookThroughPeephole(ApartmentDoor door)
        {
            Player.enabled = false; // stop the controller driving the camera; the listener moves with it
            var t = door.transform;
            Vector3 outward = -t.forward; // the door's local +z points into the flat
            Player.Cam.transform.SetPositionAndRotation(t.position + Vector3.up * 1.55f + outward * 0.12f,
                                                        Quaternion.LookRotation(outward) * Quaternion.Euler(14f, 0f, 0f));
            Player.Cam.fieldOfView = 100f;
            lens.intensity.value = 0.55f;
            lens.scale.value = 1.15f;
            peephole = true;
        }

        string Stats()
        {
            string margin = margins.Count > 0 ? $"{margins.Average():0.0} с" : "—";
            string s = $"Время: {runTime:0.0} с · в темноте: {darkTime:0.0} с · нажатий: {presses}\n" +
                       $"Средний запас света у следующей кнопки: {margin}";
            var orders = Stairwell.Orders;
            if (orders.Count > 0)
                s += $"\nПосылки: в руки {orders.Count(o => o.Status == Order.State.Handed)}, у порога {orders.Count(o => o.Status == Order.State.Left)}" +
                     $" из {orders.Count} · чаевые: {items.Tenge} тг";
            return s;
        }

        // ---------- presentation ----------

        void OnGUI()
        {
            EnsureStyles();
            float fade = 0f;
            string title = null, text = null;
            switch (Current)
            {
                case Phase.Intro:
                    fade = Mathf.Clamp01(introSeconds - phaseTime);
                    title = LevelIndex == 0 ? "Свет в подъезде" : $"{LevelIndex + 1}. {Level.Name}";
                    text = Briefing() + (string.IsNullOrEmpty(Level.Intro) ? "" : "\n\n" + Level.Intro);
                    break;
                case Phase.Caught:
                    fade = Mathf.Clamp01(phaseTime - (CaughtTextAt - 1f));
                    if (phaseTime > CaughtTextAt) { title = "Оно догнало."; text = Stats() + Kiosk() + "\n\nR — ещё раз     Esc — меню"; }
                    break;
                case Phase.Home:
                    if (phaseTime < PeepholeAt) fade = Mathf.Clamp01(phaseTime);
                    else if (phaseTime < HomeTextAt - 1.2f) fade = Mathf.Clamp01(1f - (phaseTime - PeepholeAt) / 0.8f);
                    else fade = Mathf.Clamp01((phaseTime - (HomeTextAt - 1.2f)) / 1.2f);
                    if (phaseTime > HomeTextAt)
                    {
                        title = LastLevel ? "Дома." : "Доставлено.";
                        text = Stats() + Kiosk() + (LastLevel ? "\n\nКонец.     R — сначала" : $"\n\nR — дальше: {Levels[LevelIndex + 1].Name}") + "     Esc — меню";
                    }
                    break;
            }

            fade = Mathf.Max(fade, overlay); // hiding at the neighbour's
            if (peephole && fade < 1f) DrawPeephole();
            if (fade > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, fade);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (title != null)
            {
                GUI.color = new Color(1f, 1f, 1f, Current == Phase.Intro ? fade : 1f);
                float y = Screen.height * 0.36f, titleH = titleStyle.fontSize * 1.6f;
                GUI.Label(new Rect(0, y, Screen.width, titleH), title, titleStyle);
                GUI.Label(new Rect(Screen.width * 0.1f, y + titleH + 10, Screen.width * 0.8f, textStyle.fontSize * 12f), text, textStyle);
                GUI.color = Color.white;
            }
            DrawItems();
            if (asking) DrawQuestion();
            if (notice != null && Time.unscaledTime < noticeUntil)
                GUI.Label(new Rect(0, Screen.height * 0.08f, Screen.width, 40), notice, textStyle);
            if (showDebug) DrawDebug();
        }

        /// <summary>What the player carries, along the bottom: for the first seconds of a level and after each change.</summary>
        void DrawItems()
        {
            if (items == null || !items.Carries || Current != Phase.Playing || hiding) return;
            float a = Mathf.Clamp01(Mathf.Max(5f - phaseTime, 3f - (Time.time - items.ChangedAt)));
            if (a <= 0f) return;
            var view = PixelScreen.ScreenRect;
            var rect = new Rect(view.x + 24f, view.yMax - hudStyle.fontSize * 2.6f, view.width - 48f, hudStyle.fontSize * 2f);
            string line = items.Describe();
            float shadow = Mathf.Max(1f, hudStyle.fontSize / 10f); // readable over the parcel in hand and a lit floor
            GUI.color = new Color(0f, 0f, 0f, a * 0.85f);
            GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), line, hudStyle);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(rect, line, hudStyle);
            GUI.color = Color.white;
        }

        void DrawQuestion()
        {
            var view = PixelScreen.ScreenRect;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(view.x, view.center.y - 70, view.width, 140), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(view.x, view.center.y - 50, view.width, titleStyle.fontSize * 1.6f), "На каком этаже оно?", titleStyle);
            GUI.Label(new Rect(view.x, view.center.y + 15, view.width, 40), $"0 — подвал, 1–{Mathf.Min(9, Stairwell.Floors)} — этаж", textStyle);
        }

        /// <summary>A round, soft-edged hole in black, centred on the camera's 16:9 viewport.</summary>
        void DrawPeephole()
        {
            if (peepholeMask == null)
            {
                const int n = 256;
                peepholeMask = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        float dx = (i + 0.5f) / n * 2f - 1f, dy = (j + 0.5f) / n * 2f - 1f;
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, Mathf.Sqrt(dx * dx + dy * dy)));
                        px[j * n + i] = new Color32(0, 0, 0, (byte)(a * 255f));
                    }
                peepholeMask.SetPixels32(px);
                peepholeMask.Apply();
            }
            var view = PixelScreen.ScreenRect;
            float size = view.height * 0.94f, x = view.center.x - size * 0.5f, y = view.center.y - size * 0.5f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x, y, size, size), peepholeMask);
            GUI.color = Color.black;
            var black = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(0f, 0f, x + 1f, Screen.height), black);
            GUI.DrawTexture(new Rect(x + size - 1f, 0f, Screen.width - x - size + 1f, Screen.height), black);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, y + 1f), black);
            GUI.DrawTexture(new Rect(0f, y + size - 1f, Screen.width, Screen.height - y - size + 1f), black);
            GUI.color = Color.white;
        }

        void DrawDebug()
        {
            float pf = Stairwell.FloorAt(Player.transform.position.y);
            var lamps = "";
            foreach (var l in Stairwell.Lamps) lamps += l.Burnt ? $"{l.Floor + 1}:x  " : l.IsLit ? $"{l.Floor + 1}:{l.Remaining:0.0}  " : $"{l.Floor + 1}:—  ";
            string s =
                $"{LevelIndex + 1}. {Level.Name}   {Current}{(hiding ? " (у соседа)" : "")}   t={runTime:0.0}s   в темноте={darkTime:0.0}s\n" +
                $"Игрок: этаж {pf + 1f:0.00}   бег={Player.IsRunning}   слушает={Player.ListenFocus:0.00}   страх={Player.Fear:0.00}\n" +
                $"Существо: этаж {Creature.Floor + 1f:0.00}   дистанция={Creature.Distance:0.00}   " +
                $"проснулось={Creature.IsAwake}   идёт={Creature.IsMoving}   ускорено={Creature.IsBoosted}   назад={Creature.Retreating:0.0}\n" +
                $"  шаг={Creature.Pace}   опережает средний темп на {Creature.Lead:+0.00;-0.00} эт.   рывков {Creature.Rushes}, замираний {Creature.Pauses}   ярость {Creature.Rage:0.00} эт.\n" +
                $"Лампы: {lamps}  щиток: {(Breaker.IsOut ? "ВЫБИЛО" : $"{breaker.Load:0.0}/{BreakerTripSteps:0}")} (выбивало {breaker.Trips})\n" +
                $"Запас света у последней кнопки: {(lastMargin < 0 ? "—" : lastMargin.ToString("0.0") + " с")}";
            s += $"\nВопросы: {AskOn} (F6)   бот: F8   лог: {PlaytestLog.FilePath}";
            GUI.Box(new Rect(10, 10, 760, 150), GUIContent.none);
            GUI.Label(new Rect(18, 14, 750, 145), s, debugStyle);
        }

        void EnsureStyles()
        {
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                titleStyle.normal.textColor = new Color(0.85f, 0.82f, 0.75f);
                textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true };
                textStyle.normal.textColor = new Color(0.6f, 0.58f, 0.54f);
                hudStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerLeft };
                hudStyle.normal.textColor = new Color(0.62f, 0.6f, 0.55f);
                debugStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                debugStyle.normal.textColor = new Color(0.6f, 1f, 0.6f);
            }
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            titleStyle.fontSize = Mathf.Max(20, Mathf.RoundToInt(40 * scale));
            textStyle.fontSize = Mathf.Max(12, Mathf.RoundToInt(18 * scale));
            hudStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(16 * scale));
        }
    }
}
