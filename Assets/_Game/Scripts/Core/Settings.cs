using System;
using UnityEngine;

namespace LastService
{
    /// <summary>Ajustes del jugador (se guardan en PlayerPrefs): volúmenes, idioma e información de desarrollo.</summary>
    public static class Settings
    {
        const string KMaster = "ajustes_volumen_general", KMusic = "ajustes_volumen_musica", KSfx = "ajustes_volumen_efectos",
            KVoice = "ajustes_volumen_voces", KLang = "ajustes_idioma", KDev = "ajustes_info_desarrollo";

        public static event Action Changed;

        public static float Master { get => PlayerPrefs.GetFloat(KMaster, 0.8f); set => SetFloat(KMaster, value); }
        public static float Music { get => PlayerPrefs.GetFloat(KMusic, 0.6f); set => SetFloat(KMusic, value); }
        public static float Effects { get => PlayerPrefs.GetFloat(KSfx, 0.8f); set => SetFloat(KSfx, value); }
        public static float Voices { get => PlayerPrefs.GetFloat(KVoice, 0.7f); set => SetFloat(KVoice, value); }

        /// <summary>"es" o "en".</summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(KLang, "es");
            set { PlayerPrefs.SetString(KLang, value == "en" ? "en" : "es"); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        public static bool English => Language == "en";

        /// <summary>Información de pantalla para desarrollo (noche, momento, contadores, ayuda de teclas).</summary>
        public static bool DevInfo
        {
            get => PlayerPrefs.GetInt(KDev, 0) == 1;
            set { PlayerPrefs.SetInt(KDev, value ? 1 : 0); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        static void SetFloat(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    /// <summary>Textos de interfaz en los dos idiomas. Los diálogos vienen de Data/story(_en).json.</summary>
    public static class Loc
    {
        public static string T(string es, string en) => Settings.English ? en : es;
    }
}
