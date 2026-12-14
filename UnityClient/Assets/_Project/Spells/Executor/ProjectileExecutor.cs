// §14.2 ProjectileExecutor — 조준: 열 / 스킬: S01 연막, S07 총난사

using SpellboundVR.Contracts;
using SpellboundVR.Spells.Behaviors;

namespace SpellboundVR.Spells.Executor
{
    public sealed class ProjectileExecutor : ISpellExecutor
    {
        private readonly SpellDefinition _def;
        private readonly ISpellWorld _world;

        public ProjectileExecutor(SpellDefinition definition, ISpellWorld world)
        {
            _def = definition;
            _world = world;
        }

        public void Execute(in SpellCastRequest request, Team casterTeam)
        {
            var arena = _world.Arena;
            int worldColumn = arena.ResolveLane(casterTeam, request.TargetColumn);
            float focus = SpellDamage.DamageFocus(_def, _world.CastFocus);
            // 자유 이동전: 연막은 조준 지점에 떨어지는 범위, 총난사는 바라보는 방향으로
            Arena.LaneFrame? free = null;
            if (arena.IsFree)
            {
                free = SpellDamage.FreeFrame(_world, casterTeam, request, arena.FieldLength);
                worldColumn = Arena.ArenaGeometry.EncodeHeading(free.Value.Dir);
            }
            switch (_def.Behavior)
            {
                case SpellBehaviorType.BlindShot:
                    if (arena.IsFree) BlindShot.LaunchArea(_def, _world, casterTeam, SpellDamage.FreePoint(_world, request), worldColumn, _world.CastFocus);
                    else BlindShot.Launch(_def, _world, casterTeam, worldColumn, _world.CastFocus);
                    break;

                case SpellBehaviorType.MultiShotFrontFirst:
                    _world.StartRoutine(new MultiShotFrontFirst(_def, casterTeam, worldColumn, 0, focus, free));
                    break;

                default:
                    // 단발 열 투사체: 열 가장 앞 유닛 → 없으면 플레이어
                    _world.StartRoutine(new MultiShotFrontFirst(_def, casterTeam, worldColumn, 1, focus, free));
                    break;
            }
        }
    }
}
