using System;

namespace Naval
{
    /// <summary>
    /// Turns a voice into a pirate's, sample by sample at 16 kHz, before it is sent:
    /// level it out, shift the pitch, add a growl and gravel, warm up the lows, roll off the fizz,
    /// and put it in a small wooden hold. Pure C# with no Unity calls, so it can be tested offline.
    /// </summary>
    public sealed class PirateVoice
    {
        public enum Preset { Captain, OldSalt, Parrot, Plain }

        public static readonly string[] Names = { "Captain", "Old Salt", "Parrot", "Plain" };

        public const int Rate = 16000;

        // Settings, from the preset.
        float ratio = 1f, vibratoHz, vibratoDepth;
        float drive = 1f, growlHz, growlDepth;
        float lowGain = 1f, highCut = 7000f, wet;
        bool bypass;

        // Pitch shifter: two read heads sweeping a delay line, cross-faded.
        const int Window = 640;          // 40 ms grains
        const int BufLen = 4096;         // power of two
        readonly float[] line = new float[BufLen];
        int write;
        float phase;

        // Filters and level.
        float lowState, cut1, cut2, dcIn, dcOut, env = 0.05f;
        double t;

        // A small room: three combs into an all-pass.
        readonly float[][] combs = { new float[475], new float[593], new float[658] };
        readonly int[] combPos = new int[3];
        readonly float[] allpass = new float[173];
        int apPos;

        public Preset Current { get; private set; }

        public PirateVoice(Preset preset = Preset.Captain) => Set(preset);

        public void Set(Preset preset)
        {
            Current = preset;
            bypass = false;
            vibratoHz = vibratoDepth = 0f;
            switch (preset)
            {
                case Preset.Captain:   // deep and gruff
                    ratio = 0.79f; drive = 2.4f; growlHz = 36f; growlDepth = 0.2f; lowGain = 1.9f; highCut = 3400f; wet = 0.16f;
                    break;
                case Preset.OldSalt:   // gravelly, a bit wobbly from the rum
                    ratio = 0.87f; drive = 3.4f; growlHz = 53f; growlDepth = 0.32f; lowGain = 1.5f; highCut = 2800f; wet = 0.24f;
                    vibratoHz = 5.2f; vibratoDepth = 0.014f;
                    break;
                case Preset.Parrot:    // squawk
                    ratio = 1.6f; drive = 1.6f; growlHz = 0f; growlDepth = 0f; lowGain = 0.55f; highCut = 6500f; wet = 0.08f;
                    vibratoHz = 9f; vibratoDepth = 0.03f;
                    break;
                default:
                    bypass = true;
                    break;
            }
        }

        public void Process(float[] samples, int offset, int count)
        {
            for (int i = offset; i < offset + count; i++) samples[i] = Step(samples[i]);
        }

        float Step(float x)
        {
            const float dt = 1f / Rate;
            t += dt;

            // Remove DC, then level the voice: quiet mics are lifted, loud ones tamed.
            float hp = x - dcIn + 0.995f * dcOut;
            dcIn = x; dcOut = hp;
            float a = Math.Abs(hp);
            // Fast to catch a shout (~6 ms), slow to let go (~0.8 s): a quicker release pumped the gain
            // back up between words and lifted the room's hiss with it.
            env += (a > env ? 0.01f : 0.00008f) * (a - env);
            float gain = Math.Clamp(0.22f / Math.Max(env, 1e-4f), 0.5f, 6f);
            // Don't lift silence into hiss.
            if (env < 0.006f) gain *= env / 0.006f;
            x = hp * gain;
            if (bypass) return Limit(x);

            // Pitch: the delay grows or shrinks at (1 - ratio) samples per sample.
            line[write] = x;
            float r = ratio * (1f + vibratoDepth * (float)Math.Sin(2.0 * Math.PI * vibratoHz * t));
            phase += (1f - r) / Window;
            phase -= (float)Math.Floor(phase);
            float p2 = phase + 0.5f; if (p2 >= 1f) p2 -= 1f;
            float y = Tap(phase) + Tap(p2);
            write = (write + 1) & (BufLen - 1);

            // Growl: a fast flutter in loudness, like a rough throat.
            if (growlDepth > 0f)
                y *= 1f - growlDepth * 0.5f * (1f + (float)Math.Sin(2.0 * Math.PI * growlHz * t));

            // Gravel: soft clipping.
            float d = (float)Math.Tanh(drive);
            y = (float)Math.Tanh(y * drive) / d;

            // Warm lows (below ~220 Hz) and roll off the highs.
            lowState += 0.083f * (y - lowState);
            y += (lowGain - 1f) * lowState;
            float c = 1f - (float)Math.Exp(-2.0 * Math.PI * highCut / Rate);
            cut1 += c * (y - cut1);
            cut2 += c * (cut1 - cut2);
            y = cut2;

            // The ship's hold.
            if (wet > 0f) y += wet * Room(y);
            return Limit(y * 0.8f);
        }

        float Tap(float ph)
        {
            float delay = 2f + ph * Window;
            float pos = write - delay;
            if (pos < 0f) pos += BufLen;
            int i0 = (int)pos;
            float f = pos - i0;
            float s = line[i0 & (BufLen - 1)] * (1f - f) + line[(i0 + 1) & (BufLen - 1)] * f;
            float w = (float)Math.Sin(Math.PI * ph);
            return s * w * w;
        }

        float Room(float x)
        {
            float sum = 0f;
            for (int k = 0; k < combs.Length; k++)
            {
                var buf = combs[k];
                float o = buf[combPos[k]];
                buf[combPos[k]] = x + o * 0.62f;
                combPos[k] = (combPos[k] + 1) % buf.Length;
                sum += o;
            }
            sum *= 0.33f;
            float b = allpass[apPos];
            float v = sum + b * 0.5f;
            allpass[apPos] = v;
            apPos = (apPos + 1) % allpass.Length;
            return b - v * 0.5f;
        }

        static float Limit(float x) => (float)Math.Tanh(x * 1.1f) * 0.95f;
    }
}
