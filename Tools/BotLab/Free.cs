// 자유 이동전 검사 — 실제 MatchSimulation 으로.
//
//   dotnet run -c Release -- freetest [봇 판 수, 기본 20]    이동 한계 · 웨이브 열 · 타워→플레이어 · 구조물 공격 거리 · 부활 · 봇 대전 (실패하면 exit 1)
using System;
using SpellboundVR.Arena;
using SpellboundVR.Bot;
using SpellboundVR.Combat;
using SpellboundVR.Contracts;
using SpellboundVR.Core;
using SpellboundVR.Network;
using SpellboundVR.Spells;
using UnityEngine;

internal static class Free
{
    private static int s_fails;

    private sealed class Idle : IBotBrain
    {
        public void Tick(in BotObservation obs, ref BotCommand cmd) { }
    }

    /// <summary>1:1 씬과 같은 치수</summary>
    private static ArenaGeometry Arena() => new ArenaGeometry(Vector3.zero, Vector3.forward, 41f, 7f, 5f, 13f, 6f, ArenaMode.Free);

    private static void Check(bool ok, string what)
    {
        if (ok) return;
        s_fails++;
        Console.WriteLine("  ✗ " + what);
    }

    private static MatchRuleConfig Rules()
    {
        var rules = MatchRuleConfig.CreateDefault();
        rules.ApplyFreeRules();
        rules.AfkForfeitSeconds = rules.AfkWarningSeconds = 1e9f;
        return rules;
    }

    private static MatchSimulation Start(MatchRuleConfig rules, uint seed, bool idle)
    {
        var cfg = BotConfig.CreateDefault();
        cfg.UseServerStrategy = false;
        cfg.ReportExperience = false;
        var sim = new MatchSimulation(rules, SpellCatalog.CreateDefault(), Arena(), cfg, null, null, null, seed) { LogCasts = false, AllowTestCasts = true };
        sim.JoinBot(Team.Home, idle ? new Idle() : null);
        sim.JoinBot(Team.Away, idle ? new Idle() : null);
        for (int i = 0; i < 400 && sim.Phase != MatchPhase.Playing; i++) sim.Tick(rules.LocalTickInterval);
        return sim;
    }

    private static void Run(MatchSimulation sim, MatchRuleConfig rules, float seconds)
    {
        for (float t = 0f; t < seconds && sim.Phase == MatchPhase.Playing; t += rules.LocalTickInterval) sim.Tick(rules.LocalTickInterval);
    }

    private static void Move(MatchSimulation sim, MatchRuleConfig rules, Team team, Vector2 target)
    {
        sim.SubmitMove(team, new MoveRequest { Direction = 0, Target = target });
        sim.Tick(rules.LocalTickInterval);
    }

