using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastService
{
    /// <summary>
    /// Recorre una conversación (lista de nodos). Aplica confianza y flags, salta líneas cuyos
    /// requisitos no se cumplen y, si una línea tiene "order", pausa para cocinar y después sigue.
    /// </summary>
    public class DialogueRunner
    {
        /// <summary>(plato, cliente o vacío, continuar). Se llama cuando una línea con pedido termina.</summary>
        public event Action<string, string, Action> OrderRequested;

        /// <summary>(id de quien habla, expresión o vacío). Se llama al mostrar cada línea.</summary>
        public event Action<string, string> LineShown;

        readonly GameDatabase db;
        readonly GameState state;
        readonly DialogueView view;
        readonly List<ChoiceDef> visibleChoices = new List<ChoiceDef>();
        readonly List<string> choiceLabels = new List<string>();

        ConversationDef conversation;
        NodeDef node;
        Action onFinished;

        static readonly Color SystemColor = new Color(0.95f, 0.78f, 0.35f);
        static readonly Color NarratorColor = new Color(0.78f, 0.76f, 0.82f);

        public bool IsRunning => conversation != null;

        public DialogueRunner(GameDatabase db, GameState state, DialogueView view)
        {
            this.db = db;
            this.state = state;
            this.view = view;
            view.ContinuePressed += OnContinue;
            view.ChoicePressed += OnChoice;
        }

        public void Play(ConversationDef conv, Action finished)
        {
            if (conv == null || conv.nodes == null || conv.nodes.Length == 0)
            {
                finished?.Invoke();
                return;
            }
            conversation = conv;
            onFinished = finished;
            Show(conv.nodes[0]);
        }

        /// <summary>Intercala otra conversación en medio de la actual (p. ej. reacción a la comida) y luego sigue.</summary>
        public void Interject(ConversationDef conv, Action after)
        {
            if (conversation == null || conv == null || conv.nodes == null || conv.nodes.Length == 0)
            {
                after?.Invoke();
                return;
            }
            var savedConversation = conversation;
            var savedNode = node;
            var savedFinished = onFinished;
            conversation = conv;
            onFinished = () =>
            {
                conversation = savedConversation;
                node = savedNode;
                onFinished = savedFinished;
                after?.Invoke();
            };
            Show(conv.nodes[0]);
        }

        void Show(NodeDef n)
        {
            // Saltar líneas cuyos requisitos no se cumplen (p. ej. deducciones sin las pistas necesarias).
            int guard = 0;
            while (n != null && !state.Meets(n.requires, n.requiresAny) && guard++ < 500)
            {
                if (string.IsNullOrEmpty(n.next)) { End(); return; }
                n = Find(n.next);
            }
            if (n == null) { End(); return; }

            node = n;
            state.SetFlag(n.setFlag);

            visibleChoices.Clear();
            choiceLabels.Clear();
            if (n.choices != null)
                foreach (var choice in n.choices)
                    if (IsAvailable(choice))
                    {
                        visibleChoices.Add(choice);
                        choiceLabels.Add(Format(choice.text));
                    }

            LineShown?.Invoke(n.speaker, n.expression);
            ResolveSpeaker(n.speaker, out var speakerName, out var color, out var body);
            view.Show(speakerName, color, Format(n.text), choiceLabels, body);
        }

        string Format(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text.Replace("{nombre}", state.PlayerName);
        }

        void ResolveSpeaker(string speakerId, out string speakerName, out Color color, out Color? body)
        {
            body = null;
            if (string.IsNullOrEmpty(speakerId))
            {
                speakerName = "";
                color = Color.gray;
                body = NarratorColor;
                return;
            }
            if (speakerId == "system")
            {
                speakerName = "";
                color = SystemColor;
                body = SystemColor;
                return;
            }
            if (speakerId == "player")
            {
                speakerName = string.IsNullOrEmpty(state.PlayerName) ? Loc.T("Vos", "You") : state.PlayerName;
                color = UIKit.Hex("#F2C14E");
                return;
            }
            var c = db.GetCharacter(speakerId);
            speakerName = c != null ? c.name : speakerId;
            color = c != null ? GameDatabase.ParseColor(c.color, Color.white) : Color.white;
        }

        string TargetOf(ChoiceDef c) => string.IsNullOrEmpty(c.target) ? conversation.owner : c.target;

        bool IsAvailable(ChoiceDef c)
        {
            if (c.minTrust > 0 && state.GetTrust(TargetOf(c)) < c.minTrust) return false;
            if (!string.IsNullOrEmpty(c.requireFlag) && !state.HasFlag(c.requireFlag)) return false;
            return true;
        }

        void OnContinue()
        {
            if (conversation == null) return;
            ContinueTo(node.next);
        }

        void OnChoice(int index)
        {
            if (conversation == null || index < 0 || index >= visibleChoices.Count) return;
            var choice = visibleChoices[index];
            state.AddTrust(TargetOf(choice), choice.trust);
            state.SetFlag(choice.setFlag);
            ContinueTo(choice.next);
        }

        void ContinueTo(string nextId)
        {
            if (!string.IsNullOrEmpty(node.order) && OrderRequested != null)
            {
                var order = node.order;
                view.Hide();
                OrderRequested(order, node.customer, () => GoTo(nextId));
                return;
            }
            GoTo(nextId);
        }

        NodeDef Find(string id)
        {
            foreach (var n in conversation.nodes)
                if (n.id == id) return n;
            Debug.LogWarning($"[Diálogo] '{conversation.id}': no existe el nodo '{id}'");
            return null;
        }

        void GoTo(string nodeId)
        {
            if (conversation == null) return;
            if (string.IsNullOrEmpty(nodeId)) { End(); return; }
            Show(Find(nodeId));
        }

        /// <summary>Corta la conversación sin avisar a quien la empezó (p. ej. servir durante la charla ambiental).</summary>
        public void Abort()
        {
            conversation = null;
            node = null;
            onFinished = null;
            view.Hide();
        }

        void End()
        {
            var callback = onFinished;
            conversation = null;
            node = null;
            onFinished = null;
            view.Hide();
            callback?.Invoke();
        }
    }
}
