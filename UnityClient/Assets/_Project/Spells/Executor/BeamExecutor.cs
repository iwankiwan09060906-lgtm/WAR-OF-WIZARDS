// §14.2 BeamExecutor — 조준: 열 (레인 전체) / 스킬: S05 토네이도, H02 레이저 빔, H03 흡혈

using SpellboundVR.Arena;
using SpellboundVR.Contracts;
using SpellboundVR.Spells.Behaviors;

namespace SpellboundVR.Spells.Executor
{
    public sealed class BeamExecutor : ISpellExecutor
    {
        private readonly SpellDefinition _def;
        private readonly ISpellWorld _world;

        public BeamExecutor(SpellDefinition definition, ISpellWorld world)
        {
            _def = definition;
            _world = world;
        }

        public void Execute(in SpellCastRequest request, Team casterTeam)
        {
            var arena = _world.Arena;
            int worldColumn = arena.ResolveLane(casterTeam, request.TargetColumn);
            float focus = _world.CastFocus;
            // 자유 이동전: 레인 대신 시전자가 바라보는(조준한) 방향 — 연출 worldColumn 자리에는 그 방향
            var lane = arena.IsFree ? SpellDamage.FreeFrame(_world, casterTeam, request, arena.FieldLength) : arena.GetLane(casterTeam, worldColumn);
            if (arena.IsFree) worldColumn = ArenaGeometry.EncodeHeading(lane.Dir);
            switch (_def.Behavior)
            {
                case SpellBehaviorType.TornadoLane:
                    _world.StartRoutine(new TornadoRoutine(_def, _world, casterTeam, lane, worldColumn, focus));
                    break;
                case SpellBehaviorType.DrainLife:
                    DrainLife.Apply(_def, _world, casterTeam, worldColumn, focus);
                    break;
                default:
                    _world.StartRoutine(new LaserRoutine(_def, _world, casterTeam, lane, worldColumn, focus));
                    break;
            }
        }
    }
}
