using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastService
{
    /// <summary>Menú inicial: nombre del jugador, "Continuar" si hay partida guardada y "Salir".</summary>
    public class NameEntryScreen : MonoBehaviour
    {
        RectTransform root;
        InputField input;
        Button continueButton, quitButton;
        Action<string> onConfirm;
        Action onContinue;
        int openedFrame = -1;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("Nombre", canvas).Stretch(Vector2.zero, Vector2.one);
            var menuBg = root.gameObject.AddComponent<Image>();
            menuBg.color = new Color(0.05f, 0.04f, 0.07f, 1f);
            var menuSprite = Resources.Load<Sprite>("Art/Screens/menu");
            if (menuSprite != null)
            {
                menuBg.sprite = menuSprite;
                menuBg.color = Color.white;
                // Franja oscura detrás del formulario para que se lea sobre la ilustración.
                UIKit.MakePanel("Velo", root, new Color(0.02f, 0.015f, 0.03f, 0.8f)).rectTransform.Stretch(new Vector2(0.3f, 0.06f), new Vector2(0.7f, 0.63f));
            }

            // Fondo opaco (casi negro) detrás del título para que se lea sobre la ilustración.
            UIKit.MakePanel("FondoTitulo", root, new Color(0.02f, 0.015f, 0.03f, 0.97f)).rectTransform
                .Stretch(new Vector2(0.26f, 0.64f), new Vector2(0.74f, 0.93f));
            // Logo simétrico (cuenco a cada lado); si falta, el logo original corrido a la izquierda
            // para que "THE LAST SERVICE" quede centrado.
            var logo = UIKit.MakeIcon("Logo", root, "logo_simetrico");
            if (logo != null) logo.rectTransform.Stretch(new Vector2(0.265f, 0.635f), new Vector2(0.735f, 0.935f));
            else
            {
                logo = UIKit.MakeIcon("Logo", root, "logo");
                if (logo != null) logo.rectTransform.Stretch(new Vector2(0.262f, 0.635f), new Vector2(0.662f, 0.935f));
                else UIKit.MakeLabel("Titulo", root, "THE LAST SERVICE", 72, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"))
                    .rectTransform.Stretch(new Vector2(0, 0.66f), new Vector2(1, 0.82f));
            }
            UIKit.MakeLabel("Pregunta", root, Loc.T("¿Cómo te llamás?", "What's your name?"), 40, TextAnchor.MiddleCenter, Color.white)
                .rectTransform.Stretch(new Vector2(0, 0.53f), new Vector2(1, 0.61f));

            var field = UIKit.MakeSkinnedPanel("Campo", root, "clue_card", new Color(0.95f, 0.93f, 0.88f));
            field.rectTransform.Stretch(new Vector2(0.35f, 0.43f), new Vector2(0.65f, 0.52f));
            var text = UIKit.MakeLabel("Text", field.transform, "", 40, TextAnchor.MiddleCenter, new Color(0.1f, 0.08f, 0.08f));
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4));
            var placeholder = UIKit.MakeLabel("Placeholder", field.transform, Loc.T("Escribí tu nombre", "Type your name"), 36, TextAnchor.MiddleCenter, new Color(0.1f, 0.08f, 0.08f, 0.4f));
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4));

            input = field.gameObject.AddComponent<InputField>();
            input.targetGraphic = field;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = 16;
            input.lineType = InputField.LineType.SingleLine;

            var button = UIKit.MakeButton("Empezar", root, Loc.T("Nueva partida", "New game"), UIKit.Hex("#C0392B"), Color.white, Confirm, 30);
            ((RectTransform)button.transform).Stretch(new Vector2(0.38f, 0.32f), new Vector2(0.62f, 0.4f));

            continueButton = UIKit.MakeButton("Continuar", root, Loc.T("Continuar", "Continue"), UIKit.Hex("#C0392B"), Color.white, Continue, 30);
            ((RectTransform)continueButton.transform).Stretch(new Vector2(0.38f, 0.22f), new Vector2(0.62f, 0.3f));

            quitButton = UIKit.MakeButton("Salir", root, Loc.T("Salir del juego", "Quit game"), new Color(0.3f, 0.22f, 0.25f), Color.white, Quit, 26);
            ((RectTransform)quitButton.transform).Stretch(new Vector2(0.42f, 0.12f), new Vector2(0.58f, 0.19f));
            // En la web no se puede cerrar la pestaña desde el juego.
            if (Application.platform == RuntimePlatform.WebGLPlayer) quitButton.gameObject.SetActive(false);

            root.gameObject.SetActive(false);
        }

        /// <param name="continueGame">null = no hay partida guardada (se oculta "Continuar").</param>
        public void Open(Action<string> confirmed, Action continueGame, string continueLabel)
        {
            onConfirm = confirmed;
            onContinue = continueGame;
            continueButton.gameObject.SetActive(continueGame != null);
            if (continueGame != null) UIKit.LabelOf(continueButton).text = continueLabel;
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
            if (!root.gameObject.activeSelf || Time.frameCount == openedFrame || Time.timeScale == 0f) return;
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

        void Continue()
        {
            if (onContinue == null) return;
            root.gameObject.SetActive(false);
            var cb = onContinue;
            onContinue = null;
            cb();
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>
    /// Cartel a pantalla completa: fin de noche / final (con botones o clic para seguir)
    /// y el diario que abre cada noche.
    /// </summary>
    public class CardScreen : MonoBehaviour
    {
        static readonly Color PaperInk = new Color(0.1f, 0.075f, 0.06f);

        RectTransform root;
        Text title;
        Text subtitle;
        Text help;
        Image background;
        GameObject veil;
        RectTransform buttonsRow;
        readonly List<Button> buttons = new List<Button>();
        Button clickArea;

        // Diario
        RectTransform news;
        Text newsPaper, newsEdition, newsEditionRight, newsHeadline, newsSubhead, newsBody, newsPhotoLabel;
        Image newsPhoto;

        Action onClose;
        Action[] buttonActions;
        int openedFrame = -1;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Build(RectTransform canvas)
        {
            root = UIKit.Create("Cartel", canvas).Stretch(Vector2.zero, Vector2.one);
            background = root.gameObject.AddComponent<Image>();
            background.color = new Color(0.04f, 0.03f, 0.06f, 0.97f);
            clickArea = root.gameObject.AddComponent<Button>();
            clickArea.targetGraphic = background;
            veil = UIKit.MakePanel("Velo", root, new Color(0, 0, 0, 0.6f)).gameObject;
            veil.GetComponent<Image>().raycastTarget = false;
            ((RectTransform)veil.transform).Stretch(new Vector2(0, 0.26f), new Vector2(1, 0.72f));
            clickArea.transition = Selectable.Transition.None;
            clickArea.onClick.AddListener(Close);

            title = UIKit.MakeLabel("Titulo", root, "", 64, TextAnchor.MiddleCenter, UIKit.Hex("#F2C14E"));
            title.rectTransform.Stretch(new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.68f));
            subtitle = UIKit.MakeLabel("Subtitulo", root, "", 32, TextAnchor.UpperCenter, Color.white);
            subtitle.rectTransform.Stretch(new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.49f));
            help = UIKit.MakeLabel("Ayuda", root, Loc.T("Clic para continuar", "Click to continue"), 22, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.55f));
            help.rectTransform.Stretch(new Vector2(0, 0.03f), new Vector2(1, 0.08f));

            buttonsRow = UIKit.Create("Botones", root).Stretch(new Vector2(0.25f, 0.12f), new Vector2(0.75f, 0.21f));
            var layout = buttonsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            BuildNews();
            root.gameObject.SetActive(false);
        }

        void BuildNews()
        {
            news = UIKit.Create("Diario", root);
            news.anchorMin = news.anchorMax = new Vector2(0.5f, 0.54f);
            news.sizeDelta = new Vector2(1120, 860);
            news.localRotation = Quaternion.Euler(0, 0, -1.5f);
            var paper = news.gameObject.AddComponent<Image>();
            paper.raycastTarget = false;
            var paperSprite = Resources.Load<Sprite>("Art/Screens/newspaper");
            if (paperSprite != null)
            {
                paper.sprite = paperSprite;
                paper.color = Color.white;
                // El arte de Santiago ya trae la diagramación (cabecera, franja del titular, foto y columnas).
                float aspect = paperSprite.rect.width / paperSprite.rect.height;
                news.sizeDelta = new Vector2(Mathf.Round(900f * aspect), 900f);
                BuildNewsOnTemplate();
                var templateShadow = news.gameObject.AddComponent<Shadow>();
                templateShadow.effectColor = new Color(0, 0, 0, 0.6f);
                templateShadow.effectDistance = new Vector2(10, -10);
                return;
            }
            else
            {
                var fallback = UIKit.UISprite("paper");
                paper.sprite = fallback;
                paper.type = fallback != null && fallback.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                paper.color = fallback != null ? Color.white : new Color(0.93f, 0.89f, 0.8f);
            }
            var shadow = news.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.6f);
            shadow.effectDistance = new Vector2(10, -10);

            newsPaper = PaperText("Cabecera", "", 64, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.97f));
            newsPaper.fontStyle = FontStyle.Bold;
            Rule(0.85f);
            newsEdition = PaperText("Edicion", "", 24, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.79f), new Vector2(0.95f, 0.845f));
            Rule(0.787f);
            newsHeadline = PaperText("Titular", "", 54, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.78f));
            newsHeadline.fontStyle = FontStyle.Bold;
            newsHeadline.resizeTextForBestFit = true;
            newsHeadline.resizeTextMinSize = 34;
            newsHeadline.resizeTextMaxSize = 54;
            newsSubhead = PaperText("Bajada", "", 28, TextAnchor.MiddleCenter, new Vector2(0.08f, 0.53f), new Vector2(0.92f, 0.62f));
            newsSubhead.fontStyle = FontStyle.Italic;

            var photoFrame = UIKit.MakePanel("MarcoFoto", news, new Color(0.25f, 0.23f, 0.22f));
            photoFrame.raycastTarget = false;
            photoFrame.rectTransform.Stretch(new Vector2(0.05f, 0.08f), new Vector2(0.5f, 0.5f));
            newsPhoto = UIKit.Create("Foto", photoFrame.transform).gameObject.AddComponent<Image>();
            newsPhoto.raycastTarget = false;
            newsPhoto.preserveAspect = true;
            newsPhoto.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6));
            newsPhotoLabel = UIKit.MakeLabel("SinFoto", photoFrame.transform, Loc.T("FOTO", "PHOTO"), 30, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.35f));
            newsPhotoLabel.rectTransform.Stretch(Vector2.zero, Vector2.one);

            newsBody = PaperText("Cuerpo", "", 26, TextAnchor.UpperLeft, new Vector2(0.54f, 0.08f), new Vector2(0.95f, 0.5f));
            newsBody.lineSpacing = 1.15f;
        }

        static readonly Color ColumnPaper = new Color(0.96f, 0.85f, 0.72f, 0.96f);
        static readonly Color BandCream = new Color(0.99f, 0.94f, 0.84f);

        /// <summary>Rect en coordenadas normalizadas medidas desde arriba a la izquierda de newspaper.png.</summary>
        RectTransform Area(string name, float x0, float yTop, float x1, float yBottom, Color? backing = null)
        {
            RectTransform rt;
            if (backing.HasValue)
            {
                var img = UIKit.MakePanel(name, news, backing.Value);
                img.raycastTarget = false;
                rt = img.rectTransform;
            }
            else rt = UIKit.Create(name, news);
            rt.Stretch(new Vector2(x0, 1f - yBottom), new Vector2(x1, 1f - yTop));
            return rt;
        }

        Text AreaText(RectTransform area, int size, TextAnchor align, Color color, int pad = 8)
        {
            var t = UIKit.MakeLabel("Texto", area, "", size, align, color);
            t.rectTransform.Stretch(Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));
            return t;
        }

        void BuildNewsOnTemplate()
        {
            // Cabecera: dentro de la placa del centro.
            newsPaper = AreaText(Area("Cabecera", 0.29f, 0.05f, 0.71f, 0.135f), 40, TextAnchor.MiddleCenter, PaperInk, 4);
            newsPaper.fontStyle = FontStyle.Bold;
            newsPaper.resizeTextForBestFit = true;
            newsPaper.resizeTextMinSize = 24;
            newsPaper.resizeTextMaxSize = 40;
            // Noche y título de la noche, sobre los adornos de los costados.
            newsEdition = AreaText(Area("Edicion", 0.06f, 0.06f, 0.24f, 0.125f, ColumnPaper), 22, TextAnchor.MiddleCenter, PaperInk, 2);
            newsEditionRight = AreaText(Area("EdicionDer", 0.76f, 0.06f, 0.94f, 0.125f, ColumnPaper), 22, TextAnchor.MiddleCenter, PaperInk, 2);
            newsEditionRight.resizeTextForBestFit = true;
            newsEditionRight.resizeTextMinSize = 14;
            newsEditionRight.resizeTextMaxSize = 22;
            // Titular: en la franja oscura, en crema.
            newsHeadline = AreaText(Area("Titular", 0.05f, 0.19f, 0.95f, 0.25f), 46, TextAnchor.MiddleCenter, BandCream, 4);
            newsHeadline.fontStyle = FontStyle.Bold;
            newsHeadline.resizeTextForBestFit = true;
            newsHeadline.resizeTextMinSize = 24;
            newsHeadline.resizeTextMaxSize = 46;
            var hs = newsHeadline.gameObject.AddComponent<Shadow>();
            hs.effectColor = new Color(0.2f, 0.1f, 0.05f, 0.8f);
            hs.effectDistance = new Vector2(2, -2);
            // Bajada (izquierda) y cuerpo (derecha), con papel liso detrás para tapar los renglones dibujados.
            newsSubhead = AreaText(Area("Bajada", 0.045f, 0.275f, 0.28f, 0.56f, ColumnPaper), 26, TextAnchor.UpperLeft, PaperInk);
            newsSubhead.fontStyle = FontStyle.Italic;
            newsSubhead.resizeTextForBestFit = true;
            newsSubhead.resizeTextMinSize = 16;
            newsSubhead.resizeTextMaxSize = 26;
            newsBody = AreaText(Area("Cuerpo", 0.72f, 0.275f, 0.955f, 0.56f, ColumnPaper), 24, TextAnchor.UpperLeft, PaperInk);
            newsBody.resizeTextForBestFit = true;
            newsBody.resizeTextMinSize = 15;
            newsBody.resizeTextMaxSize = 24;
            // Foto: dentro del marco central.
            var frame = Area("MarcoFoto", 0.305f, 0.275f, 0.695f, 0.545f);
            newsPhoto = UIKit.Create("Foto", frame).gameObject.AddComponent<Image>();
            newsPhoto.raycastTarget = false;
            newsPhoto.preserveAspect = true;
            newsPhoto.rectTransform.Stretch(Vector2.zero, Vector2.one);
            newsPhotoLabel = UIKit.MakeLabel("SinFoto", frame, Loc.T("FOTO", "PHOTO"), 30, TextAnchor.MiddleCenter, new Color(0.3f, 0.2f, 0.15f, 0.5f));
            newsPhotoLabel.rectTransform.Stretch(Vector2.zero, Vector2.one);
        }

        Text PaperText(string name, string text, int size, TextAnchor align, Vector2 min, Vector2 max)
        {
            var t = UIKit.MakeLabel(name, news, text, size, align, PaperInk);
            t.rectTransform.Stretch(min, max);
            return t;
        }

        void Rule(float y)
        {
            var line = UIKit.MakePanel("Linea", news, PaperInk);
            line.raycastTarget = false;
            line.rectTransform.Stretch(new Vector2(0.05f, y), new Vector2(0.95f, y), new Vector2(0, -2), new Vector2(0, 2));
        }

        /// <summary>Cartel con clic para seguir.</summary>
        /// <param name="art">Ilustración de fondo (null = fondo oscuro liso).</param>
        public void Open(string heading, string sub, Action closed, Sprite art = null)
        {
            Show(heading, sub, art, false);
            onClose = closed;
            buttonActions = null;
            SetButtons(null);
        }

        /// <summary>Cartel con botones (p. ej. "Siguiente noche" / "Volver al menú").</summary>
        public void OpenWithButtons(string heading, string sub, Sprite art, string[] labels, Action[] actions)
        {
            Show(heading, sub, art, false);
            onClose = null;
            buttonActions = actions;
            SetButtons(labels);
        }

        /// <summary>Diario del comienzo de la noche (estilo portada).</summary>
        public void OpenNews(string paperName, string edition, NewsItem item, Sprite photo, Sprite art, Action closed)
        {
            // Con el arte del diario, la noche va a la izquierda y el título a la derecha.
            if (newsEditionRight != null)
            {
                int dot = edition.IndexOf(" · ", StringComparison.Ordinal);
                newsEditionRight.text = dot >= 0 ? edition.Substring(dot + 3) : "";
                if (dot >= 0) edition = edition.Substring(0, dot);
            }
            Show("", "", art, true);
            veil.SetActive(true);
            ((RectTransform)veil.transform).Stretch(Vector2.zero, Vector2.one);
            veil.GetComponent<Image>().color = new Color(0, 0, 0, 0.65f);
            newsPaper.text = string.IsNullOrEmpty(paperName) ? "LA GACETA NOCTURNA" : paperName;
            newsEdition.text = edition;
            newsHeadline.text = item?.headline ?? "";
            newsSubhead.text = item?.subhead ?? "";
            newsBody.text = item?.body ?? "";
            newsPhoto.sprite = photo;
            newsPhoto.gameObject.SetActive(photo != null);
            newsPhotoLabel.gameObject.SetActive(photo == null);
            onClose = closed;
            buttonActions = null;
            SetButtons(null);
            help.text = Loc.T("Clic para abrir el restaurante", "Click to open the restaurant");
        }

        void Show(string heading, string sub, Sprite art, bool newsMode)
        {
            background.sprite = art;
            background.color = art != null ? Color.white : new Color(0.04f, 0.03f, 0.06f, 0.97f);
            veil.SetActive(art != null);
            ((RectTransform)veil.transform).Stretch(new Vector2(0, 0.26f), new Vector2(1, 0.72f));
            veil.GetComponent<Image>().color = new Color(0, 0, 0, 0.6f);
            news.gameObject.SetActive(newsMode);
            title.gameObject.SetActive(!newsMode);
            subtitle.gameObject.SetActive(!newsMode);
            title.text = heading;
            subtitle.text = sub;
            help.text = Loc.T("Clic para continuar", "Click to continue");
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            openedFrame = Time.frameCount;
        }

        void SetButtons(string[] labels)
        {
            int count = labels?.Length ?? 0;
            while (buttons.Count < count)
            {
                int index = buttons.Count;
                var b = UIKit.MakeButton("Boton" + index, buttonsRow, "", UIKit.Hex("#C0392B"), Color.white, () => Press(index), 30);
                buttons.Add(b);
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                buttons[i].gameObject.SetActive(i < count);
                if (i < count) UIKit.LabelOf(buttons[i]).text = labels[i];
            }
            clickArea.enabled = count == 0;
            help.gameObject.SetActive(count == 0);
        }

        void Press(int index)
        {
            if (!IsOpen || buttonActions == null || index >= buttonActions.Length) return;
            var action = buttonActions[index];
            root.gameObject.SetActive(false);
            buttonActions = null;
            action?.Invoke();
        }

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame || Time.timeScale == 0f) return;
            var kb = Keyboard.current;
            if (kb == null || !(kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return;
            if (buttonActions != null) Press(0);
            else Close();
        }

        void Close()
        {
            if (!IsOpen || Time.frameCount == openedFrame || buttonActions != null) return;
            root.gameObject.SetActive(false);
            var cb = onClose;
            onClose = null;
            cb?.Invoke();
        }
    }
}
