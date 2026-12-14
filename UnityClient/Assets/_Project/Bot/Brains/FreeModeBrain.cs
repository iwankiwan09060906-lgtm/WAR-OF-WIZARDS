// 자유 이동전 봇 두뇌 (AI 서버 · VLM 없이)
//   이동: 아군 미니언 선두 조금 뒤를 따라 전진, 체력이 낮으면 진영으로 물러난다. 좌우로 조금씩 흔들어 피한다.
//   시전: 간격마다 Ready 슬롯 하나 — 가까운 상대 플레이어, 없으면 가장 앞선 적 유닛(없으면 상대 타워) 지점을 노린다.

using System.Collections.Generic;
using SpellboundVR.Combat;
using SpellboundVR.Contracts;
using SpellboundVR.Deck;
using SpellboundVR.Spells;
using SpellboundVR.Utils;
using UnityEngine;

namespace SpellboundVR.Bot
{
    public sealed class FreeModeBrain : IBotBrain, IWorldAwareBrain
    {
        private const float MoveStep = 1.2f;       // 한 번 옮기는 거리 (0.25초마다 → 약 4.8m/s)
        private const float MoveInterval = 0.25f;
        private const float PlayerAimRange = 22f;
        private const float RetreatHp = 0.35f;
        private const float SiegeAimRange = 18f;
        /// <summary>BotConfig 시전 간격에 곱한다 — 자유 이동전은 플레이어가 쉽게 쓰러지는 대신 더 자주 싸운다</summary>
        private const float CastPace = 0.6f;

        private static readonly List<int> s_units = new List<int>(64);

        private readonly Team _team;
        private readonly int[] _deck;
        private readonly SpellCatalog _catalog;
        private readonly BotConfig _config;
        private readonly DeterministicRandom _rng;
        private MatchSimulation _sim;
        private float _nextCast = -1f, _nextMove = -1f, _nextSway = -1f, _lastTime;
        private float _sway;

        public FreeModeBrain(Team team, int[] deck, SpellCatalog catalog, BotConfig config, uint seed)
        {
            _team = team;
            _deck = deck;
            _catalog = catalog;
            _config = config;
            _rng = new DeterministicRandom(seed);
        }

        public void Observe(MatchSimulation sim, Team team) => _sim = sim;

        public void Tick(in BotObservation obs, ref BotCommand cmd)
        {
            if (_sim == null) return;
            float t = obs.MatchTimeSeconds;
            if (t < _lastTime) _nextCast = _nextMove = _nextSway = -1f; // 새 경기
            _lastTime = t;
            var self = _sim.Players[(int)_team];
            if (!self.Alive) return;

            if (t >= _nextMove)
            {
                _nextMove = t + MoveInterval;
                if (t >= _nextSway)
                {
                    _nextSway = t + _rng.Range(1.5f, 4f);
                    _sway = _rng.Range(-0.6f, 0.6f) * _sim.Arena.FieldHalfWidth;
                }
                Vector2 here = _sim.GetPlayerPosition(_team);
                Vector2 goal = MoveGoal(self);
                Vector2 delta = goal - here;
                float dist = delta.magnitude;
                if (dist > 0.5f)
                {
                    cmd.HasMoveRequest = true;
                    cmd.MoveRequest = new MoveRequest { Direction = 0, Target = here + delta * (Mathf.Min(dist, MoveStep) / dist) };
                }
            }

            if (_nextCast < 0f) _nextCast = t + _rng.Range(_config.CastIntervalMin, _config.CastIntervalMax) * CastPace;
            if (t >= _nextCast)
            {
                _nextCast = t + _rng.Range(_config.CastIntervalMin, _config.CastIntervalMax) * CastPace;
                int slot = PickReadySlot(obs.SelfSlotReadyMask);
                if (slot >= 0)
                {
                    cmd.HasCastRequest = true;
                    cmd.CastRequest = new SpellCastRequest
                    {
                        SpellId = _deck[slot],
                        SlotIndex = slot,
                        TargetColumn = Column.Center,
                        TargetDepth = 0.5f,
                        TargetPoint = AimPoint(_catalog.Get(_deck[slot])),
                    };
                }
            }
        }

