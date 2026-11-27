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
    }

    [Serializable]
    public class CookingData
    {
        public IngredientDef[] spices;     // condimentos: pimentón ahumado, hierbas de Provenza, orégano, sésamo tostado
        public DishDef[] dishes;
        public string takeoutDish;         // plato "para llevar" del último pedido (mientras suena el ambiente)
    }

    [Serializable]
    public class CharacterDef
    {
        public string id;
        public string name;
        public string color;
        public string favoriteSpice;
        public string dislikedSpice;      // condimento que dispara la reacción "no favorito"; el resto es neutra
        public string reactionFavorite;
        public string reactionNeutral;
        public string reactionDisliked;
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
        public string customer;     // quién pidió (vacío = el personaje principal de la escena)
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
        public int phase;             // 0 Apertura, 1 Primer servicio, 2 Mitad, 3 Últimos pedidos, 4 Cierre, 5 Postcierre, 6 Epílogo
        public string type;           // principal | opcional | ambiental | condicional | final
        public string host;           // personaje en la barra (escenas opcionales/principales)
        public string[] participants;
        public string[] requires;
        public string[] requiresAny;
        public bool takeout;          // pedido para llevar: el cliente se va al terminar la escena
        public string group;          // grupo exclusivo: se juega la primera escena del grupo que cumpla
        public ConversationDef conversation;

        public bool IsInteractive => type == "opcional";
        public bool IsAmbient => type == "ambiental";
    }

    /// <summary>Personajes en la barra después de esta línea (por rama; branch vacío = todas).</summary>
    [Serializable]
    public class PresenceDef
    {
        public string branch;
        public string[] ids;
    }

    /// <summary>Una fila del guion V6, en orden global. "ev" dice qué hace el juego (ver Tools/convertir_guion.py).</summary>
    [Serializable]
    public class LineDef
    {
        public string id;
        public string scene;
        public string moment;      // Apertura, Primer servicio, ... (se muestra en el HUD)
        public string speaker;     // id de personaje, "player", "system" o vacío (narrador)
        public string text;
        public string expression;
        public string ev;          // DIALOGO, ENTRADA, SALIDA, COCINA_ELEGIR, REACCION, ELECCION, ...
        public string flow;        // IF_SPICE_X / ELSE_SPICE_X / COOK_WAIT_START / ...
        public string actor;       // quién entra / sale / pidió
        public string branch;      // TODAS, A, B, TABLERO_D05, TABLERO_NO_D05, FINAL_A/B/C
        public string clue;        // Pxx / Dxx / tablero / sideN
        public string dish;        // id de plato (COCINA_ELEGIR)
        public string dishName;    // nombre como lo dice el guion ("Tomo Supremo 2.0")
        public PresenceDef[] presence;
        public string[] choices;   // ELECCION: [A], [B]
    }

    [Serializable]
    public class NightStory
    {
        public int night;
        public string title;
        public LineDef[] lines;
    }

    [Serializable]
    public class ClueDef
    {
        public string id;
        public string text;
        public string kind;       // pista | deduccion
        public string scene;
        public string source;
        public string[] requires; // deducciones: pistas necesarias
    }

    [Serializable]
    public class QuestionDef
    {
        public string id;         // deducción que otorga (D01..)
        public string text;
        public string[] options;
        public int correct;
    }

    [Serializable]
    public class StoryData
    {
        public NightStory[] nights;
        public ClueDef[] clues;
        public QuestionDef[] questions;
        public string wrongAnswer;
    }

    /// <summary>Tablero de anotaciones: qué pistas se unen con hilo a qué personaje (Resources/Data/board.json).</summary>
    [Serializable]
    public class BoardLink
    {
        public string clue;
        public string[] characters;
    }

    [Serializable]
    public class BoardData
    {
        public string[] characters;   // orden de las fotos
        public BoardLink[] links;
    }

    /// <summary>Línea agregada fuera del guion (Data/extra_lines.json): va antes o después de una línea del guion.</summary>
    [Serializable]
    public class ExtraLineDef
    {
        public string before, after, speaker, expression, text;
    }

    [Serializable]
    public class ExtraLinesData
    {
        public ExtraLineDef[] lines;
    }

    [Serializable]
    public class NewsItem
    {
        public int night;
        public string headline, subhead, body;
    }

    /// <summary>Diario del comienzo de cada noche (Data/news.json).</summary>
    [Serializable]
    public class NewsData
    {
        public string paper;
        public NewsItem[] items;
    }

    [Serializable]
    public class EndingDef
    {
        public string id, title, text;
    }

    /// <summary>Texto que sube al terminar el juego, uno por final (Data/endings.json).</summary>
    [Serializable]
    public class EndingsData
    {
        public EndingDef[] endings;
    }

    // ---------- Base de datos en memoria ----------

    public class GameDatabase
    {
        public CookingData Cooking { get; private set; }
        public CharacterDef[] Characters { get; private set; }
        public StoryData Story { get; private set; }
        public BoardData Board { get; private set; }
        public ExtraLineDef[] ExtraLines { get; private set; }
        public NewsData News { get; private set; }
        public EndingsData Endings { get; private set; }

        public EndingDef GetEnding(string id)
        {
            if (Endings?.endings == null) return null;
            foreach (var e in Endings.endings) if (e != null && e.id == id) return e;
            return null;
        }

        public NewsItem GetNews(int night)
        {
            if (News?.items == null) return null;
            foreach (var n in News.items) if (n != null && n.night == night) return n;
            return null;
        }


        readonly Dictionary<string, IngredientDef> spices = new Dictionary<string, IngredientDef>();
        readonly Dictionary<string, DishDef> dishes = new Dictionary<string, DishDef>();
        readonly Dictionary<string, CharacterDef> characters = new Dictionary<string, CharacterDef>();

        public static GameDatabase Load()
        {
            // En inglés se usan Data/<archivo>_en si existen; si no, el original en español.
            var cooking = LoadLocalized<CookingData>("Data/cooking");
            var chars = LoadLocalized<CharacterData>("Data/characters");
            var story = LoadLocalized<StoryData>("Data/story");
            if (cooking == null || chars == null || story == null)
                return null;

            var db = new GameDatabase
            {
                Cooking = cooking,
                Characters = chars.characters ?? Array.Empty<CharacterDef>(),
                Story = story,
                Board = LoadJson<BoardData>("Data/board") ?? new BoardData(),
                ExtraLines = (LoadOptional<ExtraLinesData>("Data/extra_lines")?.lines) ?? Array.Empty<ExtraLineDef>(),
                News = LoadOptional<NewsData>("Data/news"),
                Endings = LoadOptional<EndingsData>("Data/endings")
            };
            if (db.Board.characters == null) db.Board.characters = new[] { "kaoru", "reina", "tomo", "haru", "mika" };
            if (db.Board.links == null) db.Board.links = Array.Empty<BoardLink>();
            if (db.Story.questions == null) db.Story.questions = Array.Empty<QuestionDef>();
            if (string.IsNullOrEmpty(db.Story.wrongAnswer)) db.Story.wrongAnswer = "Lo anotás igual, pero algo no termina de encajar.";
            if (db.Story.nights == null) db.Story.nights = Array.Empty<NightStory>();
            if (db.Story.clues == null) db.Story.clues = Array.Empty<ClueDef>();
            if (db.Cooking.spices == null) db.Cooking.spices = Array.Empty<IngredientDef>();
            if (db.Cooking.dishes == null) db.Cooking.dishes = Array.Empty<DishDef>();

            foreach (var s in db.Cooking.spices) db.spices[s.id] = s;
            foreach (var d in db.Cooking.dishes) db.dishes[d.id] = d;
            foreach (var c in db.Characters) db.characters[c.id] = c;
            return db;
        }

        static T LoadLocalized<T>(string path) where T : class
        {
            if (Settings.English && Resources.Load<TextAsset>(path + "_en") != null) return LoadJson<T>(path + "_en");
            return LoadJson<T>(path);
        }

        static T LoadOptional<T>(string path) where T : class
        {
            if (Settings.English && Resources.Load<TextAsset>(path + "_en") != null) return LoadJson<T>(path + "_en");
            return Resources.Load<TextAsset>(path) != null ? LoadJson<T>(path) : null;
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

        public IngredientDef GetSpice(string id) => Get(spices, id);
        public DishDef GetDish(string id) => Get(dishes, id);
        public CharacterDef GetCharacter(string id) => Get(characters, id);

        public ClueDef GetClue(string id)
        {
            foreach (var c in Story.clues) if (c.id == id) return c;
            return null;
        }

        public QuestionDef GetQuestion(string id)
        {
            foreach (var q in Story.questions) if (q.id == id) return q;
            return null;
        }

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
