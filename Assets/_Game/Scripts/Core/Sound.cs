using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastService
{
    /// <summary>
    /// Música, efectos y voces (Resources/Audio).
    ///  · Music/noche_N: un tema por noche. Los temas no son loop: al final bajan de volumen, hay un respiro
    ///    y vuelven a empezar con un fundido de entrada.
    ///  · Sfx/door_open (con campanita) + Sfx/door_close: siempre juntos. Al entrar un cliente suena fuerte
    ///    la apertura; al irse, el cierre.
    ///  · Sfx/cook_loop mientras se cocina y Sfx/cook_bell al terminar.
    ///  · Voices/&lt;id&gt;_1.._N: blips cortos mientras se escribe el texto (id del personaje o "protagonista").
    /// </summary>
    public class Sound : MonoBehaviour
    {
        // Mezcla base y tiempos: Resources/Data/tuning.json (ver Tuning.cs).
        static TuningData T => Tuning.Get;
        static float MusicTailFade => T.musicFadeOutAtEnd;
        static float MusicGap => T.musicGapBeforeRestart;
        static float MusicFadeIn => T.musicFadeIn;
        static float MusicSwitchFade => T.musicChangeFade;
        float musicBase = 0.35f;
        // Puerta: el cierre empieza un poco después de la apertura (la campanita queda sonando debajo).
        static int CharsPerBlip => Mathf.Max(1, T.lettersPerVoiceBlip);

        static Sound instance;
        AudioSource music, sfx, cook, voice;
        Coroutine musicRoutine, cookFade;
        float musicFade = 1f;     // 0..1, lo maneja la rutina de música
        float cookFadeLevel;
        string currentMusic;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip[]> voices = new Dictionary<string, AudioClip[]>();

        public static Sound Create(GameObject host)
        {
            var s = host.AddComponent<Sound>();
            instance = s;
            s.music = s.NewSource(false);
            s.sfx = s.NewSource(false);
            s.cook = s.NewSource(true);
            s.voice = s.NewSource(false);
            Settings.Changed += s.ApplyVolumes;
            s.ApplyVolumes();
            return s;
        }

        void OnDestroy()
        {
            Settings.Changed -= ApplyVolumes;
            if (instance == this) instance = null;
        }

        /// <summary>Clic de los botones de la interfaz (Sfx/button_click), con el volumen de efectos.</summary>
        public static void Click()
        {
            if (instance == null) return;
            var c = instance.Clip("Sfx/button_click");
            if (c != null) instance.sfx.PlayOneShot(c, Settings.Effects * T.buttonClickVolume);
        }

        AudioSource NewSource(bool loop)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            return a;
        }

        void ApplyVolumes()
        {
            AudioListener.volume = Settings.Master;
            if (music != null) music.volume = musicBase * Settings.Music * musicFade;
            if (cook != null) cook.volume = T.cookLoopVolume * Settings.Effects * cookFadeLevel;
        }

        AudioClip Clip(string path)
        {
            if (!clips.TryGetValue(path, out var c))
            {
                c = Resources.Load<AudioClip>("Audio/" + path);
                if (c == null) Debug.LogWarning($"[Sonido] Falta Resources/Audio/{path}");
                clips[path] = c;
            }
            return c;
        }

        // ---------- Música ----------

        public void PlayNightMusic(int night)
        {
            string path = "Music/noche_" + night;
            if (path == currentMusic && music.isPlaying) return;
            var clip = Clip(path);
            if (clip == null) return;
            currentMusic = path;
            musicBase = T.MusicForNight(night);
            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(MusicLoop(clip));
        }

        public void StopMusic()
        {
            currentMusic = null;
            if (musicRoutine != null) StopCoroutine(musicRoutine);
            musicRoutine = StartCoroutine(FadeMusicTo(0f, MusicSwitchFade, true));
        }

        IEnumerator MusicLoop(AudioClip clip)
        {
            if (music.isPlaying) yield return FadeMusicTo(0f, MusicSwitchFade, true);
            music.clip = clip;
            while (true)
            {
                music.time = 0f;
                musicFade = 0f;
                ApplyVolumes();
                music.Play();
                yield return FadeMusicTo(1f, MusicFadeIn, false);
                // Espera hasta el final del tema y lo baja para que el reinicio no se note.
                float fadeAt = Mathf.Max(0f, clip.length - MusicTailFade);
                while (music.isPlaying && music.time < fadeAt) yield return null;
                yield return FadeMusicTo(0f, Mathf.Min(MusicTailFade, Mathf.Max(0.1f, clip.length - music.time)), true);
                yield return new WaitForSecondsRealtime(MusicGap);
            }
        }

        IEnumerator FadeMusicTo(float target, float seconds, bool stopAtEnd)
        {
            float start = musicFade;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                musicFade = Mathf.Lerp(start, target, t / seconds);
                ApplyVolumes();
                yield return null;
            }
            musicFade = target;
            ApplyVolumes();
            if (stopAtEnd && target <= 0f) music.Stop();
        }

        // ---------- Puerta ----------

        /// <summary>Abrir (con campanita) y cerrar. Llega alguien: la apertura fuerte. Se va: el cierre fuerte.</summary>
        public void Door(bool arriving)
        {
            // Uno se va y justo entra otro: suena una sola puerta.
            if (Time.unscaledTime - lastDoorTime < T.doorOverlapWindow) return;
            lastDoorTime = Time.unscaledTime;
            StartCoroutine(DoorRoutine(arriving));
        }

        float lastDoorTime = -100f;

        /// <summary>Sonido de anotación (lápiz + nota misteriosa) al conseguir una pista o deducción.</summary>
        public void ClueWrite()
        {
            var c = Clip("Sfx/clue_write");
            if (c != null) sfx.PlayOneShot(c, Settings.Effects * T.clueWriteVolume);
        }

        /// <summary>Hojas de diario (Sfx/newspaper) al abrir el diario de cada noche.</summary>
        public void Newspaper()
        {
            var c = Clip("Sfx/newspaper");
            if (c != null) sfx.PlayOneShot(c, Settings.Effects * T.newspaperVolume);
        }

        IEnumerator DoorRoutine(bool arriving)
        {
            var open = Clip("Sfx/door_open");
            var close = Clip("Sfx/door_close");
            if (open != null) sfx.PlayOneShot(open, Settings.Effects * (arriving ? T.doorOpenLoud : T.doorOpenSoft));
            yield return new WaitForSecondsRealtime(T.doorCloseDelay);
            if (close != null) sfx.PlayOneShot(close, Settings.Effects * (arriving ? T.doorCloseSoft : T.doorCloseLoud));
        }

        // ---------- Cocina ----------

        public void StartCooking()
        {
            var clip = Clip("Sfx/cook_loop");
            if (clip == null) return;
            if (cook.clip != clip) cook.clip = clip;
            if (!cook.isPlaying) cook.Play();
            FadeCook(1f, 0.4f);
        }

        /// <summary>Corta el sonido de cocina; si <paramref name="bell"/>, suena la campanita de "listo".</summary>
        public void StopCooking(bool bell)
        {
            if (cook.isPlaying) FadeCook(0f, 0.35f);
            if (bell)
            {
                var b = Clip("Sfx/cook_bell");
                if (b != null) sfx.PlayOneShot(b, Settings.Effects * T.cookBellVolume);
            }
        }

        void FadeCook(float target, float seconds)
        {
            if (cookFade != null) StopCoroutine(cookFade);
            cookFade = StartCoroutine(FadeCookRoutine(target, seconds));
        }

        IEnumerator FadeCookRoutine(float target, float seconds)
        {
            float start = cookFadeLevel;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                cookFadeLevel = Mathf.Lerp(start, target, t / seconds);
                ApplyVolumes();
                yield return null;
            }
            cookFadeLevel = target;
            ApplyVolumes();
            if (target <= 0f) cook.Stop();
            cookFade = null;
        }

        // ---------- Voces ----------

        int typedSinceBlip;

        /// <summary>Se llama por cada letra que aparece; suena un blip cada pocas letras.</summary>
        public void VoiceTick(string voiceId, char c)
        {
            if (string.IsNullOrEmpty(voiceId) || char.IsWhiteSpace(c) || char.IsPunctuation(c)) return;
            if (++typedSinceBlip < CharsPerBlip) return;
            typedSinceBlip = 0;
            var set = VoiceClips(voiceId);
            if (set.Length == 0) return;
            voice.PlayOneShot(set[Random.Range(0, set.Length)], T.VoiceFor(voiceId) * Settings.Voices);
        }

        public void ResetVoice() => typedSinceBlip = CharsPerBlip - 1; // la primera letra ya suena

        AudioClip[] VoiceClips(string id)
        {
            if (voices.TryGetValue(id, out var set)) return set;
            var list = new List<AudioClip>();
            for (int i = 1; i <= 8; i++)
            {
                var c = Resources.Load<AudioClip>($"Audio/Voices/{id}_{i}");
                if (c != null) list.Add(c);
            }
            set = list.ToArray();
            voices[id] = set;
            return set;
        }
    }
}
