using System.Collections;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// A parcel for this flat: the courier's orders on the way up. E at the door or its bell rings, and somebody
    /// inside gets up and comes to the door. Their steps say how long it will take: quick ones, a shuffle, a stop
    /// to look for change. While the landing's light lasts the wait is free; after that it is the creature's time.
    /// E again leaves the parcel on the mat, with no tip, but only ThresholdDrops of them per подъезд (one): the
    /// rest go into a hand, so the steps behind the door decide which resident is not worth the wait. Every parcel
    /// has to go before the last customer opens. Walk off before the door opens and nobody is there: the resident shuts the door,
    /// and you ring again. The slow ones tip more (in tenge), and now and then a match or some phone charge.
    /// The bell is noise like any other, but it does not send the creature back down: the resident expects it.
    /// </summary>
    public class Order : MonoBehaviour
    {
        public enum State { Waiting, Coming, Handed, Left, Missed }

        /// <summary>How close to the door counts as waiting at it.</summary>
        const float NearDistance = 2.6f;
        const float UnlatchSeconds = 1.1f, LeaveAfter = 0.8f;

        public ApartmentDoor Door { get; private set; }
        public int Number => Door.Number;
        /// <summary>0 = the ground floor.</summary>
        public int Floor { get; private set; }
        public State Status { get; private set; }
        public bool Pending => Status is State.Waiting or State.Coming;
        /// <summary>In a hand or on the mat: it counts for the shift.</summary>
        public bool Delivered => Status is State.Handed or State.Left;
        /// <summary>Times the resident came to the door and found nobody (telemetry).</summary>
        public int Misses { get; private set; }
        /// <summary>Seconds until the door opens, once rung: what the resident's steps tell a listener.</summary>
        public float OpensIn => Status == State.Coming ? Mathf.Max(0f, AnswerSeconds - (Time.time - rungAt)) : 0f;
        /// <summary>From the bell to the door opening; decided with the layout.</summary>
        public float AnswerSeconds { get; private set; }
        public int TipTenge { get; private set; }
        /// <summary>Seconds stood at the door waiting, and how many of them with no lamp lit anywhere.</summary>
        public float Waited { get; private set; }
        public float WaitedDark { get; private set; }

        float getUp, interval, pause;
        int steps, pauseAfter;
        bool tipsItem, near;
        float rungAt;
        AudioSource inside;
        Light spill;
        GameObject hall, onMat;
        int lastStep = -1, lastRummage = -1;

        public void Setup(ApartmentDoor door, int floor, System.Random r, Light hallLight, GameObject hallGlow, GameObject parcelOnMat)
        {
            Door = door;
            door.Order = this;
            Floor = floor;
            spill = hallLight;
            hall = hallGlow;
            onMat = parcelOnMat;

            // Who answers: quick, ordinary or slow (slippers, a stick, a stop to find the purse).
            double who = r.NextDouble();
            float F(double a, double b) => (float)(a + (b - a) * r.NextDouble());
            if (who < 0.35)
            {
                getUp = F(0.6, 1.4); interval = F(0.42, 0.52); steps = r.Next(6, 9);
            }
            else if (who < 0.7)
            {
                getUp = F(1.0, 2.2); interval = F(0.6, 0.78); steps = r.Next(8, 12);
                if (r.NextDouble() < 0.3) pause = F(2.0, 4.0);
            }
            else
            {
                getUp = F(1.8, 3.2); interval = F(0.95, 1.3); steps = r.Next(10, 14);
                if (r.NextDouble() < 0.6) pause = F(3.0, 6.5);
            }
            pauseAfter = steps / 2;
            AnswerSeconds = getUp + steps * interval + pause + UnlatchSeconds;
            TipTenge = Mathf.Max(300, Mathf.RoundToInt((300f + AnswerSeconds * 60f) / 100f) * 100);
            tipsItem = r.NextDouble() < Mathf.Clamp01(AnswerSeconds / 24f);

            var go = new GameObject("Resident");
            go.transform.SetParent(door.transform, false);
            inside = Sfx.Make3D(go, 0.6f, 9f, Bus.World);
            inside.clip = Sfx.PlayerSteps?[0]; // (no sounds in the editor preview) never played as such (one-shots only), but a filter on a clip-less source warns
            go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1100f; // through the door
            Place(3.6f);
        }

        /// <summary>Puts the resident's sounds `depth` metres into the flat, behind the door.</summary>
        void Place(float depth) => inside.transform.localPosition = new Vector3(0f, 1.1f, depth); // local +z points into the flat

        /// <summary>E at the door or the bell would ring, or (once rung) leave the parcel on the mat.</summary>
        public bool CanPress =>
            GameDirector.Instance != null && GameDirector.Instance.Current == GameDirector.Phase.Playing
            && (Status == State.Waiting || CanLeave);

        /// <summary>Rung, and the mat is still allowed: E puts it down and goes.</summary>
        bool CanLeave => Status == State.Coming && Time.time - rungAt > LeaveAfter && GameDirector.Instance.ThresholdsLeft > 0;

        /// <summary>E at the door or the bell.</summary>
        public void Press()
        {
            var director = GameDirector.Instance;
            if (director == null || director.Current != GameDirector.Phase.Playing) return;
            if (Status == State.Waiting) Ring(director);
            else if (CanLeave) Leave(director);
        }

        void Ring(GameDirector director)
        {
            Status = State.Coming;
            rungAt = Time.time;
            Door.Chime();
            Creature.Heard(Sfx.DoorBell, 1f);
            director.OnNoise(); // it hears the bell too
            StartCoroutine(Answer());
        }

        void Leave(GameDirector director)
        {
            Status = State.Left;
            Door.PutDown();
            onMat.SetActive(true);
            director.OnOrder(this);
        }

        IEnumerator Answer()
        {
            yield return new WaitForSeconds(getUp);
            int creak = -1;
            Sfx.PlayVaried(inside, Sfx.Creaks, ref creak, 0.45f, 0.9f); // a sofa, a floorboard
            for (int i = 0; i < steps; i++)
            {
                float progress = steps > 1 ? i / (steps - 1f) : 1f;
                Place(Mathf.Lerp(3.6f, 0.5f, progress));
                Sfx.PlayVaried(inside, Sfx.PlayerSteps, ref lastStep, Mathf.Lerp(0.25f, 0.6f, progress), interval > 0.9f ? 0.78f : 0.88f, 0.05f);
                yield return new WaitForSeconds(interval);
                if (i == pauseAfter && pause > 0f) // stops to look for change
                    for (float t = 0f; t < pause; t += 1.1f)
                    {
                        Sfx.PlayVaried(inside, Sfx.Rummage, ref lastRummage, 0.3f, 1.1f);
                        yield return new WaitForSeconds(Mathf.Min(1.1f, pause - t));
                    }
            }
            Door.Unlatch();
            yield return new WaitForSeconds(UnlatchSeconds);

            var director = GameDirector.Instance;
            if (director == null || director.Current != GameDirector.Phase.Playing) yield break; // caught or home: nobody opens
            if (Status == State.Coming) Status = near ? State.Handed : State.Missed;
            Door.OpenOnChain();
            hall.SetActive(true); // behind the leaf until it swings
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                spill.enabled = true;
                spill.intensity = Mathf.Lerp(0f, 1.4f, t / 0.4f);
                yield return null;
            }
            if (Status == State.Handed)
            {
                inside.pitch = 1.7f;
                inside.PlayOneShot(Sfx.Keys, 0.35f); // change
                director.OnOrder(this);
            }
            else if (Status == State.Missed) director.OnOrder(this);
            else if (Status == State.Left)
            {
                yield return new WaitForSeconds(0.6f);
                Door.PutDown(); // taken in off the mat
                onMat.SetActive(false);
            }
            yield return new WaitForSeconds(Status == State.Handed ? 1.6f : 1.2f);
            Door.CloseFromInside();
            yield return new WaitForSeconds(0.35f);
            spill.enabled = false;
            hall.SetActive(false);
            if (Status == State.Missed)
            {
                Misses++;
                Status = State.Waiting; // the parcel is still in your hands: ring again
            }
        }

        /// <summary>What the tip brings besides money: a match where there are matches, charge where there is a phone.</summary>
        public void Tip(Items items, Level level)
        {
            if (!tipsItem) return;
            bool matches = level.Matches > 0 || level.Stashes > 0, phone = level.PhoneSeconds > 0f;
            if (matches && (!phone || Random.value < 0.5f)) items.AddMatches(1, false);
            else if (phone) items.AddCharge(8f);
        }

        void Update()
        {
            var director = GameDirector.Instance;
            if (director == null || director.Player == null) return;
            Vector3 d = director.Player.transform.position - Door.transform.position;
            bool now = Mathf.Abs(d.y) < 1.3f && new Vector2(d.x, d.z).magnitude < NearDistance;
            if (now && !near && Status == State.Waiting) director.OnNearOrder(); // the HUD line: which flats
            near = now;
            if (Status != State.Coming || !near || director.Current != GameDirector.Phase.Playing) return;
            Waited += Time.deltaTime;
            if (!TimedLamp.AnyLit) WaitedDark += Time.deltaTime;
        }
    }
}
