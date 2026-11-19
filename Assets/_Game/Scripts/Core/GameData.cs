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
        public string order;        // id de plato: al terminar la conversación se abre la cocina
        public string setFlag;
    }

    [Serializable]
    public class ConversationDef
    {
        public string id;
        public string owner;
        public NodeDef[] nodes;
    }

    [Serializable]
    public class DialogueData
    {
        public ConversationDef[] conversations;
    }

    [Serializable]
    public class CounterSlotDef
    {
        public string character;
        public string conversation;
        public string afterServed;
    }

    [Serializable]
    public class TableDef
    {
        public string a;
        public string b;
        public string listen;
        public string interact;
    }

    [Serializable]
    public class NightDef
    {
        public int night;
        public string title;
        public CounterSlotDef[] counter;
        public TableDef[] tables;
    }

    // ---------- Base de datos en memoria ----------

    public class GameDatabase
    {
        public CookingData Cooking { get; private set; }
        public CharacterDef[] Characters { get; private set; }
        public NightDef Night { get; private set; }

        readonly Dictionary<string, IngredientDef> ingredients = new Dictionary<string, IngredientDef>();
        readonly Dictionary<string, IngredientDef> spices = new Dictionary<string, IngredientDef>();
        readonly Dictionary<string, DishDef> dishes = new Dictionary<string, DishDef>();
        readonly Dictionary<string, CharacterDef> characters = new Dictionary<string, CharacterDef>();
        readonly Dictionary<string, ConversationDef> conversations = new Dictionary<string, ConversationDef>();

        public static GameDatabase Load(string nightPath)
        {
            var cooking = LoadJson<CookingData>("Data/cooking");
            var chars = LoadJson<CharacterData>("Data/characters");
            var dialogue = LoadJson<DialogueData>("Data/dialogue");
            var night = LoadJson<NightDef>(nightPath);
            if (cooking == null || chars == null || dialogue == null || night == null)
                return null;

            var db = new GameDatabase
            {
                Cooking = cooking,
                Characters = chars.characters ?? Array.Empty<CharacterDef>(),
                Night = night
            };
            if (db.Cooking.trust == null) db.Cooking.trust = new TrustRules();
            if (db.Cooking.ingredients == null) db.Cooking.ingredients = Array.Empty<IngredientDef>();
            if (db.Cooking.spices == null) db.Cooking.spices = Array.Empty<IngredientDef>();
            if (db.Cooking.dishes == null) db.Cooking.dishes = Array.Empty<DishDef>();

            foreach (var i in db.Cooking.ingredients) db.ingredients[i.id] = i;
            foreach (var s in db.Cooking.spices) db.spices[s.id] = s;
            foreach (var d in db.Cooking.dishes) db.dishes[d.id] = d;
            foreach (var c in db.Characters) db.characters[c.id] = c;
            if (dialogue.conversations != null)
                foreach (var conv in dialogue.conversations)
                {
                    if (db.conversations.ContainsKey(conv.id))
                        Debug.LogWarning($"[Datos] Conversación duplicada: {conv.id}");
                    db.conversations[conv.id] = conv;
                }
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
        public ConversationDef GetConversation(string id) => Get(conversations, id);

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
