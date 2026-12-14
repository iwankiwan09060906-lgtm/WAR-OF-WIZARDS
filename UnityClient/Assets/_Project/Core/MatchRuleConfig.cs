// §3.3 수치 원칙 — 확정 수치는 기본값으로 고정, 그 외는 "추후 설정" 값을 SO로 노출한다.
// 확정 수치: 쿨타임 5/20, 고위력 3회·덱 2장, 구조물 보너스 +20%/+40%, 타워 생존 시 피해 20%,
//            넥서스 회복 10초, 강화 5분, 기권 30초, 조준 2초, 웨이브 15초(레인마다 근접1+원거리1, 3웨이브마다 Brute), 생존 상한 40

using UnityEngine;

namespace SpellboundVR.Core
{
    [CreateAssetMenu(menuName = "Spellbound/Match Rule Config", fileName = "MatchRuleConfig")]
    public sealed class MatchRuleConfig : ScriptableObject
    {
        [Header("경기 흐름")]
        [Tooltip("두 플레이어가 준비된 뒤 3-2-1 카운트다운 (초)")]
        public float CountdownSeconds = 3f;
        [Tooltip("경기 종료 후 다음 경기 자동 시작까지 (초). 0 이하면 자동 재시작 안 함")]
        public float AutoRestartDelay = 10f;
        [Tooltip("서버 모드: 첫 사람 입장 후 이 시간 안에 두 번째 사람이 없으면 봇 매칭 (§22.1)")]
        public float BotFillWaitSeconds = 30f;
        [Tooltip("서버 시뮬레이션 고정 틱 간격 (로컬 모드)")]
        public float LocalTickInterval = 1f / 30f;

        [Header("플레이어")]
        public float PlayerMaxHp = 1000f;

        [Header("쿨타임 · 고위력 (§13) — 확정")]
        public float NormalCooldown = 5f;
        public float HighPowerCooldown = 20f;
        public int HighPowerUsesPerGame = 3;
        public int MaxHighPowerInDeck = 2;
        [Tooltip("임시: 19종 미완성 동안 8장 미만 덱(빈 슬롯) 허용")]
        public bool AllowPartialDeck = true;

        [Header("방어 계층 · 배율 (§12) — 확정")]
        public float TowerAliveSkillDamageRatio = 0.2f;
        public float TowerDestroyedAttackBonus = 0.2f;
        public float NexusDestroyedAttackBonus = 0.4f;

        [Header("넥서스 회복 (§19)")]
        public float NexusRegenInterval = 10f;
        public float NexusRegenAmount = 25f;

        [Header("5분 강화 (§12.3)")]
        public float ScalingInterval = 300f;
        public float ScalingAttackPerStage = 0.15f;
        [Tooltip("강화 단계당 쿨타임 감소 비율")]
        public float ScalingCooldownReductionPerStage = 0.1f;
        [Tooltip("쿨타임 감소 하한 (기본 쿨타임 대비 비율)")]
        public float MinCooldownRatio = 0.5f;

        [Header("기권 (§10)")]
        public float AfkForfeitSeconds = 30f;
        public float AfkWarningSeconds = 20f;

        [Header("입력 (§6)")]
        [Tooltip("조준(검지 포인팅) 후 시전까지 대기 시간 (초)")]
        public float AimDurationSeconds = 3f;
        public float RuneReadyTimeoutSeconds = 5f;
        [Tooltip("이동 재입력 제한 (초)")]
        public float MoveCooldownSeconds = 0.35f;

        [Header("명중률 (§12.4)")]
        public float BaseAccuracy = 1f;

        [Header("웨이브 (§15) — 확정")]
        public float WaveInterval = 15f;
        public float FirstWaveDelay = 5f;
        [Tooltip("웨이브마다 레인(3개) 하나당 근접 수")]
        public int MeleePerLane = 1;
        [Tooltip("웨이브마다 레인(3개) 하나당 원거리 수")]
        public int RangedPerLane = 1;
        public int BruteEveryNWaves = 3;
        [Tooltip("진영당 동시 생존 상한 (§15.1)")]
        public int MaxAliveUnitsPerTeam = 40;
        public float MinionMaxLifetime = 90f;

        [Header("타워 (§18)")]
        public float TowerMaxHp = 3000f;
        [Tooltip("1회 피해 (초당 1회). 기본 88 — 터렛(S13)은 55")]
        public float TowerDamage = 88f;
        public float TowerAttacksPerSecond = 1f;
        public float TowerRange = 7f;
        [Tooltip("같은 대상 연속 타격 1회당 피해 증가 비율")]
        public float TowerComboBonusPerHit = 0f;
        public int TowerComboMaxStacks = 5;
        public float StructureRadius = 1.0f;

        [Header("넥서스 (§19)")]
        public float NexusMaxHp = 4000f;

        [Header("설치 구역 (§14.4 S13 · H06)")]
        [Tooltip("설치물 위치: 타워(없으면 넥서스) 앞 이 거리 (m)")]
        public float PlacementOffset = 3f;

        [Header("4인 개인전 — 세 상대에게 힘이 나뉘므로 1:1 보다 빠르게 (BotLab ffa 로 맞춘 값)")]
        [Tooltip("타워 · 넥서스 최대 HP 배율 (타워는 레인마다 하나씩이고 하나하나가 이 HP)")]
        public float FfaStructureHpScale = 0.5f;
        [Tooltip("강화 단계 간격 (초) — 1:1 의 ScalingInterval 대신")]
        public float FfaScalingInterval = 120f;
        [Tooltip("그 상대 쪽 레인의 타워가 살아 있어도 스킬 피해가 이만큼 들어온다 (1:1 은 0.2) — 플레이어끼리 직접 때리는 재미")]
        public float FfaTowerAliveSkillDamageRatio = 0.4f;

