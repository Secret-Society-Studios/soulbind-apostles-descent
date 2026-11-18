using UnityEngine;

namespace SoulBind.Managers
{
    /// <summary>
    /// The player's Music, Sounds and Narrator volumes, saved between launches. Each one turns its own
    /// AudioSource up or down, so every clip played through PlayMusic or PlaySfx follows it.
    /// </summary>
    public static class GameAudio
    {
        private const string MusicKey = "musicVolume"; // 0 to 1
        private const string SoundKey = "soundVolume"; // 0 to 1
        private const string NarratorKey = "narratorVolume"; // 0 to 1
        private const string OldMasterKey = "masterVolume"; // from before the split: the starting value of both
        private const string MasterKey = "audioMasterVolume";
        private const string VoiceKey = "voiceChatVolume";

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(MasterKey, 1f);
            set
            {
                PlayerPrefs.SetFloat(MasterKey, Mathf.Clamp01(value));
                AudioListener.volume = MasterVolume;
            }
        }

        public static float VoiceVolume
        {
            get => PlayerPrefs.GetFloat(VoiceKey, 1f);
            set
            {
                PlayerPrefs.SetFloat(VoiceKey, Mathf.Clamp01(value));
                if (_playerVoice != null)
                    _playerVoice.volume = VoiceVolume;
            }
        }

