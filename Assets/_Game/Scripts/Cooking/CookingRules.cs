using System;
using System.Collections.Generic;
using System.Linq;

namespace LastService
{
    public enum DishQuality { Bad, Good, Great }

    public class CookingResult
    {
        public DishDef dish;
        public bool correct;
        public string spiceId;
        public bool pairedSpice;
        public bool favoriteSpice;
        public bool dislikedSpice;
        public int trustDelta;
        public DishQuality quality;
    }

    /// <summary>
    /// Reglas de la cocina (puras, sin UI):
    /// plato correcto = ingredientes exactos en el orden exacto.
    /// Confianza = correcto + especia que combina con el plato + especia favorita del cliente - especia que odia.
    /// </summary>
    public static class CookingRules
    {
        public const string NoSpice = "ninguna";

        public static CookingResult Evaluate(DishDef dish, IReadOnlyList<string> steps, string spiceId,
            CharacterDef customer, TrustRules rules)
        {
            rules = rules ?? new TrustRules();
            var r = new CookingResult { dish = dish, spiceId = spiceId };

            r.correct = dish != null && dish.steps != null && steps != null && steps.SequenceEqual(dish.steps);
            if (!r.correct)
            {
                r.trustDelta = rules.wrongDish;
                r.quality = DishQuality.Bad;
                return r;
            }

            bool hasSpice = !string.IsNullOrEmpty(spiceId);
            r.pairedSpice = hasSpice && dish.pairsWith != null && Array.IndexOf(dish.pairsWith, spiceId) >= 0;
            // "ninguna" = el cliente prefiere el plato sin especias
            r.favoriteSpice = customer != null && (hasSpice ? spiceId == customer.favoriteSpice : customer.favoriteSpice == NoSpice);
            r.dislikedSpice = hasSpice && customer != null && spiceId == customer.dislikedSpice;

            int t = rules.correctDish;
            if (r.pairedSpice) t += rules.pairedSpice;
            if (r.favoriteSpice) t += rules.favoriteSpice;
            if (r.dislikedSpice) t += rules.dislikedSpice;
            r.trustDelta = t;

            r.quality = r.dislikedSpice ? DishQuality.Bad
                : t >= rules.greatThreshold ? DishQuality.Great
                : DishQuality.Good;
            return r;
        }
    }
}
