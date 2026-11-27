using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>
    /// Tablero de corcho "Anotaciones" (tecla L). Todo está en su lugar desde el principio:
    /// lo que falta se ve como silueta oscura y, al conseguirlo, queda clavado con su chinche.
    ///  · Arriba: aviso de recompensa + pistas P01..P13 (arte en Resources/Art/Board/clue_Pxx o Art/Evidence/Pxx).
    ///  · Medio: deducciones D01..D06 (tarjetas de papel).
    ///  · Abajo: una foto por personaje + hoja de gustos (tachado = probado y no era; verde = favorito).
    ///  · Hilos rojos: pista conseguida → foto del personaje (Resources/Data/board.json).
    /// Assets opcionales en Resources/Art/Board/: cork_bg, photo_frame, photo_&lt;id&gt;, clue_&lt;id&gt;, deduction_card,
    /// likes_sheet, title_paper, pin, thread, thread_curve, strike. Si faltan, se usan los de Art/UI o paneles lisos.
    /// </summary>
    public class CorkBoard : MonoBehaviour
    {
        class Slot
        {
            public string id;
            public Image art;
            public Text label;
            public Image pin;
            public bool hasArt;
            public bool ownPin;
            public RectTransform rect;
        }

        class SpiceRow
        {
            public string character, spice;
            public Text label;
            public Image strike;
            public Image icon;
        }

        // Tamaño de referencia del tablero (coincide con el CanvasScaler 1920x1080).
        const float W = 1920f, H = 1080f;
        static readonly Color Ink = new Color(0.07f, 0.045f, 0.035f);
        static readonly Color Faded = new Color(0.16f, 0.12f, 0.1f, 0.8f);
        static readonly Color Green = new Color(0.12f, 0.5f, 0.2f);
        static readonly Color RedInk = new Color(0.55f, 0.12f, 0.12f);
        static readonly Color Silhouette = new Color(0.03f, 0.02f, 0.03f, 0.82f);
        static readonly Color ThreadColor = new Color(0.78f, 0.09f, 0.08f, 1f);
        static readonly Color ThreadShadow = new Color(0.12f, 0.03f, 0.02f, 0.55f);
        static readonly string[] ClueOrder = { "tablero", "P01", "P02", "P03", "P04", "P05", "P06", "P07", "P08", "P09", "P10", "P11", "P12", "P13" };
        static readonly Dictionary<string, string> IconFallback = new Dictionary<string, string>
        {
            { "smoked_paprika", "icon_pimenton" }, { "herbes_de_provence", "icon_provenzal" },
            { "oregano", "icon_oregano" }, { "toasted_sesame", "icon_sesamo" }
        };

        // Nombres cortos para la hoja de gustos (el ícono acompaña). Es un método y no un diccionario estático
        // porque el idioma se lee en tiempo de ejecución (PlayerPrefs no se puede usar en inicializadores).
        static string ShortSpice(string id)
        {
            switch (id)
            {
                case "smoked_paprika": return Loc.T("Pimentón", "Paprika");
                case "herbes_de_provence": return Loc.T("Provenza", "Provence");
                case "oregano": return Loc.T("Orégano", "Oregano");
                case "toasted_sesame": return Loc.T("Sésamo", "Sesame");
            }
            return null;
        }

        GameDatabase db;
        GameState state;
        RectTransform root, board, threads;
        Text counter;
        readonly List<Slot> clueSlots = new List<Slot>();
        readonly List<Slot> deductionSlots = new List<Slot>();
        readonly Dictionary<string, RectTransform> photos = new Dictionary<string, RectTransform>();
        readonly List<SpiceRow> spiceRows = new List<SpiceRow>();
        int openedFrame = -1;
        readonly Dictionary<string, Image> glows = new Dictionary<string, Image>();
        Coroutine glowRoutine;
        RectTransform tooltip;
        Text tooltipText;
        // Zoom con la ruedita (1x a 3x, centrado en el cursor) y arrastre con el mouse para moverse.
        const float MinZoom = 1f;
        static float MaxZoom => Mathf.Max(1f, Tuning.Get.boardMaxZoom);
        static float ZoomStep => Mathf.Max(1.01f, Tuning.Get.boardZoomStep);
        float zoom = 1f;
        Canvas canvasRef;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(RectTransform canvas, GameDatabase database, GameState gameState)
        {
            db = database;
            state = gameState;

            root = UIKit.Create("Anotaciones", canvas).Stretch(Vector2.zero, Vector2.one);
            var shade = root.gameObject.AddComponent<Image>();
            shade.color = new Color(0, 0, 0, 0.85f); // bloquea clics al diálogo mientras está abierto

            board = UIKit.Create("Corcho", root);
            board.anchorMin = board.anchorMax = new Vector2(0.5f, 0.5f);
            board.sizeDelta = new Vector2(W, H);
            var bg = board.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            var cork = BoardSprite("cork_bg") ?? UIKit.UISprite("corkboard");
            if (cork != null) bg.sprite = cork;
            else bg.color = new Color(0.62f, 0.42f, 0.25f);

            threads = UIKit.Create("Hilos", board).Stretch(Vector2.zero, Vector2.one);

            // Encabezado
            var titlePaper = Paper("Titulo", board, "title_paper", 760, 34, 400, 76);
            var title = UIKit.MakeLabel("Texto", titlePaper, Loc.T("ANOTACIONES", "NOTES"), 44, TextAnchor.MiddleCenter, Ink);
            title.fontStyle = FontStyle.Bold;
            title.rectTransform.Stretch(Vector2.zero, Vector2.one);
            counter = Label("Contador", board, "", 24, TextAnchor.MiddleLeft, UIKit.Cream, 96, 52, 640, 44);
            Label("Cerrar", board, Loc.T("Ruedita: zoom · Arrastrar: mover", "Wheel: zoom · Drag: pan"), 22, TextAnchor.MiddleRight, UIKit.Cream, 1180, 52, 640, 44);

            // Pistas: 2 filas de 7
            for (int i = 0; i < ClueOrder.Length; i++)
            {
                int col = i % 7, row = i / 7;
                clueSlots.Add(MakeClueSlot(ClueOrder[i], 96 + col * 248, 128 + row * 218));
            }

            // Deducciones: 1 fila de 6
            for (int i = 0; i < 6; i++)
            {
                string id = "D0" + (i + 1);
                deductionSlots.Add(MakeDeductionSlot(id, 96 + i * 290, 572));
            }

            // Personajes: foto + hoja de gustos
            var ids = db.Board.characters;
            for (int i = 0; i < ids.Length && i < 5; i++)
                MakeCharacter(ids[i], 96 + i * 348, 708);

            // Los hilos van por delante de las tarjetas y las fotos, con chinches en las puntas.
            threads.SetAsLastSibling();
            BuildTooltip();

            var close = UIKit.MakeButton("BotonCerrar", board, "X", UIKit.Hex("#C0392B"), Color.white, Close, 28);
            Place((RectTransform)close.transform, 1830, 30, 56, 56);

            root.gameObject.SetActive(false);
        }

        // ---------- construcción ----------

        Slot MakeClueSlot(string id, float x, float y)
        {
            var slot = new Slot { id = id };
            slot.rect = UIKit.Create("Pista_" + id, board);
            Place(slot.rect, x, y, 220, 200);

            slot.art = UIKit.Create("Arte", slot.rect).gameObject.AddComponent<Image>();
            slot.art.raycastTarget = false;
            slot.art.preserveAspect = true;
            slot.art.rectTransform.Stretch(new Vector2(0, 0.36f), Vector2.one, new Vector2(10, 0), new Vector2(-10, -14));
            var sprite = BoardSprite("clue_" + id) ?? Resources.Load<Sprite>("Art/Evidence/" + id);
            slot.hasArt = sprite != null;
            slot.art.sprite = sprite ?? UIKit.UISprite("clue_card");
            // El arte nuevo de Art/Board ya trae su chinche o clip dibujado.
            slot.ownPin = BoardSprite("clue_" + id) != null;

            var caption = UIKit.MakeSkinnedPanel("Rotulo", slot.rect, "clue_card", new Color(0.95f, 0.92f, 0.84f));
            caption.raycastTarget = false;
            caption.rectTransform.Stretch(Vector2.zero, new Vector2(1, 0.36f));
            slot.label = UIKit.MakeLabel("Texto", caption.transform, "", 22, TextAnchor.MiddleCenter, Ink);
            slot.label.fontStyle = FontStyle.Bold;
            slot.label.lineSpacing = 0.9f;
            // Si el texto no entra, se achica solo (nunca menos de 13).
            slot.label.resizeTextForBestFit = true;
            slot.label.resizeTextMinSize = 16;
            slot.label.resizeTextMaxSize = 22;
            slot.label.verticalOverflow = VerticalWrapMode.Truncate;
            slot.label.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(8, 3), new Vector2(-8, -3));

            slot.pin = Pin(slot.rect);
            return slot;
        }

        Slot MakeDeductionSlot(string id, float x, float y)
        {
            var slot = new Slot { id = id };
            var card = Paper("Deduccion_" + id, board, "deduction_card", x, y, 270, 108);
            slot.rect = card;
            slot.art = card.GetComponent<Image>();
            slot.label = UIKit.MakeLabel("Texto", card, "", 22, TextAnchor.MiddleCenter, Ink);
            slot.label.resizeTextForBestFit = true;
            slot.label.resizeTextMinSize = 15;
            slot.label.resizeTextMaxSize = 22;
            slot.label.verticalOverflow = VerticalWrapMode.Truncate;
            slot.label.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(12, 8), new Vector2(-12, -14));
            slot.pin = Pin(card);
            return slot;
        }

        void MakeCharacter(string id, float x, float y)
        {
            var c = db.GetCharacter(id);
            string displayName = c != null ? c.name : id;

            // Foto: el retrato va DETRÁS del marco (photo_frame.png tiene la ventana transparente
            // en x 24..125, y 28..136 de 150x190 y una cinta arriba, así que no lleva chinche).
            var frameSprite = BoardSprite("photo_frame");
            // Brillo (invisible) detrás de la foto y la hoja de gustos: se enciende al hacer clic en el personaje.
            var glow = UIKit.MakePanel("Brillo_" + id, board, new Color(1f, 0.82f, 0.35f, 0f));
            glow.raycastTarget = false;
            Place(glow.rectTransform, x - 16, y - 22, 160 + 176 + 32, 300 + 38);
            glows[id] = glow;
            var holder = UIKit.Create("Foto_" + id, board);
            Place(holder, x, y, 150, 190);
            if (frameSprite == null) UIKit.MakeSkinnedPanel("Papel", holder, "paper", new Color(0.96f, 0.93f, 0.85f)).rectTransform.Stretch(Vector2.zero, Vector2.one);
            var photo = UIKit.Create("Retrato", holder).gameObject.AddComponent<Image>();
            photo.raycastTarget = false;
            photo.sprite = BoardSprite("photo_" + id) ?? Resources.Load<Sprite>($"Art/Characters/{id}_neutral");
            photo.color = photo.sprite != null ? Color.white : (c != null ? GameDatabase.ParseColor(c.color, Color.gray) : Color.gray);
            if (frameSprite != null)
            {
                // Ventana del marco (con 3 px de margen para que no se vean bordes).
                photo.rectTransform.anchorMin = photo.rectTransform.anchorMax = new Vector2(0, 1);
                photo.rectTransform.pivot = new Vector2(0, 1);
                photo.rectTransform.anchoredPosition = new Vector2(21, -25);
                photo.rectTransform.sizeDelta = new Vector2(108, 115);
                var frameImg = UIKit.Create("Marco", holder).gameObject.AddComponent<Image>();
                frameImg.sprite = frameSprite;
                frameImg.raycastTarget = false;
                frameImg.rectTransform.Stretch(Vector2.zero, Vector2.one);
            }
            else
            {
                photo.preserveAspect = true;
                photo.rectTransform.Stretch(new Vector2(0, 0.2f), Vector2.one, new Vector2(10, 0), new Vector2(-10, -10));
            }
            var name = UIKit.MakeLabel("Nombre", holder, displayName, 26, TextAnchor.MiddleCenter, Ink);
            name.fontStyle = FontStyle.Bold;
            name.rectTransform.Stretch(Vector2.zero, new Vector2(1, 0.25f), new Vector2(0, 4), Vector2.zero);
            if (frameSprite == null) Pin(holder);
            photos[id] = holder;

            // Hoja de gustos
            var sheet = Paper("Gustos_" + id, board, "likes_sheet", x + 160, y - 6, 176, 300);
            // likes_sheet.png ya trae el título "Gustos" y renglones: se escribe sobre los renglones.
            bool customSheet = BoardSprite("likes_sheet") != null;
            if (!customSheet)
            {
                var head = UIKit.MakeLabel("Titulo", sheet, Loc.T("Gustos", "Likes"), 22, TextAnchor.MiddleCenter, Ink);
                head.rectTransform.Stretch(new Vector2(0, 1), Vector2.one, new Vector2(10, -48), new Vector2(-10, -12));
            }
            var spices = db.Cooking.spices;
            for (int i = 0; i < spices.Length; i++)
            {
                var s = spices[i];
                var row = UIKit.Create("Especia_" + s.id, sheet);
                row.anchorMin = new Vector2(0, 1);
                row.anchorMax = new Vector2(1, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.sizeDelta = customSheet ? new Vector2(-28, 44) : new Vector2(-20, 52);
                row.anchoredPosition = customSheet ? new Vector2(0, -64 - i * 54) : new Vector2(0, -56 - i * 58);

                var icon = UIKit.MakeIcon("Icono", row, "icon_" + s.id);
                if (icon == null && IconFallback.TryGetValue(s.id, out var alt)) icon = UIKit.MakeIcon("Icono", row, alt);
                if (icon != null) icon.rectTransform.Stretch(Vector2.zero, new Vector2(0, 1), new Vector2(0, 4), new Vector2(40, -4));

                var label = UIKit.MakeLabel("Texto", row, s.name, 23, TextAnchor.MiddleLeft, Ink);
                label.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(icon != null ? 44 : 4, 0), Vector2.zero);

                var strike = UIKit.MakeSkinnedPanel("Tachado", row, "strike", RedInk);
                if (BoardSprite("strike") != null) { strike.sprite = BoardSprite("strike"); strike.color = Color.white; }
                strike.raycastTarget = false;
                strike.rectTransform.Stretch(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(40, -2), new Vector2(0, 2));

                spiceRows.Add(new SpiceRow { character = id, spice = s.id, label = label, strike = strike, icon = icon });
            }
        }

        // ---------- estado ----------

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open() => Open(null);

        /// <summary>Abre el corcho; si se pasa un personaje, su foto y su hoja de gustos brillan un momento.</summary>
        public void Open(string focusCharacter)
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
            SetZoom(1f, Vector2.zero);
            Refresh();
            foreach (var g in glows.Values) g.color = new Color(1f, 0.82f, 0.35f, 0f);
            if (glowRoutine != null) StopCoroutine(glowRoutine);
            glowRoutine = null;
            if (!string.IsNullOrEmpty(focusCharacter) && glows.TryGetValue(focusCharacter, out var glow))
                glowRoutine = StartCoroutine(Glow(glow));
        }

        System.Collections.IEnumerator Glow(Image glow)
        {
            const float duration = 1.6f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                // Dos pulsos suaves.
                float a = Mathf.Sin(t / duration * Mathf.PI * 2f - Mathf.PI * 0.5f) * 0.5f + 0.5f;
                glow.color = new Color(1f, 0.82f, 0.35f, 0.75f * a);
                yield return null;
            }
            glow.color = new Color(1f, 0.82f, 0.35f, 0f);
            glowRoutine = null;
        }

        // ---------- texto completo al pasar el mouse ----------

        void BuildTooltip()
        {
            var bg = UIKit.MakePanel("Detalle", root, new Color(0.08f, 0.06f, 0.05f, 0.95f));
            bg.raycastTarget = false;
            tooltip = bg.rectTransform;
            tooltip.anchorMin = tooltip.anchorMax = new Vector2(0.5f, 0.5f);
            tooltip.pivot = new Vector2(0.5f, 0f);
            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.8f, 0.5f, 0.9f);
            outline.effectDistance = new Vector2(2, -2);
            var layout = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 14, 14);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            var fitter = bg.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            tooltip.sizeDelta = new Vector2(620, 80);
            tooltipText = UIKit.MakeLabel("Texto", tooltip, "", 30, TextAnchor.MiddleLeft, UIKit.Cream);
            tooltip.gameObject.SetActive(false);
        }

        void UpdateTooltip(Vector2 screen)
        {
            string text = null;
            foreach (var slot in clueSlots)
                if (RectTransformUtility.RectangleContainsScreenPoint(slot.rect, screen, null)) { text = ClueDetail(slot.id); break; }
            if (text == null)
                foreach (var slot in deductionSlots)
                    if (RectTransformUtility.RectangleContainsScreenPoint(slot.rect, screen, null)) { text = DeductionDetail(slot.id); break; }
            tooltip.gameObject.SetActive(text != null);
            if (text == null) return;
            tooltipText.text = text;
            tooltip.SetAsLastSibling();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            var half = root.rect.size * 0.5f;
            float x = Mathf.Clamp(local.x, -half.x + 330f, half.x - 330f);
            float y = local.y + 36f;
            // Si no entra arriba del cursor, va debajo.
            if (y + 180f > half.y) { tooltip.pivot = new Vector2(0.5f, 1f); y = local.y - 36f; }
            else tooltip.pivot = new Vector2(0.5f, 0f);
            tooltip.anchoredPosition = new Vector2(x, y);
        }

        string ClueDetail(string id)
        {
            bool found = state.HasFlag(id);
            if (id == "tablero") return found ? Loc.T("<b>Aviso de recompensa</b>", "<b>Reward notice</b>") : "???";
            var def = db.GetClue(id);
            return found ? $"<b>{id}</b>\n{(def != null ? def.text : "")}" : $"<b>{id}</b>\n???";
        }

        string DeductionDetail(string id)
        {
            var def = db.GetClue(id);
            if (state.HasFlag(id)) return $"<b>{id}</b>\n{(def != null ? def.text : "")}";
            string req = def != null && def.requires != null && def.requires.Length > 0 ? string.Join(" + ", def.requires) : "";
            return $"<b>{id}</b>\n" + Loc.T("Necesita: ", "Needs: ") + req;
        }

        public int ClosedFrame { get; private set; } = -1;

        public void Close()
        {
            if (root != null && root.gameObject.activeSelf) ClosedFrame = Time.frameCount;
            if (root != null) root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame)) { Close(); return; }

            var mouse = Mouse.current;
            if (mouse == null) return;
            UpdateTooltip(mouse.position.ReadValue());
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, mouse.position.ReadValue(), null, out var cursor);
                SetZoom(zoom * (scroll > 0 ? ZoomStep : 1f / ZoomStep), cursor);
            }
            if (zoom > MinZoom && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed))
            {
                float scale = canvasRef != null && canvasRef.scaleFactor > 0 ? canvasRef.scaleFactor : 1f;
                board.anchoredPosition += mouse.delta.ReadValue() / scale;
                ClampPan();
            }
        }

        /// <summary>Cambia el zoom manteniendo fijo el punto del tablero que está bajo el cursor.</summary>
        void SetZoom(float target, Vector2 cursor)
        {
            if (canvasRef == null) canvasRef = root.GetComponentInParent<Canvas>();
            float old = zoom;
            zoom = Mathf.Clamp(target, MinZoom, MaxZoom);
            if (zoom <= MinZoom) board.anchoredPosition = Vector2.zero;
            else board.anchoredPosition = cursor - (cursor - board.anchoredPosition) * (zoom / old);
            board.localScale = new Vector3(zoom, zoom, 1f);
            ClampPan();
        }

        /// <summary>Evita que el tablero se salga de la pantalla al moverlo con zoom.</summary>
        void ClampPan()
        {
            Vector2 view = root.rect.size;
            float maxX = Mathf.Max(0f, (W * zoom - view.x) * 0.5f);
            float maxY = Mathf.Max(0f, (H * zoom - view.y) * 0.5f);
            var p = board.anchoredPosition;
            board.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -maxX, maxX), Mathf.Clamp(p.y, -maxY, maxY));
        }

        public void Refresh()
        {
            int clues = 0, clueTotal = 0;
            foreach (var slot in clueSlots)
            {
                bool found = state.HasFlag(slot.id);
                var def = db.GetClue(slot.id);
                string text = slot.id == "tablero" ? Loc.T("Aviso de recompensa", "Reward notice") : def != null ? def.text : slot.id;
                if (slot.id != "tablero") { clueTotal++; if (found) clues++; }

                slot.art.color = found ? Color.white : Silhouette;
                slot.pin.gameObject.SetActive(found && !slot.ownPin);
                string tag = slot.id == "tablero" ? "" : slot.id + " · ";
                slot.label.text = found ? tag + text : tag + "???";
                slot.label.color = found ? Ink : Faded;
                // Pista sin ilustración: el texto va escrito sobre la tarjeta.
                var onCard = slot.art.transform.Find("TextoTarjeta");
                if (!slot.hasArt)
                {
                    Text t = onCard != null ? onCard.GetComponent<Text>() : MakeCardText(slot.art.transform);
                    t.text = found ? text : "?";
                    t.color = found ? Ink : new Color(1, 1, 1, 0.25f);
                    t.fontSize = found ? 17 : 40;
                }
            }

            int deductions = 0;
            foreach (var slot in deductionSlots)
            {
                bool found = state.HasFlag(slot.id);
                if (found) deductions++;
                var def = db.GetClue(slot.id);
                string req = def != null && def.requires != null && def.requires.Length > 0 ? string.Join(" + ", def.requires) : "";
                slot.art.color = found ? Color.white : new Color(0.25f, 0.22f, 0.2f, 0.9f);
                slot.label.text = found ? $"<b>{slot.id}</b>\n{(def != null ? def.text : "")}" : $"<b>{slot.id}</b>\n? ({req})";
                slot.label.color = found ? RedInk : new Color(1, 1, 1, 0.8f);
                slot.pin.gameObject.SetActive(found);
            }

            int tastes = 0;
            foreach (var row in spiceRows)
            {
                var c = db.GetCharacter(row.character);
                bool favorite = c != null && c.favoriteSpice == row.spice && state.HasFlag($"gusto_{row.character}_{row.spice}");
                bool tried = state.HasFlag($"probado_{row.character}_{row.spice}");
                if (favorite) tastes++;
                row.label.color = favorite ? Green : tried ? Faded : Ink;
                row.label.fontStyle = favorite ? FontStyle.Bold : FontStyle.Normal;
                var sp = db.GetSpice(row.spice);
                string name = ShortSpice(row.spice) ?? (sp != null ? sp.name : row.spice);
                row.label.text = favorite ? "★ " + name : name;
                row.strike.gameObject.SetActive(tried && !favorite);
                if (row.icon != null) row.icon.color = tried && !favorite ? new Color(1, 1, 1, 0.4f) : Color.white;
            }

            counter.text = Loc.T($"Pistas {clues}/{clueTotal}   ·   Deducciones {deductions}/{deductionSlots.Count}   ·   Gustos {tastes}/{db.Board.characters.Length}",
                $"Clues {clues}/{clueTotal}   ·   Deductions {deductions}/{deductionSlots.Count}   ·   Likes {tastes}/{db.Board.characters.Length}");
            RebuildThreads();
        }

        void RebuildThreads()
        {
            for (int i = threads.childCount - 1; i >= 0; i--) Destroy(threads.GetChild(i).gameObject);
            // Hilo rojo opaco con una sombra corrida, por delante de todo, y una chinche en cada punta.
            var pins = new List<Vector2>();
            foreach (var link in db.Board.links)
            {
                if (link == null || !state.HasFlag(link.clue) || link.characters == null) continue;
                var slot = clueSlots.Find(s => s.id == link.clue);
                if (slot == null) continue;
                foreach (var cid in link.characters)
                {
                    if (!photos.TryGetValue(cid, out var photo)) continue;
                    Vector2 a = PinPoint(slot.rect), b = PinPoint(photo);
                    Segment("Sombra_" + link.clue + "_" + cid, a + new Vector2(2, -4), b + new Vector2(2, -4), 7f, ThreadShadow);
                    // Hilo de Santiago (Art/Board/thread.png, repetido a lo largo); si no está, una línea roja.
                    var rope = BoardSprite("thread");
                    var hilo = Segment("Hilo_" + link.clue + "_" + cid, a, b, rope != null ? 7f : 4f, rope != null ? Color.white : ThreadColor);
                    if (rope != null) { hilo.sprite = rope; hilo.type = Image.Type.Tiled; }
                    if (!pins.Contains(a)) pins.Add(a);
                    if (!pins.Contains(b)) pins.Add(b);
                }
            }
            var pinSprite = BoardSprite("pin") ?? UIKit.UISprite("pin");
            foreach (var p in pins)
            {
                var img = UIKit.Create("Chinche", threads).gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                if (pinSprite != null) { img.sprite = pinSprite; img.preserveAspect = true; }
                else img.color = new Color(0.8f, 0.15f, 0.15f);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(30, 30);
                rt.anchoredPosition = p + new Vector2(0, 8);
            }
        }

        Image Segment(string name, Vector2 a, Vector2 b, float thickness, Color color)
        {
            var line = UIKit.MakePanel(name, threads, color);
            line.raycastTarget = false;
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(Vector2.Distance(a, b), thickness);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            return line;
        }

        // ---------- helpers ----------

        /// <summary>Punto de la chinche (centro arriba) en coordenadas del tablero.</summary>
        static Vector2 PinPoint(RectTransform rt) => rt.anchoredPosition + new Vector2(0, rt.sizeDelta.y * 0.5f - 10f);

        static Sprite BoardSprite(string name) => Resources.Load<Sprite>("Art/Board/" + name);

        static Text MakeCardText(Transform parent)
        {
            var t = UIKit.MakeLabel("TextoTarjeta", parent, "", 17, TextAnchor.MiddleCenter, Ink);
            t.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(14, 10), new Vector2(-14, -10));
            return t;
        }

        static Image Pin(Transform parent)
        {
            var sprite = BoardSprite("pin") ?? UIKit.UISprite("pin");
            var img = UIKit.Create("Chinche", parent).gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (sprite != null) { img.sprite = sprite; img.preserveAspect = true; }
            else img.color = new Color(0.8f, 0.15f, 0.15f);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(36, 36);
            rt.anchoredPosition = new Vector2(0, -8);
            return img;
        }

        /// <summary>Papel (sprite de Art/Board o, si no hay, paper/clue_card de Art/UI) en coordenadas desde arriba a la izquierda.</summary>
        RectTransform Paper(string name, Transform parent, string boardSprite, float x, float y, float w, float h)
        {
            var img = UIKit.MakeSkinnedPanel(name, parent, boardSprite == "deduction_card" ? "clue_card" : "paper", new Color(0.96f, 0.93f, 0.85f));
            var custom = BoardSprite(boardSprite);
            if (custom != null)
            {
                img.sprite = custom;
                img.type = custom.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            img.raycastTarget = false;
            Place(img.rectTransform, x, y, w, h);
            return img.rectTransform;
        }

        Text Label(string name, Transform parent, string text, int size, TextAnchor align, Color color, float x, float y, float w, float h)
        {
            var t = UIKit.MakeLabel(name, parent, text, size, align, color);
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 1f);
            outline.effectDistance = new Vector2(2, -2);
            Place(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>Ubica un rect con coordenadas en píxeles desde la esquina superior izquierda del tablero (1920x1080).</summary>
        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f - W * 0.5f, H * 0.5f - y - h * 0.5f);
        }
    }
}
