// 2대2 팀전 검사 · 측정 — 실제 MatchSimulation 으로.
//
//   dotnet run -c Release -- team2test [AI 판 수, 기본 40]    짝 · 구조물 · 아군 피해 · 공용 HP · 팀 쉴드 · 열 명중 · 소환 주인 · 웨이브 · 승패 검사 + AI 2대2 (실패하면 exit 1)
using System;
using SpellboundVR.Arena;
using SpellboundVR.Bot;
using SpellboundVR.Combat;
using SpellboundVR.Contracts;
using SpellboundVR.Core;
using SpellboundVR.Network;
using SpellboundVR.Spells;
using UnityEngine;

internal static class Team2
{
    private static readonly Team[] Seats = { Team.Home, Team.Seat2, Team.Away, Team.Seat4 };
    private static int s_fails;

    private sealed class Idle : IBotBrain
    {
        public void Tick(in BotObservation obs, ref BotCommand cmd) { }
    }

    /// <summary>1:1 씬과 같은 치수 (SkillTest.Duel)</summary>
    private static ArenaGeometry Arena() => new ArenaGeometry(Vector3.zero, Vector3.forward, 41f, 7f, 5f, 13f, 6f, ArenaMode.Team2);

    private static void Check(bool ok, string what)
    {
        if (ok) return;
        s_fails++;
        Console.WriteLine("  ✗ " + what);
    }

    private static BotConfig Config()
    {
        var cfg = BotConfig.CreateDefault();
        cfg.UseServerStrategy = false;
        cfg.ReportExperience = false;
        return cfg;
    }

    /// <summary>네 자리를 채우고 경기 시작까지 돌린다 (idle = 아무것도 안 하는 봇)</summary>
    private static MatchSimulation Start(MatchRuleConfig rules, SpellCatalog catalog, uint seed, bool idle)
    {
        var cfg = Config();
        var sim = new MatchSimulation(rules, catalog, Arena(), cfg, null, null, null, seed) { LogCasts = false, AllowTestCasts = true };
        foreach (var t in Seats)
            sim.JoinBot(t, idle ? new Idle() : new AiStrategyBrain(t, sim.GetDeck(t), catalog, cfg, seed + (uint)t * 13u));
        for (int i = 0; i < 400 && sim.Phase != MatchPhase.Playing; i++) sim.Tick(rules.LocalTickInterval);
        return sim;
    }

    private static void Run(MatchSimulation sim, MatchRuleConfig rules, float seconds)
    {
        for (float t = 0f; t < seconds && sim.Phase == MatchPhase.Playing; t += rules.LocalTickInterval) sim.Tick(rules.LocalTickInterval);
    }

    private static void Cast(MatchSimulation sim, Team team, int spellId, Column column, float depth = 0.6f) =>
        sim.SubmitCast(team, new SpellCastRequest { SpellId = spellId, SlotIndex = MatchSimulation.TestCastSlot, TargetColumn = column, TargetDepth = depth });

