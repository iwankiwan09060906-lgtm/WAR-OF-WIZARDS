// 스냅샷으로 화면 좌측 하단의 전장 미니맵을 그린다.

using SpellboundVR.Arena;
using SpellboundVR.Contracts;
using SpellboundVR.Core;
using SpellboundVR.Network;
using SpellboundVR.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace SpellboundVR.UI
{
    public sealed class PolygonHudPanel
    {
        private const float MapRadius = 72f;
        private const int MaxDots = 64;
        private const int MaxLines = 18;
        private const float RefreshInterval = 0.2f;

        private readonly ClientSession _session;
        private readonly Image[] _nodes = new Image[TeamUtil.TeamCount];
        private readonly Image[] _nexus = new Image[TeamUtil.TeamCount];
        private readonly Image[] _lines = new Image[MaxLines];
        private readonly Image[] _dots = new Image[MaxDots];
        private RectTransform _map;
        private float _nextRefresh;
        private Team _builtFor = (Team)255;
        private int _builtMask = -1;

        public PolygonHudPanel(RectTransform hud, ClientSession session)
        {
            _session = session;
            BuildMap(hud);
        }

        private void BuildMap(RectTransform hud)
        {
            var back = UiKit.Panel(hud, Color.white, null, "Map");
            back.sprite = UiTheme.Cut(new Color(0f, 0f, 0f, 0.5f), UiTheme.Alpha(UiTheme.Purple, 0.4f), 8, 2);
            back.type = Image.Type.Sliced;
            Place(back.rectTransform, new Vector2(112f, 100f), new Vector2(190f, 170f));
            back.rectTransform.anchorMin = back.rectTransform.anchorMax = Vector2.zero;
            back.rectTransform.anchoredPosition = new Vector2(112f, 100f);
            _map = back.rectTransform;
            for (int i = 0; i < _lines.Length; i++)
            {
                _lines[i] = UiKit.Panel(_map, Color.white, null, "Lane" + i);
                _lines[i].rectTransform.pivot = new Vector2(0f, 0.5f);
                _lines[i].rectTransform.anchorMin = _lines[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                _lines[i].gameObject.SetActive(false);
            }
            for (int i = 0; i < _dots.Length; i++)
            {
                _dots[i] = UiKit.Panel(_map, Color.white, null, "Dot");
                _dots[i].sprite = UiTheme.Circle();
                Place(_dots[i].rectTransform, Vector2.zero, new Vector2(6f, 6f));
                _dots[i].gameObject.SetActive(false);
            }
            for (int t = 0; t < _nodes.Length; t++)
            {
                _nexus[t] = UiKit.Panel(_map, Color.white, null, "Nexus" + t);
                Place(_nexus[t].rectTransform, Vector2.zero, new Vector2(9f, 9f));
                _nodes[t] = UiKit.Panel(_map, FallbackVisuals.TeamColor((Team)t), null, "Seat" + t);
                _nodes[t].sprite = UiTheme.Circle();
                Place(_nodes[t].rectTransform, Vector2.zero, new Vector2(24f, 24f));
                Label(_nodes[t].rectTransform, Vector2.zero, new Vector2(24f, 24f), 15, TextAnchor.MiddleCenter, Color.black).text =
                    TeamUtil.SeatNumber((Team)t).ToString();
            }
        }

        private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static Text Label(RectTransform parent, Vector2 pos, Vector2 size, int fontSize, TextAnchor anchor, Color color)
        {
            var t = UiKit.Label(parent, "", fontSize, color, true, anchor);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place(t.rectTransform, pos, size);
            return t;
        }

        /// <summary>내 시점 지도 좌표 — 내 자리가 아래, 내가 보는 쪽(가운데)이 위</summary>
        private Vector2 MapPoint(Vector2 arenaPoint, Team me)
        {
            var arena = _session.Arena;
            Vector2 d = arenaPoint - arena.Center;
            float scale = MapRadius / (arena.FieldLength * 0.5f);
            return new Vector2(Vector2.Dot(d, arena.SeatRight(me)), Vector2.Dot(d, arena.SeatForward(me))) * scale;
        }

        private void LayoutMap(Team me)
        {
            var arena = _session.Arena;
            int used = 0;
            for (int lane = 0; lane < arena.LaneCount && used < _lines.Length; lane++)
            {
                if (!arena.LaneInUse(lane)) continue;
                var frame = arena.GetLane(Team.Home, lane);
                Vector2 a = MapPoint(frame.Origin, me), b = MapPoint(frame.Point(frame.Length), me);
                bool edge = arena.IsSpawnLane(arena.LaneTarget(Team.Home, lane), lane);
                var line = _lines[used++];
                line.color = UiTheme.Alpha(edge ? UiTheme.PurpleLight : UiTheme.Cyan, edge ? 0.7f : 0.22f);
                var rt = line.rectTransform;
                rt.anchoredPosition = a;
                rt.sizeDelta = new Vector2((b - a).magnitude, edge ? 3f : 1.5f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
                line.gameObject.SetActive(true);
            }
            for (int i = used; i < _lines.Length; i++) _lines[i].gameObject.SetActive(false);
            for (int t = 0; t < _nodes.Length; t++)
            {
                var team = (Team)t;
                bool inRing = arena.HasTeam(team);
                _nodes[t].gameObject.SetActive(inRing);
                _nexus[t].gameObject.SetActive(inRing);
                if (!inRing) continue;
                _nodes[t].rectTransform.anchoredPosition = MapPoint(arena.BasePosition(team), me);
                _nexus[t].rectTransform.anchoredPosition = MapPoint(arena.StructurePosition(team, true), me);
            }
        }

        public void Tick(MatchSnapshot s, Team me)
        {
            if (s == null || Time.time < _nextRefresh) return;
            _nextRefresh = Time.time + RefreshInterval;
            var arena = _session.Arena;
            if (_builtFor != me || _builtMask != arena.RingMask)
            {
                _builtFor = me;
                _builtMask = arena.RingMask;
                LayoutMap(me);
            }

            for (int t = 0; t < _nodes.Length; t++)
            {
                if (!_nodes[t].gameObject.activeSelf) continue;
                Color c = FallbackVisuals.TeamColor((Team)t);
                _nodes[t].rectTransform.localScale = Vector3.one * ((Team)t == me ? 1.25f : 1f);
                _nexus[t].color = s.Structure((Team)t, true).Alive != 0 ? c : UiTheme.Alpha(Color.white, 0.12f);
            }

            int dots = 0;
            for (int i = 0; i < s.UnitCount && dots < MaxDots; i++)
            {
                ref var u = ref s.Units[i];
                var dot = _dots[dots++];
                dot.rectTransform.anchoredPosition = MapPoint(new Vector2(u.U, u.V), me);
                dot.color = FallbackVisuals.TeamColor((Team)Mathf.Clamp(u.Team, 0, TeamUtil.TeamCount - 1));
                if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);
            }
            for (int i = dots; i < MaxDots; i++)
                if (_dots[i].gameObject.activeSelf) _dots[i].gameObject.SetActive(false);
        }

    }
}
