using System;

namespace Naval
{
    /// <summary>
    /// IMA ADPCM: 16-bit samples squeezed into 4 bits each (16 kHz voice = 8 KB/s). Every packet starts
    /// from its own predictor and step, so a lost packet costs only its own 60 ms of sound.
    /// </summary>
    public static class VoiceCodec
    {
        static readonly int[] IndexTable = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };

        static readonly int[] StepTable =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
            107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428,
            4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350,
            22385, 24623, 27086, 29794, 32767
        };

        public struct State
        {
            public short predictor;
            public byte index;
        }

        /// <summary>Encodes <paramref name="count"/> samples (-1..1) into count/2 bytes (rounded up), carrying the state on.</summary>
        public static byte[] Encode(float[] samples, int offset, int count, ref State state)
        {
            var output = new byte[(count + 1) / 2];
            int pred = state.predictor, index = state.index;
            for (int i = 0; i < count; i++)
            {
                int sample = (int)Math.Round(Math.Clamp(samples[offset + i], -1f, 1f) * 32767f);
                int step = StepTable[index];
                int diff = sample - pred;
                int code = 0;
                if (diff < 0) { code = 8; diff = -diff; }
                int delta = step >> 3;
                if (diff >= step) { code |= 4; diff -= step; delta += step; }
                if (diff >= step >> 1) { code |= 2; diff -= step >> 1; delta += step >> 1; }
                if (diff >= step >> 2) { code |= 1; delta += step >> 2; }
                pred += (code & 8) != 0 ? -delta : delta;
                pred = Math.Clamp(pred, -32768, 32767);
                index = Math.Clamp(index + IndexTable[code], 0, 88);
                if ((i & 1) == 0) output[i >> 1] = (byte)code;
                else output[i >> 1] |= (byte)(code << 4);
            }
            state.predictor = (short)pred;
            state.index = (byte)index;
            return output;
        }

        /// <summary>Decodes <paramref name="count"/> samples from a packet that began in <paramref name="state"/>.</summary>
        public static void Decode(byte[] data, int dataOffset, int count, State state, float[] output, int outOffset)
        {
            int pred = state.predictor, index = state.index;
            for (int i = 0; i < count; i++)
            {
                int b = data[dataOffset + (i >> 1)];
                int code = (i & 1) == 0 ? b & 0x0F : b >> 4;
                int step = StepTable[index];
                int delta = step >> 3;
                if ((code & 4) != 0) delta += step;
                if ((code & 2) != 0) delta += step >> 1;
                if ((code & 1) != 0) delta += step >> 2;
                pred += (code & 8) != 0 ? -delta : delta;
                pred = Math.Clamp(pred, -32768, 32767);
                index = Math.Clamp(index + IndexTable[code], 0, 88);
                output[outOffset + i] = pred / 32768f;
            }
        }
    }
}
