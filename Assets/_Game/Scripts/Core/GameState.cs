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

        /// <summary>Se llama la primera vez que se anota un flag (p. ej. una pista nueva).</summary>
        public event Action<string> FlagAdded;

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

        public string PlayerName { get; set; } = "";

        /// <summary>True si están todos los flags de "all" y, si "any" no está vacío, al menos uno de "any".</summary>
        public bool Meets(string[] all, string[] any)
        {
            if (all != null)
                foreach (var f in all)
                    if (!string.IsNullOrEmpty(f) && !flags.Contains(f)) return false;
            if (any != null && any.Length > 0)
            {
                foreach (var f in any)
                    if (flags.Contains(f)) return true;
                return false;
            }
            return true;
        }

        public bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && flags.Contains(flag);

        /// <summary>Reemplaza los flags (al continuar una partida guardada).</summary>
        public void LoadFlags(IEnumerable<string> saved)
        {
            flags.Clear();
            if (saved != null) foreach (var f in saved) if (!string.IsNullOrEmpty(f)) flags.Add(f);
            Changed?.Invoke();
        }

        public void SetFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return;
            if (flags.Add(flag))
            {
                FlagAdded?.Invoke(flag);
                Changed?.Invoke();
            }
        }
    }
}
