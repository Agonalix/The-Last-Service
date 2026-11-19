using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastService
{
    public enum GameMode { Explore, Dialogue, Cooking }

    /// <summary>
    /// Punto de entrada. Arma el restaurante provisional (figuras), la UI y conecta
    /// diálogo, cocina y mesas a partir de los JSON de Resources/Data.
    /// </summary>
    public class Game : MonoBehaviour
    {
        [SerializeField] string nightFile = "Data/night_01";

        class WorldLabel
        {
            public Transform target;
            public Vector3 offset;
            public Text text;
            public Func<string> getText;
        }

        public GameDatabase Db { get; private set; }
        public GameState State { get; private set; }
        public GameMode Mode { get; private set; }

        Camera cam;
        RectTransform canvasRect;
        RectTransform labelsRoot;
        DialogueRunner dialogue;
        CookingStation cooking;
        PlayerController player;
        Text prompt;
        Text hud;
        string lastResult = "";
        int modeChangedFrame = -1;
        readonly List<Interactable> interactables = new List<Interactable>();
        readonly List<WorldLabel> labels = new List<WorldLabel>();

        void Start()
        {
            Db = GameDatabase.Load(nightFile);
            if (Db == null)
            {
                Debug.LogError("[Game] No se pudieron cargar los datos. Revisá la consola.");
                enabled = false;
                return;
            }
            State = new GameState();

            SetupCamera();
            EnsureEventSystem();
            BuildUI();
            BuildWorld();

            State.Changed += RefreshHud;
            RefreshHud();
            SetMode(GameMode.Explore);
        }

        // ---------------- API usada por los interactuables ----------------

        public void PlayConversation(string conversationId, Action<string> onDone)
        {
            var conv = Db.GetConversation(conversationId);
            if (conv == null)
            {
                Debug.LogWarning($"[Game] No existe la conversación '{conversationId}'");
                onDone?.Invoke(null);
                return;
            }
            PlayConversation(conv, onDone);
        }

        public void PlayConversation(ConversationDef conv, Action<string> onDone)
        {
            SetMode(GameMode.Dialogue);
            dialogue.Play(conv, order =>
            {
                SetMode(GameMode.Explore);
                onDone?.Invoke(order);
            });
        }

        public void StartCooking(string dishId, CharacterDef customer, Action<CookingResult> onDone)
        {
            var dish = Db.GetDish(dishId);
            if (dish == null)
            {
                Debug.LogWarning($"[Game] No existe el plato '{dishId}'");
                return;
            }
            SetMode(GameMode.Cooking);
            cooking.Open(dish, customer, Db.Cooking.trust, result =>
            {
                SetMode(GameMode.Explore);
                State.AddTrust(customer.id, result.trustDelta);
                State.SetFlag($"served_{customer.id}_{dish.id}_{result.quality.ToString().ToLowerInvariant()}");
                lastResult = Describe(customer, result);
                RefreshHud();
                onDone?.Invoke(result);
            });
        }

        public void PlayReaction(CharacterDef customer, CookingResult result)
        {
            var id = $"{customer.id}_reaction_{result.quality.ToString().ToLowerInvariant()}";
            var conv = Db.GetConversation(id) ?? FallbackReaction(customer, result);
            PlayConversation(conv, null);
        }

        // ---------------- Loop ----------------

        void Update()
        {
            if (Mode != GameMode.Explore)
            {
                prompt.text = "";
                return;
            }

            var target = Nearest();
            prompt.text = target != null ? target.Prompt : "";
            if (target == null || Time.frameCount == modeChangedFrame) return;

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.eKey.wasPressedThisFrame) target.Primary();
            else if (kb.fKey.wasPressedThisFrame) target.Secondary();
        }

        void LateUpdate()
        {
            if (cam == null) return;
            foreach (var l in labels)
            {
                Vector2 screen = cam.WorldToScreenPoint(l.target.position + l.offset);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
                l.text.rectTransform.anchoredPosition = local;
                if (l.getText != null) l.text.text = l.getText();
            }
        }

        Interactable Nearest()
        {
            Interactable best = null;
            float bestDist = float.MaxValue;
            float px = player.transform.position.x;
            foreach (var i in interactables)
            {
                if (!i.Available) continue;
                float d = Mathf.Abs(i.Anchor.position.x - px);
                if (d <= i.Range && d < bestDist)
                {
                    best = i;
                    bestDist = d;
                }
            }
            return best;
        }

        void SetMode(GameMode mode)
        {
            Mode = mode;
            modeChangedFrame = Time.frameCount;
            if (player != null) player.CanMove = mode == GameMode.Explore;
        }

        // ---------------- Construcción ----------------

        void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.transform.position = new Vector3(0, 0, -10);
            }
            cam.orthographic = true;
            cam.orthographicSize = 5;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.06f, 0.09f);
        }

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>();
        }

        void BuildUI()
        {
            var go = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)go.transform;

            labelsRoot = UIKit.Create("Nombres", canvasRect).Stretch(Vector2.zero, Vector2.one);

            hud = UIKit.MakeLabel("HUD", canvasRect, "", 24, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.85f));
            hud.rectTransform.Stretch(new Vector2(0, 0.45f), new Vector2(0.45f, 1), new Vector2(24, 0), new Vector2(0, -18));

            var controls = UIKit.MakeLabel("Controles", canvasRect,
                "A/D o flechas: moverse   ·   E: interactuar   ·   F: intervenir", 22, TextAnchor.UpperRight, new Color(1, 1, 1, 0.5f));
            controls.rectTransform.Stretch(new Vector2(0.45f, 0.9f), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-24, -18));

            prompt = UIKit.MakeLabel("Prompt", canvasRect, "", 34, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"));
            prompt.rectTransform.Stretch(new Vector2(0.15f, 0.04f), new Vector2(0.85f, 0.14f));

            var view = go.AddComponent<DialogueView>();
            view.Build(canvasRect);
            dialogue = new DialogueRunner(Db, State, view);

            cooking = go.AddComponent<CookingStation>();
            cooking.Build(canvasRect, Db);
        }

        void BuildWorld()
        {
            var world = new GameObject("Restaurante (provisional)").transform;

            Shapes.Rect("Pared", world, new Vector2(0, 1.2f), new Vector2(20, 7.6f), UIKit.Hex("#231E33"), -10);
            Shapes.Rect("Piso", world, new Vector2(0, -3.8f), new Vector2(20, 2.6f), UIKit.Hex("#3B2A22"), -9);
            Shapes.Rect("Noren", world, new Vector2(0, 4.1f), new Vector2(5, 1.1f), UIKit.Hex("#7A1F2B"), -8);
            Shapes.Rect("Ventana", world, new Vector2(4.6f, 1.6f), new Vector2(3.2f, 2f), UIKit.Hex("#141A2E"), -8);
            Shapes.Rect("Barra", world, new Vector2(-5.3f, -1.95f), new Vector2(6.6f, 1.1f), UIKit.Hex("#8A5A3B"), 2);

            float[] seatX = { -7.3f, -5.3f, -3.3f };
            var slots = Db.Night.counter ?? Array.Empty<CounterSlotDef>();
            for (int i = 0; i < slots.Length && i < seatX.Length; i++)
            {
                var c = Db.GetCharacter(slots[i].character);
                if (c == null)
                {
                    Debug.LogWarning($"[Game] Personaje desconocido en la barra: {slots[i].character}");
                    continue;
                }
                var body = Shapes.Rect(c.name, world, new Vector2(seatX[i], -0.9f), new Vector2(0.9f, 1.6f),
                    GameDatabase.ParseColor(c.color, Color.gray), 1);
                var customer = new CounterCustomer(this, c, slots[i], body.transform);
                interactables.Add(customer);
                AddLabel(body.transform, 1.15f, () => customer.Label);
            }

            var tables = Db.Night.tables ?? Array.Empty<TableDef>();
            float[] tableX = { 4.6f };
            for (int i = 0; i < tables.Length && i < tableX.Length; i++)
            {
                float x = tableX[i];
                Shapes.Rect("Mesa", world, new Vector2(x, -2.4f), new Vector2(2.4f, 0.35f), UIKit.Hex("#6B4A33"), 3);
                Shapes.Rect("PataMesa", world, new Vector2(x, -2.95f), new Vector2(0.25f, 0.8f), UIKit.Hex("#4E3624"), 3);
                AddSeated(world, tables[i].a, new Vector2(x - 1.6f, -1.9f));
                AddSeated(world, tables[i].b, new Vector2(x + 1.6f, -1.9f));
                var anchor = new GameObject("MesaCentro").transform;
                anchor.SetParent(world, false);
                anchor.localPosition = new Vector2(x, -2.4f);
                interactables.Add(new EavesdropTable(this, tables[i], anchor));
            }

            var p = Shapes.Rect("Jugador", world, new Vector2(0, -3.3f), new Vector2(0.8f, 1.2f), UIKit.Hex("#F2C14E"), 10);
            player = p.gameObject.AddComponent<PlayerController>();
            AddLabel(p.transform, 0.95f, () => "Tú");
        }

        void AddSeated(Transform world, string characterId, Vector2 pos)
        {
            var c = Db.GetCharacter(characterId);
            if (c == null)
            {
                Debug.LogWarning($"[Game] Personaje desconocido en la mesa: {characterId}");
                return;
            }
            var body = Shapes.Rect(c.name, world, pos, new Vector2(0.9f, 1.5f), GameDatabase.ParseColor(c.color, Color.gray), 2);
            var charName = c.name;
            AddLabel(body.transform, 1.1f, () => charName);
        }

        void AddLabel(Transform target, float height, Func<string> getText)
        {
            var t = UIKit.MakeLabel("Nombre", labelsRoot, getText(), 24, TextAnchor.LowerCenter, Color.white);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.pivot = new Vector2(0.5f, 0f);
            t.rectTransform.sizeDelta = new Vector2(320, 70);
            labels.Add(new WorldLabel { target = target, offset = new Vector3(0, height, 0), text = t, getText = getText });
        }

        // ---------------- HUD / textos de depuración ----------------

        void RefreshHud()
        {
            var sb = new StringBuilder();
            sb.Append("<b>").Append(Db.Night.title).Append("</b>\n\n");
            sb.Append("<size=20>CONFIANZA (provisional, para pruebas)</size>\n");
            foreach (var c in Db.Characters)
                sb.Append(c.name).Append(": ").Append(State.GetTrust(c.id)).Append('\n');
            if (!string.IsNullOrEmpty(lastResult))
                sb.Append("\n<size=20>ÚLTIMO PLATO</size>\n").Append(lastResult).Append('\n');
            var flags = string.Join(", ", State.Flags);
            if (flags.Length > 0) sb.Append("\n<size=18>Flags: ").Append(flags).Append("</size>");
            hud.text = sb.ToString();
        }

        string Describe(CharacterDef customer, CookingResult r)
        {
            if (!r.correct) return $"{r.dish.name}: mal armado (confianza {Signed(r.trustDelta)})";
            var parts = new List<string> { r.dish.name + " correcto" };
            var spice = Db.GetSpice(r.spiceId);
            if (spice != null)
            {
                if (r.favoriteSpice) parts.Add($"{spice.name}: ¡su favorita!");
                else if (r.dislikedSpice) parts.Add($"{spice.name}: no le gusta");
                if (r.pairedSpice) parts.Add($"{spice.name} combina con el plato");
            }
            parts.Add($"confianza {Signed(r.trustDelta)}");
            return string.Join(" · ", parts);
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        static ConversationDef FallbackReaction(CharacterDef c, CookingResult r)
        {
            string text = r.quality == DishQuality.Great ? "(Reacción provisional) ¡Esto está buenísimo!"
                : r.quality == DishQuality.Good ? "(Reacción provisional) Gracias, estaba rico."
                : "(Reacción provisional) Mmm... no era lo que esperaba.";
            return new ConversationDef
            {
                id = "fallback_reaction",
                owner = c.id,
                nodes = new[] { new NodeDef { id = "n1", speaker = c.id, text = text } }
            };
        }
    }
}
