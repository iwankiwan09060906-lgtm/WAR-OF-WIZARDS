// 진영 · 열 좌표 변환 공용 함수 (§5 전장 좌표계)
//
// 서버 시뮬레이션은 "월드 열"(0 = Home 플레이어 기준 왼쪽, 2 = 오른쪽)만 사용한다.
// 요청(SpellCastRequest.TargetColumn, MoveRequest.Direction)과 게임 이벤트(IGameEvents)의
// 열은 "그 플레이어 자신의 시점" 기준이다. Away 플레이어는 Home을 마주 보므로 좌우가 반대다.
//
// 4인 개인전 자리 번호 (시계 방향, 전장 위에서 본 그림):
//        1(Home)
//   4(Seat4)  2(Seat2)      · 맞은편끼리 Home ↔ Away, Seat2 ↔ Seat4 (1:1 은 Home · Away 만 쓴다)
//        3(Away)
// 다인전(정N각형)은 Seat5 · Seat6 까지 최대 6자리를 쓰고, 링은 자리 번호(1 Home · 2 Seat2 · 3 Away · 4 Seat4 · 5 · 6) 순이다.
// 2대2 팀전(Pairs)은 1:1 전장을 그대로 쓰고 Seat2 = Home 의 짝, Seat4 = Away 의 짝이다 — 짝은 같은 발판 · 구조물 · 유닛 편(Side)을 쓴다.

using SpellboundVR.Contracts;

namespace SpellboundVR.Core
{
    public static class TeamUtil
    {
        /// <summary>진영 배열 크기 (다인전 최대 6자리 기준). 지금 경기에서 쓰는 수는 ArenaGeometry.TeamCount</summary>
        public const int TeamCount = 6;
        public const int ColumnCount = 3;

        /// <summary>2대2 팀전 중인가 — ArenaGeometry 가 경기 종류에 맞춰 켠다</summary>
        // shortcut: 프로세스에 하나뿐이라 한 프로세스에서 1:1 · 2대2 시뮬레이션을 동시에 돌리면 틀린다 (지금은 경기가 프로세스마다 하나). 동시에 돌려야 하면 ArenaGeometry 로 옮긴다
        public static bool Pairs;

        /// <summary>편 — 2대2 에서 Seat2 → Home, Seat4 → Away (구조물 · 유닛 주인 · 시점 방향). 다른 경기는 그대로</summary>
        public static Team Side(Team team) => !Pairs ? team : team == Team.Seat2 ? Team.Home : team == Team.Seat4 ? Team.Away : team;

        /// <summary>2대2 짝 (Home ↔ Seat2, Away ↔ Seat4)</summary>
        public static Team Partner(Team team)
        {
            switch (team)
            {
                case Team.Home: return Team.Seat2;
                case Team.Seat2: return Team.Home;
                case Team.Away: return Team.Seat4;
                default: return Team.Away;
            }
        }

        /// <summary>같은 편인가 (자기 자신 포함, 2대2 는 짝도)</summary>
        public static bool Allied(Team a, Team b) => Side(a) == Side(b);

        /// <summary>맞은편 자리 (1:1 의 상대, 2대2 는 상대 편의 대표 Home · Away)</summary>
        public static Team Opponent(Team team)
        {
            switch (Side(team))
            {
                case Team.Home: return Team.Away;
                case Team.Away: return Team.Home;
                case Team.Seat2: return Team.Seat4;
                default: return Team.Seat2;
            }
        }

        public static int Index(Team team) => (int)team;

        /// <summary>시계 방향 자리 순서 0 ~ 3 (Home · Seat2 · Away · Seat4). 다인전 자리 Seat5 · Seat6 은 4 · 5 (번호판용)</summary>
        public static int ClockIndex(Team team)
        {
            switch (team)
            {
                case Team.Home: return 0;
                case Team.Seat2: return 1;
                case Team.Away: return 2;
                case Team.Seat4: return 3;
                case Team.Seat5: return 4;
                default: return 5;
            }
        }

