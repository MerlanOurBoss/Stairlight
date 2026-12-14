using System.Collections;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// A neighbour's door (locked), the player's own door (ends the run), or the neighbour's whose keys the
    /// player carries (one hiding place). On some levels a bell beside it.
    /// </summary>
    public class ApartmentDoor : MonoBehaviour, IInteractable
    {
        public bool IsHome { get; private set; }
        public int Number { get; private set; }
        /// <summary>The flat the player has keys to.</summary>
        public bool Keyed { get; set; }
        /// <summary>Inside the keyed flat is something worse than the stairwell.</summary>
        public bool Worse { get; set; }
        /// <summary>A parcel for this flat: the door and its bell call the resident instead.</summary>
        public Order Order { get; set; }
        /// <summary>Somebody tried the handle of this locked door (a scare listens).</summary>
        public event System.Action Tried;
        public Transform Hinge => hinge;

        Transform hinge;
        AudioSource src;
        bool rung;

        public void Setup(Transform hingeTransform, bool home, int number)
        {
            hinge = hingeTransform;
            IsHome = home;
            Number = number;
            src = Sfx.Make3D(gameObject, 1f, 15f, Bus.World);
        }

        public void Interact(PlayerController player)
        {
            var director = GameDirector.Instance;
            if (IsHome)
            {
                if (director != null) director.OnReachedHome(this);
                return;
            }
            if (Order != null)
            {
                Order.Press();
                return;
            }
            var items = player.GetComponent<Items>();
            if (Keyed && items != null && items.HasKeys && director != null)
            {
                director.OnHide(this);
                return;
            }
            src.pitch = Random.Range(0.95f, 1.05f);
            src.PlayOneShot(Sfx.DoorLocked, 0.8f);
            Creature.Heard(Sfx.DoorLocked, 0.8f);
            Tried?.Invoke();
        }

        /// <summary>A sound from this door or just behind it (the peephole's cover, a knock from inside).</summary>
        public void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        /// <summary>Opened a crack onto the landing, slowly and without a sound.</summary>
        public void Ajar(float degrees, float seconds) => StartCoroutine(Swing(0f, hinge.localEulerAngles.y, degrees, seconds, false));

        /// <summary>The bell: the first ring distracts the creature (the director decides); later ones only click.</summary>
        /// <summary>Home, a parcel to ring for or leave, or the flat the keys are for; a locked door only rattles.</summary>
        public bool Usable(PlayerController player)
        {
            if (IsHome) return GameDirector.Instance != null;
            if (Order != null) return Order.CanPress;
            var items = player.GetComponent<Items>();
            return Keyed && items != null && items.HasKeys && GameDirector.Instance != null;
        }

        /// <summary>The bell would ring (or call the parcel's resident): rung once, it only clicks.</summary>
        public bool CanRing => Order != null ? Order.CanPress : !rung && !LightButton.GlobalDisabled;

        public void Ring()
        {
            if (Order != null)
            {
                Order.Press();
                return;
            }
            src.pitch = 1f;
            if (rung || LightButton.GlobalDisabled)
            {
                src.PlayOneShot(Sfx.ButtonClick, 0.6f);
                return;
            }
            rung = true;
            src.PlayOneShot(Sfx.DoorBell, 1f);
            Creature.Heard(Sfx.DoorBell, 1f);
            if (GameDirector.Instance != null) GameDirector.Instance.OnDoorbell(this);
        }

        /// <summary>An angry neighbour: fists on the door from inside and shouting.</summary>
        public void Shout()
        {
            src.pitch = 1f;
            src.PlayOneShot(Sfx.DoorLocked, 1f);
            src.PlayOneShot(Sfx.Quarrels[Random.Range(0, Sfx.Quarrels.Length)], 1f);
            Creature.Heard(Sfx.DoorLocked, 1f);
        }

        /// <summary>The keys: a jingle, the lock, the door swings in.</summary>
        public void Unlock()
        {
            src.pitch = 1f;
            src.PlayOneShot(Sfx.Keys, 0.9f);
            StartCoroutine(Swing(0.45f));
        }

        public void Open() => StartCoroutine(Swing(0f));

        /// <summary>The bell, with nothing else to it (a parcel's resident is expecting it).</summary>
        public void Chime()
        {
            src.pitch = 1f;
            src.PlayOneShot(Sfx.DoorBell, 1f);
        }

        /// <summary>The lock turned and the chain slid from inside.</summary>
        public void Unlatch()
        {
            src.pitch = 0.85f;
            src.PlayOneShot(Sfx.Keys, 0.55f);
        }

        /// <summary>A box set down on the mat.</summary>
        public void PutDown()
        {
            src.pitch = Random.Range(0.95f, 1.05f);
            src.PlayOneShot(Sfx.BoxDown, 0.6f);
        }

        /// <summary>Out onto the landing as far as the chain lets it.</summary>
        public void OpenOnChain() => StartCoroutine(Swing(0f, 0f, 24f, 0.45f));

        /// <summary>Pulled shut from inside, not slammed.</summary>
        public void CloseFromInside() => StartCoroutine(CloseRoutine());

        IEnumerator CloseRoutine()
        {
            float from = hinge.localEulerAngles.y;
            yield return Swing(0f, from, 0f, 0.35f, false);
            Slam(0.35f);
        }

        /// <summary>Shut. Quiet when the player closes it carefully behind them.</summary>
        public void Slam(float volume = 1f)
        {
            StopAllCoroutines();
            hinge.localRotation = Quaternion.identity;
            src.pitch = 1f;
            src.PlayOneShot(Sfx.DoorSlam, volume);
        }

        IEnumerator Swing(float delay, float from = 0f, float to = 70f, float seconds = 0.8f, bool creak = true)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (creak) src.PlayOneShot(Sfx.Creaks[0], 0.6f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                hinge.localRotation = Quaternion.Euler(0f, Mathf.SmoothStep(from, to, t / seconds), 0f);
                yield return null;
            }
            hinge.localRotation = Quaternion.Euler(0f, to, 0f);
        }
    }
}