    public static int Test(int games)
    {
        var rules = Rules();
        var arena = Arena();

        // ① 전장 · 이동 한계
        Check(arena.IsFree && arena.IsDuel && arena.TeamCount == 2, "자유 이동전 = 2자리 1:1 전장");
        Check(Mathf.Abs(arena.MaxU - 7f * 1.5f * 1.5f) < 0.01f, $"전장 반폭 {arena.MaxU} (1:1 의 1.5배여야)");
        Vector2 deep = arena.ClampFreeMove(Team.Home, new Vector2(0f, 999f), true);
        Check(deep.y < arena.FieldLength - arena.TowerDepth, $"타워가 서 있는데 상대 타워 뒤까지 들어감 (v={deep.y})");
        Check(deep.y > arena.FieldLength - arena.TowerDepth - 8f, $"상대 타워 사거리 안까지 못 들어감 (v={deep.y})");
        Vector2 deeper = arena.ClampFreeMove(Team.Home, new Vector2(0f, 999f), false);
        Check(deeper.y > deep.y && deeper.y < arena.FieldLength - arena.NexusDepth, $"타워가 무너진 뒤 넥서스 앞 한계 (v={deeper.y})");
        Vector2 dir = new Vector2(0.6f, -0.8f);
        Check((ArenaGeometry.DecodeHeading(ArenaGeometry.EncodeHeading(dir)) - dir).magnitude < 0.03f, "방향 인코딩 왕복");

        var sim = Start(rules, 3u, idle: true);
        Check(sim.Phase == MatchPhase.Playing, "두 자리가 차도 경기가 시작되지 않음");

        // ② 이동 요청: 한계 안으로 잘리고, NaN · 무한대는 거절
        Move(sim, rules, Team.Home, new Vector2(3f, 10f));
        Check((sim.GetPlayerPosition(Team.Home) - new Vector2(3f, 10f)).magnitude < 0.01f, "자유 이동이 반영되지 않음");
        Move(sim, rules, Team.Home, new Vector2(float.PositiveInfinity, 5f));
        Check((sim.GetPlayerPosition(Team.Home) - new Vector2(3f, 10f)).magnitude < 0.01f, "무한대 이동이 받아들여짐");

        // ③ 웨이브는 가운데 열에서만
        Run(sim, rules, rules.FirstWaveDelay + 2f);
        int units = 0, offLane = 0, melee = 0, ranged = 0;
        foreach (var u in sim.Units)
        {
            if (!u.Active || u.Dead) continue;
            units++;
            if (u.Lane != 1) offLane++;
            if (u.Team == Team.Home && u.Kind == MinionKind.Melee) melee++;
            if (u.Team == Team.Home && u.Kind == MinionKind.Ranged) ranged++;
        }
        Check(units > 0 && offLane == 0, $"웨이브 유닛 {units}개 중 가운데 열이 아닌 것 {offLane}개");
        Check(melee == 3 && ranged == 3, $"웨이브 한 번에 근접 {melee} · 원거리 {ranged} (3 · 3 이어야)");

        // ③' 상대 플레이어에게 파이어볼 — 피해가 들어간다
        var foe = sim.GetPlayer(Team.Away);
        Move(sim, rules, Team.Away, new Vector2(-4f, 26f));
        float foeHp = foe.Hp;
        sim.SubmitCast(Team.Home, new SpellCastRequest { SpellId = SpellIds.S03_Fireball, SlotIndex = MatchSimulation.TestCastSlot, TargetPoint = new Vector2(-4f, 26f) });
        Run(sim, rules, 3f);
        Console.WriteLine($"  파이어볼 → 상대 HP {foeHp:0} → {foe.Hp:0} / {foe.MaxHp:0}");
        Check(foe.Hp < foeHp, "상대 플레이어 자리에 떨어진 파이어볼이 피해를 안 줌");

        // ③'' 토네이도: 옆으로 쏘면 상대가 옆으로 밀리되 전장 밖으로는 안 나간다
        Move(sim, rules, Team.Home, new Vector2(8f, 16f));
        Move(sim, rules, Team.Away, new Vector2(12f, 16.5f));
        foeHp = foe.Hp;
        sim.SubmitCast(Team.Home, new SpellCastRequest { SpellId = SpellIds.S05_Tornado, SlotIndex = MatchSimulation.TestCastSlot, TargetPoint = new Vector2(20f, 16f) });
        Run(sim, rules, 4f);
        Vector2 pushed = sim.GetPlayerPosition(Team.Away);
        Console.WriteLine($"  토네이도 → 상대 위치 (12, 16.5) → ({pushed.x:0.0}, {pushed.y:0.0}), HP {foeHp:0} → {foe.Hp:0}");
        Check(pushed.x > 13f && pushed.x <= arena.MaxU, "토네이도가 상대 플레이어를 옆으로 밀지 않거나 전장 밖으로 밀어냄");
        Check(foe.Hp < foeHp || !foe.Alive, "토네이도가 상대 플레이어에게 피해를 안 줌");
        Run(sim, rules, rules.FreeRespawnSeconds + 2f); // 쓰러졌으면 부활까지

        // ③''' 프리즈: 상대 플레이어 빙결 → 풀릴 때까지 이동 요청이 무시된다
        Move(sim, rules, Team.Away, new Vector2(0f, 30f));
        Run(sim, rules, 1.5f);
        sim.SubmitCast(Team.Home, new SpellCastRequest { SpellId = SpellIds.H01_Freeze, SlotIndex = MatchSimulation.TestCastSlot });
        Run(sim, rules, 3f);
        Check(foe.FrozenUntil > sim.MatchTime, "프리즈에 맞은 상대 플레이어가 얼지 않음");
        Vector2 before = sim.GetPlayerPosition(Team.Away);
        Move(sim, rules, Team.Away, before + new Vector2(0f, 8f));
        float stepped = (sim.GetPlayerPosition(Team.Away) - before).magnitude;
        Check(stepped < 0.01f, $"얼어 있는데 {stepped:0.0}m 이동");
        Run(sim, rules, 10f);

        // ④ 플레이어 스킬: 타워에 조준하면 거리와 상관없이 들어간다 (넥서스는 타워가 무너진 뒤)
        var tower = sim.Defense.Tower(Team.Away);
        var nexus = sim.Defense.Nexus(Team.Away);
        float hp0 = tower.Hp, nexusHp0 = nexus.Hp;
        Move(sim, rules, Team.Home, new Vector2(0f, 2f));
        sim.SubmitCast(Team.Home, new SpellCastRequest { SpellId = SpellIds.S03_Fireball, SlotIndex = MatchSimulation.TestCastSlot, TargetPoint = tower.Position });
        sim.SubmitCast(Team.Home, new SpellCastRequest { SpellId = SpellIds.S06_Lightning, SlotIndex = MatchSimulation.TestCastSlot, TargetPoint = nexus.Position });
        Run(sim, rules, 4f);
        Check(tower.Hp < hp0, $"멀리서 타워에 쏜 파이어볼이 안 들어감 ({hp0} → {tower.Hp})");
        Check(Mathf.Approximately(nexus.Hp, nexusHp0), "타워가 서 있는데 넥서스에 피해가 들어감");
        Move(sim, rules, Team.Home, tower.Position - new Vector2(0f, 5f));
        float hp1 = tower.Hp;
        Run(sim, rules, 3f);
        Check(tower.Hp < hp1, "타워 사거리 안에 서 있어도 기본 공격이 나가지 않음");

        // ⑤ 타워가 플레이어를 때리고, 쓰러지면 부활 지점에서 살아난다
        var me = sim.GetPlayer(Team.Home);
        for (int i = 0; i < 60 && me.Alive && sim.Phase == MatchPhase.Playing; i++)
        {
            Move(sim, rules, Team.Home, tower.Position - new Vector2(0f, 5f)); // 밀려나도 다시 들어간다
            Run(sim, rules, 1f);
        }
        Check(!me.Alive, "상대 타워 앞에 1분 서 있어도 쓰러지지 않음");
        me.Mana = 0f;
        for (int i = 0; i < 400 && !me.Alive; i++) Run(sim, rules, 0.05f);
        Check(me.Mana >= PlayerState.MaxMana - 0.01f, $"부활했는데 마나 {me.Mana:0.0}");
        Check(me.Alive && (sim.GetPlayerPosition(Team.Home) - arena.FreeSpawn(Team.Home)).magnitude < 3f, "부활하지 않거나 부활 지점이 아님");
        Check(sim.Phase == MatchPhase.Playing, "플레이어가 쓰러졌다고 경기가 끝남");

        // ⑥ 봇끼리 (FreeModeBrain): 넥서스 파괴로 끝나는가
        int nexusEnds = 0, homeWins = 0;
        float homeTower = 0f, awayTower = 0f, length = 0f;
        for (int g = 0; g < games; g++)
        {
            var game = Start(rules, 100u + (uint)g, idle: false);
            Run(game, rules, 1200f);
            if (game.Phase == MatchPhase.Ended && game.Outcome.Reason == MatchEndReason.NexusDestroyed) nexusEnds++;
            if (game.Outcome.Winner == MatchWinner.Home) homeWins++;
            length += game.MatchTime;
            homeTower += game.Defense.Tower(Team.Home).Hp;
            awayTower += game.Defense.Tower(Team.Away).Hp;
        }
        Console.WriteLine($"  봇 {games}판: 넥서스 파괴로 끝남 {nexusEnds} · Home 승 {homeWins} · 평균 {length / Mathf.Max(1, games) / 60f:0.0}분 · 남은 타워 HP 평균 Home {homeTower / Mathf.Max(1, games):0} / Away {awayTower / Mathf.Max(1, games):0}");
        Check(games == 0 || nexusEnds * 10 >= games * 4, "봇 대전 40% 이상이 20분 안에 넥서스 파괴로 끝나지 않음");

        Console.WriteLine(s_fails == 0 ? "[freetest] 통과" : $"[freetest] 실패 {s_fails}개");
        return s_fails == 0 ? 0 : 1;
    }
}
