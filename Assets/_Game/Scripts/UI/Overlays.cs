using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>Pantalla inicial para que el jugador escriba su nombre.</summary>
    public class NameEntryScreen : MonoBehaviour
    {
        RectTransform root;
        InputField input;
        Action<string> onConfirm;
        int openedFrame = -1;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("Nombre", canvas).Stretch(Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.04f, 0.07f, 1f);

            var logo = UIKit.MakeIcon("Logo", root, "logo");
            if (logo != null) logo.rectTransform.Stretch(new Vector2(0.3f, 0.62f), new Vector2(0.7f, 0.92f));
            else UIKit.MakeLabel("Titulo", root, "THE LAST SERVICE", 72, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"))
                .rectTransform.Stretch(new Vector2(0, 0.66f), new Vector2(1, 0.82f));
            UIKit.MakeLabel("Pregunta", root, "¿Cómo te llamás?", 40, TextAnchor.MiddleCenter, Color.white)
                .rectTransform.Stretch(new Vector2(0, 0.52f), new Vector2(1, 0.6f));

            var field = UIKit.MakeSkinnedPanel("Campo", root, "clue_card", new Color(0.95f, 0.93f, 0.88f));
            field.rectTransform.Stretch(new Vector2(0.35f, 0.4f), new Vector2(0.65f, 0.49f));
            var text = UIKit.MakeLabel("Text", field.transform, "", 40, TextAnchor.MiddleCenter, new Color(0.1f, 0.08f, 0.08f));
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4));
            var placeholder = UIKit.MakeLabel("Placeholder", field.transform, "Escribí tu nombre", 36, TextAnchor.MiddleCenter, new Color(0.1f, 0.08f, 0.08f, 0.4f));
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4));

            input = field.gameObject.AddComponent<InputField>();
            input.targetGraphic = field;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = 16;
            input.lineType = InputField.LineType.SingleLine;

            var button = UIKit.MakeButton("Empezar", root, "Abrir el restaurante  [Enter]", UIKit.Hex("#C0392B"), Color.white, Confirm, 30);
            ((RectTransform)button.transform).Stretch(new Vector2(0.38f, 0.26f), new Vector2(0.62f, 0.34f));

            root.gameObject.SetActive(false);
        }

        public void Open(Action<string> confirmed)
        {
            onConfirm = confirmed;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
            StartCoroutine(FocusNextFrame());
        }

        IEnumerator FocusNextFrame()
        {
            yield return null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(input.gameObject);
            input.ActivateInputField();
        }

        void Update()
        {
            if (!root.gameObject.activeSelf || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) Confirm();
        }

        void Confirm()
        {
            var playerName = input.text.Trim();
            if (playerName.Length == 0)
            {
                input.ActivateInputField();
                return;
            }
            root.gameObject.SetActive(false);
            var cb = onConfirm;
            onConfirm = null;
            cb?.Invoke(playerName);
        }
    }

    /// <summary>Cartel a pantalla completa (inicio/fin de noche). Clic, Espacio o Enter para seguir.</summary>
    public class CardScreen : MonoBehaviour
    {
        RectTransform root;
        Text title;
        Text subtitle;
        Action onClose;
        int openedFrame = -1;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("Cartel", canvas).Stretch(Vector2.zero, Vector2.one);
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.03f, 0.06f, 0.97f);
            var b = root.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(Close);

            title = UIKit.MakeLabel("Titulo", root, "", 64, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"));
            title.rectTransform.Stretch(new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.68f));
            subtitle = UIKit.MakeLabel("Subtitulo", root, "", 32, TextAnchor.UpperCenter, Color.white);
            subtitle.rectTransform.Stretch(new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.49f));
            UIKit.MakeLabel("Ayuda", root, "Clic o Espacio para continuar", 22, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.45f))
                .rectTransform.Stretch(new Vector2(0, 0.06f), new Vector2(1, 0.12f));
            root.gameObject.SetActive(false);
        }

        public void Open(string heading, string sub, Action closed)
        {
            title.text = heading;
            subtitle.text = sub;
            onClose = closed;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) Close();
        }

        void Close()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;
            root.gameObject.SetActive(false);
            var cb = onClose;
            onClose = null;
            cb?.Invoke();
        }
    }
}
