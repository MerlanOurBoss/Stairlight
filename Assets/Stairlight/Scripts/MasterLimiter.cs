using System;
using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// Safety net on the audio listener: a linked-stereo peak limiter (instant attack, smooth release)
    /// so a rare pile-up — relay click + creature step at arm's length + door slam — never clips.
    /// Normal play stays below the ceiling; gain staging lives in the StairlightMix buses.
    /// </summary>
    public class MasterLimiter : MonoBehaviour
    {
        [Tooltip("Потолок, dBFS; с запасом, чтобы межсэмпловые пики оставались ниже −1 dBTP")]
        public float CeilingDb = -1.5f;
        public float ReleaseMs = 80f;

        float ceiling, releaseCoef, gain = 1f;

        void Awake()
        {
            ceiling = Mathf.Pow(10f, CeilingDb / 20f);
            releaseCoef = Mathf.Exp(-1f / (AudioSettings.outputSampleRate * ReleaseMs * 0.001f));
        }

        // Audio thread.
        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0f;
                for (int c = 0; c < channels; c++) peak = Math.Max(peak, Math.Abs(data[i + c]));
                float target = peak > ceiling ? ceiling / peak : 1f;
                gain = target < gain ? target : target + (gain - target) * releaseCoef;
                for (int c = 0; c < channels; c++) data[i + c] *= gain;
            }
        }
    }
}
