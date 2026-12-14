using System;

namespace Ashen
{
    /// <summary>
    /// Original mono score, synthesized once outside the audio callback. D and A
    /// recur in production sounds and resolve to major/minor in the two endings.
    /// </summary>
    static class FoundryScore
    {
        public const int SampleRate = 24000, WindRate = 12000;
        const double Tau = Math.PI * 2;

        public static float[] Cue(int id)
        {
            Voice v;
            switch (id)
            {
                case 0: // Cropped electromechanical click
                    v = new Voice(.085);
                    v.Noise(0, .009, 620, 5100, .63);
                    v.Tone(.001, 880, .018, .44, .001, 270);
                    v.Tone(.005, 1620, .013, .15);
                    break;
                case 1: // Hitch, hammer and a low ring
                    v = new Voice(.67);
                    v.Noise(0, .017, 350, 4800, .42);
                    v.Tone(0, 338, .033, .29);
                    v.Tone(.091, 122, .104, .74, .003, 95);
                    v.Tone(.094, 284, .13, .39);
                    v.Tone(.094, 739, .081, .22);
                    v.Noise(.09, .097, 65, 2200, .92);
                    break;
                case 2: // Ferrite tipping into a tray
                    v = new Voice(.37);
                    v.Noise(0, .036, 220, 3300, .37);
                    v.Tone(.007, 587.33, .056, .47);
                    v.Tone(.009, 1250, .036, .21);
                    v.Tone(.079, 880, .054, .38);
                    v.Tone(.079, 1734, .036, .086);
                    break;
                case 3:
                    v = new Voice(.326);
                    v.Noise(0, .031, 120, 3900, .92);
                    v.Tone(0, 129, .047, .38, .002, 462);
                    v.Noise(.057, .041, 160, 2800, .61);
                    v.Tone(.058, 165, .038, .35, .002, 294);
                    v.Noise(.096, .048, 85, 1000, .58);
                    v.Noise(.011, .132, 90, 660, .51);
                    break;
                case 4:
                    v = new Voice(.98);
                    v.Noise(0, .045, 130, 5100, .68);
                    v.Tone(.004, 61, .182, .62, .003, 112);
                    v.Noise(.006, .197, 43, 510, 2.12);
                    v.Tone(.013, 106, .088, .36, .011, 75);
                    v.Noise(.072, .228, 30, 264, 2.38);
                    v.Noise(.15, .107, 740, 2840, .19);
                    v.Noise(.22, .144, 560, 3230, .12);
                    break;
                case 5: // D major, open fifth over the downbeat
                    v = new Voice(3.18);
                    v.Bell(0, 293.66, .63);
                    v.Bell(.191, 440, .57);
                    v.Bell(.38, 587.33, .54);
                    v.Chord(.73, 146.83, 220, 369.994, 587.33);
                    v.Bell(.762, 739.99, .35);
                    v.Tone(.737, 73.415, .62, .49, .015, 42);
                    v.Noise(.727, .391, 1800, 7200, .102, .031);
                    break;
                case 6:
                    v = new Voice(3.2);
                    v.Bell(0, 349.23, .54);
                    v.Bell(.31, 329.63, .41);
                    v.Chord(.68, 73.415, 146.83, 174.61, 220);
                    v.Tone(.7, 65, .36, .37, .022, 78);
                    v.Noise(.69, .58, 54, 740, .53, .043);
                    break;
                case 7:
                    v = new Voice(1.19);
                    v.Bell(0, 587.33, .43);
                    v.Bell(.107, 880, .38);
                    v.Bell(.21, 1174.66, .32);
                    v.Noise(.004, .197, 1860, 5340, .15, .058);
                    break;
                case 8:
                    v = new Voice(1.58);
                    v.Bell(.014, 392, .55);
                    v.Bell(.205, 587.33, .38);
                    v.Horn(.21, 293.66, .52);
                    v.Tone(.22, 98, .35, .36, .035);
                    break;
                case 9:
                    v = new Voice(2.49);
                    v.Tone(.015, 73.415, .25, .47, .016, 49);
                    v.Noise(0, .16, 50, 950, .72);
                    v.Horn(.051, 146.83, .55);
                    v.Horn(.378, 220, .52);
                    v.Bell(.745, 293.66, .45);
                    v.Horn(.78, 110, .48);
                    v.Noise(.74, .22, 35, 690, .78);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
            return v.Finish(id >= 5, id == 3 || id == 4);
        }

        public static float[] Wind()
        {
            // The wind crossfades back into its own first second, while the slow
            // machine tones complete integral numbers of cycles in twelve seconds.
            const int size = WindRate * 12;
            var samples = new float[size];
            uint state = 1241953;
            float lo = 0, mid = 0, hi = 0;
            for (int i = 0; i < size + WindRate; i++)
            {
                float x = White(ref state);
                lo += .023f * (x - lo);
                mid += .109f * (x - mid);
                hi += .30f * (x - hi);
                float w = mid - lo + .22f * (hi - mid);
                if (i < size) samples[i] = w;
                else
                {
                    int j = i - size;
                    float t = (float)j / WindRate;
                    t = t * t * (3 - 2 * t);
                    samples[j] = w * (1 - t) + samples[j] * t;
                }
            }
            for (int i = 0; i < size; i++)
            {
                double a = Tau * i / size;
                double gust = .82 + .24 * Math.Sin(2 * a) + .15 * Math.Sin(5 * a);
                double hum = .064 * Math.Sin(a * 881) + .046 * Math.Sin(a * 1321) +
                             .022 * Math.Sin(a * 1761 + Math.Sin(3 * a));
                samples[i] = (float)((gust * samples[i] + hum) * 1.31);
            }
            return samples;
        }

        static float White(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed & 65535) / 32767.5f - 1;
        }

