// 스킬 Behavior 공용 — 피해 요청 · 범위 판정 · S10 집중 규칙.
// 피해는 전부 IDamageResolver(§12.5)를 통과한다. 여기서는 DamageContext만 만든다.

using SpellboundVR.Contracts;
using SpellboundVR.Spells.Executor;
using UnityEngine;

namespace SpellboundVR.Spells.Behaviors
{
    public static class SpellDamage
    {
        /// <summary>플레이어 몸 반경 (m) — 범위 판정 시 더해준다</summary>
        public const float PlayerBodyRadius = 0.5f;

        public static float HitUnit(ISpellWorld world, int spellId, Team casterTeam, int unitId, float damage, float focus)
        {
            if (!world.TryGetUnitInfo(unitId, out _, out TargetKind kind, out _)) return 0f;
            var ctx = new DamageContext
            {
                SpellId = spellId,
                AttackerTeam = casterTeam,
                AttackerKind = TargetKind.Player,
                AttackerId = world.GetPlayerId(casterTeam),
                TargetKind = kind,
                TargetId = unitId,
                BaseDamage = damage,
                IsPlayerSkill = true,
                FocusBonusMultiplier = focus,
                IsDodgeable = false,
            };
            return world.Damage.ResolveDamage(ctx);
        }

        /// <param name="dodgeable">true면 리졸버 ③이 aimedWorldColumn과 상대의 서버 열을 비교한다</param>
        public static float HitEnemyPlayer(ISpellWorld world, int spellId, Team casterTeam, Team enemy, float damage, float focus,
                                           bool dodgeable = false, int aimedWorldColumn = 0)
        {
            if (!world.IsPlayerAlive(enemy)) return 0f;
            var ctx = new DamageContext
            {
                SpellId = spellId,
                AttackerTeam = casterTeam,
                AttackerKind = TargetKind.Player,
                AttackerId = world.GetPlayerId(casterTeam),
                TargetKind = TargetKind.Player,
                TargetId = world.GetPlayerId(enemy),
                BaseDamage = damage,
                IsPlayerSkill = true,
                FocusBonusMultiplier = focus,
                IsDodgeable = dodgeable,
                AimedWorldColumn = aimedWorldColumn,
            };
            return world.Damage.ResolveDamage(ctx);
        }

        /// <summary>레인 상대 편의 플레이어 수 — 1:1 · 개인전 1, 2대2 는 상대와 그 짝 2 (열을 노린 스킬은 그 칸에 선 사람 모두에게)</summary>
        public static int TargetCount(ISpellWorld world) => world.Arena.IsTeam2 ? 2 : 1;

        /// <summary>TargetCount 의 k 번째 (0 = target, 1 = 2대2 짝)</summary>
        public static Team Target(Team target, int k) => k == 0 ? target : Core.TeamUtil.Partner(target);

        public static bool EnemyPlayerInRadius(ISpellWorld world, Team enemy, Vector2 center, float radius)
        {
            if (!world.IsPlayerAlive(enemy)) return false;
            float r = radius + PlayerBodyRadius;
            return (world.GetPlayerPosition(enemy) - center).sqrMagnitude <= r * r;
        }

        // ── S10 집중 규칙: 공격 → 피해, 방어 → 지속 시간, 소환 · 설치 → 체력 ─────────

        public static float DamageFocus(SpellDefinition def, float focus) =>
            def.FocusCategory == SpellFocusCategory.Attack ? Mathf.Max(1f, focus) : 1f;

        public static float DurationFocus(SpellDefinition def, float focus) =>
            def.FocusCategory == SpellFocusCategory.Defense ? Mathf.Max(1f, focus) : 1f;

        public static float HpFocus(SpellDefinition def, float focus) =>
            def.FocusCategory == SpellFocusCategory.Summon ? Mathf.Max(1f, focus) : 1f;

        /// <summary>시전자 앞 손 높이 (투사체 출발점)</summary>
        public static Vector2 Muzzle(ISpellWorld world, Team team, float forward = 0.6f)
        {
            return world.GetPlayerPosition(team) + world.Arena.SeatForward(team) * forward;
        }

        // ── 자유 이동전 조준 (SpellCastRequest.TargetPoint) ─────────

        /// <summary>조준 지점 — 전장 안으로 자른다 (NaN 은 검증기가 거절)</summary>
        public static Vector2 FreePoint(ISpellWorld world, in SpellCastRequest request) => world.Arena.ClampToField(request.TargetPoint);

        /// <summary>바라보는 방향 좌표계 — 시전자가 선 곳에서 조준 지점 쪽으로 length m</summary>
        public static Arena.LaneFrame FreeFrame(ISpellWorld world, Team team, in SpellCastRequest request, float length) =>
            world.Arena.Ray(team, world.GetPlayerPosition(team), FreePoint(world, request), length);

        /// <summary>연출(PublishFx)의 worldColumn 자리에 담는 방향 (ArenaGeometry.EncodeHeading)</summary>
        public static int FreeHeading(ISpellWorld world, Team team, Vector2 toward)
        {
            Vector2 d = toward - world.GetPlayerPosition(team);
            return Arena.ArenaGeometry.EncodeHeading(d.sqrMagnitude > 1e-4f ? d : world.Arena.SeatForward(team));
        }

        /// <summary>결정적 난수 (서버 틱 기반 재현, 할당 없음)</summary>
        public static float Hash01(uint seed)
        {
            seed ^= seed >> 16;
            seed *= 0x7feb352dU;
            seed ^= seed >> 15;
            seed *= 0x846ca68bU;
            seed ^= seed >> 16;
            return (seed & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
