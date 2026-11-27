using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>
    /// Cocina V6: el plato del pedido sale siempre; el jugador elige un condimento y cocina.
    /// Después el guion sigue con COCINANDO…, COMIDA LISTA y SERVIR. Teclas: 1-4 condimento, Enter cocinar.
    /// </summary>
    public class CookingStation : MonoBehaviour
    {
        class SpiceButton
        {
            public string id;
            public string name;
            public Image image;
            public Text label;
            public Color color;
            public Sprite normalSprite;
        }

        // Íconos de condimento: Resources/Art/UI/icon_<id> o, si no existe, estos.
        static readonly Dictionary<string, string> IconFallback = new Dictionary<string, string>
        {
            { "smoked_paprika", "icon_pimenton" }, { "herbes_de_provence", "icon_provenzal" },
            { "oregano", "icon_oregano" }, { "toasted_sesame", "icon_sesamo" }
        };
        static readonly Color DarkText = new Color(0.1f, 0.08f, 0.08f);

        GameDatabase db;
        RectTransform root;
        Image dim;
        RectTransform window;
        Text title;
        Text dishName;
        Image dishImage;
        Text hint;
        readonly List<SpiceButton> spiceButtons = new List<SpiceButton>();

        string spice;
        DishDef dish;
        CharacterDef customer;
        Action<string> onServed;
        int openedFrame = -1;
        string extraHint = "";

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        /// <summary>Si devuelve true, las teclas numéricas no eligen condimento (p. ej. hay una respuesta en pantalla).</summary>
        public Func<bool> BlockNumberKeys;
        /// <summary>Ajustes abiertos: no se lee el teclado.</summary>
        public Func<bool> Paused;

        public void Build(RectTransform canvas, GameDatabase database)
        {
            db = database;
            var grey = new Color(1, 1, 1, 0.65f);

            root = UIKit.Create("Cocina", canvas).Stretch(Vector2.zero, Vector2.one);
            dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);

            window = UIKit.MakeSkinnedPanel("Ventana", root, "dialogue_box", new Color(0.17f, 0.12f, 0.1f, 0.98f)).rectTransform;

            title = UIKit.MakeLabel("Pedido", window, "", 34, TextAnchor.MiddleCenter, Color.white);
            title.rectTransform.Stretch(new Vector2(0, 0.84f), new Vector2(1, 0.98f), new Vector2(30, 0), new Vector2(-30, 0));

            dishImage = UIKit.Create("Plato", window).gameObject.AddComponent<Image>();
            dishImage.preserveAspect = true;
            dishImage.raycastTarget = false;
            dishImage.rectTransform.Stretch(new Vector2(0.3f, 0.52f), new Vector2(0.7f, 0.84f));
            dishName = UIKit.MakeLabel("NombrePlato", window, "", 30, TextAnchor.MiddleCenter, UIKit.Cream);
            dishName.rectTransform.Stretch(new Vector2(0.05f, 0.52f), new Vector2(0.95f, 0.84f));

            UIKit.MakeLabel("EspTitulo", window, Loc.T("Condimento", "Spice"), 24, TextAnchor.LowerLeft, grey)
                .rectTransform.Stretch(new Vector2(0.05f, 0.43f), new Vector2(0.95f, 0.51f));
            var spiceRow = Row("Condimentos", window, new Vector2(0.05f, 0.27f), new Vector2(0.95f, 0.43f));
            for (int i = 0; i < db.Cooking.spices.Length; i++)
            {
                var s = db.Cooking.spices[i];
                string id = s.id;
                var color = GameDatabase.ParseColor(s.color, Color.white);
                var b = UIKit.MakeButton(id, spiceRow, $"{i + 1}. {s.name}", color, DarkText, () => SelectSpice(id), 24);
                AddIcon(b, id);
                var img = (Image)b.targetGraphic;
                spiceButtons.Add(new SpiceButton { id = id, name = $"{i + 1}. {s.name}", image = img, label = UIKit.LabelOf(b), color = color, normalSprite = img.sprite });
            }

            hint = UIKit.MakeLabel("Ayuda", window, "", 22, TextAnchor.MiddleCenter, grey);
            hint.rectTransform.Stretch(new Vector2(0.05f, 0.17f), new Vector2(0.95f, 0.26f));

            var serveRow = Row("Acciones", window, new Vector2(0.3f, 0.04f), new Vector2(0.7f, 0.16f));
            UIKit.MakeButton("Cocinar", serveRow, Loc.T("Cocinar", "Cook"), UIKit.Hex("#C0392B"), Color.white, Serve, 26);

            root.gameObject.SetActive(false);
        }

        /// <summary>Ícono a la izquierda del botón (si existe el sprite); corre el texto a la derecha.</summary>
        static void AddIcon(Button b, string spiceId)
        {
            var icon = UIKit.MakeIcon("Icono", b.transform, "icon_" + spiceId);
            if (icon == null && IconFallback.TryGetValue(spiceId, out var alt)) icon = UIKit.MakeIcon("Icono", b.transform, alt);
            if (icon == null) return;
            icon.rectTransform.Stretch(new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 6), new Vector2(62, -6));
            var label = UIKit.LabelOf(b);
            label.rectTransform.offsetMin = new Vector2(66, label.rectTransform.offsetMin.y);
            label.alignment = TextAnchor.MiddleLeft;
        }

        static RectTransform Row(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rt = UIKit.Create(name, parent).Stretch(min, max);
            var hl = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            return rt;
        }

        /// <param name="displayName">Nombre del plato como lo dice el guion (vacío = el de cooking.json).</param>
        /// <param name="chosen">Devuelve el id del condimento elegido.</param>
        public void Open(DishDef order, string displayName, CharacterDef forCustomer, Action<string> chosen)
        {
            var served = chosen;
            dish = order;
            customer = forCustomer;
            onServed = served;
            spice = null;
            extraHint = "";
            title.text = forCustomer != null ? Loc.T($"Pedido de {forCustomer.name}", $"{forCustomer.name}'s order") : Loc.T("Pedido para llevar", "Takeaway order");

            var sprite = Resources.Load<Sprite>("Art/Dishes/" + order.id);
            dishImage.sprite = sprite;
            dishImage.gameObject.SetActive(sprite != null);
            string shownName = string.IsNullOrEmpty(displayName) ? order.name : displayName;
            dishName.text = sprite != null ? "" : $"<b>{shownName}</b>";
            if (sprite != null) title.text += $": <b>{shownName}</b>";

            dim.enabled = true;
            dim.raycastTarget = true;
            window.Stretch(new Vector2(0.24f, 0.22f), new Vector2(0.76f, 0.84f));

            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
            Refresh();
        }

        /// <summary>Texto extra debajo de los condimentos (p. ej. "La charla terminó").</summary>
        public void SetHint(string text)
        {
            extraHint = text ?? "";
            Refresh();
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            if (Paused != null && Paused()) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            bool blocked = BlockNumberKeys != null && BlockNumberKeys();
            var spices = db.Cooking.spices;
            if (!blocked)
                for (int i = 0; i < spices.Length && i < 9; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame)
                        SelectSpice(spices[i].id);

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Serve();
        }

        void SelectSpice(string id)
        {
            if (!IsOpen) return;
            spice = id;
            Refresh();
        }

        void Serve()
        {
            if (!IsOpen) return;
            if (string.IsNullOrEmpty(spice))
            {
                hint.text = Loc.T("Elegí un condimento antes de cocinar.", "Pick a spice before cooking.");
                return;
            }
            root.gameObject.SetActive(false);
            var callback = onServed;
            onServed = null;
            callback?.Invoke(spice);
        }

        void Refresh()
        {
            hint.text = string.IsNullOrEmpty(spice) ? Loc.T("Elegí un condimento y cociná.", "Pick a spice and cook.") : Loc.T("Listo para cocinar.", "Ready to cook.");
            if (extraHint.Length > 0) hint.text = extraHint + "  " + hint.text;

            var highlighted = UIKit.UISprite("button_highlighted");
            foreach (var sb in spiceButtons)
            {
                bool selected = sb.id == spice;
                if (sb.normalSprite != null && highlighted != null)
                    sb.image.sprite = selected ? highlighted : sb.normalSprite;
                else
                    sb.image.color = selected ? sb.color : Color.Lerp(sb.color, Color.black, 0.45f);
                sb.label.text = selected ? "● " + sb.name : sb.name;
            }
        }
    }
}
