using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastService
{
    /// <summary>
    /// Recorre una conversación (lista de nodos). Aplica confianza y flags de las respuestas,
    /// filtra respuestas por confianza mínima / flags, y al terminar devuelve el plato pedido (si hubo).
    /// </summary>
    public class DialogueRunner
    {
        readonly GameDatabase db;
        readonly GameState state;
        readonly DialogueView view;
        readonly List<ChoiceDef> visibleChoices = new List<ChoiceDef>();
        readonly List<string> choiceLabels = new List<string>();

        ConversationDef conversation;
        NodeDef node;
        string pendingOrder;
        Action<string> onFinished;

        public bool IsRunning => conversation != null;

        public DialogueRunner(GameDatabase db, GameState state, DialogueView view)
        {
            this.db = db;
            this.state = state;
            this.view = view;
            view.ContinuePressed += OnContinue;
            view.ChoicePressed += OnChoice;
        }

        public void Play(ConversationDef conv, Action<string> finished)
        {
            if (conv == null || conv.nodes == null || conv.nodes.Length == 0)
            {
                finished?.Invoke(null);
                return;
            }
            conversation = conv;
            onFinished = finished;
            pendingOrder = null;
            Show(conv.nodes[0]);
        }

        void Show(NodeDef n)
        {
            node = n;
            state.SetFlag(n.setFlag);
            if (!string.IsNullOrEmpty(n.order)) pendingOrder = n.order;

            visibleChoices.Clear();
            choiceLabels.Clear();
            if (n.choices != null)
                foreach (var choice in n.choices)
                    if (IsAvailable(choice))
                    {
                        visibleChoices.Add(choice);
                        choiceLabels.Add(choice.text);
                    }

            ResolveSpeaker(n.speaker, out var speakerName, out var color);
            view.Show(speakerName, color, n.text, choiceLabels);
        }

        void ResolveSpeaker(string speakerId, out string speakerName, out Color color)
        {
            if (string.IsNullOrEmpty(speakerId))
            {
                speakerName = "";
                color = Color.gray;
                return;
            }
            if (speakerId == "player")
            {
                speakerName = "Tú";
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
            GoTo(node.next);
        }

        void OnChoice(int index)
        {
            if (conversation == null || index < 0 || index >= visibleChoices.Count) return;
            var choice = visibleChoices[index];
            state.AddTrust(TargetOf(choice), choice.trust);
            state.SetFlag(choice.setFlag);
            GoTo(choice.next);
        }

        void GoTo(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId))
            {
                End();
                return;
            }
            foreach (var n in conversation.nodes)
                if (n.id == nodeId)
                {
                    Show(n);
                    return;
                }
            Debug.LogWarning($"[Diálogo] '{conversation.id}': no existe el nodo '{nodeId}'");
            End();
        }

        void End()
        {
            var callback = onFinished;
            var order = pendingOrder;
            conversation = null;
            node = null;
            onFinished = null;
            pendingOrder = null;
            view.Hide();
            callback?.Invoke(order);
        }
    }
}
