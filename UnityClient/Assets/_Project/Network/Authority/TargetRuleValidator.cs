// §11 타겟팅 규칙 매트릭스 ★
//
// | 공격자 ↓ \ 대상 →  | 플레이어           | 미니언·소환수 | 설치물 | 타워 | 넥서스              |
// | 플레이어 스킬      | ○ (§12 피해 비율)  | ○ (지상 · 공중) | ○   | ✕   | ✕                   |
// | 미니언 · 소환수    | 상대 넥서스 파괴 후 ○ | ○          | ○     | ○   | 상대 타워 파괴 후 ○ |
// | 타워              | ✕                  | ○            | ✕     | —   | —                   |
// | 터렛              | ✕                  | ○            | ✕     | ✕   | ✕                   |

using SpellboundVR.Combat;
using SpellboundVR.Contracts;

namespace SpellboundVR.Network
{
    public sealed class TargetRuleValidator : ITargetRules
    {
        private readonly DefenseLayerState _defense;

        public TargetRuleValidator(DefenseLayerState defense)
        {
            _defense = defense;
        }

        /// <summary>
        /// 자유 이동전: 플레이어 스킬도 타워 · 넥서스를 치고(넥서스는 잠금 · 사거리 조건), 타워도 플레이어를 치며,
        /// 미니언 · 소환수는 넥서스 파괴 전에도 전장에 선 플레이어를 친다
        /// </summary>
        public bool FreeMode { get; set; }

        public bool IsTargetAllowed(TargetKind attackerKind, TargetKind targetKind)
        {
            switch (attackerKind)
            {
                case TargetKind.Player:
                    // Rule 5: 플레이어 스킬은 타워 · 넥서스에 데미지를 줄 수 없다 (소환된 설치물 — 터렛 · 소환탑은 맞는다)
                    return targetKind == TargetKind.Player || targetKind == TargetKind.Minion ||
                           targetKind == TargetKind.Summon || targetKind == TargetKind.Structure ||
                           (FreeMode && (targetKind == TargetKind.Tower || targetKind == TargetKind.Nexus));

                case TargetKind.Minion:
                case TargetKind.Summon:
                    return true; // 플레이어 · 넥서스 조건은 CanUnitAttackPlayer / IsNexusLocked가 추가 검증

                case TargetKind.Tower:
                case TargetKind.Structure:
                    // Rule 6: 타워 · 터렛은 플레이어를 공격하지 않는다 (자유 이동전의 타워는 예외 — 터렛은 그대로)
                    return targetKind == TargetKind.Minion || targetKind == TargetKind.Summon ||
                           (FreeMode && attackerKind == TargetKind.Tower && targetKind == TargetKind.Player);

                default:
                    return false; // 넥서스는 공격하지 않는다
            }
        }

        /// <summary>Rule 7: 미니언 · 소환수는 상대 넥서스 파괴 전 플레이어를 공격하지 않는다</summary>
        public bool CanUnitAttackPlayer(Team targetTeam)
        {
            return FreeMode || _defense.IsBreached(targetTeam);
        }

        /// <summary>§11.4 · §19 Nexus Lock — 자기 타워가 하나라도 살아있는 동안 무적 (주인 없는 전장 피해용)</summary>
        public bool IsNexusLocked(Team nexusTeam)
        {
            return _defense.TowerAlive(nexusTeam);
        }

        /// <summary>attacker 에게 잠겨 있는가 — attacker 쪽 레인의 타워가 살아있는 동안 무적</summary>
        public bool IsNexusLocked(Team nexusTeam, Team attacker)
        {
            return _defense.TowerAlive(nexusTeam, attacker);
        }
    }
}
