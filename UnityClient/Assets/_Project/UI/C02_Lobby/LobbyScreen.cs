using SpellboundVR.Backend;
using SpellboundVR.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace SpellboundVR.UI
{
    public sealed class LobbyScreen : MetaScreen
    {
        private const float HideDelay = 3f;   // 포인터가 3초 가만히 있으면 다시 '시작하기'만
        private const float EdgeZone = 0.3f;  // 화면 왼쪽/오른쪽 30% 안으로 들어가면 그쪽 메뉴
        private int _onlineFriends = -1;
        private RectTransform _leftPanel, _rightPanel;
        private CanvasGroup _leftGroup, _rightGroup;
        private Vector2 _lastMouse;
        private float _lastMouseMove;
        private float _leftReveal, _rightReveal;
        private PanelSide _activeSide;
        private bool _choosingMatch;
        private bool _modePicked;

        private enum PanelSide { None, Left, Right }

        public override string Title => null;
        public override bool ShowBackToLobby => false;
        public override float CircleAlpha => 0.42f;

        protected override void OnOpen()
        {
            _onlineFriends = -1;
            _activeSide = PanelSide.None;
            _choosingMatch = false;
            _modePicked = false;
            _lastMouse = KeyInput.MousePosition();
            _lastMouseMove = float.NegativeInfinity;
            _leftReveal = _rightReveal = 0f;
            CountFriends();
            MetaState.RefreshMails();
            MetaState.RefreshProfile();
        }

        private void CountFriends()
        {
            if (MetaState.Offline || !AuthService.IsLoggedIn) return;
            FriendService.List(false, list =>
            {
                int n = 0;
                foreach (var f in list) if (f.relation == "friend" && MetaState.Online.Contains(f.friendPlayerId)) n++;
                _onlineFriends = n;
                Redraw();
            });
        }

        protected override void HandleStateChanged(string key)
        {
            if (key == "online") CountFriends();
            if (key == "profile" || key == "deck" || key == "mails") Redraw();
        }

        protected override void Build(RectTransform body)
        {
            var row = UiKit.Stretch(UiKit.HBox(body, 40, 0, TextAnchor.MiddleCenter, "Lobby"));
            var hg = row.GetComponent<HorizontalLayoutGroup>();
            hg.childForceExpandHeight = false;
            hg.childForceExpandWidth = false;
            string problem = MetaState.DeckProblem();
            var left = CreatePanelFrame(row);
            BuildPlayer(left, problem);
            _leftPanel = (RectTransform)left.GetChild(0);
            _leftGroup = _leftPanel.gameObject.AddComponent<CanvasGroup>();
            BuildCenter(row);
            var right = CreatePanelFrame(row);
            BuildMenu(right);
            _rightPanel = (RectTransform)right.GetChild(0);
            _rightGroup = _rightPanel.gameObject.AddComponent<CanvasGroup>();
            if (Ui.IsVr)
            {
                BuildSideTab(left, PanelSide.Left, "‹");
                BuildSideTab(right, PanelSide.Right, "›");
            }
            PaintPanels();
        }

        private static RectTransform CreatePanelFrame(Transform row)
        {
            var slot = UiKit.Node(row, "Panel space");
            return UiKit.Size(slot, 440f, 900f);
        }

        private void BuildSideTab(RectTransform slot, PanelSide side, string symbol)
        {
            var tab = UiKit.Button(slot, symbol, BtnStyle.Ghost, () =>
                _activeSide = _activeSide == side ? PanelSide.None : side, 46f, 80f, 32);
            var rt = (RectTransform)tab.transform;
            float edge = side == PanelSide.Left ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(edge, 0.5f);
            rt.pivot = new Vector2(1f - edge, 0.5f);
            rt.sizeDelta = new Vector2(46f, 80f);
            rt.anchoredPosition = new Vector2(side == PanelSide.Left ? 4f : -4f, 0f);
        }

        public override void Tick(float dt)
        {
            if (!Ui.IsVr) UpdateMouseSide();
            _leftReveal = Mathf.MoveTowards(_leftReveal, _activeSide == PanelSide.Left ? 1f : 0f, dt / 0.24f);
            _rightReveal = Mathf.MoveTowards(_rightReveal, _activeSide == PanelSide.Right ? 1f : 0f, dt / 0.24f);
            PaintPanels();
        }

        private void UpdateMouseSide()
        {
            Vector2 mouse = KeyInput.MousePosition();
            bool moved = (mouse - _lastMouse).sqrMagnitude > 0.01f;
            _lastMouse = mouse;
            bool overPanel = _activeSide switch
            {
                PanelSide.Left => IsOverPanel(_leftGroup, _leftPanel, mouse),
                PanelSide.Right => IsOverPanel(_rightGroup, _rightPanel, mouse),
                _ => false,
            };
            float now = Time.unscaledTime;
            if (overPanel || moved)
            {
                _lastMouseMove = now;
                // 포인터가 있는 위치로 고른다 (가운데로 오면 지금 열린 메뉴는 그대로 → 3초 뒤 닫힘)
                float x = mouse.x / Mathf.Max(1, Screen.width);
                if (x < EdgeZone) _activeSide = PanelSide.Left;
                else if (x > 1f - EdgeZone) _activeSide = PanelSide.Right;
            }
            else if (now - _lastMouseMove >= HideDelay) _activeSide = PanelSide.None;
        }

        private static bool IsOverPanel(CanvasGroup group, RectTransform panel, Vector2 mouse) =>
            group != null && group.blocksRaycasts && RectTransformUtility.RectangleContainsScreenPoint(panel, mouse);

        private void PaintPanels()
        {
            PaintPanel(_leftPanel, _leftGroup, _leftReveal, PanelSide.Left, Vector2.left);
            PaintPanel(_rightPanel, _rightGroup, _rightReveal, PanelSide.Right, Vector2.right);
        }

        private void PaintPanel(RectTransform panel, CanvasGroup group, float reveal, PanelSide side, Vector2 direction)
        {
            if (group == null) return;
            float t = Mathf.SmoothStep(0f, 1f, reveal);
            panel.anchoredPosition = direction * (55f * (1f - t));
            group.alpha = t;
            group.blocksRaycasts = group.interactable = _activeSide == side && t >= 0.8f;
        }

        private void ChooseMatch(bool choosing)
        {
            _choosingMatch = choosing;
            _modePicked = false;
            Redraw();
        }

        private void BuildCenter(Transform parent)
        {
            var col = UiKit.VBox(parent, 0, 0, TextAnchor.MiddleCenter, "Center");
            col.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
            UiKit.Size(col, -1, -1, 1);

            if (!_choosingMatch)
            {
                UiKit.Button(col, "시작하기", BtnStyle.Play, () => ChooseMatch(true), 440, 96, UiTheme.FontTitle + 4);
                UiKit.Spacer(col, 0, 18);
                UiKit.Label(col, Ui.IsVr ? "‹ 내 정보 · 마법서          메뉴 ›" : "← 포인터를 옮기면 내 정보 · 마법서          메뉴 →",
                            UiTheme.FontSmall - 3, UiTheme.Text3, false, TextAnchor.MiddleCenter).horizontalOverflow = HorizontalWrapMode.Overflow;
                return;
            }

            UiKit.Display(col, "대전 고르기", 54, UiTheme.Text, TextAnchor.MiddleCenter);
            UiKit.Spacer(col, 0, 20);

            var buttons = UiKit.VBox(col, 16, 0, TextAnchor.MiddleCenter, "Buttons");
            buttons.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
            // 대전 모드(경기 인원)를 먼저 고르면 그 아래에 랭킹전 · 봇 연습전 · 친선전이 열린다
            PlayerChoice(buttons, "다인전", MatchContext.PolygonPlayers);
            PlayerChoice(buttons, "4인 개인전", 4);
            PlayerChoice(buttons, "2대2 팀전", MatchContext.Team2Players);
            PlayerChoice(buttons, "1:1 대전", 2);
            PlayerChoice(buttons, "자유 이동전", MatchContext.FreePlayers);
            UiKit.Button(buttons, "← 돌아가기", BtnStyle.Ghost, () => ChooseMatch(false), 176, 48, UiTheme.FontSmall);
            if (MetaState.Offline)
            {
                UiKit.Spacer(col, 0, 10);
                UiKit.Chip(col, "오프라인 모드 · 봇 연습전만 가능 · 전적 저장 안 함", Tone.Amber, UiTheme.FontSmall - 2);
            }
        }

        private void PlayerChoice(Transform parent, string label, int players)
        {
            bool on = _modePicked && MetaState.PreferredPlayers == players;
            UiKit.Button(parent, label, on ? BtnStyle.Play : BtnStyle.Info, () =>
            {
                _modePicked = !on;
                MetaState.PreferredPlayers = players;
                Redraw();
            }, 440, 72, UiTheme.FontTitle);
            if (!on) return;

            // 대전 종류를 고르면 덱 선택(C09 대전 준비)을 거쳐 시작한다
            var kinds = UiKit.HBox(parent, 12, 0, TextAnchor.MiddleCenter, "Kinds");
            kinds.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var ranked = UiKit.Button(kinds, "랭킹전", BtnStyle.Info,
                () => DeckBuilderScreen.OpenForBattle(Ui, "랭킹전", () => Ui.Go(MetaScreenId.Queue)), 138, 60, UiTheme.FontBody);
            ranked.interactable = !MetaState.Offline;
            UiKit.Button(kinds, "봇전", BtnStyle.Info, () => DeckBuilderScreen.OpenForBattle(Ui, "봇 연습전",
                () => MetaFlow.Instance.StartMatch(new MatchContext { Mode = MatchResultService.ModeBot, OpponentName = "Bot", OpponentRating = MetaState.Rating, OpponentBot = true, Players = MetaState.PreferredPlayers })),
                138, 60, UiTheme.FontBody);
            var friendly = UiKit.Button(kinds, "친선전", BtnStyle.Info, () => Ui.Go(MetaScreenId.Room), 138, 60, UiTheme.FontBody);
            friendly.interactable = !MetaState.Offline;
        }

        // ── 왼쪽: 내 마법사 · 마법서 ─────────────────────────────

        private void BuildPlayer(Transform parent, string problem)
        {
            var card = SidePanel(parent, "Player");
            UiKit.Kicker(card, "Wizard", UiTheme.Alpha(UiTheme.PurpleLight, 0.8f), TextAnchor.MiddleLeft, 14);
            var who = UiKit.HBox(card, 16, 0, TextAnchor.MiddleLeft, "Who");
            who.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            UiKit.Wizard(who, false, 110);
            var txt = UiKit.VBox(who, 4, 0, TextAnchor.MiddleLeft, "Text");
            UiKit.Size(txt, -1, -1, 1);
            UiKit.Label(txt, MetaState.Nickname, UiTheme.FontTitle, UiTheme.Text, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            var p = MetaState.Profile;
            if (MetaState.Offline) UiKit.Label(txt, "오프라인", UiTheme.FontSmall, UiTheme.Amber);
            else
            {
                UiKit.Label(txt, $"{MetaState.TierOf(MetaState.Rating)} · {MetaState.Rating}", UiTheme.FontSmall, UiTheme.CyanLight, true);
                if (p != null) UiKit.Label(txt, $"{p.wins}승 {p.losses}패 · 승률 {MetaState.WinRate(p.wins, p.losses)}%", UiTheme.FontSmall - 3, UiTheme.Text3);
            }
            Line(card);

            var head = UiKit.HBox(card, 10, 0, TextAnchor.MiddleLeft, "DeckHead");
            UiKit.Kicker(head, "내 마법서", UiTheme.PurpleLight, TextAnchor.MiddleLeft, UiTheme.FontLabel);
            UiKit.Spacer(head);
            UiKit.Button(head, "편성 →", BtnStyle.Text, () => Ui.Go(MetaScreenId.Spellbook), -1, 40, UiTheme.FontSmall - 2);
            if (MetaState.Deck.Count == 0)
                UiKit.Label(card, "아직 덱이 없습니다. 마법서에서 스킬 8장을 편성해야 대전을 시작할 수 있어요.", UiTheme.FontSmall - 2, UiTheme.Amber);
            else
            {
                var grid = UiKit.Grid(card, new Vector2(84, 84), new Vector2(10, 10), 4, "Deck");
                UiKit.Size(grid, -1, 2 * 84 + 10);
                foreach (var code in MetaState.Deck) UiKit.SkillIcon(grid, code, 84);
                if (problem != null) UiKit.Label(card, problem, UiTheme.FontSmall - 3, UiTheme.Amber);
            }
            UiKit.Spacer(card);
            var exits = UiKit.HBox(card, 10, 0, TextAnchor.MiddleCenter, "Exits");
            exits.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            UiKit.Size(UiKit.Button(exits, "로그아웃", BtnStyle.Ghost, () =>
            {
                MetaState.SignOut();
                Ui.Go(MetaScreenId.Login);
            }, 186, 54, UiTheme.FontSmall - 1), 186, -1, 1);
            UiKit.Size(UiKit.Button(exits, "게임 종료", BtnStyle.Danger, () => MetaFlow.Instance.QuitGame(), 186, 54, UiTheme.FontSmall - 1), 186, -1, 1);
        }

        // ── 오른쪽: 메뉴 ───────────────────────────────────────

        private void BuildMenu(Transform parent)
        {
            var card = SidePanel(parent, "Menu");
            UiKit.Kicker(card, "Menu", UiTheme.Alpha(UiTheme.PurpleLight, 0.8f), TextAnchor.MiddleLeft, 14);
            var p = MetaState.Profile;
            int unread = MetaState.UnreadMail() + MetaState.UnreadCount(true);
            Item(card, "마법서", "19종 중 8장 덱 편성", MetaScreenId.Spellbook);
            Item(card, "마이페이지", "전적 · 프로필 · 비밀번호", MetaScreenId.MyPage);
            Item(card, "친구", MetaState.Offline ? "서버 연결 필요" : _onlineFriends < 0 ? "확인 중…" : $"접속 중 {_onlineFriends}명", MetaScreenId.Friends);
            Item(card, "우편함 · 공지", unread > 0 ? $"읽지 않음 {unread}건" : "새 우편 없음", MetaScreenId.Mailbox, unread);
            Item(card, "랭킹", "랭킹전 레이팅 기준", MetaScreenId.Ranking);
            Item(card, "환경설정", "카메라 · 소리 · 제스처", MetaScreenId.Settings);
            UiKit.Spacer(card);

            // 스킬 테스트: 덱과 상관없이 19종 룬을 모두 그려 볼 수 있는 봇전 (GameBootstrap.recognizeAllRunes)
            var test = UiKit.Card(card, 18, 8, "SkillTest", new Color(0.03f, 0.2f, 0.26f, 0.35f), UiTheme.Alpha(UiTheme.Cyan, 0.45f));
            UiKit.Label(test, "스킬 테스트 (19종 전부)", UiTheme.FontBody - 2, UiTheme.Text, true);
            UiKit.Label(test, "봇전에서 덱 밖의 룬도 그려서 바로 시전", UiTheme.FontSmall - 4, UiTheme.Text3);
            UiKit.Button(test, "시작", BtnStyle.Info, () =>
            {
                if (MetaState.Deck.Count == 0) MetaState.Deck = new System.Collections.Generic.List<string> { "S03", "S07", "S08", "S01", "S11", "S13", "H01", "H04" };
                MetaFlow.Instance.StartMatch(new MatchContext { Mode = "", OpponentName = "Bot (테스트)", OpponentRating = MetaState.Rating, OpponentBot = true });
            }, -1, 50, UiTheme.FontSmall);
        }

        // ── 부품 ───────────────────────────────────────────────

        private static RectTransform SidePanel(Transform parent, string name)
        {
            var card = UiKit.Card(parent, 26, 12, name, UiTheme.Panel, UiTheme.Alpha(UiTheme.Purple, 0.3f));
            card.sizeDelta = new Vector2(440f, 900f);
            return card;
        }

        private static void Line(Transform parent)
        {
            UiKit.Size(UiKit.Panel(parent, UiTheme.Alpha(UiTheme.Purple, 0.25f)), -1, 1);
        }

        private void Item(Transform parent, string title, string sub, MetaScreenId target, int badge = 0)
        {
            var b = UiKit.Button(parent, "", BtnStyle.Ghost, () => Ui.Go(target), -1, 78);
            b.GetComponent<Image>().sprite = UiTheme.Cut(UiTheme.Panel2, UiTheme.Alpha(UiTheme.Purple, 0.28f), 8, 2);
            UiKit.Clear(b.transform);
            var row = UiKit.Stretch(UiKit.HBox(b.transform, 12, 0, TextAnchor.MiddleLeft, "Row"), 20, 0, 18, 0);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var txt = UiKit.VBox(row, 0, 0, TextAnchor.MiddleLeft, "Text");
            UiKit.Size(txt, -1, -1, 1);
            UiKit.Label(txt, title, UiTheme.FontBody, UiTheme.Text, true);
            UiKit.Label(txt, sub, UiTheme.FontSmall - 4, UiTheme.Text3);
            if (badge > 0) UiKit.Badge(row, badge, 32);
            UiKit.Label(row, "›", UiTheme.FontTitle, UiTheme.PurpleLight, true, TextAnchor.MiddleCenter);
        }


    }
}