        [Header("마나 폭풍 (4인 개인전 후반) — 웨이브끼리 상쇄돼도 경기가 끝나도록 구조물 · 플레이어를 깎는다")]
        [Tooltip("경기 시작 후 폭풍이 시작되는 시각 (초)")]
        public float StormStartSeconds = 210f;
        public float StormInterval = 5f;
        [Tooltip("간격마다 타워(무너지면 넥서스)가 잃는 HP")]
        public float StormStructureDamage = 60f;
        [Tooltip("간격마다 플레이어가 잃는 HP의 시작값")]
        public float StormPlayerDamage = 6f;
        [Tooltip("폭풍이 칠 때마다 플레이어 피해가 이만큼 늘어난다")]
        public float StormPlayerRamp = 1f;

        [Header("돌파 (§11.1)")]
        [Tooltip("돌파 지점: 상대 Commander 발판 앞 거리 (m)")]
        public float BreachPointOffset = 1.5f;

        public float GetBaseCooldown(Contracts.SpellTier tier)
        {
            return tier == Contracts.SpellTier.HighPower ? HighPowerCooldown : NormalCooldown;
        }

        /// <summary>baseOverride: 스킬만의 기본 쿨타임 (SpellDefinition.CooldownOverride, 0 이면 등급 기본값)</summary>
        public float GetCooldown(Contracts.SpellTier tier, int scalingStage, float baseOverride = 0f)
        {
            float baseCd = baseOverride > 0f ? baseOverride : GetBaseCooldown(tier);
            float ratio = 1f - ScalingCooldownReductionPerStage * Mathf.Max(0, scalingStage);
            return baseCd * Mathf.Max(MinCooldownRatio, ratio);
        }

        /// <summary>4인 개인전 값으로 바꾼다 — 에셋 원본이 아니라 사본에 부른다 (GameBootstrap · BotLab)</summary>
        [Tooltip("다인전: 이 인원(사람 + AI)이 모이면 카운트다운 — 그 순간 인원이 정N각형의 N (최대 6)")]
        public int PolygonMinPlayers = 3;
        [Tooltip("다인전: 플레이어 체력 배율 — 타워가 없어 스킬이 처음부터 100% 들어오므로 오래 버티게")]
        public float PolygonPlayerHpScale = 3f;

        [Header("자유 이동전 — 넥서스 파괴 승리 · 부활 (플레이어는 전장에서 쉽게 쓰러진다)")]
        [Tooltip("플레이어 체력 배율 — 타워 · 미니언에게도 맞으므로 쉽게 쓰러진다")]
        public float FreePlayerHpScale = 0.5f;
        [Tooltip("타워 · 넥서스 체력 배율 — 플레이어 스킬도 맞으므로 단단하게")]
        public float FreeStructureHpScale = 1.5f; // BotLab freetest: 2.5 면 봇끼리 20분 안에 끝나는 판이 14%, 1.5 면 62%
        [Tooltip("부활까지 (초) — 강화 단계마다 FreeRespawnPerStage 초씩 늘어난다")]
        public float FreeRespawnSeconds = 8f;
        public float FreeRespawnPerStage = 2f;
        [Tooltip("웨이브마다 가운데 레인 하나에 근접 · 원거리 수")]
        public int FreeMeleePerWave = 3;
        public int FreeRangedPerWave = 3;
        [Tooltip("웨이브 미니언 체력 배율 — 플레이어 스킬 · 기본 공격에 너무 쉽게 녹지 않게")]
        public float FreeMinionHpScale = 1.25f;
        [Tooltip("상대 타워 · 넥서스 사거리 안에 서 있으면 저절로 나가는 기본 공격")]
        public float FreeBasicAttackDamage = 50f;
        public float FreeBasicAttackInterval = 1f;


        /// <summary>자유 이동전 규칙 — 1:1 수치에서 플레이어는 약하게, 구조물은 단단하게, 타워 생존 피해 감소 없음</summary>
        public void ApplyFreeRules()
        {
            PlayerMaxHp *= FreePlayerHpScale;
            TowerMaxHp *= FreeStructureHpScale;
            NexusMaxHp *= FreeStructureHpScale;
            TowerAliveSkillDamageRatio = 1f;
            MeleePerLane = FreeMeleePerWave;
            RangedPerLane = FreeRangedPerWave;
        }

        /// <summary>다인전 규칙 = 개인전 규칙 + 플레이어 체력 배율</summary>
        public void ApplyPolygonRules()
        {
            ApplyFfaRules();
            PlayerMaxHp *= PolygonPlayerHpScale;
            // 채운 정N각형은 상대 모두에게 웨이브 — 6진영 × 상한이 유닛 풀(MatchSnapshot.MaxUnits 176) 안에 들게
            MaxAliveUnitsPerTeam = Mathf.Min(MaxAliveUnitsPerTeam, 28);
        }

        public void ApplyFfaRules()
        {
            TowerMaxHp *= FfaStructureHpScale;
            NexusMaxHp *= FfaStructureHpScale;
            ScalingInterval = FfaScalingInterval;
            TowerAliveSkillDamageRatio = FfaTowerAliveSkillDamageRatio;
        }

        public static MatchRuleConfig CreateDefault()
        {
            var cfg = CreateInstance<MatchRuleConfig>();
            cfg.name = "MatchRuleConfig (Runtime Default)";
            return cfg;
        }
    }
}
