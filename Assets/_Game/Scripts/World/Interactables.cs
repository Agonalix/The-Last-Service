using UnityEngine;

namespace LastService
{
    /// <summary>Algo con lo que el jugador puede interactuar al acercarse (E = principal, F = secundaria).</summary>
    public abstract class Interactable
    {
        public Transform Anchor { get; protected set; }
        public float Range { get; protected set; } = 1.3f;
        public abstract bool Available { get; }
        public abstract string Prompt { get; }
        public abstract void Primary();
        public virtual void Secondary() { }
    }

    /// <summary>Cliente en la barra: charla, pide un plato, reacciona a la comida.</summary>
    public class CounterCustomer : Interactable
    {
        readonly Game game;
        readonly CharacterDef character;
        readonly CounterSlotDef slot;
        bool served;

        public CounterCustomer(Game game, CharacterDef character, CounterSlotDef slot, Transform anchor)
        {
            this.game = game;
            this.character = character;
            this.slot = slot;
            Anchor = anchor;
        }

        public string Label => served ? $"{character.name}\n<size=18>(comiendo)</size>" : character.name;

        public override bool Available => !served || !string.IsNullOrEmpty(slot.afterServed);

        public override string Prompt => $"[E] Hablar con {character.name}";

        public override void Primary()
        {
            if (served)
            {
                game.PlayConversation(slot.afterServed, null);
                return;
            }

            game.PlayConversation(slot.conversation, order =>
            {
                if (string.IsNullOrEmpty(order)) return;
                game.StartCooking(order, character, result =>
                {
                    served = true;
                    game.PlayReaction(character, result);
                });
            });
        }
    }

    /// <summary>Mesa con dos personas: E escucha su charla, F interviene con una respuesta pregrabada.</summary>
    public class EavesdropTable : Interactable
    {
        readonly Game game;
        readonly TableDef table;
        bool listened;

        public EavesdropTable(Game game, TableDef table, Transform anchor)
        {
            this.game = game;
            this.table = table;
            Anchor = anchor;
            Range = 2.2f;
        }

        bool CanIntervene => listened && !string.IsNullOrEmpty(table.interact);

        public override bool Available => true;

        public override string Prompt => CanIntervene
            ? "[E] Escuchar de nuevo      [F] Intervenir"
            : "[E] Escuchar la conversación";

        public override void Primary()
        {
            game.PlayConversation(table.listen, _ => listened = true);
        }

        public override void Secondary()
        {
            if (CanIntervene) game.PlayConversation(table.interact, null);
        }
    }
}
