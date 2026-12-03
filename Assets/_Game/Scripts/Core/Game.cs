using System;
using System.Collections;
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
    /// Punto de entrada y director de las noches (guion V6, lineal por eventos).
    /// Cada noche es una lista de líneas en orden global; cada línea tiene un evento (ver Tools/convertir_guion.py):
    /// entradas y salidas con fundido, saludo, pedido, condimento, COCINANDO…, servir, reacción según condimento,
    /// pistas/deducciones al tablero de Anotaciones, elección de apoyo y ramas (A/B, tablero, finales).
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
        const float DishCenterYPx = 610f, DishSizePx = 130f;
        const float ShadowTopPx = 586f; // borde de atrás de la barra: ahí empieza la sombra de cada personaje
        static Color Dimmed { get { float k = Mathf.Clamp01(Tuning.Get.dimmedBrightness); return new Color(k, k, k, 1f); } }
        string spotlightId; // personaje con quien se está hablando (queda iluminado también cuando responde el protagonista)

        // Ritmo: la barra queda un momento como está antes de que entre alguien (acá irá la campanita),
        // el retrato aparece/desaparece con un fundido y hay un respiro después de cada salida.
        // Tiempos ajustables a mano en Resources/Data/tuning.json.
        static float ArrivalPause => Tuning.Get.pauseBeforeCustomerEnters;
        static float FadeTime => Mathf.Max(0.01f, Tuning.Get.characterFadeSeconds);
        static float AfterLeavePause => Tuning.Get.pauseAfterCustomerLeaves;
        static float ShortCookTime => Tuning.Get.shortCookSeconds;
        static readonly int[] SeatPreference = { 2, 3, 1, 4, 0, 5 };

        public GameDatabase Db { get; private set; }
        public GameState State { get; private set; }
        public GameMode Mode { get; private set; }

        // UI
        Camera cam;
        RectTransform canvasRect;
        RectTransform labelsRoot;
        DialogueRunner dialogue;
        DialogueView dialogueView;
        CookingStation cooking;
        NameEntryScreen nameEntry;
        CardScreen card;
        EndingCrawl crawl;
        CorkBoard board;
        SettingsScreen settings;
        Button settingsButton, notebookButton;
        Image notebookOutline; // contorno amarillo del cuaderno al pasar el mouse
        RectTransform topBar;
        // Nombres: visibles durante la primera visita de cada personaje; después, solo al pasar el mouse.
        readonly HashSet<string> namesAlways = new HashSet<string>();
        readonly Dictionary<string, SpriteRenderer> shadowsById = new Dictionary<string, SpriteRenderer>();
        readonly HashSet<string> leaving = new HashSet<string>();
        readonly Dictionary<string, SpriteRenderer[]> outlines = new Dictionary<string, SpriteRenderer[]>();
        string hovered;
        Sound sound;
        string voiceId = "";
        Text hud, controlsLabel, toast, cookingBadge;
        float toastUntil;
        // Cartel de recompensa: más grande, cálido y en cursiva, con fundido.
        CanvasGroup rewardGroup;
        Coroutine rewardRoutine;
        // Última expresión mostrada de cada personaje (al dejar de hablar vuelve a neutral, salvo happy).
        readonly Dictionary<string, string> currentExpression = new Dictionary<string, string>();

        // Mundo
        Transform world;
        readonly Dictionary<string, SpriteRenderer> bodiesById = new Dictionary<string, SpriteRenderer>();
        readonly Dictionary<string, WorldLabel> labelsById = new Dictionary<string, WorldLabel>();
        readonly Dictionary<string, int> seats = new Dictionary<string, int>();
        readonly Dictionary<string, GameObject> dishesById = new Dictionary<string, GameObject>();

        // Progreso
        int nightIndex = -1;
        int lineIndex = -1;
        string moment = "";
        readonly Dictionary<string, string> chosenSpice = new Dictionary<string, string>(); // cliente -> condimento
        string lastCustomer;
        bool cookingInBackground;

        NightStory Night => Db.Story.nights[nightIndex];

        void Start()
        {
            Tuning.Reload(); // relee tuning.json en cada Play
            Db = GameDatabase.Load();
            if (Db == null || Db.Story.nights.Length == 0 || Db.Story.nights[0].lines == null)
            {
                Debug.LogError("[Game] No se pudieron cargar los datos (Resources/Data/story.json V6). Revisá la consola.");
                enabled = false;
                return;
            }
            State = new GameState();

            SetupCamera();
            EnsureEventSystem();
            sound = Sound.Create(gameObject);
            BuildUI();
            BuildWorld();
            State.Changed += RefreshHud;
            Settings.Changed += ApplyDevInfo;
            ApplyDevInfo();

            SetMode(GameMode.Menu);
            sound.PlayNightMusic(1); // el tema de la noche 1 ya suena en la pantalla de inicio y sigue sin cortarse
            OpenMenu();
        }

        /// <summary>Menú: nueva partida (nombre) o Continuar desde el comienzo de la noche guardada.</summary>
        void OpenMenu()
        {
            Action continueGame = null;
            string continueLabel = null;
            if (SaveGame.Load(out int savedNight, out string savedName, out string[] savedFlags) && savedNight < Db.Story.nights.Length)
            {
                continueLabel = Loc.T($"Continuar (noche {Db.Story.nights[savedNight].night})", $"Continue (night {Db.Story.nights[savedNight].night})");
                continueGame = () =>
                {
                    State.PlayerName = savedName;
                    State.LoadFlags(savedFlags);
                    StartNight(savedNight);
                };
            }
            nameEntry.Open(playerName =>
            {
                State.PlayerName = playerName;
                State.LoadFlags(null);
                StartNight(0);
            }, continueGame, continueLabel);
        }

        static void ReloadToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void OnDestroy()
        {
            Settings.Changed -= ApplyDevInfo;
            Time.timeScale = 1f;
        }

        // ================= Noches =================

        void StartNight(int index)
        {
            nightIndex = index;
            lineIndex = -1;
            moment = "";
            chosenSpice.Clear();
            lastCustomer = null;
            cookingInBackground = false;
            ClearBar();
            SetCookingBadge(false);
            sound.StopCooking(false);
            sound.PlayNightMusic(Night.night);
            playedExtras.Clear();
            RefreshHud();
            SetMode(GameMode.Menu);
            // Guardado: al empezar cada noche (Continuar retoma desde acá).
            SaveGame.Save(nightIndex, State.PlayerName, State.Flags);
            var news = Db.GetNews(Night.night);
            string edition = $"{Loc.T("Noche", "Night")} {Night.night} · {Night.title}";
            if (news != null)
            {
                sound.Newspaper();
                card.OpenNews(Db.News.paper, edition, news, Resources.Load<Sprite>("Art/News/news_" + Night.night),
                    Resources.Load<Sprite>("Art/Screens/night_card"), NextLine);
            }
            else
                card.Open($"{Loc.T("Noche", "Night")} {Night.night}", Night.title, NextLine, Resources.Load<Sprite>("Art/Screens/night_card"));
        }

        void EndNight()
        {
            SetMode(GameMode.Menu);
            SetCookingBadge(false);
            sound.StopCooking(false);
            cookingInBackground = false;
            dialogueView.ListenMode = false;
            ClearBar();
            bool last = nightIndex + 1 >= Db.Story.nights.Length;
            if (last)
            {
                string ending = Ending().ToLowerInvariant();
                string endingName = ending == "c" ? Loc.T("Comprensión casi completa", "Almost complete understanding")
                    : ending == "b" ? Loc.T("Comprensión parcial", "Partial understanding") : Loc.T("Comprensión limitada", "Limited understanding");
                SaveGame.Delete(); // partida terminada: el menú ya no ofrece Continuar
                // Primero el texto que sube (Data/endings.json) y después el cartel de fin.
                var endingDef = Db.GetEnding(ending.ToUpperInvariant());
                if (endingDef != null && !string.IsNullOrWhiteSpace(endingDef.text))
                {
                    crawl.Play(endingDef.title, endingDef.text, Resources.Load<Sprite>("Art/Screens/ending_" + ending),
                        () => ShowEndCard(ending, endingName));
                    return;
                }
                ShowEndCard(ending, endingName);
                return;
            }
            // Se guarda la noche siguiente: si vuelve al menú, Continuar arranca desde ahí.
            SaveGame.Save(nightIndex + 1, State.PlayerName, State.Flags);
            card.OpenWithButtons(Loc.T($"Fin de la noche {Night.night}", $"End of night {Night.night}"),
                Loc.T($"Anotaciones: {CountFound("pista")} pistas · {CountFound("deduccion")} deducciones",
                      $"Notes: {CountFound("pista")} clues · {CountFound("deduccion")} deductions"),
                Resources.Load<Sprite>("Art/Screens/night_card"),
                new[] { Loc.T("Siguiente noche", "Next night"), Loc.T("Volver al menú", "Back to menu") },
                new Action[] { () => StartNight(nightIndex + 1), ReloadToMenu });
        }

        void ShowEndCard(string ending, string endingName)
        {
            card.OpenWithButtons(Loc.T("Fin", "The End"), endingName + Loc.T("\n\nGracias por jugar esta versión de prueba.",
                "\n\nThanks for playing this test version."),
                Resources.Load<Sprite>("Art/Screens/ending_" + ending),
                new[] { Loc.T("Volver al menú", "Back to menu") }, new Action[] { ReloadToMenu });
        }

        /// <summary>Final según el tablero: C = D02+D03+D04+D05; B = D01+D03; si no, A.</summary>
        string Ending()
        {
            if (State.HasFlag("D02") && State.HasFlag("D03") && State.HasFlag("D04") && State.HasFlag("D05")) return "C";
            if (State.HasFlag("D01") && State.HasFlag("D03")) return "B";
            return "A";
        }

        bool BranchActive(string branch)
        {
            if (string.IsNullOrEmpty(branch) || branch == "TODAS") return true;
            switch (branch)
            {
                case "A":
                case "B": return State.HasFlag($"side{Night.night}_{branch}");
                case "TABLERO_D05": return State.HasFlag("D05");
                case "TABLERO_NO_D05": return !State.HasFlag("D05");
                case "FINAL_A": return Ending() == "A";
                case "FINAL_B": return Ending() == "B";
                case "FINAL_C": return Ending() == "C";
                case "NO_FINAL_C": return Ending() != "C";   // V7: Reina solo confiesa con el final C
            }
            Debug.LogWarning($"[Game] Rama desconocida '{branch}': se reproduce igual.");
            return true;
        }

        void NextLine()
        {
            var lines = Night.lines;
            while (++lineIndex < lines.Length)
            {
                var line = lines[lineIndex];
                if (!BranchActive(line.branch)) continue;
                if (!string.IsNullOrEmpty(line.moment) && line.moment != moment)
                {
                    moment = line.moment;
                    RefreshHud();
                }
                RunWithExtras(line, () => Execute(line, () => SyncPresence(line, NextLine)));
                return;
            }
            EndNight();
        }

        // ================= Líneas agregadas (Data/extra_lines.json) =================

        readonly HashSet<string> playedExtras = new HashSet<string>();

        /// <summary>Dice las líneas agregadas "before" de esta línea, la ejecuta y después las "after".</summary>
        void RunWithExtras(LineDef line, Action run)
        {
            var before = ExtrasFor(line.id, true);
            var after = ExtrasFor(line.id, false);
            if (before.Count == 0 && after.Count == 0) { run(); return; }
            PlayExtras(before, 0, () =>
            {
                if (after.Count == 0) { run(); return; }
                // "after": se intercalan antes de pasar a la línea siguiente del guion.
                var original = line;
                Execute(original, () => PlayExtras(after, 0, () => SyncPresence(original, NextLine)));
            });
        }

        List<ExtraLineDef> ExtrasFor(string id, bool before)
        {
            var list = new List<ExtraLineDef>();
            foreach (var e in Db.ExtraLines)
            {
                if (e == null || string.IsNullOrEmpty(e.text)) continue;
                string target = before ? e.before : e.after;
                if (target != id) continue;
                string key = (before ? "b:" : "a:") + id + ":" + e.text.GetHashCode();
                if (playedExtras.Contains(key)) continue;
                // Solo si el que habla está en la barra (o es el protagonista / narrador).
                if (Db.GetCharacter(e.speaker ?? "") != null && !bodiesById.ContainsKey(e.speaker)) continue;
                playedExtras.Add(key);
                list.Add(e);
            }
            return list;
        }

        void PlayExtras(List<ExtraLineDef> list, int i, Action done)
        {
            if (i >= list.Count) { done(); return; }
            var e = list[i];
            SetMode(GameMode.Dialogue);
            dialogueView.ListenMode = false;
            Say(e.speaker ?? "", e.text, e.expression ?? "", () => PlayExtras(list, i + 1, done));
        }

        // ================= Eventos =================

        void Execute(LineDef line, Action done)
        {
            switch (line.ev)
            {
                case "ENTRADA":
                    StartCoroutine(Enter(line.actor, () => ShowLine(line, done)));
                    return;

                case "SALIDA":
                    ShowLine(line, () => StartCoroutine(Leave(line.actor, done)));
                    return;

                case "COCINA_ELEGIR":
                    OpenCooking(line, done);
                    return;

                case "COCINA_ESPERA":
                    if (line.flow == "COOK_WAIT_START")
                    {
                        // La charla de fondo (COCINA_FONDO) sigue sola bajo el cartel hasta COCINA_FIN.
                        cookingInBackground = true;
                        SetCookingBadge(true);
                        sound.StartCooking();
                        done();
                    }
                    else StartCoroutine(ShortCook(done));
                    return;

                case "COCINA_FIN":
                    cookingInBackground = false;
                    SetCookingBadge(false);
                    sound.StopCooking(true); // campanita de "listo"
                    ShowLine(line, done);
                    return;

                case "COCINA_SERVIR":
                    PlaceDish(line.actor);   // acá irá el sonido del plato
                    ShowLine(line, done);
                    return;

                case "REACCION":
                    if (!ReactionMatches(line)) { done(); return; }
                    ShowLine(line, done);
                    return;

                case "PISTA_UNLOCK":
                case "TABLERO_UNLOCK":
                    if (!string.IsNullOrEmpty(line.clue) && !State.HasFlag(line.clue))
                    {
                        State.SetFlag(line.clue);
                        if (line.ev == "TABLERO_UNLOCK")
                            ShowBanner(Loc.T("Un aviso de recompensa apareció en el corcho…", "A reward notice appeared on the board…"),
                                Loc.T("Revisá tus Anotaciones", "Check your Notes"), true);
                        else
                            ShowBanner(Loc.T("Anotaste algo nuevo en el corcho…", "You noted something new on the board…"),
                                ClueText(line.clue), true);
                    }
                    ShowLine(line, done);
                    return;

                case "PISTA_UPDATE":
                    State.SetFlag(line.clue); // no duplica: si ya estaba, solo se actualiza el contexto
                    ShowBanner(Loc.T("Una pista tomó otro sentido…", "A clue took on a new meaning…"), ClueText(line.clue), true);
                    ShowLine(line, done);
                    return;

                case "DEDUCCION":
                    AskDeduction(line, done);
                    return;

                case "ELECCION":
                    AskSide(line, done);
                    return;

                default:
                    ShowLine(line, done);
                    return;
            }
        }

        void ShowLine(LineDef line, Action done)
        {
            if (string.IsNullOrEmpty(line.text)) { done(); return; }
            SetMode(GameMode.Dialogue);
            dialogueView.ListenMode = cookingInBackground && line.ev == "COCINA_FONDO";
            Say(line.speaker, line.text, line.expression, done);
        }

        void Say(string speaker, string text, string expression, Action done)
        {
            var conv = new ConversationDef
            {
                id = "linea",
                owner = speaker,
                nodes = new[] { new NodeDef { id = "l", speaker = speaker, text = text, expression = expression, next = "" } }
            };
            dialogue.Play(conv, done);
        }

        IEnumerator ShortCook(Action done)
        {
            SetMode(GameMode.Menu);
            SetCookingBadge(true);
            sound.StartCooking();
            yield return new WaitForSeconds(ShortCookTime);
            SetCookingBadge(false);
            sound.StopCooking(true);
            done();
        }

        void OpenCooking(LineDef line, Action done)
        {
            var dish = Db.GetDish(line.dish);
            var customer = Db.GetCharacter(line.actor);
            if (dish == null)
            {
                Debug.LogWarning($"[Game] {line.id}: plato desconocido '{line.dish}'");
                done();
                return;
            }
            StartCoroutine(OpenCookingAfterPause(dish, line, customer, done));
        }

        IEnumerator OpenCookingAfterPause(DishDef dish, LineDef line, CharacterDef customer, Action done)
        {
            // Un respiro para que la ventana de cocina no aparezca de golpe después del diálogo.
            SetMode(GameMode.Menu);
            yield return new WaitForSeconds(Tuning.Get.pauseBeforeCookingWindow);
            SetMode(GameMode.Cooking);
            cooking.Open(dish, line.dishName, customer, spice =>
            {
                SetMode(GameMode.Menu);
                lastCustomer = line.actor;
                if (!string.IsNullOrEmpty(line.actor))
                {
                    chosenSpice[line.actor] = spice;
                    State.SetFlag($"probado_{line.actor}_{spice}");
                }
                done();
            });
        }

        /// <summary>IF_SPICE_X: solo si se eligió X. ELSE_SPICE_X: solo si no. Acertar el favorito registra el coleccionable.</summary>
        bool ReactionMatches(LineDef line)
        {
            string flow = line.flow ?? "";
            bool isIf = flow.StartsWith("IF_SPICE_"), isElse = flow.StartsWith("ELSE_SPICE_");
            if (!isIf && !isElse) return true;
            string target = flow.Substring(isIf ? 9 : 11).ToLowerInvariant();
            string who = Db.GetCharacter(line.speaker) != null ? line.speaker : lastCustomer;
            chosenSpice.TryGetValue(who ?? "", out var spice);
            bool hit = spice == target;
            if (isIf && hit)
            {
                string flag = $"gusto_{who}_{target}";
                if (!State.HasFlag(flag))
                {
                    State.SetFlag(flag);
                    var c = Db.GetCharacter(who);
                    var sp = Db.GetSpice(target);
                    ShowBanner(Loc.T("Descubriste un gusto…", "You discovered a favorite…"),
                        $"{(c != null ? c.name : who)} · {(sp != null ? sp.name : target)}", false);
                }
            }
            return isIf ? hit : !hit;
        }

        /// <summary>Pregunta corta del tablero (aprobada). Correcta: se anota la deducción. Incorrecta: no.</summary>
        void AskDeduction(LineDef line, Action done)
        {
            var clue = Db.GetClue(line.clue);
            if (clue != null && clue.requires != null && !State.Meets(clue.requires, null)) { done(); return; }
            var q = Db.GetQuestion(line.clue);
            if (q == null || q.options == null || q.options.Length == 0)
            {
                GrantDeduction(line, done);
                return;
            }
            var choices = new ChoiceDef[q.options.Length];
            for (int i = 0; i < choices.Length; i++)
                choices[i] = new ChoiceDef { text = q.options[i], next = "", setFlag = i == q.correct ? "ok_" + q.id : "" };
            SetMode(GameMode.Dialogue);
            dialogueView.ListenMode = false;
            var conv = new ConversationDef
            {
                id = "pregunta_" + q.id,
                owner = "system",
                nodes = new[] { new NodeDef { id = "q", speaker = "system", text = q.text, choices = choices, next = "" } }
            };
            dialogue.Play(conv, () =>
            {
                if (State.HasFlag("ok_" + q.id)) GrantDeduction(line, done);
                else Say("", Db.Story.wrongAnswer, "", done);
            });
        }

        void GrantDeduction(LineDef line, Action done)
        {
            if (!State.HasFlag(line.clue))
            {
                State.SetFlag(line.clue);
                ShowBanner(Loc.T("Una idea toma forma en el corcho…", "An idea takes shape on the board…"), ClueText(line.clue), true);
            }
            ShowLine(line, done);
        }

        /// <summary>Apoyo de la noche: [A] / [B]. Habilita la rama A o B (charla privada) solo esta noche.</summary>
        void AskSide(LineDef line, Action done)
        {
            if (line.choices == null || line.choices.Length < 2) { done(); return; }
            int n = Night.night;
            var choices = new[]
            {
                new ChoiceDef { text = line.choices[0], next = "", setFlag = $"side{n}_A" },
                new ChoiceDef { text = line.choices[1], next = "", setFlag = $"side{n}_B" }
            };
            SetMode(GameMode.Dialogue);
            dialogueView.ListenMode = false;
            var conv = new ConversationDef
            {
                id = "eleccion_" + n,
                owner = "player",
                nodes = new[] { new NodeDef { id = "e", speaker = "player", text = "", choices = choices, next = "" } }
            };
            dialogue.Play(conv, done);
        }

        // ================= Barra: entradas, salidas, platos =================

        IEnumerator Enter(string id, Action done)
        {
            var c = Db.GetCharacter(id);
            if (c == null || bodiesById.ContainsKey(id)) { done(); yield break; }
            SetMode(GameMode.Menu);
            sound.Door(true); // se abre la puerta (campanita) y el cliente entra mientras suena
            yield return new WaitForSeconds(ArrivalPause);
            int stool = SeatFor(id);
            if (stool < 0) { done(); yield break; }
            var body = SpawnBody(c, stool);
            yield return Fade(body, 0f, 1f);
            done();
        }

        IEnumerator Leave(string id, Action done)
        {
            if (string.IsNullOrEmpty(id) || !bodiesById.TryGetValue(id, out var body)) { done(); yield break; }
            SetMode(GameMode.Menu);
            sound.Door(false); // al irse, el que importa es el cierre
            leaving.Add(id);
            if (labelsById.TryGetValue(id, out var label) && label.text != null) label.text.gameObject.SetActive(false);
            yield return Fade(body, 1f, 0f);
            RemoveCharacter(id);
            yield return new WaitForSeconds(AfterLeavePause);
            done();
        }

        IEnumerator Fade(SpriteRenderer body, float from, float to)
        {
            if (body == null) yield break;
            var baseColor = body.color;
            for (float t = 0; t < FadeTime; t += Time.deltaTime)
            {
                if (body == null) yield break;
                baseColor.a = Mathf.Lerp(from, to, t / FadeTime);
                body.color = baseColor;
                yield return null;
            }
            if (body != null) { baseColor.a = to; body.color = baseColor; }
        }

        /// <summary>Red de seguridad: si la columna "Personajes presentes" no coincide con la barra, se corrige.</summary>
        void SyncPresence(LineDef line, Action done)
        {
            var target = PresenceFor(line);
            if (target == null) { done(); return; }
            var missing = new List<string>();
            var extra = new List<string>();
            foreach (var id in target) if (!bodiesById.ContainsKey(id) && Db.GetCharacter(id) != null) missing.Add(id);
            foreach (var id in bodiesById.Keys) if (Array.IndexOf(target, id) < 0) extra.Add(id);
            if (missing.Count == 0 && extra.Count == 0) { done(); return; }
            Debug.LogWarning($"[Game] {line.id}: la barra no coincide con 'Personajes presentes' (faltan {string.Join(",", missing)}; sobran {string.Join(",", extra)}).");
            foreach (var id in extra) RemoveCharacter(id);
            foreach (var id in missing)
            {
                int stool = SeatFor(id);
                if (stool >= 0) SpawnBody(Db.GetCharacter(id), stool);
            }
            done();
        }

        string[] PresenceFor(LineDef line)
        {
            if (line.presence == null) return null;
            foreach (var p in line.presence)
                if (string.IsNullOrEmpty(p.branch) || BranchActive(p.branch)) return p.ids ?? Array.Empty<string>();
            return null;
        }

        int SeatFor(string id)
        {
            if (seats.TryGetValue(id, out var s)) return s;
            // Cada cliente elige una banqueta libre al azar (no siempre la del medio).
            var free = new List<int>();
            foreach (var candidate in SeatPreference) if (!seats.ContainsValue(candidate)) free.Add(candidate);
            if (free.Count == 0) return -1;
            int pick = free[UnityEngine.Random.Range(0, free.Count)];
            seats[id] = pick;
            return pick;
        }

        /// <summary>El plato servido queda en la barra frente al cliente hasta que se va.</summary>
        void PlaceDish(string id)
        {
            if (string.IsNullOrEmpty(id) || !seats.TryGetValue(id, out var seat)) return;
            var lines = Night.lines;
            string dishId = null;
            for (int i = lineIndex; i >= 0; i--)
                if (lines[i].ev == "COCINA_ELEGIR" && lines[i].actor == id) { dishId = lines[i].dish; break; }
            if (string.IsNullOrEmpty(dishId)) return;
            if (dishesById.TryGetValue(id, out var old) && old != null) Destroy(old);
            var sr = SpawnDish(dishId, StoolPx[seat]);
            if (sr != null) dishesById[id] = sr.gameObject;
        }

        // Caldos: llevan vapor animado encima (Art/Effects/steam_0..N).
        static readonly HashSet<string> SteamDishes = new HashSet<string> { "arroz_caldo", "caldo_huevo", "sopa_verduras" };
        Sprite[] steamFrames;

        void AddSteam(Transform dish, float dishScale, float dishHeight, float dishWidth)
        {
            if (steamFrames == null)
            {
                var list = new List<Sprite>();
                for (int i = 0; i < 64; i++)
                {
                    var s = Resources.Load<Sprite>("Art/Effects/steam_" + i);
                    if (s == null) break;
                    list.Add(s);
                }
                steamFrames = list.ToArray();
            }
            if (steamFrames.Length == 0) return;
            var go = new GameObject("Vapor");
            go.transform.SetParent(dish, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = steamFrames[0];
            sr.sortingOrder = 13;
            sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Tuning.Get.steamAlpha));
            // Ancho del vapor: un poco más de la mitad del bol; se apoya sobre el borde de arriba.
            float worldScale = dishWidth * 0.55f / steamFrames[0].bounds.size.x;
            go.transform.localScale = Vector3.one * (worldScale / dishScale);
            float steamHeight = steamFrames[0].bounds.size.y * worldScale;
            go.transform.localPosition = new Vector3(0f, (dishHeight * 0.3f + steamHeight * 0.5f) / dishScale, 0f);
            var loop = go.AddComponent<SpriteLoop>();
            loop.frames = steamFrames;
            loop.fps = Tuning.Get.steamFps;
        }

        SpriteRenderer SpawnDish(string dishId, float xPx)
        {
            // En la barra va el plato de frente (Art/DishesServed); la vista de arriba (Art/Dishes) queda para cocinar.
            var sprite = Resources.Load<Sprite>("Art/DishesServed/" + dishId);
            bool front = sprite != null;
            if (!front) sprite = Resources.Load<Sprite>("Art/Dishes/" + dishId);
            if (sprite == null) return null;
            var go = new GameObject("Plato_" + dishId);
            go.transform.SetParent(world, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 12; // delante de la barra y de las sombras
            if (front)
            {
                // Ancho fijo y apoyado sobre la barra (el dibujo viene recortado: su borde de abajo es la base del bol).
                float width = Tuning.Get.dishWidthPx / ArtHeightPx * WorldHeight;
                float scale = width / sprite.bounds.size.x;
                go.transform.localScale = new Vector3(scale, scale, 1f);
                var bottom = PxToWorld(xPx, Tuning.Get.dishBottomPx);
                go.transform.localPosition = new Vector2(bottom.x, bottom.y + sprite.bounds.size.y * scale * 0.5f);
                if (SteamDishes.Contains(dishId)) AddSteam(go.transform, scale, sprite.bounds.size.y * scale, width);
            }
            else
            {
                float size = DishSizePx / ArtHeightPx * WorldHeight;
                float scale = size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                go.transform.localScale = new Vector3(scale, scale, 1f);
                go.transform.localPosition = PxToWorld(xPx, DishCenterYPx);
            }
            // El plato queda dentro de la sombra del cliente (la luz viene de atrás): algo más oscuro.
            float k = Mathf.Clamp01(Tuning.Get.dishBrightness);
            sr.color = new Color(k, k * 0.95f, k * 0.9f, 1f);
            return sr;
        }

        void RemoveCharacter(string id)
        {
            if (bodiesById.TryGetValue(id, out var body) && body != null) Destroy(body.gameObject);
            bodiesById.Remove(id);
            if (labelsById.TryGetValue(id, out var label) && label.text != null) Destroy(label.text.gameObject);
            labelsById.Remove(id);
            if (dishesById.TryGetValue(id, out var dish) && dish != null) Destroy(dish);
            dishesById.Remove(id);
            if (shadowsById.TryGetValue(id, out var shadow) && shadow != null) Destroy(shadow.gameObject);
            shadowsById.Remove(id);
            seats.Remove(id);
            outlines.Remove(id);
            namesAlways.Remove(id);
            leaving.Remove(id);
            if (hovered == id) hovered = null;
        }

        void ClearBar()
        {
            foreach (var id in new List<string>(bodiesById.Keys)) RemoveCharacter(id);
            foreach (var d in dishesById.Values) if (d != null) Destroy(d);
            dishesById.Clear();
            seats.Clear();
        }

        void SetCookingBadge(bool on)
        {
            if (cookingBadge != null) cookingBadge.gameObject.SetActive(on);
        }

        // ================= Loop =================

        void Update()
        {
            if (toast != null && toast.text.Length > 0 && Time.unscaledTime > toastUntil) toast.text = "";
            if (cookingBadge != null && cookingBadge.gameObject.activeSelf)
                cookingBadge.color = new Color(0.95f, 0.76f, 0.31f, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)));

            var kb = Keyboard.current;
            UpdateSettingsButton();
            // Esc: ajustes (si no se acaba de cerrar el corcho o los ajustes con esa misma tecla).
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !settings.IsOpen && !board.IsOpen
                && settings.ClosedFrame != Time.frameCount && board.ClosedFrame != Time.frameCount)
                settings.Open();
            if (nightIndex >= 0 && !settings.IsOpen) UpdateHover();
            if (kb == null || nightIndex < 0 || settings.IsOpen) return;
            // El corcho se puede abrir siempre durante la noche, también mientras se cocina.
            bool canBoard = !card.IsOpen && !crawl.IsOpen;
            if (kb.lKey.wasPressedThisFrame && canBoard && !board.IsOpen && board.ClosedFrame != Time.frameCount) board.Open();
            if (!canBoard && board.IsOpen) board.Close();

            // Atajo de prueba (Editor / build de desarrollo): F5 salta a la noche siguiente.
            if (Debug.isDebugBuild && kb.f5Key.wasPressedThisFrame && !card.IsOpen && Mode != GameMode.Cooking)
            {
                StopAllCoroutines();
                rewardRoutine = null;
                if (rewardGroup != null) rewardGroup.gameObject.SetActive(false);
                dialogue.Abort();
                lineIndex = Night.lines.Length;
                EndNight();
            }
        }

        void LateUpdate()
        {
            // La sombra aparece y se va junto con el personaje.
            foreach (var kv in shadowsById)
            {
                if (kv.Value == null) continue;
                float a = bodiesById.TryGetValue(kv.Key, out var b) && b != null ? b.color.a : 0f;
                kv.Value.color = new Color(1f, 1f, 1f, a * Tuning.Get.characterShadowAlpha);
            }
            if (cam == null) return;
            foreach (var l in labelsById.Values)
            {
                if (l.target == null) continue;
                string id = null;
                foreach (var kv in labelsById) if (kv.Value == l) { id = kv.Key; break; }
                bool visible = id != null && !leaving.Contains(id) && (namesAlways.Contains(id) || id == hovered);
                if (l.text.gameObject.activeSelf != visible) l.text.gameObject.SetActive(visible);
                if (!visible) continue;
                Vector2 screen = cam.WorldToScreenPoint(l.target.position + l.offset);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
                l.text.rectTransform.anchoredPosition = local;
            }
        }

        void SetMode(GameMode mode)
        {
            Mode = mode;
        }

        // ================= Personajes en la barra =================

        static float WorldWidth => WorldHeight * ArtWidthPx / ArtHeightPx;
        static Vector2 PxToWorld(float px, float py) =>
            new Vector2((px / ArtWidthPx - 0.5f) * WorldWidth, (0.5f - py / ArtHeightPx) * WorldHeight);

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
            bodiesById[c.id] = body;
            // Si entra mientras otro personaje tiene la palabra, entra ya apagado.
            if (spotlightId != null && spotlightId != c.id && bodiesById.ContainsKey(spotlightId) && body.sprite != Shapes.Square)
            {
                var dim = Dimmed; dim.a = body.color.a; body.color = dim;
            }
            SpawnShadow(c.id, stool);
            AddLabel(c.id, body.transform, labelHeight, c.name);
            if (portrait != null) outlines[c.id] = MakeOutline(body);
            // Nombre fijo solo la primera vez que aparece cada personaje en la noche 1; después, solo con el mouse encima.
            string seen = "visto_" + c.id;
            if (Night.night == 1 && !State.HasFlag(seen))
            {
                State.SetFlag(seen);
                namesAlways.Add(c.id);
            }
            return body;
        }

        /// <summary>
        /// Sombra del personaje sobre la barra (la luz viene de atrás, de las ventanas y las lámparas).
        /// Arte: Resources/Art/Shadows/&lt;id&gt;.png, hecho a 2x (la mitad de sus píxeles = píxeles del fondo).
        /// La intensidad se ajusta con characterShadowAlpha en tuning.json.
        /// </summary>
        void SpawnShadow(string id, int stool)
        {
            var sprite = Resources.Load<Sprite>("Art/Shadows/" + id);
            if (sprite == null) return;
            var go = new GameObject("Sombra_" + id);
            go.transform.SetParent(world, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 11; // sobre la barra, debajo de los platos
            float widthPx = sprite.rect.width * 0.5f, heightPx = sprite.rect.height * 0.5f;
            float scale = widthPx / ArtHeightPx * WorldHeight / sprite.bounds.size.x;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            go.transform.localPosition = PxToWorld(StoolPx[stool], ShadowTopPx + heightPx * 0.5f);
            sr.color = new Color(1f, 1f, 1f, 0f);
            shadowsById[id] = sr;
        }

        /// <summary>Contorno para el mouse: cuatro copias del retrato corridas un poquito, detrás, en color claro.</summary>
        SpriteRenderer[] MakeOutline(SpriteRenderer body)
        {
            const float px = 0.05f; // grosor en unidades de mundo
            float s = Mathf.Max(0.0001f, body.transform.localScale.x);
            var offsets = new[] { new Vector2(px, 0), new Vector2(-px, 0), new Vector2(0, px), new Vector2(0, -px) };
            var list = new SpriteRenderer[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                var go = new GameObject("Contorno");
                go.transform.SetParent(body.transform, false);
                go.transform.localPosition = offsets[i] / s;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = body.sprite;
                sr.color = new Color(1f, 0.92f, 0.7f, 0.95f);
                sr.sortingOrder = body.sortingOrder - 1;
                sr.enabled = false;
                list[i] = sr;
            }
            return list;
        }

        /// <summary>Personaje bajo el mouse (null si no hay o si hay algo de interfaz encima).</summary>
        string CharacterUnderMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || cam == null) return null;
            if (nightIndex < 0 || card.IsOpen || crawl.IsOpen || board.IsOpen || settings.IsOpen || Mode == GameMode.Cooking) return null;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return null;
            Vector2 world = cam.ScreenToWorldPoint(mouse.position.ReadValue());
            string best = null;
            float bestDx = float.MaxValue;
            foreach (var kv in bodiesById)
            {
                var b = kv.Value;
                if (b == null || b.sprite == Shapes.Square || b.color.a < 0.95f || leaving.Contains(kv.Key)) continue;
                var bounds = b.bounds;
                float halfW = bounds.extents.x * 0.55f;   // los retratos tienen aire a los costados
                float dx = Mathf.Abs(world.x - bounds.center.x);
                if (dx > halfW || world.y < bounds.min.y || world.y > bounds.max.y - bounds.size.y * 0.08f) continue;
                if (dx < bestDx) { bestDx = dx; best = kv.Key; }
            }
            return best;
        }

        void UpdateHover()
        {
            hovered = CharacterUnderMouse();
            foreach (var kv in outlines)
            {
                bool on = kv.Key == hovered && bodiesById.TryGetValue(kv.Key, out var body) && body != null;
                foreach (var sr in kv.Value)
                {
                    if (sr == null) continue;
                    sr.enabled = on;
                    if (on) sr.sprite = bodiesById[kv.Key].sprite; // sigue la expresión actual
                }
            }
            // Clic en un personaje: abre el corcho y su foto brilla ("acá están sus gustos").
            var mouse = Mouse.current;
            if (hovered != null && mouse != null && mouse.leftButton.wasPressedThisFrame) board.Open(hovered);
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

        /// <summary>La expresión va a quien habla. Se ilumina quien habla y se atenúan los demás.</summary>
        void OnLineShown(string speakerId, string expression)
        {
            bool castSpeaks = !string.IsNullOrEmpty(speakerId) && bodiesById.ContainsKey(speakerId);
            // Voz: blips del personaje (o del protagonista); el narrador y el sistema no tienen voz.
            voiceId = speakerId == "player" ? "protagonista" : Db.GetCharacter(speakerId ?? "") != null ? speakerId : "";
            sound.ResetVoice();
            if (castSpeaks && !string.IsNullOrEmpty(expression))
            {
                var body = bodiesById[speakerId];
                var sprite = Portrait(speakerId, expression);
                if (body != null && sprite != null && body.sprite != Shapes.Square)
                {
                    body.sprite = sprite;
                    currentExpression[speakerId] = expression.ToLowerInvariant();
                }
            }
            // Quien terminó de hablar vuelve a la cara neutral, salvo que estuviera contento.
            foreach (var kv in bodiesById)
            {
                if (castSpeaks && kv.Key == speakerId) continue;
                if (kv.Value == null || kv.Value.sprite == Shapes.Square) continue;
                if (!currentExpression.TryGetValue(kv.Key, out var last) || last == "neutral" || last == "happy") continue;
                var neutral = Portrait(kv.Key, "neutral");
                if (neutral != null) kv.Value.sprite = neutral;
                currentExpression[kv.Key] = "neutral";
            }
            // Quién queda iluminado:
            //  · habla un personaje: solo él;
            //  · habla el protagonista: sigue iluminado el último personaje que habló (le está respondiendo);
            //  · narrador / sistema: no cambia nada.
            if (castSpeaks) spotlightId = speakerId;
            if (spotlightId != null && !bodiesById.ContainsKey(spotlightId)) spotlightId = null;
            foreach (var kv in bodiesById)
            {
                if (kv.Value == null || kv.Value.sprite == Shapes.Square) continue;
                var col = spotlightId == null || kv.Key == spotlightId ? Color.white : Dimmed;
                col.a = kv.Value.color.a;
                kv.Value.color = col;
            }
        }

        void AddLabel(string id, Transform target, float height, string text)
        {
            var t = UIKit.MakeLabel("Nombre", labelsRoot, text, 26, TextAnchor.LowerCenter, Color.white);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.pivot = new Vector2(0.5f, 0f);
            t.rectTransform.sizeDelta = new Vector2(320, 40);
            if (labelsById.TryGetValue(id, out var old) && old.text != null) Destroy(old.text.gameObject);
            labelsById[id] = new WorldLabel { target = target, offset = new Vector3(0, height, 0), text = t };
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

            controlsLabel = UIKit.MakeLabel("Controles", canvasRect,
                Loc.T("Espacio o clic: seguir  ·  L: anotaciones  ·  F5: saltar noche", "Space or click: continue  ·  L: notes  ·  F5: skip night"), 22, TextAnchor.UpperRight, new Color(1, 1, 1, 0.5f));
            controlsLabel.rectTransform.Stretch(new Vector2(0.35f, 0.9f), new Vector2(0.86f, 1), Vector2.zero, new Vector2(-24, -18));

            var view = go.AddComponent<DialogueView>();
            view.charsPerSecond = Mathf.Max(1f, Tuning.Get.textLettersPerSecond);
            view.listenHoldSeconds = Tuning.Get.backgroundChatHoldSeconds;
            view.Build(canvasRect);
            dialogueView = view;
            dialogue = new DialogueRunner(Db, State, view);
            dialogue.LineShown += OnLineShown;
            view.CharTyped = c => sound.VoiceTick(voiceId, c);

            cooking = go.AddComponent<CookingStation>();
            cooking.Build(canvasRect, Db);
            cooking.BlockNumberKeys = () => dialogueView.ShowingChoices;

            cookingBadge = UIKit.MakeLabel("Cocinando", canvasRect, "COCINANDO…", 34, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"));
            cookingBadge.rectTransform.Stretch(new Vector2(0.35f, 0.9f), new Vector2(0.65f, 0.97f));
            cookingBadge.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            cookingBadge.gameObject.SetActive(false);

            toast = UIKit.MakeLabel("Aviso", canvasRect, "", 30, TextAnchor.MiddleCenter, Color.white);
            toast.rectTransform.Stretch(new Vector2(0.2f, 0.8f), new Vector2(0.8f, 0.88f));
            toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            BuildRewardBanner();

            board = go.AddComponent<CorkBoard>();
            board.Build(canvasRect, Db, State);

            card = go.AddComponent<CardScreen>();
            card.Build(canvasRect);
            crawl = go.AddComponent<EndingCrawl>();
            crawl.Build(canvasRect);
            nameEntry = go.AddComponent<NameEntryScreen>();
            nameEntry.Build(canvasRect);

            settings = go.AddComponent<SettingsScreen>();
            settings.Build(canvasRect);
            settings.GameStarted = () => nightIndex >= 0;
            settings.LanguageChangedBeforeStart = () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            settings.BackToMenu = ReloadToMenu;
            topBar = UIKit.Create("BotonesArriba", canvasRect).Stretch(Vector2.zero, Vector2.one);
            settingsButton = UIKit.MakeButton("BotonAjustes", topBar, Loc.T("Ajustes", "Settings"),
                new Color(0.2f, 0.15f, 0.2f, 0.9f), Color.white, () => settings.Open(), 22);
            ((RectTransform)settingsButton.transform).Stretch(new Vector2(0.865f, 0.93f), new Vector2(0.99f, 0.985f));

            // Botón de Anotaciones (cuaderno). Con Resources/Art/UI/notebook_button.png se ve el dibujo; si no, un botón con texto.
            var notebookSprite = UIKit.UISprite("notebook_button");
            notebookButton = UIKit.MakeButton("BotonAnotaciones", topBar, notebookSprite != null ? "" : Loc.T("Anotaciones", "Notes"),
                new Color(0.2f, 0.15f, 0.2f, 0.9f), Color.white, () => board.Open(), 22);
            var nbRect = (RectTransform)notebookButton.transform;
            if (notebookSprite != null)
            {
                var img = notebookButton.GetComponent<Image>();
                img.sprite = notebookSprite;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                notebookButton.transition = Selectable.Transition.ColorTint;
                nbRect.anchorMin = nbRect.anchorMax = new Vector2(1f, 1f);
                nbRect.pivot = new Vector2(1f, 1f);
                nbRect.sizeDelta = new Vector2(130, 130);
                nbRect.anchoredPosition = new Vector2(-20, -80);
                // Contorno (Art/UI/notebook_button_outline.png: mismo dibujo con 16 px de margen por lado sobre 256).
                var outlineSprite = UIKit.UISprite("notebook_button_outline");
                if (outlineSprite != null)
                {
                    notebookOutline = UIKit.MakePanel("Contorno", nbRect, Color.white);
                    notebookOutline.sprite = outlineSprite;
                    notebookOutline.raycastTarget = false;
                    float m = 130f * 16f / 256f;
                    notebookOutline.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(-m, -m), new Vector2(m, m));
                    notebookOutline.gameObject.SetActive(false);
                }
            }
            else nbRect.Stretch(new Vector2(0.865f, 0.865f), new Vector2(0.99f, 0.92f));

            dialogueView.Blocked = () => board.IsOpen || settings.IsOpen;
            cooking.Paused = () => settings.IsOpen || board.IsOpen;
        }

        /// <summary>El botón de ajustes queda siempre arriba de todo, salvo con el corcho o los ajustes abiertos.</summary>
        void UpdateSettingsButton()
        {
            if (settingsButton == null) return;
            bool show = !settings.IsOpen && !board.IsOpen;
            if (settingsButton.gameObject.activeSelf != show) settingsButton.gameObject.SetActive(show);
            bool showNotebook = show && nightIndex >= 0 && !card.IsOpen && !crawl.IsOpen && !nameEntry.IsOpen;
            if (notebookButton.gameObject.activeSelf != showNotebook) notebookButton.gameObject.SetActive(showNotebook);
            if (notebookOutline != null)
            {
                var mouse = Mouse.current;
                bool over = showNotebook && mouse != null && notebookButton.interactable
                    && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)notebookButton.transform, mouse.position.ReadValue(), null);
                if (notebookOutline.gameObject.activeSelf != over) notebookOutline.gameObject.SetActive(over);
            }
            if (topBar.GetSiblingIndex() != topBar.parent.childCount - 1) topBar.SetAsLastSibling();
        }

        void ApplyDevInfo()
        {
            bool on = Settings.DevInfo;
            if (hud != null) hud.gameObject.SetActive(on);
            if (controlsLabel != null) controlsLabel.gameObject.SetActive(on);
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
            AddRain(back);
            if (front != null) AddArt("Barra", front, 10);
        }

        /// <summary>
        /// Lluvia animada en las ventanas (Art/Effects/rain_0..N, mismo tamaño que env_back): sobre el fondo,
        /// detrás de los personajes y la barra. Velocidad y transparencia en tuning.json (rainFps, rainAlpha).
        /// </summary>
        void AddRain(Sprite background)
        {
            var frames = new List<Sprite>();
            for (int i = 0; i < 64; i++)
            {
                var s = Resources.Load<Sprite>("Art/Effects/rain_" + i);
                if (s == null) break;
                frames.Add(s);
            }
            if (frames.Count == 0) return;
            var go = new GameObject("Lluvia");
            go.transform.SetParent(world, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingOrder = 1;
            sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Tuning.Get.rainAlpha));
            // Ocupa la misma altura que el fondo (y centrado igual), así calza aunque los cuadros vengan en otra resolución.
            float scale = WorldHeight / frames[0].bounds.size.y;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var loop = go.AddComponent<SpriteLoop>();
            loop.frames = frames.ToArray();
            loop.fps = Tuning.Get.rainFps;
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

        // ================= HUD =================

        void RefreshHud()
        {
            if (nightIndex < 0) { hud.text = ""; return; }
            var sb = new StringBuilder();
            sb.Append("<b>").Append(Loc.T("Noche ", "Night ")).Append(Night.night).Append(" · ").Append(Night.title).Append("</b>\n");
            if (!string.IsNullOrEmpty(moment)) sb.Append(moment).Append('\n');
            sb.Append(Loc.T("\nAnotaciones [L]: ", "\nNotes [L]: ")).Append(CountFound("pista")).Append(Loc.T(" pistas, ", " clues, "))
              .Append(CountFound("deduccion")).Append(Loc.T(" deducciones\n", " deductions\n"));
            sb.Append(Loc.T("Gustos descubiertos: ", "Favorites found: ")).Append(CountTastes()).Append(" / ").Append(TasteTotal()).Append('\n');
            hud.text = sb.ToString();
            if (board != null && board.IsOpen) board.Refresh();
        }

        int CountTastes()
        {
            int n = 0;
            foreach (var c in Db.Characters)
                if (!string.IsNullOrEmpty(c.favoriteSpice) && State.HasFlag($"gusto_{c.id}_{c.favoriteSpice}")) n++;
            return n;
        }

        int TasteTotal()
        {
            int n = 0;
            foreach (var c in Db.Characters) if (!string.IsNullOrEmpty(c.favoriteSpice)) n++;
            return n;
        }

        int CountFound(string kind)
        {
            int n = 0;
            foreach (var c in Db.Story.clues) if (c.kind == kind && State.HasFlag(c.id)) n++;
            return n;
        }

        void ShowToast(string text)
        {
            toast.text = text;
            toastUntil = Time.unscaledTime + Tuning.Get.noticeSeconds;
        }

        Text rewardTitle, rewardSub;

        void BuildRewardBanner()
        {
            var amber = new Color(1f, 0.66f, 0.25f);
            var panel = UIKit.MakePanel("Recompensa", canvasRect, new Color(0.13f, 0.05f, 0.02f, 0.9f));
            panel.raycastTarget = false;
            panel.rectTransform.Stretch(new Vector2(0.18f, 0.72f), new Vector2(0.82f, 0.9f));
            var border = panel.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(0.85f, 0.45f, 0.12f, 0.9f);
            border.effectDistance = new Vector2(3, -3);
            rewardGroup = panel.gameObject.AddComponent<CanvasGroup>();
            rewardGroup.blocksRaycasts = false;
            rewardGroup.interactable = false;
            rewardGroup.alpha = 0f;

            rewardTitle = UIKit.MakeLabel("Texto", panel.transform, "", 50, TextAnchor.MiddleCenter, amber);
            rewardTitle.fontStyle = FontStyle.Italic;
            rewardTitle.resizeTextForBestFit = true;
            rewardTitle.resizeTextMinSize = 32;
            rewardTitle.resizeTextMaxSize = 50;
            rewardTitle.rectTransform.Stretch(new Vector2(0, 0.42f), Vector2.one, new Vector2(24, 0), new Vector2(-24, -8));
            var glow = rewardTitle.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(0.55f, 0.15f, 0.02f, 0.9f);
            glow.effectDistance = new Vector2(3, -3);

            rewardSub = UIKit.MakeLabel("Subtitulo", panel.transform, "", 28, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.62f));
            rewardSub.fontStyle = FontStyle.Italic;
            rewardSub.resizeTextForBestFit = true;
            rewardSub.resizeTextMinSize = 20;
            rewardSub.resizeTextMaxSize = 28;
            rewardSub.rectTransform.Stretch(Vector2.zero, new Vector2(1, 0.44f), new Vector2(24, 8), new Vector2(-24, 0));

            panel.gameObject.SetActive(false);
        }

        /// <summary>Texto de una pista o deducción para el cartel.</summary>
        string ClueText(string id)
        {
            var def = Db.GetClue(id);
            return def != null && !string.IsNullOrEmpty(def.text) ? def.text : Loc.T("Revisá tus Anotaciones", "Check your Notes");
        }

        /// <summary>Cartel cálido y misterioso para recompensa, pistas, deducciones y gustos (con sonido de anotación).</summary>
        void ShowBanner(string title, string subtitle, bool writeSound)
        {
            if (writeSound) sound.ClueWrite();
            if (rewardGroup == null) { ShowToast(title + "  " + subtitle); return; }
            rewardTitle.text = title;
            rewardSub.text = subtitle;
            if (rewardRoutine != null) StopCoroutine(rewardRoutine);
            rewardRoutine = StartCoroutine(RewardRoutine());
        }

        IEnumerator RewardRoutine()
        {
            var go = rewardGroup.gameObject;
            bool wasVisible = go.activeSelf && rewardGroup.alpha > 0.5f; // si ya estaba visible, no vuelve a aparecer desde cero
            go.SetActive(true);
            go.transform.SetAsLastSibling();
            float t = wasVisible ? 0.8f : 0f;
            while (t < 0.8f) { t += Time.unscaledDeltaTime; rewardGroup.alpha = Mathf.Clamp01(t / 0.8f); yield return null; }
            rewardGroup.alpha = 1f;
            float hold = 0f;
            while (hold < Tuning.Get.rewardNoticeSeconds)
            {
                hold += Time.unscaledDeltaTime;
                // Pulso lento del brillo, para que se note sin ser estridente.
                float k = 0.5f + 0.5f * Mathf.Sin(hold * 2.2f);
                rewardTitle.color = Color.Lerp(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.8f, 0.45f), k);
                yield return null;
            }
            t = 0f;
            while (t < 1f) { t += Time.unscaledDeltaTime; rewardGroup.alpha = 1f - Mathf.Clamp01(t); yield return null; }
            go.SetActive(false);
            rewardGroup.alpha = 0f;
            rewardRoutine = null;
        }
    }
}