        sealed class Voice
        {
            readonly float[] _pcm;
            uint _seed = 0x89DCA1EDu;
            public Voice(double seconds) { _pcm = new float[(int)(seconds * SampleRate)]; }

            public void Chord(double t, double root, double fifth, double third, double high)
            {
                Horn(t, root, .63);
                Horn(t + .018, fifth, .40);
                Horn(t + .048, third, .29);
                Horn(t + .068, high, .2);
            }

            public void Bell(double t, double hz, double gain)
            {
                Tone(t, hz, .257, gain, .005);
                Tone(t + .002, hz * 2.006, .132, gain * .29);
                Tone(t, hz * 3.071, .085, gain * .13);
                Tone(t + .009, hz * .5, .167, gain * .21, .021);
            }

            public void Horn(double t, double hz, double gain)
            {
                Tone(t, hz, .627, gain, .077);
                Tone(t, hz * 2, .462, gain * .36, .081);
                Tone(t + .007, hz * 1.004, .509, gain * .47, .127);
                Tone(t + .011, hz * 3.005, .321, gain * .18, .082);
                Tone(t, hz * 4.004, .247, gain * .118, .055);
            }

            public void Tone(double t, double hz, double decay, double gain,
                double attack = .003, double sweep = 0)
            {
                int first = (int)(t * SampleRate);
                int end = Math.Min(_pcm.Length, first + (int)(decay * 7 * SampleRate));
                double increment = Tau * hz / SampleRate, phase = 0;
                double bend = Tau * sweep / SampleRate, fall = Math.Exp(-1 / (decay * SampleRate));
                double onset = 1 / (attack * SampleRate);
                for (int i = first; i < end; i++)
                {
                    double value = gain * Math.Min(1, (i - first) * onset);
                    _pcm[i] += (float)(value * Math.Sin(phase));
                    phase += increment + bend;
                    bend *= .99655;
                    gain *= fall;
                }
            }

            public void Noise(double t, double decay, double low, double high, double gain,
                double attack = .001)
            {
                int first = (int)(t * SampleRate);
                int end = Math.Min(_pcm.Length, first + (int)(decay * 7 * SampleRate));
                double a = 1 - Math.Exp(-Tau * low / SampleRate);
                double b = 1 - Math.Exp(-Tau * high / SampleRate);
                double fall = Math.Exp(-1 / (decay * SampleRate));
                double onset = 1 / (attack * SampleRate);
                double lower = 0, upper = 0;
                for (int i = first; i < end; i++)
                {
                    float input = White(ref _seed);
                    lower += a * (input - lower);
                    upper += b * (input - upper);
                    _pcm[i] += (float)(gain * Math.Min(1, (i - first) * onset) * (upper - lower));
                    gain *= fall;
                }
            }

            public float[] Finish(bool resonant, bool impact)
            {
                int fade = (int)(Math.Min(resonant ? .275 : .06, _pcm.Length * .28 / SampleRate) * SampleRate);
                float peak = .001f;
                for (int i = 0; i < _pcm.Length; i++)
                {
                    if (resonant && i > 2863)
                        _pcm[i] += .185f * _pcm[i - 1933] - .13f * _pcm[i - 2863];
                    float value = _pcm[i];
                    if (impact) value *= 1 / (1 + .97f * Math.Abs(value));
                    value *= Math.Min(1, (_pcm.Length - i - 1) / (float)fade);
                    peak = Math.Max(peak, Math.Abs(value));
                    _pcm[i] = value;
                }
                float normalise = .78f / peak;
                for (int i = 0; i < _pcm.Length; i++) _pcm[i] *= normalise;
                return _pcm;
            }
        }
    }
}
