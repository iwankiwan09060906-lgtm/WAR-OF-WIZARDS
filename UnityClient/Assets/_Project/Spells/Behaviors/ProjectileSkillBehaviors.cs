// 투사체 계열 스킬 동작 (§14.4)
//   S01 연막    : 맵 밖에서 상대 플레이어에게 연기탄 (열 지정 · 회피 가능, 유닛을 뚫고 지나감). 실제 피해가 들어가면 EffectDuration 동안 시야 암전.
//   S03 파이어볼 : 시전자 등 뒤 맵 밖에서 조준 지점으로 유성처럼 비행 → 착탄 순간 범위 폭발 (그 순간 위치로 판정)
//   S04: A spiral of falling arrows lands in successive waves around the aimed point.
// 맵 밖 출발점은 스킬 데이터(SpellDefinition.OffMap*)가 정한다 — None 이면 예전처럼 시전자 손에서 나간다 (OffMapShot).

using SpellboundVR.Arena;
using SpellboundVR.Contracts;
using SpellboundVR.Spells.Executor;
using UnityEngine;

namespace SpellboundVR.Spells.Behaviors
{
    public sealed class BlindShot : IProjectileHitHandler
    {
        private readonly float _duration;
        /// <summary>자유 이동전 범위 연막 — 이 스킬 정의로 범위 피해 (null 이면 플레이어 단일 탄)</summary>
        private readonly SpellDefinition _area;
        private static readonly System.Collections.Generic.List<int> s_buffer = new System.Collections.Generic.List<int>(48);

        /// <summary>자유 이동전 연막 반경 — 파이어볼(S03 Radius 2.35) × 2.5. 1:1 의 S01 Radius 는 그대로 둔다</summary>
        public const float FreeRadius = 2.35f * 2.5f;

        private BlindShot(float duration, SpellDefinition area = null)
        {
            _duration = duration;
            _area = area;
        }

        /// <summary>
        /// 자유 이동전: 파이어볼처럼 조준 지점에 떨어져 반경 FreeRadius(파이어볼 반경의 2.5배) 안을 친다 —
        /// 안의 적 유닛 · 구조물과 상대 플레이어에게 피해, 실제로 맞은 플레이어는 시야 암전
        /// </summary>
        public static void LaunchArea(SpellDefinition def, ISpellWorld world, Team casterTeam, Vector2 center, int heading, float focus)
        {
            Vector2 from = SpellDamage.Muzzle(world, casterTeam);
            world.PublishFx(def.SpellId, VfxPart.Cast, from, 1.5f, heading);
            var launch = new ProjectileLaunch
            {
                SpellId = def.SpellId,
                CasterTeam = casterTeam,
                WorldColumn = heading,
                From = from,
                Height = 1.5f,
                Speed = Mathf.Max(1f, def.ProjectileSpeed),
                Damage = def.BaseDamage,
                IsPlayerSkill = true,
                FocusBonus = SpellDamage.DamageFocus(def, focus),
                Mode = ProjectileMode.Point,
                TargetPoint = center,
                TargetHeight = 0.3f,
                ArcHeight = def.ArcHeight,
                OnHit = new BlindShot(def.EffectDuration, def),
            };
            OffMapShot.Apply(def, world, casterTeam, center, ref launch);
            world.LaunchProjectile(launch);
        }

        public static void Launch(SpellDefinition def, ISpellWorld world, Team casterTeam, int worldColumn, float focus)
        {
            Vector2 from = SpellDamage.Muzzle(world, casterTeam);
            world.PublishFx(def.SpellId, VfxPart.Cast, from, 1.5f, world.GetPlayerWorldColumn(casterTeam));
            var launch = new ProjectileLaunch
            {
                SpellId = def.SpellId,
                CasterTeam = casterTeam,
                WorldColumn = worldColumn,
                TargetTeam = world.GetLaneTarget(casterTeam, worldColumn),
                AimColumn = world.GetAimColumn(casterTeam, worldColumn),
                From = from,
                Height = 1.5f,
                Speed = Mathf.Max(1f, def.ProjectileSpeed),
                Damage = def.BaseDamage,
                TargetUnitId = 0, // 유닛을 뚫고 상대 플레이어에게
                Dodgeable = def.Dodgeable,
                IsPlayerSkill = true,
                FocusBonus = SpellDamage.DamageFocus(def, focus),
                ArcHeight = def.ArcHeight,
                OnHit = new BlindShot(def.EffectDuration),
            };
            OffMapShot.Apply(def, world, casterTeam, world.Arena.PlayerPosition(launch.TargetTeam, launch.AimColumn), ref launch, -1);
            world.LaunchProjectile(launch);
        }