        /// <summary>The music's volume: 0 = silent, 1 = full.</summary>
        public static float MusicVolume
        {
            get => Saved(MusicKey);
            set
            {
                float volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicKey, volume);
                if (_music != null)
                    _music.volume = volume * _musicGain;
            }
        }

        /// <summary>The sound effects' volume: 0 = silent, 1 = full.</summary>
        public static float SoundVolume
        {
            get => Saved(SoundKey);
            set
            {
                float volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SoundKey, volume);
                if (_sfx != null)
                    _sfx.volume = volume;
                if (_countdown != null)
                    _countdown.volume = volume;
                if (_voice != null && !PlayerPrefs.HasKey(NarratorKey))
                    _voice.volume = volume;
            }
        }

        /// <summary>The narrator's volume: 0 = silent, 1 = full. It starts at the Sounds volume.</summary>
        public static float NarratorVolume
        {
            get => PlayerPrefs.GetFloat(NarratorKey, SoundVolume);
            set
            {
                float volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(NarratorKey, volume);
                if (_voice != null)
                    _voice.volume = volume;
            }
        }

        /// <summary>Writes the volumes to disk (call when the player lets go of the slider).</summary>
        public static void Save() => PlayerPrefs.Save();

        // A saved volume, or the old master volume for a player who has not moved this slider yet.
        private static float Saved(string key) => PlayerPrefs.GetFloat(key, PlayerPrefs.GetFloat(OldMasterKey, 1f));

        // ---------- Playing ----------

        private static AudioSource _music; // loops one track at a time
        private static float _musicGain = 1f;
        private static MusicFade _musicFade;
        internal static bool MusicFadingIn => _musicGain < 1f;
        private static AudioSource _sfx;   // one-shots, many at once
        private static AudioSource _voice; // the narrator, one line at a time
        private static AudioSource _playerVoice;
        private static AudioSource _countdown;
        private static readonly int[] NoteIntervals = { 0, 3, 7, 10, 12, 15, 19, 22 };
        private static readonly AudioClip[] CardNotes = new AudioClip[NoteIntervals.Length];
        private static readonly AudioClip[] PickupNotes = new AudioClip[NoteIntervals.Length];
        private static readonly AudioClip[] CountdownNotes = new AudioClip[NoteIntervals.Length];
        private const float CountdownSeconds = 0.16f;
        internal static bool IsCountdownPlaying => _countdown != null && _countdown.isPlaying;

        /// <summary>Plays a received player voice clip through the separate voice channel.</summary>
        public static void PlayPlayerVoice(AudioClip clip)
        {
            if (clip == null || !SoulBind.Utility.ChatSettings.Enabled || SoulBind.Utility.ChatSettings.MuteOthers)
                return;
            EnsureSources();
            if (_playerVoice == null)
            {
                _playerVoice = _voice.gameObject.AddComponent<AudioSource>();
                _playerVoice.playOnAwake = false;
                _playerVoice.volume = VoiceVolume;
            }
            _playerVoice.PlayOneShot(clip);
        }

        internal static void StopPlayerVoice()
        {
            if (_playerVoice != null)
                _playerVoice.Stop();
        }

        /// <summary>True while the narrator is speaking.</summary>
        public static bool IsVoicePlaying => _voice != null && _voice.isPlaying;

        /// <summary>Plays a narrator line, in place of any other.</summary>
        public static void PlayVoice(AudioClip clip)
        {
            if (clip == null)
                return;
            EnsureSources();
            _voice.clip = clip;
            _voice.Play();
        }

        /// <summary>Stops the narrator.</summary>
        public static void StopVoice()
        {
            if (_voice != null)
                _voice.Stop();
        }

        /// <summary>Plays a sound once. A null clip (empty slot) does nothing.</summary>
        public static void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null)
                return;
            EnsureSources();
            _sfx.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }

        internal static void PlayCardStackNote(int step) => PlayNote(CardNotes, step, 262f, 0.38f, 0.30f);
        internal static void PlayPickupNote(int step) => PlayNote(PickupNotes, step, 523f, 0.21f, 0.26f);

        internal static void PlayCountdown(int secondsLeft)
        {
            if (IsVoicePlaying || IsCountdownPlaying || SoundVolume <= 0f)
                return;
            EnsureSources();
            _countdown.clip = GetNote(CountdownNotes, 5 - secondsLeft, 330f, CountdownSeconds);
            _countdown.Play();
        }

        internal static void StopCountdown()
        {
            if (_countdown != null)
                _countdown.Stop();
        }

        // Cache each pitch as a clip so overlapping notes keep their own pitch on the shared SFX source.
        private static void PlayNote(AudioClip[] notes, int step, float root, float seconds, float volume)
        {
            if (SoundVolume <= 0f)
                return;
            PlaySfx(GetNote(notes, step, root, seconds), volume);
        }

        private static AudioClip GetNote(AudioClip[] notes, int step, float root, float seconds)
        {
            int index = Mathf.Clamp(step, 0, notes.Length - 1);
            if (notes[index] == null)
            {
                const int rate = 24000;
                float frequency = root * Mathf.Pow(2f, NoteIntervals[index] / 12f);
                float gain = notes == CountdownNotes ? 0.32f : 1f;
                var samples = new float[Mathf.RoundToInt(rate * seconds)];
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)i / rate;
                    float phase = 2f * Mathf.PI * frequency * t;
                    float envelope = Mathf.Clamp01(t / 0.006f) * Mathf.Pow(1f - t / seconds, 3f);
                    samples[i] = gain * envelope * (0.65f * Mathf.Sin(phase) + 0.20f * Mathf.Sin(phase * 2f)
                        + 0.10f * Mathf.Sin(phase * 3f));
                }
                AudioClip clip = AudioClip.Create("Stack chime", samples.Length, 1, rate, false);
                clip.SetData(samples, 0);
                notes[index] = clip;
            }
            return notes[index];
        }

        /// <summary>Loops a music track. The same track keeps playing; null stops the music.</summary>
        public static void PlayMusic(AudioClip clip, float fadeInSeconds = 0f)
        {
            if (clip == null)
            {
                _musicGain = 1f;
                if (_music != null)
                {
                    _musicFade.Begin(0f);
                    _music.Stop();
                }
                return;
            }
            EnsureSources();
            if (_music.clip == clip && _music.isPlaying)
                return;
            _musicGain = fadeInSeconds > 0f ? 0f : 1f;
            _music.volume = MusicVolume * _musicGain;
            _music.clip = clip;
            _music.Play();
            _musicFade.Begin(fadeInSeconds);
        }

        private sealed class MusicFade : MonoBehaviour
        {
            private float _duration;
            private float _elapsed;

            public void Begin(float duration)
            {
                _duration = duration;
                _elapsed = 0f;
                enabled = duration > 0f;
            }

            private void Update()
            {
                _elapsed += Time.unscaledDeltaTime;
                _musicGain = Mathf.Clamp01(_elapsed / _duration);
                _music.volume = MusicVolume * _musicGain;
                enabled = _musicGain < 1f;
            }
        }

        // One hidden object that survives scene loads holds both sources.
        private static void EnsureSources()
        {
            if (_music != null && _sfx != null && _voice != null && _countdown != null)
                return;
            var go = new GameObject("GameAudio");
            Object.DontDestroyOnLoad(go);
            _music = go.AddComponent<AudioSource>();
            _musicFade = go.AddComponent<MusicFade>();
            _musicFade.enabled = false;
            _music.loop = true;
            _music.playOnAwake = false;
            _music.volume = MusicVolume;
            _sfx = go.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.volume = SoundVolume;
            _voice = go.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.volume = NarratorVolume;
            _countdown = go.AddComponent<AudioSource>();
            _countdown.playOnAwake = false;
            _countdown.volume = SoundVolume;
        }

        // Forgets the sources on every Play, even with domain reload turned off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _music = null;
            _musicFade = null;
            _musicGain = 1f;
            _sfx = null;
            _voice = null;
            _playerVoice = null;
            _countdown = null;
            AudioListener.volume = MasterVolume;
        }
    }
}