        public static Team TeamAtClock(int clock)
        {
            switch (((clock % 4) + 4) % 4)
            {
                case 0: return Team.Home;
                case 1: return Team.Seat2;
                case 2: return Team.Away;
                default: return Team.Seat4;
            }
        }

        private static readonly Team[] s_seatOrder = { Team.Home, Team.Seat2, Team.Away, Team.Seat4, Team.Seat5, Team.Seat6 };

        /// <summary>자리 순서(ClockIndex) 0 ~ 5 의 진영 — 다인전 링 순서</summary>
        public static Team TeamAtSeat(int index) => s_seatOrder[((index % TeamCount) + TeamCount) % TeamCount];

        /// <summary>전장 그림의 발판 번호 1 ~ 6 (다인전은 링을 시계 방향으로 도는 순서)</summary>
        public static int SeatNumber(Team team) => ClockIndex(team) + 1;

        /// <summary>내 열 중 그 상대를 가리키는 열 (ArenaGeometry.ColumnTarget 의 반대) — 1:1 의 상대는 항상 가운데</summary>
        public static Column ColumnToward(Team self, Team other)
        {
            int diff = (ClockIndex(other) - ClockIndex(self) + 4) % 4;
            return diff == 0 ? Column.Center : (Column)(diff - 1);
        }

        public static int ToWorldColumn(Team viewer, Column localColumn)
        {
            int c = (int)localColumn;
            return Side(viewer) == Team.Away ? 2 - c : c;
        }

        public static Column ToLocalColumn(Team viewer, int worldColumn)
        {
            if (worldColumn < 0) worldColumn = 0;
            if (worldColumn > 2) worldColumn = 2;
            return (Column)(Side(viewer) == Team.Away ? 2 - worldColumn : worldColumn);
        }

        public static int ToWorldDirection(Team viewer, sbyte localDirection)
        {
            int d = localDirection < 0 ? -1 : (localDirection > 0 ? 1 : 0);
            return Side(viewer) == Team.Away ? -d : d;
        }

        public static string ColumnLabel(Column c)
        {
            switch (c)
            {
                case Column.Left: return "L";
                case Column.Center: return "C";
                default: return "R";
            }
        }

        /// <summary>엔티티 ID 규칙 — 플레이어: 1 + 진영 (Home 1, Away 2, Seat2 3, Seat4 4, Seat5 5, Seat6 6)</summary>
        public static int PlayerId(Team team) => 1 + (int)team;

        /// <summary>구조물 ID 시작값 — 구조물 ID - 이 값 = 구조물 배열 번호 (MatchSnapshot)</summary>
        public const int FirstStructureId = 10;

        /// <summary>엔티티 ID 규칙 — 구조물: 10 + team*2 + (넥서스?1:0)</summary>
        public static int StructureId(Team team, bool isNexus) => FirstStructureId + (int)team * 2 + (isNexus ? 1 : 0);

        /// <summary>엔티티 ID 규칙 — 타워: 가운데 레인은 StructureId, 개인전 왼쪽 · 오른쪽 레인은 18 + team*2 + (오른쪽?1:0)</summary>
        public static int TowerId(Team team, Column column)
        {
            if (column == Column.Center) return StructureId(team, false);
            return FirstStructureId + TeamCount * 2 + (int)team * 2 + (column == Column.Right ? 1 : 0);
        }

        public static bool IsPlayerId(int id) => id >= 1 && id <= TeamCount;

        public static bool IsStructureId(int id) => id >= FirstStructureId && id < FirstStructureId + TeamCount * 4;

        public static Team TeamOfPlayerId(int id) => (Team)(id - 1);

        public static Team TeamOfStructureId(int id) => (Team)((id - FirstStructureId) % (TeamCount * 2) / 2);

        /// <summary>유닛 ID는 이 값 이상</summary>
        public const int FirstUnitId = 1000;
    }
}
