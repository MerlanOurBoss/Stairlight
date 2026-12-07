using UnityEngine;
using UnityEngine.Audio;

namespace Stairlight
{
    public enum Bus { Creature, World, Player, Ambience }

    /// <summary>
    /// Routing into Resources/StairlightMix:
    ///   Master ← Creature
    ///   Master ← Surroundings ← World (lamps, buttons, doors), Player (steps), Ambience
    /// The creature has its own path, so listening ducks everything else without touching it.
    /// Exposed parameters: MasterVolume (settings slider), ListenDuck (Surroundings fader).
    /// </summary>
    public static class Mix
    {
        public static AudioMixer Mixer { get; private set; }

        static readonly string[] Paths =
            { "Master/Creature", "Master/Surroundings/World", "Master/Surroundings/Player", "Master/Surroundings/Ambience" };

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
            groups = new AudioMixerGroup[Paths.Length];
            for (int i = 0; i < Paths.Length; i++)
            {
                var found = Mixer.FindMatchingGroups(Paths[i]);
                groups[i] = found.Length > 0 ? found[0] : null;
            }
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

        /// <summary>Listening: everything except the creature drops by up to <paramref name="maxDuckDb"/>.</summary>
        public static void SetListenDuck(float amount01, float maxDuckDb = -14f)
        {
            if (Mixer != null) Mixer.SetFloat("ListenDuck", maxDuckDb * Mathf.Clamp01(amount01));
        }
    }
}