        /// <summary>
        /// 아군 선두 2m 뒤 (없으면 진영 앞 1/4), 체력이 낮으면 진영. 아군이 상대 구조물에 붙었으면
        /// 그 구조물을 칠 수 있는 거리까지 들어간다 (타워는 아군 유닛을 먼저 노린다). 좌우는 흔들기
        /// </summary>
        private Vector2 MoveGoal(PlayerState self)
        {
            var arena = _sim.Arena;
            var enemy = Core.TeamUtil.Opponent(_team);
            Vector2 basePos = arena.BasePosition(_team), fwd = arena.SeatForward(_team);
            float along = arena.FieldLength * 0.25f;
            if (self.Hp > self.MaxHp * RetreatHp)
            {
                float front = 0f;
                _sim.CollectTeamUnits(_team, false, s_units);
                for (int i = 0; i < s_units.Count; i++)
                    if (_sim.TryGetUnitInfo(s_units[i], out Vector2 p, out _, out _))
                        front = Mathf.Max(front, Vector2.Dot(p - basePos, fwd));
                along = Mathf.Max(along, front - 2f);
                float siege = Vector2.Dot(SiegeTarget(enemy) - basePos, fwd) - arena.TowerReach + 1.5f;
                if (front >= siege) along = Mathf.Max(along, siege);
            }
            else along = 1f;
            Vector2 goal = basePos + fwd * along;
            goal.x = _sway;
            return arena.ClampFreeMove(_team, goal, _sim.Defense.TowerAlive(enemy));
        }

        /// <summary>지금 칠 수 있는 상대 구조물 자리 — 타워, 무너졌으면 넥서스</summary>
        private Vector2 SiegeTarget(Team enemy) => _sim.Arena.StructurePosition(enemy, !_sim.Defense.TowerAlive(enemy));

        /// <summary>노릴 지점 — 사거리 안 상대, 없으면 가장 앞선 적 유닛, 없으면 상대 타워</summary>
        private Vector2 AimPoint(SpellDefinition def)
        {
            Vector2 here = _sim.GetPlayerPosition(_team);
            var enemy = Core.TeamUtil.Opponent(_team);
            if (def != null && (def.Targeting == SpellTargeting.Summon || def.Targeting == SpellTargeting.Structure))
                return here + _sim.Arena.SeatForward(_team) * 10f;
            Vector2 structure = SiegeTarget(enemy);
            bool canSiege = (structure - here).magnitude < SiegeAimRange; // 스킬은 거리와 상관없이 구조물에 들어간다
            if (_sim.IsPlayerAlive(enemy))
            {
                Vector2 p = _sim.GetPlayerPosition(enemy);
                float range = canSiege ? 10f : PlayerAimRange; // 구조물을 칠 수 있으면 가까운 상대만 먼저
                if ((p - here).sqrMagnitude < range * range) return p;
            }
            if (canSiege) return structure;
            _sim.CollectTeamUnits(enemy, false, s_units);
            float best = float.MaxValue;
            Vector2 aim = structure;
            for (int i = 0; i < s_units.Count; i++)
            {
                if (!_sim.TryGetUnitInfo(s_units[i], out Vector2 p, out _, out _)) continue;
                float d = (p - here).sqrMagnitude;
                if (d < best) { best = d; aim = p; }
            }
            return aim;
        }

        private int PickReadySlot(byte mask)
        {
            int count = 0;
            for (int i = 0; i < DeckData.SlotCount; i++) if ((mask & (1 << i)) != 0) count++;
            if (count == 0) return -1;
            int k = _rng.Range(0, count);
            for (int i = 0; i < DeckData.SlotCount; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                if (k-- == 0) return i;
            }
            return -1;
        }
    }
}