    public static int Test(int games)
    {
        var rules = MatchRuleConfig.CreateDefault();
        var catalog = SpellCatalog.CreateDefault();
        var arena = Arena();

        // ① 짝은 편의 발판 · 시점을 쓴다
        Check(arena.BasePosition(Team.Seat2) == arena.BasePosition(Team.Home) && arena.BasePosition(Team.Seat4) == arena.BasePosition(Team.Away), "짝의 발판이 편과 다름");
        Check(TeamUtil.ToWorldColumn(Team.Seat4, Column.Left) == TeamUtil.ToWorldColumn(Team.Away, Column.Left), "Seat4 열 방향이 Away 와 다름");
        Check(TeamUtil.Opponent(Team.Seat2) == Team.Away && TeamUtil.Opponent(Team.Seat4) == Team.Home, "짝의 상대 편");
        Check(arena.ColumnTarget(Team.Seat2, Column.Center) == Team.Away && arena.TeamCount == 4 && arena.IsDuel, "2대2 전장 = 1:1 전장 + 4자리");

        var sim = Start(rules, catalog, 11u, idle: true);
        Check(sim.Phase == MatchPhase.Playing, "4자리가 차도 경기가 시작되지 않음");

        // ② 구조물은 편마다 (짝은 같이 쓴다)
        int alive = 0;
        foreach (var s in sim.Structures) if (s.Alive) alive++;
        Check(alive == 4, $"서 있는 구조물 {alive}개 (편마다 타워 1 + 넥서스 1 = 4)");
        Check(sim.Defense.Tower(Team.Seat2) == sim.Defense.Tower(Team.Home) && sim.Defense.Nexus(Team.Seat4) == sim.Defense.Nexus(Team.Away), "짝이 편의 구조물을 안 씀");

        // ③ 짝끼리는 안 맞는다
        var ff = new DamageContext
        {
            SpellId = SpellIds.S03_Fireball, AttackerTeam = Team.Home, AttackerKind = TargetKind.Player, AttackerId = TeamUtil.PlayerId(Team.Home),
            TargetKind = TargetKind.Player, TargetId = TeamUtil.PlayerId(Team.Seat2), BaseDamage = 100f, IsPlayerSkill = true,
        };
        Check(sim.Resolver.ResolveDamage(ff) == 0f, "짝에게 피해가 들어감");

        // ④ 첫 웨이브는 편마다 한 번 (레인 3 × 근접 1 + 원거리 1)
        Run(sim, rules, rules.FirstWaveDelay + 0.5f);
        int home = 0, away = 0, other = 0;
        foreach (var u in sim.Units)
        {
            if (!u.Active || u.Dead) continue;
            if (u.Team == Team.Home) home++;
            else if (u.Team == Team.Away) away++;
            else other++;
        }
        Check(home == 6 && away == 6 && other == 0, $"첫 웨이브 Home {home} · Away {away} · 짝 {other} (6 · 6 · 0)");

        // ⑤ 짝(Seat2)의 소환은 편(Home)의 유닛
        Cast(sim, Team.Seat2, SpellIds.S11_AxeWarrior, Column.Center, 0.3f);
        Run(sim, rules, 3f);
        bool orc = false;
        foreach (var u in sim.Units) if (u.Active && !u.Dead && u.Kind == MinionKind.AxeOrc) orc |= u.Team == Team.Home;
        Check(orc, "Seat2 의 도끼 전사가 Home 유닛이 아님");

        // ⑥ HP 는 편마다 한 덩어리 (1인 HP × 2)
        Check(Mathf.Approximately(sim.GetPlayer(Team.Home).MaxHp, rules.PlayerMaxHp * 2f) && Mathf.Approximately(sim.GetPlayer(Team.Seat2).Hp, sim.GetPlayer(Team.Home).Hp), "짝의 HP 가 합쳐지지 않음");

        // ⑦ 레이저(H02): 조준한 칸에 선 상대 모두 맞아 공용 HP 가 두 번 깎인다, 한 명이 피하면 한 번
        sim.GetPlayer(Team.Away).WorldColumn = 1;
        sim.GetPlayer(Team.Seat4).WorldColumn = 1;
        float a0 = sim.GetPlayer(Team.Away).Hp;
        Cast(sim, Team.Seat2, SpellIds.H02_Laser, Column.Center);
        Run(sim, rules, 4.5f);
        float both = a0 - sim.GetPlayer(Team.Away).Hp;
        Check(both > 0f && Mathf.Approximately(sim.GetPlayer(Team.Seat4).Hp, sim.GetPlayer(Team.Away).Hp), "레이저 피해가 짝과 공유되지 않음");
        sim.GetPlayer(Team.Seat4).WorldColumn = 0;
        a0 = sim.GetPlayer(Team.Away).Hp;
        Cast(sim, Team.Home, SpellIds.H02_Laser, Column.Center);
        Run(sim, rules, 4.5f);
        float one = a0 - sim.GetPlayer(Team.Away).Hp;
        Check(one > 0f && one < both * 0.75f, $"한 명이 피했는데 피해가 줄지 않음 (둘 {both:0} · 하나 {one:0})");

        // ⑧ 쉴드(S08)는 짝에게도 씌워진다
        Cast(sim, Team.Seat2, SpellIds.S08_Shield, Column.Center);
        Run(sim, rules, 0.5f);
        var snap = new MatchSnapshot();
        sim.WriteSnapshot(snap);
        Check(snap.Players[(int)Team.Seat2].Shield > 0 && snap.Players[(int)Team.Home].Shield > 0, "쉴드가 짝에게 씌워지지 않음");

        // ⑨ 공용 HP 가 0 이 되면 둘이 함께 쓰러져 진다
        sim.DebugSetHp(Team.Home, 0f);
        Run(sim, rules, 0.5f);
        Check(sim.Phase == MatchPhase.Ended && sim.Outcome.Winner == MatchWinner.Away, $"편이 모두 쓰러졌는데 {sim.Phase} · 승자 {sim.Outcome.Winner}");
        Check(MatchResultResolver.ToLocalResult(MatchWinner.Away, Team.Seat4) == MatchResult.Win &&
              MatchResultResolver.ToLocalResult(MatchWinner.Away, Team.Seat2) == MatchResult.Lose, "짝의 승패가 편을 따르지 않음");

        // ⑩ 기권은 그 편 전체 패배
        var sim2 = Start(rules, catalog, 12u, idle: true);
        sim2.Forfeit(Team.Seat4);
        Run(sim2, rules, 0.5f);
        Check(sim2.Phase == MatchPhase.Ended && sim2.Outcome.Winner == MatchWinner.Home, "Seat4 기권 → Home 승리가 아님");

        // ⑪ AI 2대2
        int homeWins = 0, awayWins = 0, draws = 0, timeouts = 0, errors = 0;
        double total = 0;
        for (int g = 0; g < games; g++)
        {
            var m = Start(rules, catalog, (uint)(104729 * (g + 1)), idle: false);
            try
            {
                Run(m, rules, 900f);
            }
            catch (Exception e)
            {
                errors++;
                Console.WriteLine($"  판 {g} 오류: {e.Message}\n{e.StackTrace}");
                continue;
            }
            if (m.Phase != MatchPhase.Ended) { timeouts++; continue; }
            total += m.Duration;
            if (m.Outcome.Winner == MatchWinner.Home) homeWins++;
            else if (m.Outcome.Winner == MatchWinner.Away) awayWins++;
            else draws++;
        }
        int done = homeWins + awayWins + draws;
        Console.WriteLine($"  AI 2대2 {games}판: Home 편 {homeWins} · Away 편 {awayWins} · 무승부 {draws} · 시간 초과 {timeouts} · 오류 {errors} · 평균 {(done > 0 ? total / done : 0):0}초");
        Check(errors == 0, "AI 2대2 에서 오류");
        Check(games == 0 || timeouts < games / 2, "AI 2대2 절반 이상이 15분 안에 안 끝남");

        Console.WriteLine(s_fails == 0 ? "■ 2대2 팀전 규칙 검사 통과" : $"■ 2대2 팀전 검사 실패 {s_fails}개");
        return s_fails == 0 ? 0 : 1;
    }
}
