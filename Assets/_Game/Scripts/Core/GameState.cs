using System;
using System.Collections.Generic;

namespace LastService
{
    /// <summary>Estado de la partida: confianza por personaje y flags (pistas, eventos vistos).</summary>
    public class GameState
    {
        readonly Dictionary<string, int> trust = new Dictionary<string, int>();
        readonly HashSet<string> flags = new HashSet<string>();

        public event Action Changed;

        public IEnumerable<string> Flags => flags;

        public int GetTrust(string characterId)
        {
            return !string.IsNullOrEmpty(characterId) && trust.TryGetValue(characterId, out var v) ? v : 0;
        }

        public void AddTrust(string characterId, int delta)
        {
            if (string.IsNullOrEmpty(characterId) || delta == 0) return;
            trust[characterId] = GetTrust(characterId) + delta;
            Changed?.Invoke();
        }

        public bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && flags.Contains(flag);

        public void SetFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return;
            if (flags.Add(flag)) Changed?.Invoke();
        }
    }
}
