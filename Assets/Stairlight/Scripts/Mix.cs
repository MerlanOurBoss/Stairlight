using UnityEngine;
using UnityEngine.Audio;

namespace Stairlight
{
    public enum Bus { Creature, World, Player, Ambience, Gate }

    /// <summary>
    /// Routing into Resources/StairlightMix:
    ///   Master ← Creature
    ///   Master ← Creature ← Gate (its blows on a gate, with a reverb of their own)
    ///   Master ← Surroundings ← World (lamps, buttons, doors), Player (steps), Ambience, Echo
    /// The creature has its own path, so listening ducks everything else without touching it.
    /// Echo is the concrete stairwell: one reverb that World and Player send to. Ambience stays dry.
    /// Exposed parameters: MasterVolume (settings slider), ListenDuck (Surroundings fader), EchoLevel.
    /// </summary>
    public static class Mix
    {
        public static AudioMixer Mixer { get; private set; }

        static readonly string[] Names = // in the order of Bus
            { "Creature", "World", "Player", "Ambience", "Gate" };

        static AudioMixerGroup[] groups;

        public static void Init()
        {
            if (Mixer != null) return;
            Mixer = Resources.Load<AudioMixer>("StairlightMix");
            if (Mixer == null)
            {
                Debug.LogWarning("[Stairlight] Resources/StairlightMix not found: sounds bypass the mixer.");
                return;
            }
            var all = Mixer.FindMatchingGroups("");
            groups = System.Array.ConvertAll(Names, name => System.Array.Find(all, g => g.name == name));
        }

        public static void Route(AudioSource source, Bus bus)
        {
            if (groups != null) source.outputAudioMixerGroup = groups[(int)bus];
        }

        /// <summary>A 0..1 settings slider → exposed volume in dB. Squared for an even feel; 0 is silence (−80 dB).</summary>
        public static void SetVolume(string exposedParameter, float slider01)
        {
            if (Mixer == null) return;
            float gain = Mathf.Clamp01(slider01);
            Mixer.SetFloat(exposedParameter, gain <= 0f ? -80f : 20f * Mathf.Log10(gain * gain));
        }

        /// <summary>The stairwell's echo under every sound in it: 0 dB out on the stairs, less in a lift's cabin or a flat.</summary>
        public static void SetEcho(float db)
        {
            if (Mixer != null) Mixer.SetFloat("EchoLevel", db);
        }

        /// <summary>Listening: everything except the creature drops by up to <paramref name="maxDuckDb"/>.</summary>
        public static void SetListenDuck(float amount01, float maxDuckDb = -14f)
        {
            if (Mixer != null) Mixer.SetFloat("ListenDuck", maxDuckDb * Mathf.Clamp01(amount01));
        }
    }
}
