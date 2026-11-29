// 8슬롯 상태를 클라이언트 입력과 룬 인식기에 전달한다.

using System;
using SpellboundVR.Contracts;

namespace SpellboundVR.Deck
{
    public sealed class EightSlotDeckManager : IDisposable
    {
        private readonly SlotState[] _states = new SlotState[DeckData.SlotCount];
        private readonly IGameEvents _events;

        public EightSlotDeckManager(DeckData deck, IGameEvents events)
        {
            Deck = deck;
            _events = events;
            for (int i = 0; i < DeckData.SlotCount; i++)
            {
                _states[i] = SlotState.Disabled; // 서버 상태 수신 전에는 시전 불가
            }
            _events.OnSlotStateChanged += HandleSlotState;
        }

        public DeckData Deck { get; }

        /// <summary>슬롯 상태가 바뀔 때마다 (후보 재구성 트리거)</summary>
        public event Action OnChanged;

        public SlotState GetState(int slot) => slot >= 0 && slot < DeckData.SlotCount ? _states[slot] : SlotState.Disabled;

        public bool IsReady(int slot) => GetState(slot) == SlotState.Ready;

        public int GetSpellId(int slot) => Deck[slot];

        public int FindSlot(int spellId) => Deck.IndexOf(spellId);

        public int ReadyCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < DeckData.SlotCount; i++) if (_states[i] == SlotState.Ready) n++;
                return n;
            }
        }

        private void HandleSlotState(int slot, SlotState state)
        {
            if (slot < 0 || slot >= DeckData.SlotCount) return;
            if (_states[slot] == state) return;
            _states[slot] = state;
            OnChanged?.Invoke();
        }

        public void Dispose()
        {
            _events.OnSlotStateChanged -= HandleSlotState;
        }
    }
}
