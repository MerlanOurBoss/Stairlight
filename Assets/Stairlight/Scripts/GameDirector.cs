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
    /// the same подъезд after being caught, the next one after «Доставлено.», after the last one's «Дома.» the
    /// morning (the same house, down and out into the day: the end). «Смена» runs address after address instead.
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

        /// <summary>Out: the morning's street door opened on the day.</summary>
        public enum Phase { Title, Intro, Playing, Caught, Home, Out }
        public Phase Current { get; private set; }

        /// <summary>The story's подъезды; the morning after the last one; «Смена», address after address.</summary>
        public enum Mode { Story, Morning, Shift }

        public Stairwell Stairwell { get; private set; }
        public PlayerController Player { get; private set; }
        public Creature Creature { get; private set; }
        public int LevelIndex { get; private set; }
        /// <summary>What is being played: one of Levels, the morning, or a shift's address.</summary>
        public Level Level { get; private set; }
        public static Mode RunMode => mode;
        bool LastLevel => mode == Mode.Story && LevelIndex == Levels.Length - 1;
        bool IsMorning => mode == Mode.Morning;

        /// <summary>Where the player is, for the pause menu.</summary>
        public string PlaceName => mode switch
        {
            Mode.Morning => "Утро",
            Mode.Shift => $"{ShiftName}, адрес {shiftAddress}",
            _ => $"{LevelIndex + 1}. {Level.Name}",
        };

        static string ShiftName => shiftDaily ? $"Смена дня ({Shift.Date(runSeed)})" : "Смена";

        /// <summary>The level being played; a scene reload (R, F8) keeps it until the director moves on.</summary>
        static int? playing;
        /// <summary>The next load opens on the title: at launch and after «Главное меню».</summary>
        static bool atTitle = true;
        static Mode mode;
        /// <summary>The morning: the layout seed of the night it follows. A shift: its seed (the date for the day's).</summary>
        static int runSeed;
        static int shiftAddress = 1, shiftTips;
        static bool shiftDaily;

        // Home: the door swings, black, slam; then the landing through the peephole, where the light comes on by itself.
        const float CaughtTextAt = 5f, SlamAt = 1.3f, PeepholeAt = 2.2f, LampByItselfAt = 4.4f, HomeTextAt = 8.5f;
        // Out: white, then black, then the last words.
        const float WhiteSeconds = 1.8f, BlackAt = 3.5f, OutTextAt = 6f;

        AudioSource ambience, inside, pocket; // pocket: the phone and the money on you
        Items items;
        Breaker breaker;
        GameMenu menu;
        Scare scare;
        LensDistortion lens;
        Texture2D peepholeMask;
        float phaseTime, runTime, darkTime, lastMargin = -1f, introSeconds, overlay, echo;
        int presses, seedUsed, noises, rings, hides;
        bool showDebug, peephole, hiding, shiftRecord;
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
            mode = Mode.Story;
            runSeed = 0;
            shiftAddress = 1;
            shiftTips = 0;
            shiftDaily = false;
        }

        void Awake()
        {
            Instance = this;
            if (Levels == null || Levels.Length == 0) Levels = Level.Defaults();
            bool bot = botRun = PlaytestBot.NextRun != null;
            bool title = ShowTitle && atTitle && !bot; // behind the title stands the подъезд «Продолжить» would open
            atTitle = false;
            if (title) mode = Mode.Story; // behind the title stands a подъезд of the story
            LevelIndex = Mathf.Clamp(title ? Prefs.Last : playing ?? StartLevel - 1, 0, Levels.Length - 1);
            if (mode == Mode.Morning) LevelIndex = Levels.Length - 1;
            playing = LevelIndex;
            Level = mode switch
            {
                Mode.Morning => Level.Morning(Levels[^1]),
                Mode.Shift => Shift.Make(runSeed, shiftAddress),
                _ => Levels[LevelIndex],
            };
            introSeconds = IntroSeconds + (LevelIndex > 0 || mode != Mode.Story ? 1.5f : 0f) + (mode == Mode.Shift ? 2f : 0f); // more to read
            LightButton.GlobalDisabled = false;
            Mix.Init();
            Mix.SetListenDuck(0f); // exposed params outlive the scene: reset after a restart
            Mix.SetEcho(0f);
            Sfx.Init();
            SetupRendering();

            seedUsed = mode switch
            {
                Mode.Morning when runSeed != 0 => runSeed, // the house of the night before
                Mode.Shift => Shift.LayoutSeed(runSeed, shiftAddress),
                _ => Seed != 0 ? Seed : Random.Range(1, int.MaxValue),
            };
            Stairwell = BuildStairwell(seedUsed, null, Level);
            foreach (var stash in Stairwell.Stashes) stash.SearchSeconds = StashSearchSeconds;
            foreach (var repair in Stairwell.Repairs)
                repair.TrySeconds = repair.GetComponent<TimedLamp>() != null ? BulbTapSeconds : RepairTrySeconds;
            foreach (var gate in Stairwell.Grates)
            {
                gate.LatchSeconds = GrateLatchSeconds;
                gate.HoldSeconds = Random.Range(GrateBreakMinSeconds, Mathf.Max(GrateBreakMinSeconds, GrateBreakMaxSeconds));
            }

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
            if (IsMorning) stockReturned = true; // nothing to take out into the morning, nothing to give back
            else TakeStock();
            breaker = new GameObject("Breaker").AddComponent<Breaker>();
            breaker.Setup(Stairwell, Player, BreakerTripSteps, BreakerCoolPerSecond, BreakerOutSeconds);

            Creature = new GameObject("Creature").AddComponent<Creature>();
            Creature.Init(Stairwell, Player, CreatureStartFloor, Level.CreatureSecondsPerFloor);
            Creature.Mimic = Level.Mimic;
            Creature.BlackoutSpeedMultiplier = BlackoutRush;
            if (!IsMorning) scare = Scare.Place(this, Level.Scare, seedUsed);

            ambience = gameObject.AddComponent<AudioSource>();
            ambience.clip = Sfx.RoomTone;
            ambience.loop = true;
            ambience.spatialBlend = 0f;
            ambience.volume = 0.35f;
            Mix.Route(ambience, Bus.Ambience);
            ambience.Play();
            pocket = gameObject.AddComponent<AudioSource>();
            pocket.playOnAwake = false;
            pocket.spatialBlend = 0f;
            Mix.Route(pocket, Bus.Player);
            if (IsMorning) SetupMorning();
            else StartCoroutine(NightWind());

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
                if (!bot && mode == Mode.Story) Prefs.Started(LevelIndex);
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
            bool walledIn = peephole || Stairwell.Lift != null && Stairwell.Lift.PlayerInside; // a flat, a cabin: the stairwell is outside
            echo = Mathf.MoveTowards(echo, walledIn ? -12f : 0f, dt * 24f);
            Mix.SetEcho(echo);

            // Closer than FearDistance floors, the player's breathing and steps speed up. Frozen at the end.
            float fear = IsMorning ? 0f : Mathf.Clamp01((FearDistance - Creature.Distance) / (FearDistance - 0.4f));
            Player.Fear = Current == Phase.Playing ? Mathf.MoveTowards(Player.Fear, fear, dt * 0.35f) : 0f;

            switch (Current)
            {
                case Phase.Intro:
                    if (phaseTime >= introSeconds)
                    {
                        Player.CanMove = true;
                        Creature.Active = !IsMorning; // asleep in the basement all morning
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
                case Phase.Out:
                    if (Current == Phase.Caught) ambience.volume = Mathf.MoveTowards(ambience.volume, 0f, dt * 0.35f); // dead quiet, then it breathes
                    if (AwaitsRestart && !botRun && Current != Phase.Out)
                    {
                        var pad = Gamepad.current;
                        if (kb != null && kb.digit1Key.wasPressedThisFrame || pad != null && pad.buttonWest.wasPressedThisFrame) Buy(true);
                        if (kb != null && kb.digit2Key.wasPressedThisFrame || pad != null && pad.buttonNorth.wasPressedThisFrame) Buy(false);
                    }
                    bool restart = (kb != null && kb.rKey.wasPressedThisFrame)
                                   || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
                    if (AwaitsRestart && restart) Next();
                    break;
            }
        }

        // ---------- menu ----------

        /// <summary>Parcels this attempt may still leave on a mat without the resident.</summary>
        public int ThresholdsLeft => Mathf.Max(0, ThresholdDrops - thresholdsUsed);

        /// <summary>The pause menu may open: not on the title, not while the playtest question waits for a digit.</summary>
        public bool CanPause => Current != Phase.Title && !asking;

        /// <summary>The end text is up: R / Start mean «again» (or «next»), not pause.</summary>
        public bool AwaitsRestart => (Current == Phase.Caught && phaseTime > CaughtTextAt) || (Current == Phase.Home && phaseTime > HomeTextAt)
                                     || (Current == Phase.Out && phaseTime > OutTextAt);

        /// <summary>
        /// R at the end: caught, the same подъезд again (a shift starts over); home, the next подъезд, the next
        /// address, or after the last подъезд the morning; out in the morning, the title.
        /// </summary>
        void Next()
        {
            switch (Current)
            {
                case Phase.Out:
                    ToTitle();
                    return;
                case Phase.Home when mode == Mode.Shift:
                    shiftAddress++;
                    break;
                case Phase.Home when LastLevel:
                    mode = Mode.Morning;
                    runSeed = seedUsed;
                    break;
                case Phase.Home:
                    playing = (LevelIndex + 1) % Levels.Length;
                    break;
                case Phase.Caught when mode == Mode.Shift:
                    StartShift(shiftDaily, shiftDaily ? runSeed : NewShiftSeed());
                    break;
            }
            Reload();
        }

        /// <summary>From the title: play this подъезд. The one already standing behind the menu starts at once.</summary>
        public void Begin(int level)
        {
            mode = Mode.Story;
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

        /// <summary>The same подъезд from the start, new layout; a shift from its first address; the same morning.</summary>
        public void Restart()
        {
            if (mode == Mode.Shift) StartShift(shiftDaily, runSeed);
            Reload();
        }

        /// <summary>From the menu: the morning after the last подъезд (in a house of its own).</summary>
        public void BeginMorning()
        {
            mode = Mode.Morning;
            runSeed = Random.Range(1, int.MaxValue);
            Reload();
        }

        /// <summary>From the menu: today's shift (the same for everyone today) or a random one.</summary>
        public void BeginShift(bool daily)
        {
            StartShift(daily, daily ? Shift.DailySeed(System.DateTime.Now) : NewShiftSeed());
            Reload();
        }

        static int NewShiftSeed() => Random.Range(1, 1000000);

        static void StartShift(bool daily, int seed)
        {
            mode = Mode.Shift;
            shiftDaily = daily;
            runSeed = seed;
            shiftAddress = 1;
            shiftTips = 0;
        }

        public void ToTitle()
        {
            atTitle = true;
            mode = Mode.Story;
            Reload();
        }

        static void Reload() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

        void SetPhase(Phase phase)
        {
            Current = phase;
            phaseTime = 0f;
            if (phase == Phase.Intro && !IsMorning) StartCoroutine(Arrive());
        }

        // ---------- events ----------

        /// <summary>A landing lamp switched on by its button or its motion sensor; `presses` counts them on that floor.</summary>
        public void OnLightSwitched(int floor, int floorPresses)
        {
            presses++;
            if (!IsMorning) Creature.Wake(); // the click and the light reach the basement; in the morning it sleeps on
            if (scare != null) scare.OnLight(floor, floorPresses);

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
            if (IsMorning) return "";
            int home = Stairwell.HomeDoor != null ? Stairwell.HomeDoor.Number : 0;
            if (mode == Mode.Shift)
                return $"{Level.Name}. {ShiftName}, чаевые за смену: {shiftTips} тг.\nПоследний заказ — кв. {home}, {Stairwell.Floors}-й этаж." +
                       (string.IsNullOrEmpty(Level.Comment) ? "" : $"\nКомментарий: «{Level.Comment}»") +
                       (Stairwell.Orders.Count > 0 ? "\nСначала — по пути: " + Flats(Stairwell.Orders) : "");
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
            if (mode == Mode.Shift)
            {
                shiftTips += items.Tenge;
                if (!botRun) shiftRecord = Prefs.RecordShift(shiftDaily, runSeed, shiftAddress - 1, shiftTips);
            }
            Debug.Log("[Stairlight] Caught. " + Stats().Replace('\n', ' '));
            LogAttempt("догнало");
        }

        public void OnReachedHome(ApartmentDoor door)
        {
            if (Current != Phase.Playing) return;
            if (IsMorning)
            {
                Notify("Смена в девять. Вниз.");
                return;
            }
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
            if (mode == Mode.Shift) shiftTips += items.Tenge;
            else if (!BotPlaying) Prefs.Finished(LevelIndex, Levels.Length);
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
            if (logged || IsMorning) return;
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
                mode == Mode.Shift ? $"смена {runSeed}/{shiftAddress} {Level.Name}" : $"{LevelIndex + 1} {Level.Name}",
                noises.ToString(), rings.ToString(), hides.ToString(),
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
                botRun ? "" : Prefs.Wallet.ToString(), boughtMatches.ToString(), F(boughtCharge),
                Stairwell.Lift != null ? Stairwell.Lift.Rides.ToString() : "", Stairwell.Lift != null ? Stairwell.Lift.Stucks.ToString() : "",
                scare != null ? Level.Scare.ToString() : "");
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
            {
                Notify(match ? "Куплена спичка" : $"Куплен заряд: +{ChargeSeconds:0} с фонарика");
                pocket.PlayOneShot(Sfx.Coins, 0.5f);
            }
            else
            {
                Notify("Не хватает чаевых");
                pocket.PlayOneShot(Sfx.ButtonClick, 0.4f);
            }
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

        // ---------- the night ----------

        /// <summary>In off the street: the door falls shut behind you and the stairwell answers; then the phone buzzes with the order.</summary>
        IEnumerator Arrive()
        {
            yield return new WaitForSeconds(0.2f);
            var door = Sfx.Make3D(new GameObject("Street_Door_Sound"), 2f, 30f, Bus.World);
            door.transform.SetParent(transform);
            door.transform.position = Stairwell.ExitDoor.position + Vector3.up * 1.2f;
            door.PlayOneShot(Sfx.StreetDoor, 0.8f);
            yield return new WaitForSeconds(1.3f);
            pocket.PlayOneShot(Sfx.PhoneBuzz, 0.3f);
        }

        /// <summary>Wind in the window of the nearest middle landing, now and then; never over a player who is listening.</summary>
        IEnumerator NightWind()
        {
            var src = Sfx.Make3D(new GameObject("Wind"), 1.5f, 14f, Bus.Ambience);
            src.transform.SetParent(transform);
            int last = -1;
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(9f, 22f));
                if (Player.IsListening || Current == Phase.Caught) continue;
                float f = Mathf.Max(0f, Mathf.Floor(Stairwell.FloorAt(Player.transform.position.y))) + 0.5f;
                src.transform.position = Stairwell.transform.TransformPoint(
                    new Vector3(Stairwell.Width * 0.5f, f * Stairwell.FloorHeight + 1.3f, Stairwell.LandingDepth + Stairwell.FlightRun + Stairwell.MidDepth));
                Sfx.PlayVaried(src, Sfx.Winds, ref last, 0.7f, 1f, 0.08f, 3f);
            }
        }

        // ---------- the morning ----------

        /// <summary>
        /// Out of the flat at the top, the door shut behind you, grey day in the windows. Nothing is wrong on the stairs
        /// this time; somebody goes down ahead of you; the yard is awake. Near the bottom, from the basement, it breathes.
        /// </summary>
        void SetupMorning()
        {
            var home = Stairwell.HomeDoor;
            if (home != null)
            {
                Vector3 outward = -home.transform.forward;
                Player.PlaceAt(home.transform.position + outward * 0.8f + Vector3.up * 0.05f, Quaternion.LookRotation(outward).eulerAngles.y);
                home.Slam(0.3f);
            }
            Stairwell.Dawn(new Color(0.46f, 0.5f, 0.56f));
            var ambient = new Color(0.075f, 0.08f, 0.09f);
            RenderSettings.ambientLight = ambient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fogColor = new Color(0.1f, 0.105f, 0.115f);
            RenderSettings.fogDensity = FogDensity * 0.6f;
            StreetExit.Add(Stairwell.ExitDoor);
            StartCoroutine(MorningLife());
            StartCoroutine(Yard());
        }

        IEnumerator MorningLife()
        {
            var go = new GameObject("Neighbour_Leaving");
            var src = Sfx.Make3D(go, 1f, 18f, Bus.World);
            while (Current != Phase.Playing) yield return null;
            yield return new WaitForSeconds(3f);
            // A door two floors down, a key in its lock, and somebody's steps going down to work ahead of you.
            float f = Mathf.Max(1f, Stairwell.Floors - 3);
            go.transform.position = Stairwell.PathPoint(f) + Vector3.down * 0.5f;
            src.PlayOneShot(Sfx.DoorSlam, 0.45f);
            yield return new WaitForSeconds(0.7f);
            src.PlayOneShot(Sfx.DoorLocked, 0.35f);
            yield return new WaitForSeconds(1.2f);
            int last = 0;
            while (f > 0.05f && Current == Phase.Playing)
            {
                f -= 0.085f;
                go.transform.position = Stairwell.PathPoint(f) + Vector3.down * 0.9f;
                Sfx.PlayVaried(src, Sfx.PlayerSteps, ref last, 0.45f, 0.94f, 0.05f);
                yield return new WaitForSeconds(0.52f);
            }
            if (Current != Phase.Playing) yield break;
            go.transform.position = Stairwell.ExitDoor.position + Vector3.up * 1.2f;
            src.PlayOneShot(Sfx.ExitBuzz, 0.6f);
            yield return new WaitForSeconds(1.4f);
            src.PlayOneShot(Sfx.StreetDoor, 0.55f);

            // It is still down there. It never woke up.
            while (Current == Phase.Playing && Stairwell.FloorAt(Player.transform.position.y) > 0.6f) yield return null;
            if (Current != Phase.Playing) yield break;
            yield return new WaitForSeconds(1.5f);
            go.transform.position = Stairwell.transform.TransformPoint(new Vector3(Stairwell.Width * 0.5f, -Stairwell.FloorHeight + 0.8f, Stairwell.LandingDepth));
            src.pitch = 0.92f;
            src.PlayOneShot(Sfx.Sniff, 0.5f);
            yield return new WaitForSeconds(2.2f);
            src.PlayOneShot(Sfx.Breath, 0.35f);
        }

        /// <summary>The day outside, through the glass: a car going past, the crows.</summary>
        IEnumerator Yard()
        {
            var src = Sfx.Make3D(new GameObject("Yard_Sounds"), 4f, 40f, Bus.Ambience);
            src.transform.SetParent(transform);
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(5f, 12f));
                float f = Mathf.Max(0f, Stairwell.FloorAt(Player.transform.position.y));
                src.transform.position = Stairwell.transform.TransformPoint(
                    new Vector3(Stairwell.Width * 0.5f + Random.Range(-6f, 6f), f * Stairwell.FloorHeight + 1.5f, Stairwell.LandingDepth + 2.4f + Stairwell.MidDepth + 6f));
                var clip = Random.value < 0.45f ? Sfx.Traffic : Sfx.Crows[Random.Range(0, Sfx.Crows.Length)];
                src.PlayOneShot(clip, Random.Range(0.4f, 0.6f));
            }
        }

        /// <summary>The street door opened on the morning: white, and the end.</summary>
        public void OnLeftBuilding()
        {
            if (Current != Phase.Playing || !IsMorning) return;
            SetPhase(Phase.Out);
            Player.CanMove = false;
            Player.CanInteract = false;
            if (!botRun) Prefs.EndingSeen = true;
            Debug.Log("[Stairlight] Morning: out.");
        }

        /// <summary>The caught screen of a shift: how far it went, and the record it plays for.</summary>
        string ShiftOver()
        {
            int done = shiftAddress - 1;
            var best = shiftDaily ? Prefs.DayBest(runSeed) : Prefs.ShiftBest;
            string s = $"\n\nСмена окончена. Адресов сдано: {done} · чаевые за смену: {shiftTips} тг";
            if (botRun) return s;
            if (shiftRecord) s += shiftDaily ? "\nРекорд дня!" : "\nРекорд!";
            else if (best.addresses > 0 || best.tips > 0) s += $"\n{(shiftDaily ? "Рекорд дня" : "Рекорд")}: {best.addresses} адр. · {best.tips} тг";
            return s;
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
                    title = mode switch
                    {
                        Mode.Morning => "Утро",
                        Mode.Shift => $"Адрес {shiftAddress}",
                        _ => LevelIndex == 0 ? "Свет в подъезде" : $"{LevelIndex + 1}. {Level.Name}",
                    };
                    string brief = Briefing();
                    text = brief + (string.IsNullOrEmpty(Level.Intro) ? "" : (brief.Length > 0 ? "\n\n" : "") + Level.Intro);
                    break;
                case Phase.Caught:
                    fade = Mathf.Clamp01(phaseTime - (CaughtTextAt - 1f));
                    if (phaseTime > CaughtTextAt)
                    {
                        title = "Оно догнало.";
                        text = mode == Mode.Shift
                            ? Stats() + ShiftOver() + Kiosk() + (shiftDaily ? "\n\nR — смена дня заново" : "\n\nR — новая смена") + "     Esc — меню"
                            : Stats() + Kiosk() + "\n\nR — ещё раз     Esc — меню";
                    }
                    break;
                case Phase.Home:
                    if (phaseTime < PeepholeAt) fade = Mathf.Clamp01(phaseTime);
                    else if (phaseTime < HomeTextAt - 1.2f) fade = Mathf.Clamp01(1f - (phaseTime - PeepholeAt) / 0.8f);
                    else fade = Mathf.Clamp01((phaseTime - (HomeTextAt - 1.2f)) / 1.2f);
                    if (phaseTime > HomeTextAt)
                    {
                        title = LastLevel ? "Дома." : "Доставлено.";
                        string next = mode == Mode.Shift ? $"\n\nАдрес сдан. Чаевые за смену: {shiftTips} тг\n\nR — следующий адрес"
                                    : LastLevel ? "\n\nR — утро" : $"\n\nR — дальше: {Levels[LevelIndex + 1].Name}";
                        text = Stats() + Kiosk() + next + "     Esc — меню";
                    }
                    break;
                case Phase.Out:
                    fade = Mathf.Clamp01(phaseTime / WhiteSeconds);
                    if (phaseTime > OutTextAt)
                    {
                        title = "Конец.";
                        text = $"Ночная смена позади: {Levels.Length} подъездов. В кошельке {Prefs.Wallet} тг.\n\n" +
                               "Открыт режим «Смена»: адрес за адресом, пока не догонит. Каждый день — своя смена дня.\n\nR — главное меню";
                    }
                    break;
            }

            fade = Mathf.Max(fade, overlay); // hiding at the neighbour's
            if (peephole && fade < 1f) DrawPeephole();
            if (fade > 0f)
            {
                var shade = Current == Phase.Out ? Color.Lerp(new Color(0.95f, 0.95f, 0.92f), Color.black, Mathf.Clamp01((phaseTime - BlackAt) / 2f)) : Color.black;
                GUI.color = new Color(shade.r, shade.g, shade.b, fade);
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
                $"{PlaceName}   {Current}{(hiding ? " (у соседа)" : "")}   t={runTime:0.0}s   в темноте={darkTime:0.0}s\n" +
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
