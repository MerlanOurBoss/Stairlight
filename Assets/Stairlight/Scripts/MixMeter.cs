using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stairlight
{
    /// <summary>
    /// Dev tool on the audio listener. F9 starts/stops recording the final mix; on stop it logs
    /// sample peak, an estimated true peak, BS.1770 integrated and max short-term loudness,
    /// and writes a 32-bit float WAV to Application.persistentDataPath.
    /// Targets: true peak ≤ −1 dBTP; integrated ≈ −24 LUFS (±2) for PC.
    /// </summary>
    public class MixMeter : MonoBehaviour
    {
        public float MaxSeconds = 120f;

        public bool IsRecording => recording;
        public string LastReport { get; private set; }

        float[] buffer;
        int written, channels = 2, rate;
        volatile bool recording;

        void Awake() => rate = AudioSettings.outputSampleRate;

        void Update()
        {
            var kb = Keyboard.current; // a tuning tool: the editor and Development Builds only
            if (kb == null || !Debug.isDebugBuild || !kb.f9Key.wasPressedThisFrame) return;
            if (recording) Stop();
            else Begin();
        }

        public void Begin()
        {
            buffer ??= new float[Mathf.CeilToInt(MaxSeconds * rate) * 2];
            written = 0;
            recording = true;
            Debug.Log("[MixMeter] recording…");
        }

        public string Stop()
        {
            recording = false;
            int n = written, ch = channels;
            LastReport = Analyze(buffer, n, ch, rate);
            string path = Path.Combine(Application.persistentDataPath, $"mix_{DateTime.Now:yyyyMMdd_HHmmss}.wav");
            WriteWav(path, buffer, n, ch, rate);
            Debug.Log($"[MixMeter] {LastReport}\n{path}");
            return LastReport;
        }

        // Audio thread: receives the listener's full mix.
        void OnAudioFilterRead(float[] data, int ch)
        {
            if (!recording) return;
            channels = ch;
            int n = Math.Min(data.Length, buffer.Length - written);
            Array.Copy(data, 0, buffer, written, n);
            written += n;
            if (written >= buffer.Length) recording = false;
        }

        // ---------- measurement ----------

        public static string Analyze(float[] buf, int count, int ch, int fs)
        {
            int frames = count / ch;
            if (frames < fs) return "too short (< 1 s)";
            int used = Math.Min(ch, 2); // L/R only (BS.1770 weight 1 each)
            int hop = fs / 10, hops = frames / hop;
            var hopEnergy = new double[hops];
            float peak = 0f, truePeak = 0f;

            for (int c = 0; c < used; c++)
            {
                var k = new KWeighting(fs);
                for (int i = 0; i < frames; i++)
                {
                    float x = buf[i * ch + c];
                    peak = Math.Max(peak, Math.Abs(x));
                    if (i >= 1 && i < frames - 2) // 4x Catmull-Rom oversampling: inter-sample peak estimate
                    {
                        float p0 = buf[(i - 1) * ch + c], p2 = buf[(i + 1) * ch + c], p3 = buf[(i + 2) * ch + c];
                        for (int s = 1; s < 4; s++)
                        {
                            float t = s * 0.25f;
                            float v = 0.5f * (2f * x + (p2 - p0) * t + (2f * p0 - 5f * x + 4f * p2 - p3) * t * t
                                              + (3f * x - p0 - 3f * p2 + p3) * t * t * t);
                            truePeak = Math.Max(truePeak, Math.Abs(v));
                        }
                    }
                    double y = k.Process(x);
                    int h = i / hop;
                    if (h < hops) hopEnergy[h] += y * y;
                }
            }
            for (int h = 0; h < hops; h++) hopEnergy[h] /= hop;
            truePeak = Math.Max(truePeak, peak);

            // 400 ms blocks with 75% overlap, absolute gate −70 LUFS, relative gate −10 LU.
            var blocks = new List<double>();
            for (int b = 0; b + 4 <= hops; b++)
                blocks.Add((hopEnergy[b] + hopEnergy[b + 1] + hopEnergy[b + 2] + hopEnergy[b + 3]) / 4.0);
            double integrated = Gate(blocks, double.NegativeInfinity);
            if (!double.IsNegativeInfinity(integrated)) integrated = Gate(blocks, integrated - 10.0);

            double maxShort = double.NegativeInfinity; // 3 s windows
            for (int b = 0; b + 30 <= hops; b++)
            {
                double sum = 0;
                for (int j = 0; j < 30; j++) sum += hopEnergy[b + j];
                maxShort = Math.Max(maxShort, Lufs(sum / 30.0));
            }

            return $"{frames / (float)fs:0.0} s: integrated {Fmt(integrated)} LUFS, max short-term {Fmt(maxShort)} LUFS, " +
                   $"sample peak {Fmt(Db(peak))} dBFS, true peak ≈ {Fmt(Db(truePeak))} dBTP";
        }

        static double Gate(List<double> blocks, double relativeGate)
        {
            double sum = 0;
            int n = 0;
            foreach (double z in blocks)
            {
                double l = Lufs(z);
                if (l > -70.0 && l > relativeGate) { sum += z; n++; }
            }
            return n == 0 ? double.NegativeInfinity : Lufs(sum / n);
        }

        static double Lufs(double meanSquare) => -0.691 + 10.0 * Math.Log10(Math.Max(meanSquare, 1e-12));
        static double Db(float amplitude) => 20.0 * Math.Log10(Math.Max(amplitude, 1e-9f));
        static string Fmt(double v) => double.IsNegativeInfinity(v) ? "-inf" : v.ToString("0.0");

        /// <summary>BS.1770 K-weighting (high shelf + high pass), coefficients as in libebur128.</summary>
        internal class KWeighting
        {
            readonly double b0, b1, b2, a1, a2, d1, d2;
            double x1, x2, y1, y2, u1, u2, w1, w2;

            public KWeighting(int fs)
            {
                double f0 = 1681.974450955533, gain = 3.999843853973347, q = 0.7071752369554196;
                double k = Math.Tan(Math.PI * f0 / fs), vh = Math.Pow(10.0, gain / 20.0), vb = Math.Pow(vh, 0.4996667741545416);
                double a0 = 1.0 + k / q + k * k;
                b0 = (vh + vb * k / q + k * k) / a0;
                b1 = 2.0 * (k * k - vh) / a0;
                b2 = (vh - vb * k / q + k * k) / a0;
                a1 = 2.0 * (k * k - 1.0) / a0;
                a2 = (1.0 - k / q + k * k) / a0;

                f0 = 38.13547087602444;
                q = 0.5003270373238773;
                k = Math.Tan(Math.PI * f0 / fs);
                double e0 = 1.0 + k / q + k * k;
                d1 = 2.0 * (k * k - 1.0) / e0;
                d2 = (1.0 - k / q + k * k) / e0;
            }

            public double Process(double x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                double z = y - 2.0 * u1 + u2 - d1 * w1 - d2 * w2;
                u2 = u1; u1 = y; w2 = w1; w1 = z;
                return z;
            }
        }

        static void WriteWav(string path, float[] buf, int count, int ch, int fs)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = count * 4;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)3); w.Write((short)ch);
            w.Write(fs); w.Write(fs * ch * 4); w.Write((short)(ch * 4)); w.Write((short)32);
            w.Write("data".ToCharArray()); w.Write(bytes);
            for (int i = 0; i < count; i++) w.Write(buf[i]);
        }
    }
}
