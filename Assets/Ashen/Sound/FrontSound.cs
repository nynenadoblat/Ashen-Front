using System;
using UnityEngine;

namespace Ashen
{
    /// <summary>
    /// Bounded 2D mix. Sources are assigned to distinct parts of the mix so a
    /// dense firefight cannot evict a touch, research cue or end-of-match score.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FrontSound : MonoBehaviour
    {
        [SerializeField, Range(0, 1)] float master = .88f;
        [SerializeField, Range(0, 1)] float atmosphere = .65f;
        public float Atmosphere { get => atmosphere; set => atmosphere = Mathf.Clamp01(value); }

        // Tap, build, delivery, skirmish, heavy, victory, defeat, lab, control, intro.
        static readonly double[] Interval = { .06, .28, .48, .15, .36, 1.6, 1.6, .5, 1.2, .9 };
        static readonly float[] Level = { .068f, .123f, .053f, .079f, .15f, .32f, .31f, .14f, .167f, .24f };
        static readonly string[] Title =
        {
            "Relay", "Foundry", "Consignment", "Contact", "Aftershock",
            "Raise the standard", "Embers", "Concordance", "Claim", "To the valley", "Smokestacks"
        };
        const int Score = 7, Bed = 10;
        readonly AudioClip[] _clips = new AudioClip[Title.Length];
        readonly AudioSource[] _sources = new AudioSource[11];
        readonly double[] _next = new double[Interval.Length];
        uint _noise = 0x73875E27u;
        double _resolvedUntil;

        void Awake()
        {
            for (int i = 0; i < _clips.Length; i++)
            {
                bool loop = i == Bed;
                float[] samples = loop ? FoundryScore.Wind() : FoundryScore.Cue(i);
                AudioClip clip = AudioClip.Create(Title[i], samples.Length, 1,
                    loop ? FoundryScore.WindRate : FoundryScore.SampleRate, false);
                _clips[i] = clip;
                if (!clip.SetData(samples, 0))
                    throw new InvalidOperationException("Could not initialize Ashen Front audio: " + Title[i]);
                var source = gameObject.AddComponent<AudioSource>();
                _sources[i] = source;
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.dopplerLevel = 0;
                source.loop = loop;
                source.priority = i == Score ? 32 : i == Bed ? 200 : 100;
            }
            _sources[Bed].clip = _clips[Bed];
        }

        void OnEnable()
        {
            if (!_sources[Bed]) return;
            _sources[Bed].volume = 0;
            _sources[Bed].Play();
        }

        void Update()
        {
            AudioSource bed = _sources[Bed];
            float target = master * atmosphere * (_sources[Score].isPlaying ? .054f : .114f);
            bed.volume = Mathf.MoveTowards(bed.volume, target, Time.unscaledDeltaTime * .14f);
        }

        public void Cue(int id)
        {
            if ((uint)id >= Interval.Length) throw new ArgumentOutOfRangeException(nameof(id));
            if (!isActiveAndEnabled || master <= 0) return;
            double now = AudioSettings.dspTime;
            if (now < _next[id]) return;
            if (id == 9)
            {
                _resolvedUntil = 0;
                Array.Clear(_next, 0, _next.Length);
            }
            else if (id == 5 || id == 6) _resolvedUntil = now + 2.1;
            else if (id != 0 && now < _resolvedUntil) return;

            int lane = id switch
            {
                3 => _sources[3].isPlaying ? 4 : 3,
                4 => _sources[5].isPlaying ? 6 : 5,
                5 or 6 or 9 => Score,
                7 => 8,
                8 => 9,
                _ => id
            };
            AudioSource src = _sources[lane];
            if (src.isPlaying && lane != Score) return;
            bool combat = id == 3 || id == 4;
            _next[id] = now + Interval[id];
            src.clip = _clips[id];
            src.volume = Level[id] * master * (combat && _sources[Score].isPlaying ? .47f : 1f);
            src.pitch = combat ? .88f + .25f * Vary() : id < 3 ? .97f + .06f * Vary() : 1;
            src.panStereo = combat ? Vary() * .54f - .27f : 0;
            src.Play();
        }

        // Separate stream: audio never advances the simulation's random state.
        float Vary()
        {
            _noise ^= _noise << 13;
            _noise ^= _noise >> 17;
            _noise ^= _noise << 5;
            return (_noise & 65535) / 65535f;
        }

        void OnDisable()
        {
            foreach (AudioSource source in _sources) if (source) source.Stop();
        }

        void OnDestroy()
        {
            foreach (AudioSource source in _sources) Release(source);
            foreach (AudioClip clip in _clips) Release(clip);
        }

        static void Release(UnityEngine.Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
