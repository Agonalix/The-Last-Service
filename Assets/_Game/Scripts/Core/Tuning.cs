using System;
using UnityEngine;

namespace LastService
{
    [Serializable] public class NamedVolume { public string id; public float volume = 1f; }

    /// <summary>Valores para ajustar a mano en Resources/Data/tuning.json (se leen al darle Play).</summary>
    [Serializable]
    public class TuningData
    {
        // ---- Volúmenes base (0 a 1). Se multiplican por los deslizadores de Ajustes. ----
        public float musicVolume = 0.35f;
        public float[] musicPerNight = { 1f, 1f, 1f, 1f, 1f, 1f, 1f };
        public float doorOpenLoud = 1f, doorOpenSoft = 0.35f, doorCloseLoud = 1f, doorCloseSoft = 0.35f;
        public float cookLoopVolume = 0.45f, cookBellVolume = 1f, buttonClickVolume = 1f, clueWriteVolume = 0.9f, newspaperVolume = 0.9f;
        public float voiceVolume = 0.8f;
        public NamedVolume[] voicePerCharacter = Array.Empty<NamedVolume>();

        // ---- Música ----
        public float musicFadeIn = 2.5f, musicFadeOutAtEnd = 4f, musicGapBeforeRestart = 1.5f, musicChangeFade = 1.5f;

        // ---- Puerta y voces ----
        public float doorCloseDelay = 1.6f, doorOverlapWindow = 3f;
        public int lettersPerVoiceBlip = 3;

        // ---- Ritmo ----
        public float textLettersPerSecond = 50f;
        public float backgroundChatHoldSeconds = 2.2f;
        public float pauseBeforeCustomerEnters = 1.1f, characterFadeSeconds = 0.45f, pauseAfterCustomerLeaves = 0.6f;
        public float shortCookSeconds = 1.8f;
        public float noticeSeconds = 4f, rewardNoticeSeconds = 4.5f;
        public float endingCrawlSpeed = 38f, endingCrawlFastMultiplier = 4f;
        public float characterShadowAlpha = 0.8f, dishBrightness = 0.85f, dishWidthPx = 104f, dishBottomPx = 616f;
        public float steamAlpha = 0.55f, steamFps = 8f;
        public float rainAlpha = 1f, rainFps = 10f;
        public float dimmedBrightness = 0.6f;
        public float pauseBeforeCookingWindow = 0.6f;

        // ---- Corcho ----
        public float boardMaxZoom = 3f, boardZoomStep = 1.15f;

        public float MusicForNight(int night) =>
            musicVolume * (musicPerNight != null && night >= 1 && night <= musicPerNight.Length ? musicPerNight[night - 1] : 1f);

        public float VoiceFor(string id)
        {
            float v = voiceVolume;
            if (voicePerCharacter != null)
                foreach (var nv in voicePerCharacter)
                    if (nv != null && nv.id == id) return v * nv.volume;
            return v;
        }
    }

    public static class Tuning
    {
        static TuningData data;

        public static TuningData Get
        {
            get
            {
                if (data != null) return data;
                var asset = Resources.Load<TextAsset>("Data/tuning");
                if (asset != null)
                {
                    try { data = JsonUtility.FromJson<TuningData>(asset.text); }
                    catch (Exception e) { Debug.LogError("[Tuning] Error leyendo Data/tuning.json: " + e.Message); }
                }
                if (data == null) data = new TuningData();
                return data;
            }
        }

        /// <summary>Vuelve a leer el archivo (cada vez que empieza el juego).</summary>
        public static void Reload() => data = null;
    }
}
