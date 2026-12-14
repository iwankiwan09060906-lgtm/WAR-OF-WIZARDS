# 경기별 게임 서버: 매칭되면 그 경기 서버를 켜고(모드 · 세션), 경기가 끝나면 끈다 — 진짜 Unity 서버 대신 가짜 프로세스
# 실행: python test_match_servers.py
import os
import sys
import tempfile

sys.stdout.reconfigure(encoding="utf-8")   # wow_server.main() 처럼

os.environ["WOW_DB_FILE"] = os.path.join(tempfile.mkdtemp(), "t.sqlite")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wow_server as w  # noqa: E402

launched = []


class FakeProcess:
    def __init__(self, args, **kw):
        self.args, self.alive = args, True
        launched.append(self)

    def poll(self):
        return None if self.alive else 0

    def kill(self):
        self.alive = False


w.subprocess.Popen = FakeProcess
w.GAME_SERVER_DIR = tempfile.mkdtemp()
w._adopt_game_server = lambda p: None
w.init_db()

with w.get_db() as c:
    ids = [r["id"] for r in c.execute("SELECT id FROM players LIMIT 3")]
seats = [{"player_id": i, "bot_name": "", "bot_rating": 0} for i in ids]

poly = w.create_match_session("RANK-T1", seats, "ranked", w.POLY_PLAYERS)
duel = w.create_match_session("RANK-T2", [seats[0], {"player_id": None, "bot_name": "B", "bot_rating": 1000}], "ranked")
# 두 번째 매칭이 첫 자리 사람의 예전 방(poly)을 CANCELLED 로 만든다 → 그 서버는 꺼져야 한다
assert len(launched) == 2 and set(w.MATCH_SERVERS) == {poly, duel}
assert "-polygon" in launched[0].args and "-duel" in launched[1].args
session = launched[1].args[launched[1].args.index("-session") + 1]
assert session == w.match_session_name(duel) and session.endswith(f"-m{duel}")
with w.get_db() as c:
    members = w.session_members(c, duel)
assert w.matched_payload([seats[0], {"player_id": None, "bot_name": "B", "bot_rating": 1000}], ids[0], "RANK-T2", duel, members)["session"] == session

w.reap_match_servers_once()
assert not launched[0].alive and launched[1].alive and set(w.MATCH_SERVERS) == {duel}

with w.get_db() as c:
    c.execute("UPDATE match_sessions SET status = 'ENDED' WHERE id = ?", (duel,))
    c.commit()
w.reap_match_servers_once()
assert not launched[1].alive and not w.MATCH_SERVERS

w._adopt_game_server = None   # --game-servers 없이 켜면 서버도 세션도 없다 (예전 고정 세션)
w.create_match_session("RANK-T3", seats[:2], "ranked")
assert len(launched) == 2 and w.match_session_name(5) == ""
print("OK — 경기별 게임 서버 켜기 · 끄기")
