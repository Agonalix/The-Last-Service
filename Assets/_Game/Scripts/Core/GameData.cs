using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastService
{
    // ---------- Definiciones de datos (se leen desde Resources/Data/*.json) ----------

    [Serializable]
    public class IngredientDef
    {
        public string id;
        public string name;
        public string color;
    }

    [Serializable]
    public class DishDef
    {
        public string id;
        public string name;
        public string[] steps;      // ingredientes en el orden correcto
        public string[] pairsWith;  // especias que combinan con el plato
    }

    [Serializable]
    public class TrustRules
    {
        public int correctDish = 1;
        public int pairedSpice = 1;
        public int favoriteSpice = 2;
        public int dislikedSpice = -2;
        public int wrongDish = 0;
        public int greatThreshold = 3;
    }

    [Serializable]
    public class CookingData
    {
        public IngredientDef[] ingredients;
        public IngredientDef[] spices;
        public DishDef[] dishes;
        public TrustRules trust;
    }

    [Serializable]
    public class CharacterDef
    {
        public string id;
        public string name;
        public string color;
        public string favoriteSpice;
        public string dislikedSpice;
    }

    [Serializable]
    public class CharacterData
    {
        public CharacterDef[] characters;
    }

    [Serializable]
    public class ChoiceDef
    {
        public string text;
        public string next;         // vacío = termina la conversación
        public int trust;           // cambio de confianza al elegirla
        public string target;       // personaje afectado (vacío = dueño de la conversación)
        public string setFlag;
        public int minTrust;        // solo aparece si la confianza del objetivo es >= minTrust
        public string requireFlag;  // solo aparece si el flag existe
    }

    [Serializable]
    public class NodeDef
    {
        public string id;
        public string speaker;      // id de personaje, "player" o vacío (narración)
        public string text;
        public string next;
        public ChoiceDef[] choices;
        public string order;        // id de plato: después de esta línea se abre la cocina
        public string setFlag;
        public string[] requires;     // la línea solo aparece si están todos estos flags
        public string[] requiresAny;  // ...y al menos uno de estos (si hay)
        public string expression;     // neutral | happy | sad | surprised | uncomfortable (opcional)
    }

    [Serializable]
    public class ConversationDef
    {
        public string id;
        public string owner;
        public NodeDef[] nodes;
    }

    [Serializable]
    public class SceneDef
    {
        public string id;
        public string title;
        public int phase;             // 0 Apertura, 1 Primer servicio, 2 Mitad, 3 Últimos pedidos, 4 Cierre, 5 Epílogo
        public string type;           // principal | opcional | ambiental | condicional | final
        public string host;           // personaje en la barra (escenas opcionales/principales)
        public string[] participants;
        public string[] requires;
        public string[] requiresAny;
        public string group;          // grupo exclusivo: se juega la primera escena del grupo que cumpla
        public ConversationDef conversation;
        public ConversationDef onGreat;   // líneas extra si la comida sale excelente

        public bool IsInteractive => type == "opcional" || type == "ambiental";
        public bool IsAmbient => type == "ambiental";
    }

    [Serializable]
    public class NightStory
    {
        public int night;
        public string title;
        public SceneDef[] scenes;
    }

    [Serializable]
    public class ClueDef
    {
        public string id;
        public string text;
        public string kind;   // pista | deduccion
    }

    [Serializable]
    public class StoryData
    {
        public NightStory[] nights;
        public ClueDef[] clues;
    }

    // ---------- Base de datos en memoria ----------

    public class GameDatabase
    {
        public CookingData Cooking { get; private set; }
        public CharacterDef[] Characters { get; private set; }
        public StoryData Story { get; private set; }

        public static readonly string[] PhaseNames =
            { "Apertura", "Primer servicio", "Mitad", "Últimos pedidos", "Cierre", "Epílogo" };

        readonly Dictionary<string, IngredientDef> ingredients = new Dictionary<string, IngredientDef>();
        readonly Dictionary<string, IngredientDef> spices = new Dictionary<string, IngredientDef>();
        readonly Dictionary<string, DishDef> dishes = new Dictionary<string, DishDef>();
        readonly Dictionary<string, CharacterDef> characters = new Dictionary<string, CharacterDef>();

        public static GameDatabase Load()
        {
            var cooking = LoadJson<CookingData>("Data/cooking");
            var chars = LoadJson<CharacterData>("Data/characters");
            var story = LoadJson<StoryData>("Data/story");
            if (cooking == null || chars == null || story == null)
                return null;

            var db = new GameDatabase
            {
                Cooking = cooking,
                Characters = chars.characters ?? Array.Empty<CharacterDef>(),
                Story = story
            };
            if (db.Story.nights == null) db.Story.nights = Array.Empty<NightStory>();
            if (db.Story.clues == null) db.Story.clues = Array.Empty<ClueDef>();
            if (db.Cooking.trust == null) db.Cooking.trust = new TrustRules();
            if (db.Cooking.ingredients == null) db.Cooking.ingredients = Array.Empty<IngredientDef>();
            if (db.Cooking.spices == null) db.Cooking.spices = Array.Empty<IngredientDef>();
            if (db.Cooking.dishes == null) db.Cooking.dishes = Array.Empty<DishDef>();

            foreach (var i in db.Cooking.ingredients) db.ingredients[i.id] = i;
            foreach (var s in db.Cooking.spices) db.spices[s.id] = s;
            foreach (var d in db.Cooking.dishes) db.dishes[d.id] = d;
            foreach (var c in db.Characters) db.characters[c.id] = c;
            return db;
        }

        static T LoadJson<T>(string path) where T : class
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null)
            {
                Debug.LogError($"[Datos] No se encontró Resources/{path}.json");
                return null;
            }
            try
            {
                return JsonUtility.FromJson<T>(asset.text);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Datos] Error leyendo {path}.json: {e.Message}");
                return null;
            }
        }

        public IngredientDef GetIngredient(string id) => Get(ingredients, id);
        public IngredientDef GetSpice(string id) => Get(spices, id);
        public DishDef GetDish(string id) => Get(dishes, id);
        public CharacterDef GetCharacter(string id) => Get(characters, id);

        static T Get<T>(Dictionary<string, T> dict, string id) where T : class
        {
            if (string.IsNullOrEmpty(id)) return null;
            return dict.TryGetValue(id, out var value) ? value : null;
        }

        public static Color ParseColor(string hex, Color fallback)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }
    }
}
