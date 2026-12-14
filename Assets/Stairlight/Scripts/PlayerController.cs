using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Stairlight
{
    /// <summary>
    /// First-person controller: WASD + mouse, E — light button / door, Shift — run (loud),
    /// hold RMB — freeze and listen. Creates its own camera and audio listener.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Движение")]
        [Tooltip("~7 с на этаж от кнопки до кнопки")] public float WalkSpeed = 1.4f;
        [Tooltip("~4 с на этаж")] public float RunSpeed = 2.45f;
        public float Acceleration = 10f;
        public float EyeHeight = 1.6f;

        [Header("Обзор")]
        public float MouseSensitivity = 0.08f;
        public float GamepadLookSpeed = 150f;

        [Header("Действия")]
        public float InteractDistance = 1.8f;
        [Tooltip("Сколько слушать до полной ясности (1 с — близко/далеко, 3 с — точный этаж)")]
        public float ListenFullSeconds = 3f;
        public float StepDistanceWalk = 0.62f;
        public float StepDistanceRun = 0.9f;
        [Tooltip("Сколько секунд света съедает каждый шаг бегом: топот трясёт реле")]
        public float RunStepLightCost = 0.5f;
        [Tooltip("Шанс споткнуться на каждом шаге бегом в темноте")] public float DarkRunTripChance = 0.12f;
        [Tooltip("Сколько секунд встаёшь после падения")] public float TripSeconds = 2f;

        public Camera Cam { get; private set; }
        public bool IsRunning { get; private set; }
        /// <summary>Horizontal speed, m/s (motion sensors).</summary>
        public float Speed { get; private set; }
        public bool IsListening { get; private set; }
        public float ListenSeconds { get; private set; }
        public float ListenFocus => Mathf.Clamp01(ListenSeconds / ListenFullSeconds);
        /// <summary>Fell running in the dark: on the floor for TripSeconds, and loud.</summary>
        public bool IsTripped => tripTimer > 0f;
        public int Trips { get; private set; }
        /// <summary>Hands in a panel (set by the Stash): standing still, and the rustle covers the creature.</summary>
        public bool IsRummaging { get; set; }
        /// <summary>Hands on a dead light or a gate (set by them): standing still, but it is quiet, the creature stays audible.</summary>
        public bool IsBusy { get; set; }
        /// <summary>E (or the bot) is held down: searching goes on only while it is.</summary>
        public bool InteractHeld => CanInteract && (interact.IsPressed() || BotInteract);
        /// <summary>What E would use right now, if it would do anything; null otherwise. Where to show it: FocusPoint.</summary>
        public IInteractable Focus { get; private set; }
        public Vector3 FocusPoint { get; private set; }
        /// <summary>The last input came from a gamepad: prompts show its button instead of the key.</summary>
        public bool UsesGamepad { get; private set; }
        /// <summary>What the player carries (matches, phone), once the director has handed it out.</summary>
        [System.NonSerialized] public Items Carried;

        [HideInInspector] public bool CanMove = true;
        [HideInInspector] public bool CanInteract = true;
        /// <summary>In a lift that is moving or stuck (set by the <see cref="Lift"/>): the feet stay put, the head and the ears still work.</summary>
        [System.NonSerialized] public bool Riding;
        /// <summary>0..1, how close it is (set by the director). Breathing and steps quicken and cover its sounds.</summary>
        [HideInInspector] public float Fear;

        /// <summary>Playtest bot input: when set, replaces WASD / the stick. The bot also holds run and listen.</summary>
        [System.NonSerialized] public Vector2? BotMove;
        [System.NonSerialized] public bool BotRun, BotListen, BotInteract;

        public const float BaseFov = 70f;
        const int IgnoreRaycastLayer = 2;

        CharacterController cc;
        InputAction move, look, lookPad, interact, run, listen;
        readonly Collider[] nearby = new Collider[64]; // walls, slabs and rail blockers come too
        AudioSource steps, breath;
        Vector3 velocity;
        float vertical, yaw, pitch, stepAccum, bobPhase, breathTimer, tripTimer, fall;
        int lastStep = -1, lastBreath = -1;

        public void Init(float yawDegrees)
        {
            yaw = yawDegrees;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Puts the player somewhere else at once, standing, looking level (out of a neighbour's flat).</summary>
        public void PlaceAt(Vector3 position, float yawDegrees)
        {
            cc.enabled = false;
            transform.position = position;
            cc.enabled = true;
            velocity = Vector3.zero;
            vertical = 0f;
            yaw = yawDegrees;
            pitch = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Cam.transform.SetLocalPositionAndRotation(new Vector3(0f, EyeHeight, 0f), Quaternion.identity);
            Cam.fieldOfView = BaseFov;
        }

        /// <summary>Held where what the player stands on puts them (the lift's cabin), keeping the look.</summary>
        public void Pin(Vector3 position)
        {
            cc.enabled = false;
            transform.position = position;
            cc.enabled = true;
        }

        /// <summary>Turns the head (for the playtest bot).</summary>
        public void SetLook(float yawDegrees, float pitchDegrees)
        {
            yaw = yawDegrees;
            pitch = Mathf.Clamp(pitchDegrees, -85f, 85f);
        }

        void Awake()
        {
            gameObject.layer = IgnoreRaycastLayer; // keeps our own capsule out of interaction casts
            cc = GetComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.03f;

            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            Cam = camGo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Color.black;
            Cam.nearClipPlane = 0.05f;
            Cam.farClipPlane = 60f;
            Cam.fieldOfView = BaseFov;
            Cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camGo.AddComponent<PixelScreen>();
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<MasterLimiter>(); // filter order = component order: limit first…
            camGo.AddComponent<MixMeter>();      // …then measure what the player hears (F9)
            gameObject.AddComponent<InteractPrompt>();

            steps = gameObject.AddComponent<AudioSource>();
            steps.playOnAwake = false;
            steps.spatialBlend = 0f;
            Mix.Route(steps, Bus.Player);
            breath = gameObject.AddComponent<AudioSource>();
            breath.playOnAwake = false;
            breath.spatialBlend = 0f;
            Mix.Route(breath, Bus.Player);

            move =new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");
            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            lookPad = new InputAction("LookPad", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");
            interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonSouth");
            run = new InputAction("Run", InputActionType.Button, "<Keyboard>/leftShift");
            run.AddBinding("<Gamepad>/leftStickPress");
            listen = new InputAction("Listen", InputActionType.Button, "<Mouse>/rightButton");
            listen.AddBinding("<Gamepad>/leftTrigger");
        }

        void OnEnable()
        {
            move.Enable(); look.Enable(); lookPad.Enable(); interact.Enable(); run.Enable(); listen.Enable();
        }

        void OnDisable()
        {
            move.Disable(); look.Disable(); lookPad.Disable(); interact.Disable(); run.Disable(); listen.Disable();
        }

        void OnDestroy()
        {
            move.Dispose(); look.Dispose(); lookPad.Dispose(); interact.Dispose(); run.Dispose(); listen.Dispose();
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (GameMenu.BlocksInput) return; // the title or the pause has the keys
            float dt = Time.deltaTime;
            HandleCursor();

            // Look (allowed even while frozen)
            Vector2 d = Vector2.zero;
            if (Cursor.lockState == CursorLockMode.Locked) d += look.ReadValue<Vector2>() * MouseSensitivity;
            d += lookPad.ReadValue<Vector2>() * GamepadLookSpeed * dt;
            d *= Prefs.LookScale;
            if (Prefs.InvertY) d.y = -d.y;
            yaw += d.x;
            pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Listen: stand still, the world goes quiet, the creature gets clearer
            IsListening = CanMove && (listen.IsPressed() || BotListen);
            if (IsListening && ListenSeconds == 0f) breath.PlayOneShot(Sfx.BreathIn, Mathf.Lerp(0.2f, 0.4f, Fear)); // held from here…
            else if (!IsListening && CanMove && ListenSeconds > 0.8f) breath.PlayOneShot(Sfx.BreathOut, Mathf.Lerp(0.25f, 0.6f, Fear)); // …and let go
            ListenSeconds = IsListening ? ListenSeconds + dt : 0f;

            // Move
            if (tripTimer > 0f) tripTimer -= dt;
            Vector2 input = CanMove && !IsListening && !IsTripped && !IsRummaging && !IsBusy && !Riding
                ? Vector2.ClampMagnitude(BotMove ?? move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            bool wantsRun = input.sqrMagnitude > 0.04f && (run.IsPressed() || BotRun);
            Vector3 target = (transform.right * input.x + transform.forward * input.y) * (wantsRun ? RunSpeed : WalkSpeed);
            velocity = Vector3.MoveTowards(velocity, target, Acceleration * dt);
            if (cc.isGrounded && vertical < 0f) vertical = -3f; // stick to the ramps going down
            else vertical -= 20f * dt;
            cc.Move((velocity + Vector3.up * vertical) * dt);

            float speed = Speed = new Vector2(velocity.x, velocity.z).magnitude;
            IsRunning = wantsRun && speed > WalkSpeed * 1.15f;
            float stepLength = (IsRunning ? StepDistanceRun : StepDistanceWalk) * Mathf.Lerp(1f, 0.72f, Fear); // hurried steps

            if (cc.isGrounded && speed > 0.2f)
            {
                stepAccum += speed * dt;
                if (stepAccum >= stepLength)
                {
                    stepAccum = 0f;
                    PlayStep();
                }
            }
            Breathe(dt);

            // Head bob and a slight zoom while listening
            bobPhase += speed * dt / stepLength * Mathf.PI;
            float amp = Mathf.Clamp01(speed / WalkSpeed) * (IsRunning ? 0.05f : 0.025f);
            // A fall: down onto the steps at once, then slowly back up.
            float fallTarget = IsTripped ? Mathf.Clamp01(tripTimer / (TripSeconds * 0.6f)) : 0f;
            fall = Mathf.MoveTowards(fall, fallTarget, dt * (fallTarget > fall ? 8f : 2f));
            Cam.transform.localPosition = new Vector3(0f, EyeHeight - Mathf.Abs(Mathf.Sin(bobPhase)) * amp - fall * 0.75f, 0f);
            Cam.transform.localRotation = Quaternion.Euler(pitch + fall * 25f, 0f, fall * 8f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, IsListening ? BaseFov - 8f : BaseFov, dt * 3f);

            var actor = move.activeControl ?? look.activeControl ?? lookPad.activeControl ?? interact.activeControl;
            if (actor != null) UsesGamepad = actor.device is Gamepad;

            Collider at = null;
            var reached = CanInteract ? Pick(out at) : null;
            bool working = (IsRummaging || IsBusy) && InteractHeld; // hands already on it
            Focus = reached != null && !working && reached.Usable(this) ? reached : null;
            if (Focus != null) FocusPoint = at.bounds.center;

            if (CanInteract && interact.WasPressedThisFrame()) reached?.Interact(this);
        }

        /// <summary>What E reaches: what the eyes point at, or in the dark the nearest thing inside a narrow cone.</summary>
        IInteractable Pick(out Collider at)
        {
            Vector3 origin = Cam.transform.position, fwd = Cam.transform.forward;
            int mask = ~(1 << IgnoreRaycastLayer);
            at = null;
            IInteractable best = null;
            // Exactly where the eyes point first: small things side by side (the lift's panel) need it.
            if (Physics.Raycast(origin, fwd, out var exact, InteractDistance, mask, QueryTriggerInteraction.Collide)
                && exact.collider.GetComponentInParent<IInteractable>() is { } aimed)
            {
                at = exact.collider;
                return aimed;
            }
            if (Physics.SphereCast(origin, 0.1f, fwd, out var hit, InteractDistance, mask, QueryTriggerInteraction.Collide))
            {
                best = hit.collider.GetComponentInParent<IInteractable>();
                at = hit.collider;
            }

            if (best == null)
            {
                // Forgiving fallback for the dark: the nearest interactable inside a narrow cone.
                float bestAngle = 22f;
                int n = Physics.OverlapSphereNonAlloc(origin, InteractDistance, nearby, mask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                {
                    var c = nearby[i];
                    var candidate = c.GetComponentInParent<IInteractable>();
                    if (candidate == null) continue;
                    float angle = Vector3.Angle(fwd, c.bounds.center - origin);
                    if (angle < bestAngle)
                    {
                        bestAngle = angle;
                        best = candidate;
                        at = c;
                    }
                }
            }
            return best;
        }

        void PlayStep()
        {
            Sfx.PlayVaried(steps, Sfx.PlayerSteps, ref lastStep, (IsRunning ? 0.9f : 0.4f) * (1f + 0.35f * Fear), IsRunning ? 1.05f : 1f, 0.08f);
            if (Random.value < 0.3f) Creature.Heard(Sfx.PlayerSteps[lastStep], IsRunning ? 0.9f : 0.5f); // only some: an echo, not a copy
            if (!IsRunning) return;
            // In the light, stomping shakes the relays, eats the light and loads the breaker until it trips;
            // in the dark you can't see the steps, unless a match or the phone shows them.
            if (TimedLamp.AnyLit)
            {
                TimedLamp.Shake(RunStepLightCost);
                Breaker.Stomp();
            }
            else if (!(Carried != null && Carried.ShowsSteps) && Random.value < DarkRunTripChance) Trip();
        }

        void Trip()
        {
            tripTimer = TripSeconds;
            Trips++;
            velocity = Vector3.zero;
            stepAccum = 0f;
            steps.pitch = Random.Range(0.96f, 1.04f);
            steps.PlayOneShot(Sfx.Fall, 1f);
            Sfx.PlayVaried(breath, Sfx.PlayerBreaths, ref lastBreath, 0.8f, 1.12f, 0.03f);
        }

        /// <summary>The closer it is, the faster and louder you breathe. Listening means holding your breath.</summary>
        void Breathe(float dt)
        {
            breathTimer -= dt;
            if (breathTimer > 0f || Fear < 0.15f || IsListening) return;
            breathTimer = Mathf.Lerp(3.4f, 1.15f, Fear) * Random.Range(0.9f, 1.1f);
            Sfx.PlayVaried(breath, Sfx.PlayerBreaths, ref lastBreath, Mathf.Lerp(0.2f, 0.75f, Fear),
                           Mathf.Lerp(0.96f, 1.1f, Fear), 0.03f, 1.5f);
        }

        /// <summary>A click back into the window takes the mouse again. Esc is the pause menu's.</summary>
        static void HandleCursor()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
