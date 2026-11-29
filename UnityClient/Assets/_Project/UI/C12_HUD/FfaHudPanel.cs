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
    public sealed class FfaHudPanel
    {
        private const float MapRadius = 72f;
        private const int MaxDots = 64;
        private const float RefreshInterval = 0.2f;

        private readonly ClientSession _session;
        /// <summary>4인 개인전 자리 수 (TeamUtil.TeamCount 는 다인전 6자리)</summary>
        private const int Seats = 4;
        private readonly Image[] _nodes = new Image[Seats];
        private readonly Text[] _nodeLabels = new Text[Seats];
        private readonly Image[] _edges = new Image[6];
        private readonly Image[] _towers = new Image[Seats * TeamUtil.ColumnCount];
        private readonly Image[] _dots = new Image[MaxDots];
        private RectTransform _map;
        private float _nextRefresh;
        private Team _builtFor = (Team)255;

        public FfaHudPanel(RectTransform hud, ClientSession session)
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
            for (int i = 0; i < _edges.Length; i++)
            {
                _edges[i] = UiKit.Panel(_map, UiTheme.Alpha(UiTheme.PurpleLight, 0.55f), null, "Lane" + i);
                _edges[i].rectTransform.pivot = new Vector2(0f, 0.5f);
                _edges[i].rectTransform.anchorMin = _edges[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            }
            for (int i = 0; i < _dots.Length; i++)
            {
                _dots[i] = UiKit.Panel(_map, Color.white, null, "Dot");
                _dots[i].sprite = UiTheme.Circle();
                Place(_dots[i].rectTransform, Vector2.zero, new Vector2(6f, 6f));
                _dots[i].gameObject.SetActive(false);
            }
            for (int i = 0; i < _towers.Length; i++)
            {
                _towers[i] = UiKit.Panel(_map, Color.white, null, "Tower" + i);
                Place(_towers[i].rectTransform, Vector2.zero, new Vector2(9f, 9f));
            }
            for (int t = 0; t < _nodes.Length; t++)
            {
                _nodes[t] = UiKit.Panel(_map, FallbackVisuals.TeamColor((Team)t), null, "Seat" + t);
                _nodes[t].sprite = UiTheme.Circle();
                Place(_nodes[t].rectTransform, Vector2.zero, new Vector2(24f, 24f));
                _nodeLabels[t] = Label(_nodes[t].rectTransform, Vector2.zero, new Vector2(24f, 24f), 15, TextAnchor.MiddleCenter, Color.black);
                _nodeLabels[t].text = TeamUtil.SeatNumber((Team)t).ToString();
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

        /// <summary>내 시점 전장 지도 좌표 — 내 발판이 아래, 내가 보는 쪽이 위</summary>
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
            for (int lane = 0; lane < _edges.Length; lane++)
            {
                var frame = arena.GetLane(Team.Home, lane);
                Vector2 a = MapPoint(frame.Origin, me);
                Vector2 b = MapPoint(frame.Point(frame.Length), me);
                var rt = _edges[lane].rectTransform;
                rt.anchoredPosition = a;
                rt.sizeDelta = new Vector2((b - a).magnitude, 2f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
            for (int t = 0; t < _nodes.Length; t++)
            {
                _nodes[t].rectTransform.anchoredPosition = MapPoint(arena.BasePosition((Team)t), me);
                for (int c = 0; c < TeamUtil.ColumnCount; c++)
                    _towers[t * TeamUtil.ColumnCount + c].rectTransform.anchoredPosition = MapPoint(arena.TowerPosition((Team)t, (Column)c), me);
            }
        }

        public void Tick(MatchSnapshot s, Team me)
        {
            if (s == null || Time.time < _nextRefresh) return;
            _nextRefresh = Time.time + RefreshInterval;
            if (_builtFor != me)
            {
                _builtFor = me;
                LayoutMap(me);
            }

            for (int t = 0; t < _nodes.Length; t++)
            {
                bool out_ = s.Players[t].Place != 0 && (MatchPhase)s.Header.Phase == MatchPhase.Playing;
                Color c = FallbackVisuals.TeamColor((Team)t);
                _nodes[t].color = out_ ? UiTheme.Alpha(c, 0.3f) : c;
                _nodes[t].rectTransform.localScale = Vector3.one * ((Team)t == me ? 1.25f : 1f);
                for (int k = 0; k < TeamUtil.ColumnCount; k++)
                    _towers[t * TeamUtil.ColumnCount + k].color = s.Tower((Team)t, (Column)k).Alive != 0 ? c : UiTheme.Alpha(Color.white, 0.12f);
            }

            int shown = 0;
            for (int i = 0; i < s.UnitCount && shown < MaxDots; i++)
            {
                ref var u = ref s.Units[i];
                var dot = _dots[shown++];
                dot.rectTransform.anchoredPosition = MapPoint(new Vector2(u.U, u.V), me);
                dot.color = FallbackVisuals.TeamColor((Team)Mathf.Clamp(u.Team, 0, TeamUtil.TeamCount - 1));
                if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);
            }
            for (int i = shown; i < MaxDots; i++)
                if (_dots[i].gameObject.activeSelf) _dots[i].gameObject.SetActive(false);
        }

    }
}
