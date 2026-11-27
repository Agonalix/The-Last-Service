using System;
using UnityEngine;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>Helpers para armar UI provisional por código (sin prefabs).</summary>
    public static class UIKit
    {
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("Fonts/DotGothic16");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static readonly Color Cream = new Color(0.95f, 0.88f, 0.74f);
        static readonly System.Collections.Generic.Dictionary<string, Sprite> sprites =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>Sprite de Resources/Art/UI (null si no existe: se usa el panel de color provisional).</summary>
        public static Sprite UISprite(string name)
        {
            if (!sprites.TryGetValue(name, out var s))
            {
                s = Resources.Load<Sprite>("Art/UI/" + name);
                sprites[name] = s;
            }
            return s;
        }

        /// <summary>Panel 9-slice con el arte de UI; si falta el sprite, panel liso del color dado.</summary>
        public static Image MakeSkinnedPanel(string name, Transform parent, string spriteName, Color fallback)
        {
            var img = MakePanel(name, parent, fallback);
            var sp = UISprite(spriteName);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = sp.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            return img;
        }

        public static Image MakeIcon(string name, Transform parent, string spriteName)
        {
            var sp = UISprite(spriteName);
            if (sp == null) return null;
            var img = Create(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(this RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static Image MakePanel(string name, Transform parent, Color color)
        {
            var img = Create(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text MakeLabel(string name, Transform parent, string text, int size, TextAnchor align, Color color)
        {
            var t = Create(name, parent).gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button MakeButton(string name, Transform parent, string label, Color background, Color textColor,
            Action onClick, int fontSize = 28)
        {
            var img = MakePanel(name, parent, background);
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var normal = UISprite("button_normal");
            if (normal != null)
            {
                img.sprite = normal;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState
                {
                    highlightedSprite = UISprite("button_highlighted"),
                    pressedSprite = UISprite("button_pressed"),
                    selectedSprite = null
                };
                textColor = Cream;
            }
            button.onClick.AddListener(Sound.Click); // clic de botón (volumen de efectos)
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var text = MakeLabel("Label", img.transform, label, fontSize, TextAnchor.MiddleCenter, textColor);
            text.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(10, 4), new Vector2(-10, -4));
            return button;
        }

        public static Text LabelOf(Button button) => button.GetComponentInChildren<Text>(true);

        public static Color Hex(string hex) => GameDatabase.ParseColor(hex, Color.magenta);
    }
}
