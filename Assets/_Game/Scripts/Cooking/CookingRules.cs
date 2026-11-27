namespace LastService
{
    public enum SpiceReaction { None, Favorite, Neutral, Disliked }

    public class CookingResult
    {
        public DishDef dish;
        public string spiceId;
        public SpiceReaction reaction;
        public string line;          // lo que dice el cliente (vacío si es para llevar)
        public string expression;    // happy | neutral | uncomfortable
        public string collectibleId; // p. ej. "kaoru_hierbas" si acertó el favorito
    }

    /// <summary>
    /// Reglas de la cocina V4 (puras, sin UI): el plato siempre sale; el condimento solo cambia
    /// la reacción del cliente y, si es su favorito, registra un coleccionable. No toca la historia.
    /// </summary>
    public static class CookingRules
    {
        public static CookingResult Evaluate(DishDef dish, string spiceId, CharacterDef customer)
        {
            var r = new CookingResult { dish = dish, spiceId = spiceId, reaction = SpiceReaction.None };
            if (customer == null || string.IsNullOrEmpty(customer.favoriteSpice)) return r;

            if (spiceId == customer.favoriteSpice)
            {
                r.reaction = SpiceReaction.Favorite;
                r.line = customer.reactionFavorite;
                r.expression = "happy";
                r.collectibleId = customer.id + "_" + customer.favoriteSpice;
            }
            else if (spiceId == customer.dislikedSpice)
            {
                r.reaction = SpiceReaction.Disliked;
                r.line = customer.reactionDisliked;
                r.expression = "uncomfortable";
            }
            else
            {
                r.reaction = SpiceReaction.Neutral;
                r.line = customer.reactionNeutral;
                r.expression = "neutral";
            }
            return r;
        }
    }
}
