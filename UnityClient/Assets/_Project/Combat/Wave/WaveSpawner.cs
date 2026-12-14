// §15 미니언 웨이브 — 15초마다 각 진영 레인 3개에 Melee ×1 + Ranged ×1씩 (총 6), 3번째 웨이브마다 Brute ×1 (waveIndex % 3 == 0, 레인 순환)
// 유닛은 스폰 시 열(레인)을 배정받는다. 상한 도달 시 그 진영 웨이브는 스킵(누적 금지).
// 4인 개인전: 살아 있는 상대에게 가는 레인에만 나온다 (진영당 최대 3레인 — 1:1 과 같은 수).
// 다인전(가운데를 채운 정N각형, ArenaGeometry.FilledPolygon): 살아 있는 상대 모두에게 레인마다 나온다.

using SpellboundVR.Contracts;
using SpellboundVR.Core;
using UnityEngine;

namespace SpellboundVR.Combat
{
    public sealed class WaveSpawner
    {
        private float _timer;

        public int WaveIndex { get; private set; }

        public float NextWaveIn => _timer < 0f ? 0f : _timer;

        public void Reset(Core.MatchRuleConfig rules)
        {
            WaveIndex = 0;
            _timer = rules.FirstWaveDelay;
        }

        public bool NextIsBrute(Core.MatchRuleConfig rules)
        {
            return rules.BruteEveryNWaves > 0 && (WaveIndex + 1) % rules.BruteEveryNWaves == 0;
        }

        public void Tick(MatchSimulation sim, float dt)
        {
            _timer -= dt;
            if (_timer > 0f) return;
            _timer += Mathf.Max(1f, sim.Rules.WaveInterval);
            WaveIndex++;
            for (int t = 0; t < sim.Arena.TeamCount; t++)
            {
                var team = (Team)t;
                if (TeamUtil.Side(team) != team) continue; // 2대2: 웨이브는 편마다 하나 — 짝 중 한 명이라도 살아 있으면
                if (sim.IsPlayerAlive(team) || (sim.Arena.IsTeam2 && sim.IsPlayerAlive(TeamUtil.Partner(team)))) SpawnWave(sim, team);
            }
        }

        private void SpawnWave(MatchSimulation sim, Team team)
        {
            var rules = sim.Rules;
            if (!AliveUnitLimiter.CanSpawn(sim, team))
            {
                Debug.Log($"[WaveSpawner] {team} 웨이브 {WaveIndex} 스킵 — 생존 상한 {rules.MaxAliveUnitsPerTeam}");
                return;
            }

            for (int c = 0; c < sim.Arena.ColumnSlots; c++) // 다인전은 상대마다 열 (시연 전장은 모든 상대에게 레인)
            {
                if (sim.Arena.IsFree && c != 1) continue; // 자유 이동전: 가운데 레인 하나로만 (수는 MatchRuleConfig.ApplyFreeRules)
                if (!sim.Arena.ColumnValid(team, (Contracts.Column)c)) continue; // 다인전 3명: 가운데 열은 없다
                int lane = sim.Arena.IsDuel ? c : sim.Arena.ResolveLane(team, (Contracts.Column)c);
                if (!sim.IsLaneOpen(team, lane) || !sim.Arena.IsSpawnLane(team, lane)) continue; // 다인전은 좌 · 우 이웃 레인만
                int order = 0;
                for (int i = 0; i < rules.MeleePerLane; i++, order++)
                    TrySpawn(sim, team, MinionKind.Melee, lane, order);
                for (int i = 0; i < rules.RangedPerLane; i++, order++)
                    TrySpawn(sim, team, MinionKind.Ranged, lane, order);
            }
            if (rules.BruteEveryNWaves > 0 && WaveIndex % rules.BruteEveryNWaves == 0)
            {
                // 레인 순환 — 닫힌 레인(탈락한 상대)은 건너뛴다
                int start = WaveIndex / rules.BruteEveryNWaves;
                for (int i = 0; i < 3; i++)
                {
                    int c = sim.Arena.IsFree ? 1 : (start + i) % 3;
                    if (!sim.Arena.ColumnValid(team, (Contracts.Column)c)) continue;
                    int lane = sim.Arena.IsDuel ? c : sim.Arena.ResolveLane(team, (Contracts.Column)c);
                    if (!sim.IsLaneOpen(team, lane) || !sim.Arena.IsSpawnLane(team, lane)) continue;
                    TrySpawn(sim, team, MinionKind.Brute, lane, 2);
                    break;
                }
            }
        }

        private static void TrySpawn(MatchSimulation sim, Team team, MinionKind kind, int lane, int order)
        {
            if (!AliveUnitLimiter.CanSpawn(sim, team)) return;
            Vector2 pos = sim.Arena.SpawnPosition(team, lane);
            pos += sim.Arena.ColumnAxis(team) * ((order % 2 == 0) ? -0.4f : 0.4f);
            if (sim.Arena.IsFree) pos -= sim.Arena.SeatForward(team) * (order / 2 * 0.9f); // 한 레인에 6기 — 두 줄로 세운다
            sim.SpawnUnit(team, sim.GetMinionDefinition(kind), lane, pos, sim.Arena.IsFree ? sim.Rules.FreeMinionHpScale : 1f, out _);
        }
    }
}
