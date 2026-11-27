using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastService
{
    /// <summary>
    /// Guardado simple en PlayerPrefs: se guarda al empezar cada noche (número de noche, nombre y todo lo
    /// anotado hasta ese momento). "Continuar" retoma desde el comienzo de esa noche.
    /// </summary>
    public static class SaveGame
    {
        const string Key = "partida_guardada";

        [Serializable]
        class Data
        {
            public int nightIndex;
            public string playerName;
            public string[] flags;
        }

        public static bool Exists => PlayerPrefs.HasKey(Key) && Load(out _, out _, out _);

        public static void Save(int nightIndex, string playerName, IEnumerable<string> flags)
        {
            var d = new Data { nightIndex = nightIndex, playerName = playerName, flags = new List<string>(flags).ToArray() };
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        public static bool Load(out int nightIndex, out string playerName, out string[] flags)
        {
            nightIndex = 0; playerName = ""; flags = Array.Empty<string>();
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                var d = JsonUtility.FromJson<Data>(json);
                if (d == null) return false;
                nightIndex = Mathf.Max(0, d.nightIndex);
                playerName = d.playerName ?? "";
                flags = d.flags ?? Array.Empty<string>();
                return true;
            }
            catch (Exception) { return false; }
        }

        public static void Delete()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
