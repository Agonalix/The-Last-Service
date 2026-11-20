using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>
    /// Minijuego de cocina: tocás los ingredientes en orden, opcionalmente una especia, y servís.
    /// Teclas: 1-9 ingredientes, Retroceso deshacer, R recetario, Enter servir.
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

        const int MaxSteps = 6;
        static readonly Color DarkText = new Color(0.1f, 0.08f, 0.08f);

        GameDatabase db;
        RectTransform root;
        RectTransform plateRow;
        Text title;
        Text plateHint;
        GameObject recipePanel;
        readonly List<SpiceButton> spiceButtons = new List<SpiceButton>();

        readonly List<string> steps = new List<string>();
        string spice;
        DishDef dish;
        CharacterDef customer;
        TrustRules rules;
        Action<CookingResult> onServed;
        int openedFrame = -1;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(RectTransform canvas, GameDatabase database)
        {
            db = database;
            var grey = new Color(1, 1, 1, 0.6f);

            root = UIKit.Create("Cocina", canvas).Stretch(Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.65f);

            var win = UIKit.MakeSkinnedPanel("Ventana", root, "dialogue_box", new Color(0.17f, 0.12f, 0.1f, 0.98f)).rectTransform
                .Stretch(new Vector2(0.1f, 0.07f), new Vector2(0.9f, 0.93f));

            title = UIKit.MakeLabel("Pedido", win, "", 40, TextAnchor.MiddleCenter, Color.white);
            title.rectTransform.Stretch(new Vector2(0, 0.87f), new Vector2(1, 1));

            UIKit.MakeLabel("PlatoTitulo", win, "En el plato:", 26, TextAnchor.LowerLeft, grey)
                .rectTransform.Stretch(new Vector2(0.04f, 0.79f), new Vector2(0.96f, 0.86f));
            plateRow = UIKit.MakePanel("Plato", win, new Color(1, 1, 1, 0.08f)).rectTransform
                .Stretch(new Vector2(0.04f, 0.6f), new Vector2(0.96f, 0.79f));
            var hl = plateRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14;
            hl.padding = new RectOffset(18, 18, 14, 14);
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;
            plateHint = UIKit.MakeLabel("PlatoVacio", win, "", 26, TextAnchor.MiddleCenter, grey);
            plateHint.rectTransform.Stretch(new Vector2(0.04f, 0.6f), new Vector2(0.96f, 0.79f));

            UIKit.MakeLabel("IngTitulo", win, "Ingredientes (teclas 1-" + db.Cooking.ingredients.Length + ")", 26, TextAnchor.LowerLeft, grey)
                .rectTransform.Stretch(new Vector2(0.04f, 0.5f), new Vector2(0.96f, 0.57f));
            var ingRow = Row("Ingredientes", win, new Vector2(0.04f, 0.38f), new Vector2(0.96f, 0.5f));
            for (int i = 0; i < db.Cooking.ingredients.Length; i++)
            {
                var ing = db.Cooking.ingredients[i];
                string id = ing.id;
                var b = UIKit.MakeButton(id, ingRow, $"{i + 1}. {ing.name}", GameDatabase.ParseColor(ing.color, Color.white),
                    DarkText, () => AddIngredient(id), 26);
                AddIcon(b, "icon_" + id);
            }

            UIKit.MakeLabel("EspTitulo", win, "Especia (opcional, una sola)", 26, TextAnchor.LowerLeft, grey)
                .rectTransform.Stretch(new Vector2(0.04f, 0.29f), new Vector2(0.96f, 0.36f));
            var spiceRow = Row("Especias", win, new Vector2(0.04f, 0.18f), new Vector2(0.96f, 0.29f));
            foreach (var s in db.Cooking.spices)
            {
                string id = s.id;
                var color = GameDatabase.ParseColor(s.color, Color.white);
                var b = UIKit.MakeButton(id, spiceRow, s.name, color, DarkText, () => ToggleSpice(id), 24);
                AddIcon(b, "icon_" + id);
                var img = (Image)b.targetGraphic;
                spiceButtons.Add(new SpiceButton { id = id, name = s.name, image = img, label = UIKit.LabelOf(b), color = color, normalSprite = img.sprite });
            }

            var actions = Row("Acciones", win, new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.14f));
            var btnColor = new Color(0.32f, 0.25f, 0.22f);
            UIKit.MakeButton("Deshacer", actions, "Deshacer [Retroceso]", btnColor, Color.white, Undo, 24);
            UIKit.MakeButton("Tirar", actions, "Tirar todo", btnColor, Color.white, Clear, 24);
            UIKit.MakeButton("Recetario", actions, "Recetario [R]", btnColor, Color.white, ToggleRecipes, 24);
            UIKit.MakeButton("Servir", actions, "Servir [Enter]", UIKit.Hex("#C0392B"), Color.white, Serve, 26);

            recipePanel = UIKit.MakeSkinnedPanel("RecetarioPanel", root, "paper", new Color(0.96f, 0.93f, 0.85f, 0.98f)).gameObject;
            ((RectTransform)recipePanel.transform).Stretch(new Vector2(0.56f, 0.2f), new Vector2(0.88f, 0.86f));
            var recipeText = UIKit.MakeLabel("Texto", recipePanel.transform, BuildRecipeText(), 24, TextAnchor.UpperLeft, DarkText);
            recipeText.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(48, 44), new Vector2(-48, -44));
            recipePanel.SetActive(false);

            root.gameObject.SetActive(false);
        }

        /// <summary>Ícono a la izquierda del botón (si existe el sprite); corre el texto a la derecha.</summary>
        static void AddIcon(Button b, string spriteName)
        {
            var icon = UIKit.MakeIcon("Icono", b.transform, spriteName);
            if (icon == null) return;
            icon.rectTransform.Stretch(new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 6), new Vector2(76, -6));
            var label = UIKit.LabelOf(b);
            label.rectTransform.offsetMin = new Vector2(80, label.rectTransform.offsetMin.y);
            label.alignment = TextAnchor.MiddleLeft;
        }

        static RectTransform Row(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rt = UIKit.Create(name, parent).Stretch(min, max);
            var hl = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            return rt;
        }

        string BuildRecipeText()
        {
            var sb = new StringBuilder("<b>RECETARIO</b>\n\n");
            foreach (var d in db.Cooking.dishes)
            {
                var names = new List<string>();
                if (d.steps != null)
                    foreach (var s in d.steps) names.Add(db.GetIngredient(s)?.name ?? s);
                var pairs = new List<string>();
                if (d.pairsWith != null)
                    foreach (var p in d.pairsWith) pairs.Add(db.GetSpice(p)?.name ?? p);
                sb.Append("<b>").Append(d.name).Append("</b>\n  ").Append(string.Join(" → ", names));
                if (pairs.Count > 0) sb.Append("\n  <i>Combina con: ").Append(string.Join(", ", pairs)).Append("</i>");
                sb.Append("\n\n");
            }
            return sb.ToString();
        }

        public void Open(DishDef order, CharacterDef forCustomer, TrustRules trustRules, Action<CookingResult> served)
        {
            dish = order;
            customer = forCustomer;
            rules = trustRules;
            onServed = served;
            steps.Clear();
            spice = null;
            title.text = $"Pedido de {forCustomer.name}: <b>{order.name}</b>";
            recipePanel.SetActive(false);
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
            Refresh();
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            var ings = db.Cooking.ingredients;
            for (int i = 0; i < ings.Length && i < 9; i++)
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame)
                    AddIngredient(ings[i].id);

            if (kb.backspaceKey.wasPressedThisFrame) Undo();
            if (kb.rKey.wasPressedThisFrame) ToggleRecipes();
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Serve();
        }

        void AddIngredient(string id)
        {
            if (!IsOpen || steps.Count >= MaxSteps) return;
            steps.Add(id);
            Refresh();
        }

        void Undo()
        {
            if (steps.Count == 0) return;
            steps.RemoveAt(steps.Count - 1);
            Refresh();
        }

        void Clear()
        {
            steps.Clear();
            spice = null;
            Refresh();
        }

        void ToggleSpice(string id)
        {
            spice = spice == id ? null : id;
            Refresh();
        }

        void ToggleRecipes() => recipePanel.SetActive(!recipePanel.activeSelf);

        void Serve()
        {
            if (!IsOpen || steps.Count == 0) return;
            var result = CookingRules.Evaluate(dish, steps, spice, customer, rules);
            root.gameObject.SetActive(false);
            var callback = onServed;
            onServed = null;
            callback?.Invoke(result);
        }

        void Refresh()
        {
            for (int i = plateRow.childCount - 1; i >= 0; i--)
            {
                var child = plateRow.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            for (int i = 0; i < steps.Count; i++)
            {
                var ing = db.GetIngredient(steps[i]);
                var chip = UIKit.MakePanel("Paso" + i, plateRow, GameDatabase.ParseColor(ing?.color, Color.white));
                chip.gameObject.AddComponent<LayoutElement>().preferredWidth = 190;
                UIKit.MakeLabel("Label", chip.transform, $"{i + 1}. {ing?.name ?? steps[i]}", 24, TextAnchor.MiddleCenter, DarkText)
                    .rectTransform.Stretch(Vector2.zero, Vector2.one);
            }

            var spiceDef = db.GetSpice(spice);
            if (spiceDef != null)
            {
                var chip = UIKit.MakePanel("Especia", plateRow, GameDatabase.ParseColor(spiceDef.color, Color.white));
                chip.gameObject.AddComponent<LayoutElement>().preferredWidth = 230;
                UIKit.MakeLabel("Label", chip.transform, "+ " + spiceDef.name, 24, TextAnchor.MiddleCenter, DarkText)
                    .rectTransform.Stretch(Vector2.zero, Vector2.one);
            }

            plateHint.text = steps.Count == 0 && spiceDef == null ? "(vacío: tocá los ingredientes en el orden correcto)" : "";

            foreach (var sb in spiceButtons)
            {
                bool selected = sb.id == spice;
                if (sb.normalSprite != null && sb.normalSprite != Shapes.Square && UIKit.UISprite("button_highlighted") != null)
                    sb.image.sprite = selected ? UIKit.UISprite("button_highlighted") : sb.normalSprite;
                else
                    sb.image.color = selected ? sb.color : Color.Lerp(sb.color, Color.black, 0.45f);
                sb.label.text = selected ? "● " + sb.name : sb.name;
            }
        }
    }
}
