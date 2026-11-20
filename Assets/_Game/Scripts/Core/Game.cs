using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastService
{
    public enum GameMode { Menu, Explore, Dialogue, Cooking }

    /// <summary>
    /// Punto de entrada y director de las noches.
    /// Cada noche se juega por momentos (Apertura → Epílogo). En cada momento:
    ///   1) se reproducen las escenas principales / condicionales / finales que cumplan requisitos;
    ///   2) aparecen las escenas opcionales (clientes en la barra) y ambientales (grupo para escuchar);
    ///   3) cuando no quedan, o el jugador aprieta Tab, se pasa al siguiente momento.
    /// </summary>
    public class Game : MonoBehaviour
    {
        class WorldLabel
        {
            public Transform target;
            public Vector3 offset;
            public Text text;
        }

        // Fondo: env_back (pared, ventana, banquetas) detrás, env_front (barra) delante; personajes en el medio.
        const float ArtWidthPx = 1672f, ArtHeightPx = 941f, WorldHeight = 10f;
        static readonly float[] StoolPx = { 316f, 550f, 784f, 1028f, 1274f, 1500f };
        const float CharTopPx = 360f, CharBottomPx = 700f, CharWidthPx = 140f;   // rectángulo provisional
        const float PortraitBottomPx = 630f, PortraitHeightPx = 300f;           // retratos reales
        static readonly Color Dimmed = new Color(0.72f, 0.72f, 0.72f, 1f);
        readonly Dictionary<string, SpriteRenderer> bodiesById = new Dictionary<string, SpriteRenderer>();

        public GameDatabase Db { get; private set; }
        public GameState State { get; private set; }
        public GameMode Mode { get; private set; }

        // UI
        Camera cam;
        RectTransform canvasRect;
        RectTransform labelsRoot;
        DialogueRunner dialogue;
        CookingStation cooking;
        NameEntryScreen nameEntry;
        CardScreen card;
        Text prompt, hud, toast, phaseHint, notebookText;
        GameObject notebook;
        float toastUntil;

        // Mundo
        Transform world;
        readonly List<GameObject> spawned = new List<GameObject>();
        readonly List<WorldLabel> labels = new List<WorldLabel>();
        readonly List<SceneSpot> spots = new List<SceneSpot>();
        int selected;

        // Progreso
        int nightIndex = -1;
        int phase;
        readonly List<SceneDef> pending = new List<SceneDef>();
        readonly HashSet<string> resolvedGroups = new HashSet<string>();
        SceneDef currentScene;
        int modeChangedFrame = -1;

        NightStory Night => Db.Story.nights[nightIndex];

        void Start()
        {
            Db = GameDatabase.Load();
            if (Db == null || Db.Story.nights.Length == 0)
            {
                Debug.LogError("[Game] No se pudieron cargar los datos (Resources/Data). Revisá la consola.");
                enabled = false;
                return;
            }
            State = new GameState();

            SetupCamera();
            EnsureEventSystem();
            BuildUI();
            BuildWorld();
            State.Changed += RefreshHud;

            SetMode(GameMode.Menu);
            nameEntry.Open(playerName =>
            {
                State.PlayerName = playerName;
                StartNight(0);
            });
        }

        // ================= Noches y momentos =================

        void StartNight(int index)
        {
            nightIndex = index;
            resolvedGroups.Clear();
            ClearSpots();
            RefreshHud();
            SetMode(GameMode.Menu);
            card.Open($"Noche {Night.night}", Night.title, () => BeginPhase(0));
        }

        void BeginPhase(int p)
        {
            phase = p;
            pending.Clear();
            ClearSpots();
            if (phase >= GameDatabase.PhaseNames.Length)
            {
                EndNight();
                return;
            }
            RefreshHud();

            var auto = new List<SceneDef>();
            foreach (var s in Night.scenes)
            {
                if (s.phase != phase) continue;
                bool meets = State.Meets(s.requires, s.requiresAny);
                if (!string.IsNullOrEmpty(s.group))
                {
                    if (resolvedGroups.Contains(s.group) || !meets) continue;
                    resolvedGroups.Add(s.group);
                }
                else if (!meets) continue;

                if (s.IsInteractive) pending.Add(s);
                else auto.Add(s);
            }
            PlayAutoScenes(auto, 0);
        }

        void PlayAutoScenes(List<SceneDef> list, int i)
        {
            if (i >= list.Count)
            {
                ShowPendingOrAdvance();
                return;
            }
            PlayScene(list[i], () => PlayAutoScenes(list, i + 1));
        }

        void ShowPendingOrAdvance()
        {
            if (pending.Count == 0)
            {
                BeginPhase(phase + 1);
                return;
            }
            RebuildSpots();
            SetMode(GameMode.Explore);
        }

        public void PlayInteractiveScene(SceneDef scene)
        {
            pending.Remove(scene);
            PlayScene(scene, ShowPendingOrAdvance);
        }

        void SkipPhase()
        {
            pending.Clear();
            BeginPhase(phase + 1);
        }

        void EndNight()
        {
            SetMode(GameMode.Menu);
            bool last = nightIndex + 1 >= Db.Story.nights.Length;
            if (last)
            {
                card.Open("Fin", "Gracias por jugar esta versión de prueba.\n(Clic para volver a empezar)",
                    () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
                return;
            }
            int found = CountClues();
            card.Open($"Fin de la noche {Night.night}", $"Libreta: {found} anotaciones", () => StartNight(nightIndex + 1));
        }

        // ================= Escenas, diálogo y cocina =================

        void PlayScene(SceneDef scene, Action done)
        {
            if (!scene.IsInteractive) ShowParticipants(scene);
            else HighlightOnly(scene);
            currentScene = scene;
            SetMode(GameMode.Dialogue);
            dialogue.Play(scene.conversation, () =>
            {
                currentScene = null;
                State.SetFlag("visto_" + scene.id);
                done?.Invoke();
            });
        }

        void OnOrderRequested(string dishId, Action resume)
        {
            var dish = Db.GetDish(dishId);
            var customer = currentScene != null ? Db.GetCharacter(FirstNonEmpty(currentScene.host, currentScene.participants)) : null;
            if (dish == null || customer == null)
            {
                Debug.LogWarning($"[Game] Pedido inválido: plato '{dishId}' en escena '{currentScene?.id}'");
                resume();
                return;
            }
            SetMode(GameMode.Cooking);
            cooking.Open(dish, customer, Db.Cooking.trust, result =>
            {
                State.AddTrust(customer.id, result.trustDelta);
                State.SetFlag($"plato_{customer.id}_{result.quality.ToString().ToLowerInvariant()}");
                ShowToast(Describe(customer, result));
                SetExpression(customer.id, result.quality == DishQuality.Great ? "happy"
                    : result.quality == DishQuality.Bad ? "uncomfortable" : "neutral");
                SetMode(GameMode.Dialogue);
                // Las líneas "extra de comida" del guion requieren este flag.
                if (result.quality == DishQuality.Great && currentScene != null)
                    State.SetFlag("excelente_" + currentScene.id);
                if (result.quality == DishQuality.Great && currentScene?.onGreat?.nodes != null && currentScene.onGreat.nodes.Length > 0)
                    dialogue.Interject(currentScene.onGreat, resume);
                else
                    resume();
            });
        }

        static string FirstNonEmpty(string a, string[] list)
        {
            if (!string.IsNullOrEmpty(a)) return a;
            return list != null && list.Length > 0 ? list[0] : null;
        }

        // ================= Loop =================

        void Update()
        {
            if (toast != null && toast.text.Length > 0 && Time.unscaledTime > toastUntil) toast.text = "";

            var kb = Keyboard.current;
            bool canNotebook = Mode == GameMode.Explore || Mode == GameMode.Dialogue;
            if (kb != null && kb.lKey.wasPressedThisFrame && canNotebook && nightIndex >= 0) ToggleNotebook();
            if (!canNotebook && notebook.activeSelf) notebook.SetActive(false);

            if (Mode != GameMode.Explore || spots.Count == 0)
            {
                prompt.text = "";
                phaseHint.text = "";
                return;
            }

            phaseHint.text = $"[Tab] Terminar «{GameDatabase.PhaseNames[phase]}» ({pending.Count} pendiente{(pending.Count == 1 ? "" : "s")})";
            if (Time.frameCount == modeChangedFrame) { RefreshSelection(); return; }

            // Mouse: pasar por encima selecciona, clic interactúa.
            var mouse = Mouse.current;
            if (mouse != null && cam != null && !PointerOverUI())
            {
                Vector2 wp = cam.ScreenToWorldPoint(mouse.position.ReadValue());
                for (int i = 0; i < spots.Count; i++)
                    if (spots[i].Contains(wp))
                    {
                        if (mouse.delta.ReadValue().sqrMagnitude > 0.01f || mouse.leftButton.wasPressedThisFrame) selected = i;
                        if (mouse.leftButton.wasPressedThisFrame) { Activate(spots[i]); return; }
                    }
            }

            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame) { SkipPhase(); return; }
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) selected--;
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) selected++;
                selected = Mathf.Clamp(selected, 0, spots.Count - 1);
                if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                {
                    Activate(spots[selected]);
                    return;
                }
            }
            RefreshSelection();
        }

        static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        void Activate(SceneSpot spot) => PlayInteractiveScene(spot.Scene);

        void RefreshSelection()
        {
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, spots.Count - 1));
            for (int i = 0; i < spots.Count; i++) spots[i].SetHighlighted(i == selected);
            prompt.text = spots.Count > 0 ? spots[selected].Prompt : "";
        }

        void LateUpdate()
        {
            if (cam == null) return;
            foreach (var l in labels)
            {
                if (l.target == null) continue;
                Vector2 screen = cam.WorldToScreenPoint(l.target.position + l.offset);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
                l.text.rectTransform.anchoredPosition = local;
            }
        }

        void SetMode(GameMode mode)
        {
            Mode = mode;
            modeChangedFrame = Time.frameCount;
        }

        // ================= Personajes en la barra =================

        static float WorldWidth => WorldHeight * ArtWidthPx / ArtHeightPx;
        static Vector2 PxToWorld(float px, float py) =>
            new Vector2((px / ArtWidthPx - 0.5f) * WorldWidth, (0.5f - py / ArtHeightPx) * WorldHeight);

        void ClearSpots()
        {
            foreach (var go in spawned) if (go != null) Destroy(go);
            spawned.Clear();
            bodiesById.Clear();
            foreach (var l in labels) if (l.text != null) Destroy(l.text.gameObject);
            labels.Clear();
            spots.Clear();
        }

        /// <summary>Sienta en las banquetas a los clientes de las escenas pendientes.
        /// Un grupo ambiental espera a que terminen las escenas de barra de sus mismos personajes.</summary>
        void RebuildSpots()
        {
            ClearSpots();
            var atCounter = new HashSet<string>();
            int stool = 0;
            foreach (var s in pending)
            {
                if (s.IsAmbient || stool >= StoolPx.Length) continue;
                var c = Db.GetCharacter(FirstNonEmpty(s.host, s.participants));
                if (c == null) continue;
                atCounter.Add(c.id);
                var body = SpawnBody(c, stool++);
                spots.Add(new SceneSpot(s, new List<SpriteRenderer> { body }, c.name));
            }

            foreach (var s in pending)
            {
                if (!s.IsAmbient) continue;
                int n = s.participants?.Length ?? 0;
                bool blocked = n == 0 || stool + n > StoolPx.Length;
                if (s.participants != null)
                    foreach (var p in s.participants) if (atCounter.Contains(p)) blocked = true;
                if (blocked) continue;

                var names = new List<string>();
                var bodies = new List<SpriteRenderer>();
                foreach (var id in s.participants)
                {
                    var c = Db.GetCharacter(id);
                    if (c == null) continue;
                    names.Add(c.name);
                    bodies.Add(SpawnBody(c, stool++));
                }
                if (bodies.Count > 0) spots.Add(new SceneSpot(s, bodies, JoinNames(names)));
                break; // un grupo a la vez
            }
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, spots.Count - 1));
            RefreshSelection();
        }

        /// <summary>Escena automática: se sientan solo sus participantes, centrados.</summary>
        void ShowParticipants(SceneDef scene)
        {
            ClearSpots();
            int n = scene.participants?.Length ?? 0;
            int start = Mathf.Max(0, (StoolPx.Length - n) / 2);
            for (int i = 0; i < n && start + i < StoolPx.Length; i++)
            {
                var c = Db.GetCharacter(scene.participants[i]);
                if (c != null) SpawnBody(c, start + i);
            }
        }

        void HighlightOnly(SceneDef scene)
        {
            foreach (var sp in spots) sp.SetHighlighted(sp.Scene == scene);
        }

        static string JoinNames(List<string> names)
        {
            if (names.Count <= 1) return names.Count == 1 ? names[0] : "la barra";
            return string.Join(", ", names.GetRange(0, names.Count - 1)) + " y " + names[names.Count - 1];
        }

        SpriteRenderer SpawnBody(CharacterDef c, int stool)
        {
            SpriteRenderer body;
            float labelHeight;
            var portrait = Portrait(c.id, "neutral");
            if (portrait != null)
            {
                var go = new GameObject(c.name);
                go.transform.SetParent(world, false);
                body = go.AddComponent<SpriteRenderer>();
                body.sprite = portrait;
                body.sortingOrder = 5;
                float h = PortraitHeightPx / ArtHeightPx * WorldHeight;
                float scale = h / portrait.bounds.size.y;
                go.transform.localScale = new Vector3(scale, scale, 1f);
                var bottom = PxToWorld(StoolPx[stool], PortraitBottomPx);
                go.transform.localPosition = new Vector2(bottom.x, bottom.y + h * 0.5f);
                labelHeight = h * 0.5f + 0.1f;
            }
            else
            {
                // Sin retrato: rectángulo de color provisional.
                var top = PxToWorld(StoolPx[stool], CharTopPx);
                var bot = PxToWorld(StoolPx[stool], CharBottomPx);
                float width = CharWidthPx / ArtHeightPx * WorldHeight;
                var size = new Vector2(width, top.y - bot.y);
                body = Shapes.Rect(c.name, world, new Vector2(top.x, (top.y + bot.y) * 0.5f), size,
                    GameDatabase.ParseColor(c.color, Color.gray), 5);
                labelHeight = size.y * 0.5f + 0.15f;
            }
            spawned.Add(body.gameObject);
            bodiesById[c.id] = body;
            AddLabel(body.transform, labelHeight, c.name);
            return body;
        }

        // ---- Retratos y expresiones (Resources/Art/Characters/<id>_<expresión>.png) ----

        readonly Dictionary<string, Sprite> portraitCache = new Dictionary<string, Sprite>();

        Sprite Portrait(string characterId, string expression)
        {
            var key = characterId + "_" + (string.IsNullOrEmpty(expression) ? "neutral" : expression.ToLowerInvariant());
            if (!portraitCache.TryGetValue(key, out var sprite))
            {
                sprite = Resources.Load<Sprite>("Art/Characters/" + key);
                portraitCache[key] = sprite;
            }
            return sprite;
        }

        void SetExpression(string characterId, string expression)
        {
            if (!bodiesById.TryGetValue(characterId, out var body) || body == null) return;
            var sprite = Portrait(characterId, expression);
            if (sprite != null && body.sprite != Shapes.Square) body.sprite = sprite;
        }

        /// <summary>Mientras alguien habla, se ilumina quien habla y se atenúan los demás.</summary>
        void OnLineShown(string speakerId, string expression)
        {
            // La expresión va a quien habla; si habla la protagonista o el narrador, al cliente de la escena.
            if (!string.IsNullOrEmpty(expression))
            {
                var target = !string.IsNullOrEmpty(speakerId) && bodiesById.ContainsKey(speakerId)
                    ? speakerId
                    : currentScene != null ? FirstNonEmpty(currentScene.host, currentScene.participants) : null;
                if (target != null) SetExpression(target, expression);
            }
            bool castSpeaks = !string.IsNullOrEmpty(speakerId) && bodiesById.ContainsKey(speakerId);
            foreach (var kv in bodiesById)
            {
                if (kv.Value == null) continue;
                if (kv.Value.sprite != Shapes.Square)
                    kv.Value.color = !castSpeaks || kv.Key == speakerId ? Color.white : Dimmed;
            }
        }

        void AddLabel(Transform target, float height, string text)
        {
            var t = UIKit.MakeLabel("Nombre", labelsRoot, text, 26, TextAnchor.LowerCenter, Color.white);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.pivot = new Vector2(0.5f, 0f);
            t.rectTransform.sizeDelta = new Vector2(320, 40);
            labels.Add(new WorldLabel { target = target, offset = new Vector3(0, height, 0), text = t });
        }

        // ================= Construcción =================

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
            hud.rectTransform.Stretch(new Vector2(0, 0.6f), new Vector2(0.4f, 1), new Vector2(24, 0), new Vector2(0, -18));

            var controls = UIKit.MakeLabel("Controles", canvasRect,
                "A/D o flechas: elegir cliente  ·  E o clic: interactuar  ·  L: libreta", 22, TextAnchor.UpperRight, new Color(1, 1, 1, 0.5f));
            controls.rectTransform.Stretch(new Vector2(0.45f, 0.9f), new Vector2(1, 1), Vector2.zero, new Vector2(-24, -18));

            phaseHint = UIKit.MakeLabel("Momento", canvasRect, "", 22, TextAnchor.UpperRight, new Color(1, 1, 1, 0.65f));
            phaseHint.rectTransform.Stretch(new Vector2(0.45f, 0.85f), new Vector2(1, 0.92f), Vector2.zero, new Vector2(-24, 0));

            prompt = UIKit.MakeLabel("Prompt", canvasRect, "", 34, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"));
            prompt.rectTransform.Stretch(new Vector2(0.15f, 0.04f), new Vector2(0.85f, 0.14f));

            var view = go.AddComponent<DialogueView>();
            view.Build(canvasRect);
            dialogue = new DialogueRunner(Db, State, view);
            dialogue.OrderRequested += OnOrderRequested;
            dialogue.LineShown += OnLineShown;

            cooking = go.AddComponent<CookingStation>();
            cooking.Build(canvasRect, Db);

            toast = UIKit.MakeLabel("Aviso", canvasRect, "", 30, TextAnchor.MiddleCenter, Color.white);
            toast.rectTransform.Stretch(new Vector2(0.2f, 0.8f), new Vector2(0.8f, 0.88f));
            toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

            var notebookImage = UIKit.MakeSkinnedPanel("Libreta", canvasRect, "paper", new Color(0.96f, 0.93f, 0.85f, 0.98f));
            notebookImage.raycastTarget = false; // no bloquea clics del diálogo
            notebook = notebookImage.gameObject;
            ((RectTransform)notebook.transform).Stretch(new Vector2(0.22f, 0.36f), new Vector2(0.78f, 0.92f));
            notebookText = UIKit.MakeLabel("Texto", notebook.transform, "", 22, TextAnchor.UpperLeft, new Color(0.12f, 0.1f, 0.1f));
            notebookText.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(56, 48), new Vector2(-56, -48));
            notebook.SetActive(false);

            card = go.AddComponent<CardScreen>();
            card.Build(canvasRect);
            nameEntry = go.AddComponent<NameEntryScreen>();
            nameEntry.Build(canvasRect);
        }

        void BuildWorld()
        {
            world = new GameObject("Restaurante").transform;
            var back = Resources.Load<Sprite>("Art/env_back");
            var front = Resources.Load<Sprite>("Art/env_front");
            if (back == null)
            {
                Debug.LogWarning("[Game] No encontré Resources/Art/env_back (¿se importó como Sprite?). Uso fondo provisional.");
                Shapes.Rect("Fondo", world, Vector2.zero, new Vector2(WorldWidth, WorldHeight), UIKit.Hex("#231E33"), 0);
                Shapes.Rect("Barra", world, new Vector2(0, -3.3f), new Vector2(WorldWidth, 3.4f), UIKit.Hex("#8A5A3B"), 10);
                return;
            }
            AddArt("Fondo", back, 0);
            if (front != null) AddArt("Barra", front, 10);
        }

        void AddArt(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(world, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            float scale = WorldHeight / sprite.bounds.size.y;
            go.transform.localScale = new Vector3(scale, scale, 1f);
        }

        // ================= HUD / libreta =================

        void RefreshHud()
        {
            if (nightIndex < 0) { hud.text = ""; return; }
            var sb = new StringBuilder();
            sb.Append("<b>Noche ").Append(Night.night).Append(" · ").Append(Night.title).Append("</b>\n");
            if (phase < GameDatabase.PhaseNames.Length) sb.Append(GameDatabase.PhaseNames[phase]).Append('\n');
            sb.Append("\nLibreta [L]: ").Append(CountClues()).Append(" anotaciones\n");
            sb.Append("\n<size=18>CONFIANZA (para pruebas)\n");
            foreach (var c in Db.Characters)
                if (!string.IsNullOrEmpty(c.favoriteSpice))
                    sb.Append(c.name).Append(": ").Append(State.GetTrust(c.id)).Append("   ");
            sb.Append("</size>");
            hud.text = sb.ToString();
            if (notebook.activeSelf) RefreshNotebook();
        }

        int CountClues()
        {
            int n = 0;
            foreach (var c in Db.Story.clues) if (State.HasFlag(c.id)) n++;
            return n;
        }

        void ToggleNotebook()
        {
            notebook.SetActive(!notebook.activeSelf);
            if (notebook.activeSelf) RefreshNotebook();
        }

        void RefreshNotebook()
        {
            var sb = new StringBuilder("<b>LIBRETA</b>   <size=18>(L para cerrar)</size>\n\n");
            bool any = false;
            foreach (var c in Db.Story.clues)
            {
                if (!State.HasFlag(c.id)) continue;
                any = true;
                if (c.kind == "deduccion") sb.Append("<color=#8E2C2C><b>⇒ ").Append(c.text).Append("</b></color>\n");
                else sb.Append("• ").Append(c.text).Append('\n');
            }
            if (!any) sb.Append("<i>Todavía no anotaste nada.</i>");
            notebookText.text = sb.ToString();
        }

        void ShowToast(string text)
        {
            toast.text = text;
            toastUntil = Time.unscaledTime + 4f;
        }

        string Describe(CharacterDef customer, CookingResult r)
        {
            if (!r.correct) return $"{customer.name}: «{r.dish.name}» no salió bien.";
            var parts = new List<string>();
            var spice = Db.GetSpice(r.spiceId);
            if (r.quality == DishQuality.Great) parts.Add($"A {customer.name} le encantó");
            else if (r.quality == DishQuality.Bad) parts.Add($"A {customer.name} no le gustó");
            else parts.Add($"{customer.name} quedó conforme");
            if (spice != null && r.dislikedSpice) parts.Add($"no soporta el {spice.name.ToLowerInvariant()}");
            if (r.favoriteSpice && spice == null) parts.Add("lo prefiere sin especias");
            parts.Add($"confianza {(r.trustDelta > 0 ? "+" : "")}{r.trustDelta}");
            return string.Join(" · ", parts);
        }
    }
}
