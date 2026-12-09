using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// An electrical panel left ajar on a mid landing, full of junk where a match may turn up. Hold E to feel around
    /// inside: every SearchSeconds is one try, and the tries get worse (the first finds a match most often, the last
    /// rarely); after the last one the door swings shut. It is push-your-luck against the clock: rummaging burns
    /// the landing's light, and the rustle drowns the creature out like running does. No fixed habit ("two tries",
    /// "to the bottom") is right everywhere: how deep to dig depends on how far below it is. Let go, listen, decide.
    /// That is what hearing it is for.
    /// </summary>
    public class Stash : MonoBehaviour, IInteractable, IHoldTask
    {
        /// <summary>Chance of a match on each try in turn; the panel is empty after the last.</summary>
        public static readonly float[] TryChances = { 0.6f, 0.45f, 0.3f, 0.2f };

        [Tooltip("Секунд на одну попытку (задаёт GameDirector)")] public float SearchSeconds = 3f;
        const float Reach = 2.3f;       // from the panel to the eyes; walking off ends the search
        const float OpenAngle = -55f;   // the door hangs open into the landing

        /// <summary>The mid landing above this floor (0-based).</summary>
        public int Floor { get; private set; }
        /// <summary>Tries still to go before it is empty.</summary>
        public int TriesLeft => outcomes.Length - next;
        /// <summary>Matches the remaining tries would turn up (telemetry and bots only: the player can't know).</summary>
        public int Left
        {
            get
            {
                int n = 0;
                for (int i = next; i < outcomes.Length; i++) if (outcomes[i]) n++;
                return n;
            }
        }
        /// <summary>Hanging open, so worth a try; shut once searched to the end.</summary>
        public bool IsOpen => TriesLeft > 0;

        public bool Available => IsOpen;
        public int TriesDone => next;
        public Vector3 Point => transform.position;
        public void Begin(PlayerController player) => Interact(player);
        public bool Usable(PlayerController player) => IsOpen;

        /// <summary>The panel E is held at, for the progress ring (<see cref="InteractPrompt"/>); null when none.</summary>
        public static Stash Searched { get; private set; }
        /// <summary>How far the current try has got, 0..1: at 1 it turns up a match or nothing.</summary>
        public float Progress => progress / SearchSeconds;
        /// <summary>Where the prompt sits: the middle of the reach-in zone, as for the E before it.</summary>
        public Vector3 Anchor => GetComponent<Collider>().bounds.center;

        bool[] outcomes;
        int next;
        Transform hinge;
        GameObject junk;
        AudioSource src;
        PlayerController searcher;
        float progress, rustleTimer, swing = 1f; // door: 1 open, 0 shut
        int lastRustle = -1;

        /// <summary>outcomes: whether each try in turn finds a match, rolled with the layout.</summary>
        public void Setup(int floor, bool[] tries, Transform doorHinge, GameObject matchbox)
        {
            Floor = floor;
            outcomes = tries;
            hinge = doorHinge;
            junk = matchbox;
            hinge.localRotation = Quaternion.Euler(0f, OpenAngle, 0f);
            src = Sfx.Make3D(gameObject, 1f, 12f, Bus.World);
        }

        public void Interact(PlayerController player)
        {
            if (!IsOpen) return; // a shut panel is just a panel
            searcher = player;
            Searched = this;
        }

        void OnDisable() => Stop();

        void Update()
        {
            if (!IsOpen && swing > 0f)
            {
                swing = Mathf.MoveTowards(swing, 0f, Time.deltaTime * 5f);
                hinge.localRotation = Quaternion.Euler(0f, OpenAngle * swing, 0f);
                if (swing <= 0f) src.PlayOneShot(Sfx.PanelDoor, 0.55f);
            }
            if (searcher == null) return;

            // Holding E, standing here; letting go of E or walking off ends it (E again picks up where it was).
            bool holding = IsOpen && searcher.CanMove && searcher.InteractHeld
                           && (searcher.Cam.transform.position - transform.position).sqrMagnitude < Reach * Reach;
            if (!holding)
            {
                Stop();
                return;
            }
            searcher.IsRummaging = !searcher.IsListening; // RMB pauses the hands: you can't rummage and listen at once
            if (!searcher.IsRummaging) return;
            float dt = Time.deltaTime;
            rustleTimer -= dt;
            if (rustleTimer <= 0f)
            {
                rustleTimer = Random.Range(0.28f, 0.45f);
                Sfx.PlayVaried(src, Sfx.Rummage, ref lastRustle, 0.5f, 1f, 0.1f);
                if (Random.value < 0.2f) Creature.Heard(Sfx.Rummage[lastRustle], 0.45f);
            }
            progress += dt; // a search let go halfway goes on where it stopped
            if (progress < SearchSeconds) return;
            progress = 0f;
            Try();
        }

        void Try()
        {
            if (outcomes[next++])
            {
                src.pitch = Random.Range(0.95f, 1.05f);
                src.PlayOneShot(Sfx.Matchbox, 0.75f);
                if (searcher.Carried != null) searcher.Carried.AddMatches(1);
            }
            else
            {
                src.pitch = Random.Range(0.55f, 0.62f); // fingers on the bare steel at the back: nothing this time
                src.PlayOneShot(Sfx.ButtonClick, 0.35f);
            }
            if (IsOpen) return;
            junk.SetActive(false); // nothing left but the fuses, and the door shuts
            Stop();
        }

        void Stop()
        {
            if (searcher != null) searcher.IsRummaging = false;
            searcher = null;
            if (Searched == this) Searched = null;
        }
    }
}