        public void OnProjectileArrived(ISpellWorld world, in ProjectileArrival arrival)
        {
            if (_area != null)
            {
                world.CollectEnemyUnitsInRadius(arrival.CasterTeam, arrival.Position, FreeRadius, s_buffer);
                for (int i = 0; i < s_buffer.Count; i++)
                    SpellDamage.HitUnit(world, _area.SpellId, arrival.CasterTeam, s_buffer[i], arrival.Damage, arrival.FocusBonus);
                for (int t = 0; t < world.Arena.TeamCount; t++)
                {
                    var enemy = (Team)t;
                    if (Core.TeamUtil.Allied(enemy, arrival.CasterTeam) || !SpellDamage.EnemyPlayerInRadius(world, enemy, arrival.Position, FreeRadius)) continue;
                    if (SpellDamage.HitEnemyPlayer(world, _area.SpellId, arrival.CasterTeam, enemy, arrival.Damage, arrival.FocusBonus) > 0f)
                        world.BlindPlayer(enemy, _duration);
                }
                return;
            }
            // 회피 · MISS · 쉴드 흡수 · 반사면 0 → 암전 없음 ("방어하지 않았다면")
            if (arrival.AppliedDamage <= 0f) return;
            world.BlindPlayer(arrival.TargetTeam, _duration);
        }
    }

    public static class FireballLob
    {
        public static void Launch(SpellDefinition def, ISpellWorld world, Team casterTeam, Vector2 center, int worldColumn, float focus)
        {
            Vector2 from = SpellDamage.Muzzle(world, casterTeam);
            world.PublishFx(def.SpellId, VfxPart.Cast, from, 1.6f, world.GetPlayerWorldColumn(casterTeam));
            world.PublishFx(def.SpellId, VfxPart.Telegraph, center, 0.05f, worldColumn);
            var launch = new ProjectileLaunch
            {
                SpellId = def.SpellId,
                CasterTeam = casterTeam,
                WorldColumn = worldColumn,
                From = from,
                Height = 1.8f,
                Speed = Mathf.Max(1f, def.ProjectileSpeed),
                Damage = def.BaseDamage,
                IsPlayerSkill = true,
                FocusBonus = SpellDamage.DamageFocus(def, focus),
                Mode = ProjectileMode.Point,
                TargetPoint = center,
                TargetHeight = 0.3f,
                ArcHeight = def.ArcHeight,
                SuppressImpactFx = true, // 폭발은 처리기가 (반경 기준) 발행
                OnHit = new SplashOnArrive(def.SpellId, def.BaseDamage, def.Radius, true),
            };
            OffMapShot.Apply(def, world, casterTeam, center, ref launch);
            world.LaunchProjectile(launch);
        }
    }

    public sealed class ArrowVolleyRoutine : ISpellRoutine
    {
        private readonly SpellDefinition _def;
        private readonly Team _team;
        private readonly Vector2 _center;
        private readonly int _worldColumn;
        private readonly float _focus;
        private readonly LaneFrame _lane;
        private readonly SplashOnArrive _onHit;
        private int _fired;
        private float _timer;

        public ArrowVolleyRoutine(SpellDefinition def, ISpellWorld world, Team team, Vector2 center, int worldColumn, float focus)
        {
            _def = def;
            _team = team;
            _center = center;
            _worldColumn = worldColumn;
            _focus = SpellDamage.DamageFocus(def, focus);
            _lane = world.Arena.GetLane(team, worldColumn);
            _onHit = new SplashOnArrive(def.SpellId, def.BaseDamage, def.Radius, false);
            world.PublishFx(def.SpellId, VfxPart.Telegraph, center, 0.05f, worldColumn);
        }

        public bool Tick(float deltaTime, ISpellWorld world)
        {
            _timer -= deltaTime;
            while (_timer <= 0f && _fired < _def.ShotCount)
            {
                int end = Mathf.Min(_fired + ArrowsPerWave, _def.ShotCount);
                while (_fired < end) FireOne(world, _fired++);
                _timer += Mathf.Max(0.01f, _def.ShotInterval);
            }
            return _fired < _def.ShotCount;
        }

        public const int ArrowsPerWave = 4;
        public const float Spread = 2.6f;

        private void FireOne(ISpellWorld world, int index)
        {
            // A spiral of impact points opens out from the marked center.
            float angle = index * 2.399963f;
            float radius = Spread * Mathf.Sqrt(index / (float)Mathf.Max(1, _def.ShotCount - 1));
            float halfWidth = world.Arena.LaneHalfWidth;
            float lateral = _lane.Lateral(_center) + Mathf.Cos(angle) * radius;
            if (!world.Arena.IsFree) lateral = Mathf.Clamp(lateral, -halfWidth, halfWidth); // 자유 이동전은 레인에 묶이지 않는다
            float along = Mathf.Clamp(_lane.Along(_center) + Mathf.Sin(angle) * radius, 0f, _lane.Length);
            Vector2 target = world.Arena.ClampToField(_lane.Point(along) + _lane.Right * lateral);
            var launch = new ProjectileLaunch
            {
                SpellId = _def.SpellId,
                CasterTeam = _team,
                WorldColumn = _worldColumn,
                From = target - _lane.Dir * 3f,
                Height = 22f,
                Speed = Mathf.Max(1f, _def.ProjectileSpeed),
                Damage = _def.BaseDamage,
                IsPlayerSkill = true,
                FocusBonus = _focus,
                Mode = ProjectileMode.Point,
                TargetPoint = target,
                TargetHeight = 0.05f,
                ArcHeight = _def.ArcHeight,
                OnHit = _onHit,
            };
            // All arrows descend across the target area in the same direction.
            OffMapShot.Apply(_def, world, _team, target, ref launch);
            world.LaunchProjectile(launch);
        }
    }
}
