using SpellboundVR.Combat;
using SpellboundVR.Contracts;
using SpellboundVR.Deck;
using SpellboundVR.Spells;

namespace SpellboundVR.Network
{
    // Slot IDs stay stable for input and networking. RotationIndex is the position in the hand/queue.
    public static class HandRotationService
    {
        public static void Initialize(PlayerState player, int[] deck, SpellCatalog catalog)
        {
            for (int i = 0; i < DeckData.SlotCount; i++)
            {
                int id = deck != null && i < deck.Length ? deck[i] : 0;
                var definition = id > 0 ? catalog.Get(id) : null;
                player.Slots[i] = new SlotRuntime
                {
                    SpellId = id,
                    RotationIndex = (byte)i,
                    ManaCost = definition != null ? (byte)definition.ManaCost : (byte)0,
                    State = definition != null ? SlotState.Ready : SlotState.Disabled,
                };
            }
            MoveDisabledToBack(player);
        }

        public static SlotState GetState(PlayerState player, int slot)
        {
            ref readonly var card = ref player.Slots[slot];
            if (card.SpellId <= 0 || card.State == SlotState.Disabled) return SlotState.Disabled;
            if (card.RotationIndex >= PlayerState.HandSize) return SlotState.Queued;
            return player.Mana >= card.ManaCost ? SlotState.Ready : SlotState.InsufficientMana;
        }

        public static void Consume(PlayerState player, int slot, int manaCost)
        {
            player.Mana -= manaCost;
            SendToBack(player, slot);
            MoveDisabledToBack(player);
        }

        public static void SetDisabled(PlayerState player, int slot)
        {
            player.Slots[slot].State = SlotState.Disabled;
            SendToBack(player, slot);
        }

        private static void MoveDisabledToBack(PlayerState player)
        {
            for (int i = 0; i < DeckData.SlotCount; i++)
                if (player.Slots[i].State == SlotState.Disabled) SendToBack(player, i);
        }

        private static void SendToBack(PlayerState player, int slot)
        {
            byte previous = player.Slots[slot].RotationIndex;
            for (int i = 0; i < DeckData.SlotCount; i++)
                if (player.Slots[i].RotationIndex > previous) player.Slots[i].RotationIndex--;
            player.Slots[slot].RotationIndex = DeckData.SlotCount - 1;
        }
    }
}
