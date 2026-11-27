using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>Caja de diálogo provisional: nombre, texto con efecto máquina de escribir y botones de respuesta.</summary>
    public class DialogueView : MonoBehaviour
    {
        public event Action ContinuePressed;
        public event Action<int> ChoicePressed;

        public float charsPerSecond = 50f;
        static readonly Color DefaultBody = new Color(0.93f, 0.91f, 0.87f);

        RectTransform root;
        RectTransform choicesRoot;
        Text nameText;
        Image namePlate;
        Text bodyText;
        Text hintText;
        readonly List<Button> choiceButtons = new List<Button>();

        string fullText = "";
        float visibleChars;
        bool typing;
        int choiceCount;
        int shownFrame = -1;

        public bool IsVisible => root != null && root.gameObject.activeSelf;

        /// <summary>Hay respuestas en pantalla esperando al jugador.</summary>
        public bool ShowingChoices => IsVisible && !typing && choiceCount > 0;

        /// <summary>Modo charla ambiental: las líneas avanzan solas y Enter/E quedan para la cocina.</summary>
        public bool ListenMode;
        public float listenHoldSeconds = 2.2f;

        /// <summary>Si devuelve true (p. ej. el corcho está abierto) no se lee el teclado y la charla automática espera.</summary>
        public Func<bool> Blocked;
        /// <summary>Se llama por cada letra nueva que aparece (voces de los personajes).</summary>
        public Action<char> CharTyped;
        float autoAdvanceAt = -1f;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("Dialogo", canvas).Stretch(new Vector2(0.08f, 0.03f), new Vector2(0.92f, 0.32f));
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.06f, 0.09f, 0.94f);
            var boxSprite = UIKit.UISprite("dialogue_box");
            if (boxSprite != null)
            {
                bg.sprite = boxSprite;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
            }
            var clickArea = root.gameObject.AddComponent<Button>();
            clickArea.targetGraphic = bg;
            clickArea.transition = Selectable.Transition.None;
            clickArea.onClick.AddListener(OnContinueInput);

            namePlate = UIKit.MakeSkinnedPanel("Placa", root, "nameplate", new Color(0, 0, 0, 0));
            namePlate.rectTransform.anchorMin = namePlate.rectTransform.anchorMax = new Vector2(0, 1);
            namePlate.rectTransform.pivot = new Vector2(0, 0.5f);
            namePlate.rectTransform.sizeDelta = new Vector2(320, 62);
            namePlate.rectTransform.anchoredPosition = new Vector2(28, 0);
            nameText = UIKit.MakeLabel("Nombre", namePlate.transform, "", 32, TextAnchor.MiddleCenter, Color.white);
            nameText.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(12, 4), new Vector2(-12, -4));

            bodyText = UIKit.MakeLabel("Texto", root, "", 32, TextAnchor.UpperLeft, DefaultBody);
            bodyText.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(48, 40), new Vector2(-48, -48));

            hintText = UIKit.MakeLabel("Ayuda", root, "", 20, TextAnchor.LowerRight, new Color(1, 1, 1, 0.45f));
            hintText.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(36, 12), new Vector2(-24, -12));

            choicesRoot = UIKit.Create("Respuestas", canvas).Stretch(new Vector2(0.5f, 0.34f), new Vector2(0.92f, 0.8f));
            var layout = choicesRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.LowerRight;
            layout.spacing = 12;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Hide();
        }

        public void Show(string speakerName, Color nameColor, string text, IReadOnlyList<string> choices, Color? bodyColor = null)
        {
            root.gameObject.SetActive(true);
            choicesRoot.gameObject.SetActive(true);
            nameText.text = speakerName ?? "";
            namePlate.gameObject.SetActive(!string.IsNullOrEmpty(speakerName));
            nameText.color = nameColor;
            bodyText.color = bodyColor ?? DefaultBody;
            fullText = text ?? "";
            visibleChars = 0;
            typing = fullText.Length > 0;
            bodyText.text = "";
            shownFrame = Time.frameCount;

            choiceCount = choices?.Count ?? 0;
            while (choiceButtons.Count < choiceCount)
            {
                int index = choiceButtons.Count;
                var b = UIKit.MakeButton($"Respuesta{index + 1}", choicesRoot, "", new Color(0.22f, 0.17f, 0.24f, 0.96f),
                    Color.white, () => OnChoiceInput(index), 28);
                // La altura sigue al texto: las respuestas largas ocupan dos o tres renglones sin salirse.
                var le = b.gameObject.AddComponent<LayoutElement>();
                le.minHeight = 62;
                var fit = b.gameObject.AddComponent<VerticalLayoutGroup>();
                fit.padding = new RectOffset(14, 14, 10, 10);
                fit.childControlWidth = true;
                fit.childControlHeight = true;
                fit.childForceExpandWidth = true;
                fit.childForceExpandHeight = true;
                fit.childAlignment = TextAnchor.MiddleLeft;
                UIKit.LabelOf(b).alignment = TextAnchor.MiddleLeft;
                choiceButtons.Add(b);
            }
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                bool used = i < choiceCount;
                if (used) UIKit.LabelOf(choiceButtons[i]).text = $"  {i + 1}.  {choices[i]}";
                choiceButtons[i].gameObject.SetActive(false); // aparecen al terminar de escribirse el texto
            }
            if (!typing) FinishTyping();
            else hintText.text = "";
        }

        public void Hide()
        {
            root.gameObject.SetActive(false);
            choicesRoot.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsVisible) return;

            if (Blocked != null && Blocked())
            {
                // Corcho o ajustes abiertos: el texto y la charla automática esperan.
                if (autoAdvanceAt > 0f) autoAdvanceAt += Time.unscaledDeltaTime;
                return;
            }

            if (typing)
            {
                int before = Mathf.Min(fullText.Length, Mathf.FloorToInt(visibleChars));
                visibleChars += charsPerSecond * Time.unscaledDeltaTime;
                int n = Mathf.Min(fullText.Length, Mathf.FloorToInt(visibleChars));
                bodyText.text = fullText.Substring(0, n);
                if (CharTyped != null)
                    for (int i = before; i < n; i++) CharTyped(fullText[i]);
                if (n >= fullText.Length) FinishTyping();
            }

            if (ListenMode && !typing && choiceCount == 0 && autoAdvanceAt > 0f && Time.unscaledTime >= autoAdvanceAt)
            {
                autoAdvanceAt = -1f;
                ContinuePressed?.Invoke();
                return;
            }

            if (Time.frameCount == shownFrame) return; // evita que la tecla que abrió el diálogo lo avance
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
                OnContinueInput();

            if (!typing)
                for (int i = 0; i < choiceCount && i < 9; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame || kb[(Key)((int)Key.Numpad1 + i)].wasPressedThisFrame)
                    {
                        OnChoiceInput(i);
                        break;
                    }
        }

        void FinishTyping()
        {
            typing = false;
            bodyText.text = fullText;
            for (int i = 0; i < choiceButtons.Count; i++)
                choiceButtons[i].gameObject.SetActive(i < choiceCount);
            hintText.text = choiceCount > 0 ? Loc.T("Elegí una respuesta", "Pick an answer")
                : ListenMode ? Loc.T("Charla de fondo (avanza sola)", "Background chat (advances on its own)")
                : Loc.T("Clic para seguir", "Click to continue");
            // En la charla ambiental cada línea queda un rato y avanza sola (más tiempo si es larga).
            autoAdvanceAt = ListenMode ? Time.unscaledTime + listenHoldSeconds + fullText.Length * 0.02f : -1f;
        }

        void OnContinueInput()
        {
            if (!IsVisible || Time.frameCount == shownFrame) return;
            if (typing) { FinishTyping(); return; }
            if (choiceCount == 0) ContinuePressed?.Invoke();
        }

        void OnChoiceInput(int index)
        {
            if (!IsVisible || typing || index >= choiceCount) return;
            ChoicePressed?.Invoke(index);
        }
    }
}
