// §18 타워
//   · 플레이어를 공격하지 않음 (Rule 6), 적 유닛만
//   · Target Priority: Brute → 먼저 진입한 유닛 → 근접 → 원거리
//   · 공격: 초당 1회, 단일 — 1회 피해 = S07 Gatling 총 피해의 절반 (MatchRuleConfig.TowerDamage). 연속 타격 보너스는 기본 0
//   · 자유 이동전: 우선순위 소환수 → 미니언 → 플레이어. 사거리 안에 같은 편 유닛이 있으면 플레이어는 맞지 않는다

using SpellboundVR.Contracts;
using SpellboundVR.Core;
using UnityEngine;

namespace SpellboundVR.Combat
{
    public static class TowerAI
    {
        public static void Tick(MatchSimulation sim, StructureState tower, float dt)
        {
            if (tower.IsNexus || !tower.Alive) return;
            if (tower.IsFrozen(sim.Time)) return; // H01 프리즈: 공격 정지

            var rules = sim.Rules;
            int self = tower.Index;
            float now = sim.Time;
            float rangeSq = (rules.TowerRange + tower.Radius) * (rules.TowerRange + tower.Radius);

            // 사거리 진입 시각 갱신 + 우선순위 대상 선택
            int bestId = 0;
            int bestGroup = int.MaxValue;
            float bestEntered = float.MaxValue;
            int bestPriority = int.MaxValue;
            var units = sim.Units;
            for (int i = 0; i < units.Length; i++)
            {
                var u = units[i];
                if (!u.Active || u.Dead || u.Team == tower.Team || u.IsStructure) continue; // §11 타워 → 설치물 ✕
                bool inRange = (u.Position - tower.Position).sqrMagnitude <= rangeSq;
                if (!inRange)
                {
                    u.EnteredTowerRangeTime[self] = -1f;
                    continue;
                }
                if (u.EnteredTowerRangeTime[self] < 0f) u.EnteredTowerRangeTime[self] = now;

                int group = sim.Arena.IsFree ? (u.TargetKindSelf == TargetKind.Summon ? 0 : 1) : u.Kind == MinionKind.Brute ? 0 : 1;
                int priority = u.Def.TowerTargetPriority;
                float entered = u.EnteredTowerRangeTime[self];
                bool better = group < bestGroup ||
                              (group == bestGroup && entered < bestEntered - 1e-4f) ||
                              (group == bestGroup && Mathf.Abs(entered - bestEntered) <= 1e-4f && priority < bestPriority);
                if (better)
                {
                    bestId = u.Id;
                    bestGroup = group;
                    bestEntered = entered;
                    bestPriority = priority;
                }
            }

            if (bestId == 0 && sim.Arena.IsFree)
            {
                // 자유 이동전: 유닛이 없으면 사거리 안의 상대 플레이어
                for (int t = 0; t < sim.Arena.TeamCount; t++)
                {
                    var enemy = (Team)t;
                    if (TeamUtil.Allied(enemy, tower.Team) || !sim.IsPlayerAlive(enemy)) continue;
                    if ((sim.GetPlayerPosition(enemy) - tower.Position).sqrMagnitude > rangeSq) continue;
                    bestId = TeamUtil.PlayerId(enemy);
                    break;
                }
            }

            tower.AttackTimer -= dt;
            if (bestId == 0)
            {
                tower.ComboCount = 0;
                tower.LastTargetId = 0;
                if (tower.AttackTimer < 0f) tower.AttackTimer = 0f;
                return;
            }
            if (tower.AttackTimer > 0f) return;

            tower.AttackTimer += 1f / Mathf.Max(0.1f, rules.TowerAttacksPerSecond);
            tower.ComboCount = bestId == tower.LastTargetId ? Mathf.Min(tower.ComboCount + 1, rules.TowerComboMaxStacks) : 0;
            tower.LastTargetId = bestId;
            tower.ShotCount++;

            float dmg = rules.TowerDamage * (1f + tower.ComboCount * rules.TowerComboBonusPerHit);
            if (tower.IsBuffed(now)) dmg *= tower.BuffAttack; // S09 타워 버프
            var ctx = new DamageContext
            {
                SpellId = 0,
                AttackerTeam = tower.Team,
                AttackerKind = TargetKind.Tower,
                AttackerId = tower.Id,
                TargetKind = TeamUtil.IsPlayerId(bestId) ? TargetKind.Player : sim.FindUnit(bestId).TargetKindSelf,
                TargetId = bestId,
                BaseDamage = dmg,
                IsPlayerSkill = false,
                FocusBonusMultiplier = 1f,
            };
            sim.Resolver.ResolveDamage(ctx);
        }
    }
}
