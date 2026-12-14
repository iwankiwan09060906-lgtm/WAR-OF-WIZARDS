// 전투 HUD — 순환 손패, 체력, 마나, 별도 경기 시간과 전장 지도.

using SpellboundVR.Contracts;
using SpellboundVR.Combat;
using SpellboundVR.Core;
using SpellboundVR.Deck;
using SpellboundVR.Network;
using SpellboundVR.Spells;
using UnityEngine;
using UnityEngine.UI;

namespace SpellboundVR.UI
{
    public sealed class BattleHudView : MonoBehaviour
    {
        private const float CanvasWidth = 550f;
        private const float CanvasHeight = 332f;

        [Tooltip("HUD 위치 (부모 = 플레이어 리그 기준). VR: 눈 아래 약 57° · 1m — 내려다보는 전장(레인)을 가리지 않도록 발판 쪽에 둔다")]
        public Vector3 localPosition = new Vector3(0f, -0.85f, 0.55f);
        [Tooltip("눈을 향하도록 기울임 (≈ atan(아래 / 앞))")]
        public float tiltDegrees = 57f;
        [Tooltip("캔버스 1px = 이 값(m). 0.0006 → 폭 0.6m")]
        public float worldScale = 0.0006f;

        private static readonly Color Dim = UiTheme.Hex(0x969b9d);
        private static readonly Color Brass = UiTheme.Hex(0xc6a675);
        private static readonly Color Slate = UiTheme.Hex(0x263331);
        private static readonly Color ManaColor = UiTheme.Hex(0x83bab2);

        private struct SlotView
        {
            public Image Card;
            public Text Name;
            public Text Info;
            public Image UnavailableMask;
            public int Cost;
            public bool High;
            public bool Empty;
            public SlotState State;
        }

        private ClientSession _session;
        private IGameEvents _events;
        private readonly SlotView[] _slots = new SlotView[DeckData.SlotCount];
        private readonly int[] _hp = new int[TeamUtil.TeamCount];
        private readonly int[] _maxHp = new int[TeamUtil.TeamCount];
        private readonly bool[] _tower = Filled(TeamUtil.TeamCount, true);
        private readonly bool[] _nexus = Filled(TeamUtil.TeamCount, true);
        /// <summary>개인전 레인 타워 — 무너진 것만 알리려고 지난 상태를 둔다 (진영 × 열)</summary>
        private readonly bool[] _laneTower = Filled(TeamUtil.TeamCount * TeamUtil.ColumnCount, true);

        private static T[] Filled<T>(int n, T value)
        {
            var a = new T[n];
            for (int i = 0; i < n; i++) a[i] = value;
            return a;
        }
        private Text _myHp, _time, _stageText, _upText, _stormText, _wave, _status, _message, _center, _afk;
        private Text _myTitle;
        private FfaHudPanel _ffa;
        private PolygonHudPanel _poly;
        /// <summary>관전 중 보고 있는 사람 (null = 내 시점)</summary>
        private Team? _spectated;
        /// <summary>관전 안내 한 줄 — 다른 알림이 사라지면 다시 나온다</summary>
        private string _spectateText;
        private RectTransform _myBar;
        private Text _mana;
        private readonly Image[] _manaCells = new Image[PlayerState.MaxMana];
        private int _displayMana = -1;
        private readonly int[] _rotation = new int[DeckData.SlotCount];
        private GameObject _centerBack;
        private readonly Image[] _posCells = new Image[3];
        private readonly Text[] _posLabels = new Text[3];
        private bool Ffa => !_session.Arena.IsDuel;
        /// <summary>다인전 (정N각형) — 타워가 없고 상대가 5명까지</summary>
        private bool Polygon => _session.Arena.IsPolygon;
        private float _messageUntil;
        private float _centerUntil = -1f;
        private float _shieldEnd;
        private bool _focusOn;
        private bool _reflectOn;
        private int _lastShieldSecond = -1;
        private float _matchTime;
        private int _stage;
        private RectTransform _canvasRt;
        private readonly Vector2[] _slotPos = new Vector2[DeckData.SlotCount];

        public bool Desktop => _desktopCamera != null;
        private Camera _desktopCamera;

        public void Initialize(ClientSession session, Transform parent, Camera desktopCamera = null, Transform viewHead = null)
        {
            _session = session;
            _events = session.Events;
            _desktopCamera = desktopCamera;
            BuildCanvas(parent, viewHead);
            Subscribe();
        }

        private void OnDestroy()
        {
            if (_events == null) return;
            _events.OnHpChanged -= HandleHp;
            _events.OnPositionChanged -= HandlePosition;
            _events.OnSlotStateChanged -= HandleSlotState;
            _events.OnCastRejected -= HandleRejected;
            _events.OnStatusEffectChanged -= HandleStatus;
            _events.OnDefenseLayerChanged -= HandleDefense;
            _events.OnMatchTimeChanged -= HandleMatchTime;
            _events.OnScalingStageChanged -= HandleStage;
            _events.OnWaveTimerChanged -= HandleWave;
            _events.OnAfkWarning -= HandleAfk;
            _events.OnBreachStarted -= HandleBreach;
            _session.Events.OnPlayerEliminated -= HandleEliminated;
            _events.OnMatchStarted -= HandleMatchStarted;
            _events.OnMatchEnded -= HandleMatchEnded;
            if (_session != null) _session.Events.OnPhaseInfo -= HandlePhase;
        }

        private void Subscribe()
        {
            _events.OnHpChanged += HandleHp;
            _events.OnPositionChanged += HandlePosition;
            _events.OnSlotStateChanged += HandleSlotState;
            _events.OnCastRejected += HandleRejected;
            _events.OnStatusEffectChanged += HandleStatus;
            _events.OnDefenseLayerChanged += HandleDefense;
            _events.OnMatchTimeChanged += HandleMatchTime;
            _events.OnScalingStageChanged += HandleStage;
            _events.OnWaveTimerChanged += HandleWave;
            _events.OnAfkWarning += HandleAfk;
            _events.OnBreachStarted += HandleBreach;
            _session.Events.OnPlayerEliminated += HandleEliminated;
            _events.OnMatchStarted += HandleMatchStarted;
            _events.OnMatchEnded += HandleMatchEnded;
            _session.Events.OnPhaseInfo += HandlePhase;
        }

        // ── 레이아웃 ─────────────────────────────────────────

        private void BuildCanvas(Transform parent, Transform viewHead)
        {
            var root = new GameObject("BattleHUD", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var canvas = root.AddComponent<Canvas>();
            var scaler = root.AddComponent<CanvasScaler>();
            RectTransform rt;
            if (Desktop)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = _desktopCamera;
                canvas.planeDistance = 0.55f;
                canvas.sortingOrder = 10;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1600f, 900f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

                rt = new GameObject("Battle panel", typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(root.transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                const float desktopScale = 0.84f;
                rt.anchoredPosition = new Vector2(0f, 8f + CanvasHeight * desktopScale / 2f);
                rt.localScale = Vector3.one * desktopScale;
            }
            else
            {
                canvas.renderMode = RenderMode.WorldSpace;
                scaler.dynamicPixelsPerUnit = 1.5f;
                rt = (RectTransform)root.transform;
                rt.localPosition = localPosition + Vector3.down * 0.05f;
                rt.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);
                rt.localScale = Vector3.one * worldScale;
            }
            rt.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            _canvasRt = rt;

            // 바탕: 반투명 짙은 보라 판 + 보라 테두리 + 모서리 ㄱ자
            Sliced(rt, "Bg", Vector2.zero, new Vector2(CanvasWidth, CanvasHeight),
                   UiTheme.Cut(new Color(0.075f, 0.063f, 0.12f, 0.94f), UiTheme.Alpha(Brass, 0.48f), 12, 2));

            _myHp = BuildHealth(rt, out _myBar, out _myTitle);
            var overlay = Desktop ? (RectTransform)root.transform : BuildHeadOverlay(viewHead ?? parent);
            var timer = UiKit.Node(overlay, "Match timing");
            timer.anchorMin = timer.anchorMax = new Vector2(0.5f, 1f);
            timer.anchoredPosition = new Vector2(0f, -36f);
            BuildTimer(timer);
            if (Polygon) _poly = new PolygonHudPanel(overlay, _session);
            else if (Ffa) _ffa = new FfaHudPanel(overlay, _session);

            _wave = Label(rt, "Wave", new Vector2(-163f, 115f), new Vector2(190f, 24f), 14, TextAnchor.MiddleLeft, UiTheme.Amber, true);
            BuildPosition(rt, new Vector2(0f, 115f));
            _status = Label(rt, "Status", new Vector2(163f, 115f), new Vector2(190f, 24f), 14, TextAnchor.MiddleRight, UiTheme.CyanLight, true);

            for (int i = 0; i < DeckData.SlotCount; i++)
            {
                _rotation[i] = i;
                _slotPos[i] = CardPosition(i);
                BuildSlot(rt, i, _slotPos[i], new Vector2(126f, 158f));
                _slots[i].Card.gameObject.SetActive(i < PlayerState.HandSize);
            }
            _mana = Label(rt, "Mana", new Vector2(0f, -86f), new Vector2(180f, 22f), 16, TextAnchor.MiddleCenter, ManaColor, true);
            for (int i = 0; i < _manaCells.Length; i++)
            {
                var track = Box(rt, "ManaCell", new Vector2(-239.4f + 53.2f * i, -105f), new Vector2(49.2f, 10f), Slate);
                var fill = Box(track.rectTransform, "Fill", Vector2.zero, new Vector2(49.2f, 10f), ManaColor);
                fill.sprite = UiTheme.Cut(Color.white, Color.white, 0, 0);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillAmount = 0f;
                _manaCells[i] = fill;
            }

            _message = Label(rt, "Message", new Vector2(0f, -126f), new Vector2(532f, 25f), 16, TextAnchor.MiddleCenter, UiTheme.Orange, true);
            Glow(_message, UiTheme.Alpha(Color.black, 0.8f));
            _afk = Label(rt, "Afk", new Vector2(0f, 182f), new Vector2(532f, 25f), 19, TextAnchor.MiddleCenter, UiTheme.Enemy, true);
            Glow(_afk, UiTheme.Alpha(Color.black, 0.8f));
            var hint = Label(rt, "Hint", new Vector2(0f, -149f), new Vector2(532f, 24f), 13, TextAnchor.MiddleCenter, UiTheme.Text2, false);
            hint.text = Desktop
                ? "클릭 가이드 · 드래그 룬 · F 인식 · G 조준 · A/D 이동 · X 취소"
                : "카드 핀치 가이드 · 핀치 룬 · 주먹 인식 · 검지 조준 · 손바닥 취소 · 손 휘둘러 이동";

            // 가운데 큰 글자 뒤 어두운 띠 (슬롯 위에 겹쳐도 읽히게, 글자가 있을 때만)
            _centerBack = Sliced(rt, "CenterBack", new Vector2(0f, 60f), new Vector2(532f, 116f),
                                 UiTheme.Cut(new Color(4 / 255f, 2 / 255f, 14 / 255f, 0.9f), UiTheme.Alpha(UiTheme.Purple, 0.55f), 14, 2)).gameObject;
            _centerBack.SetActive(false);
            _center = Label(rt, "Center", new Vector2(0f, 60f), new Vector2(532f, 116f), 51, TextAnchor.MiddleCenter, UiTheme.Text, true);
            _center.font = UiTheme.Display;
            var o = _center.gameObject.AddComponent<Outline>();
            o.effectColor = UiTheme.Alpha(UiTheme.Purple, 0.6f);
            o.effectDistance = new Vector2(3f, 3f);
            _center.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.9f);

            _myHp.text = "--";
            _time.text = "대기";
            _stageText.text = "S0";
            _upText.text = "-:--";
            _wave.text = "";
            _status.text = "";
            _message.text = "";
            _afk.text = "";
            _center.text = "";
        }

        private static Vector2 CardPosition(int position) =>
            new Vector2(-201f + position % PlayerState.HandSize * 134f, 15f);

        private static Text BuildHealth(RectTransform rt, out RectTransform fill, out Text title)
        {
            var track = Sliced(rt, "Health", new Vector2(0f, 144f), new Vector2(528f, 27f),
                               UiTheme.Cut(UiTheme.Hex(0x3b2927), UiTheme.Hex(0x73534b), 4, 1));
            var bar = Box(track.rectTransform, "HealthFill", Vector2.zero, Vector2.zero, UiTheme.Hex(0x9d5546)).rectTransform;
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.one;
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            fill = bar;
            title = Label(rt, "HealthTitle", new Vector2(-190f, 144f), new Vector2(135f, 24f), 17, TextAnchor.MiddleLeft, UiTheme.Text, true);
            title.text = "내 체력";
            return Label(rt, "HealthValue", new Vector2(0f, 144f), new Vector2(200f, 25f), 18, TextAnchor.MiddleCenter, UiTheme.Text, true);
        }

        private RectTransform BuildHeadOverlay(Transform head)
        {
            var go = new GameObject("Head-up indicators", typeof(RectTransform), typeof(Canvas));
            var rt = (RectTransform)go.transform;
            rt.SetParent(head, false);
            rt.localPosition = new Vector3(0f, 0f, 1.45f);
            rt.localScale = Vector3.one * 0.00125f;
            rt.sizeDelta = new Vector2(920f, 660f);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            return rt;
        }

        private void BuildTimer(RectTransform rt)
        {
            Sliced(rt, "TimerPanel", Vector2.zero, new Vector2(Ffa ? 420f : 320f, 70f),
                   UiTheme.Cut(new Color(0f, 0f, 0f, 0.55f), UiTheme.Alpha(UiTheme.Purple, 0.45f), 10, 2));
            _stageText = TimerCell(rt, Ffa ? -150f : -100f, "단계", Dim);
            _time = TimerCell(rt, Ffa ? -50f : 0f, "경기 시간", UiTheme.Text);
            _upText = TimerCell(rt, Ffa ? 50f : 100f, "강화", Brass);
            if (Ffa)
            {
                _stormText = TimerCell(rt, 150f, "폭풍", UiTheme.Orange);
                _stormText.text = "-:--";
            }
        }

        /// <summary>입력 장치 안내 (웹캠 손 추적 연결 상태)</summary>
        public void ShowInputStatus(string text)
        {
            ShowMessage(text, UiTheme.CyanLight);
        }

        private static Text TimerCell(RectTransform rt, float x, string title, Color color)
        {
            var k = UiKit.Kicker(rt, title, UiTheme.Alpha(UiTheme.PurpleLight, 0.75f), TextAnchor.MiddleCenter, 11);
            Place(k.rectTransform, new Vector2(x, 20f), new Vector2(100f, 20f));
            var v = Label(rt, title, new Vector2(x, -10f), new Vector2(100f, 36f), 26, TextAnchor.MiddleCenter, color, true);
            v.font = UiTheme.Display;
            return v;
        }

        private void BuildPosition(RectTransform rt, Vector2 pos)
        {
            string[] names = { "L", "C", "R" };
            for (int i = 0; i < 3; i++)
            {
                var cell = Sliced(rt, "Pos" + names[i], pos + new Vector2((i - 1) * 50f, 0f), new Vector2(44f, 32f),
                                  UiTheme.Cut(new Color(1f, 1f, 1f, 0.12f), Color.white, 0, 2));
                _posCells[i] = cell;
                _posLabels[i] = Label(cell.rectTransform, "L", Vector2.zero, new Vector2(44f, 32f), 18, TextAnchor.MiddleCenter, Dim, true);
                _posLabels[i].font = UiTheme.Display;
                _posLabels[i].text = names[i];
                if (_session.Arena.IsFree) cell.gameObject.SetActive(false); // 자유 이동전에는 열이 없다
            }
            PaintPosition(-1);
        }

        private void BuildSlot(RectTransform rt, int i, Vector2 pos, Vector2 size)
        {
            int spellId = _session.LocalDeck[i];
            var def = spellId > 0 ? _session.Catalog.Get(spellId) : null;
            string code = spellId > 0 ? SpellIds.Code(spellId) : "";
            var card = Sliced(rt, "Slot" + (i + 1), pos, size, null);
            var crt = card.rectTransform;

            // 룬 획순 가이드와 비활성 표시
            float icon = 70f;
            var art = string.IsNullOrEmpty(code) ? null : UiKit.RuneGuide(crt, spellId, code, icon);
            Image mask = null;
            if (art != null)
            {
                Place(art, new Vector2(0f, 17f), new Vector2(icon, icon));
                mask = UiKit.Panel(art, new Color(0.02f, 0.01f, 0.06f, 0.72f), null, "Unavailable");
                mask.sprite = UiTheme.Circle();
                mask.type = UnityEngine.UI.Image.Type.Filled;
                mask.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
                mask.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
                mask.fillClockwise = false;
                mask.fillAmount = 0f;
                UiKit.Stretch(mask.rectTransform);
            }

            float textW = size.x - 8f;
            string display = string.IsNullOrEmpty(code) ? "-" : MetaSkills.TryGet(code, out var info) ? info.Name : def != null ? def.DisplayName : code;
            var name = Label(crt, "Name", new Vector2(0f, -34f), new Vector2(textW, 27f), 18, TextAnchor.MiddleCenter, UiTheme.Text, true);
            name.text = display;
            var infoText = Label(crt, "Info", new Vector2(0f, -59f), new Vector2(textW, 20f), 13, TextAnchor.MiddleCenter, UiTheme.Text2, true);

            _slots[i] = new SlotView
            {
                Card = card,
                Name = name,
                Info = infoText,
                UnavailableMask = mask,
                Cost = def != null ? def.ManaCost : 0,
                High = def != null && def.ManaCost >= 6,
                Empty = string.IsNullOrEmpty(code),
                State = SlotState.Disabled,
            };
            RefreshSlot(i);
        }

        // ── 만들기 도우미 ─────────────────────────────────────

        private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static Image Box(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var img = UiKit.Panel(parent, color, null, name);
            Place(img.rectTransform, pos, size);
            return img;
        }

        private static Image Sliced(RectTransform parent, string name, Vector2 pos, Vector2 size, Sprite sprite)
        {
            var img = UiKit.Panel(parent, Color.white, null, name);
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            Place(img.rectTransform, pos, size);
            return img;
        }

        private static Text Label(RectTransform parent, string name, Vector2 pos, Vector2 size, int fontSize, TextAnchor anchor, Color color, bool bold)
        {
            var t = UiKit.Label(parent, "", fontSize, color, bold, anchor, name);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place(t.rectTransform, pos, size);
            return t;
        }

        private static void Glow(Text t, Color color)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(2f, 2f);
        }

        // ── 이벤트 처리 ───────────────────────────────────────

        private Team Local => _session.Events.HasLocalTeam ? _session.Events.LocalTeam : Team.Home;

        /// <summary>HUD 가 보여 주는 사람 — 평소엔 나, 관전 중엔 보고 있는 사람</summary>
        private Team Viewed => _spectated ?? Local;

        private void HandleHp(Team team, int current, int max)
        {
            _hp[(int)team] = current;
            _maxHp[(int)team] = max;
            RefreshHp();
        }

        private void RefreshHp()
        {
            int me = (int)Viewed;
            _myHp.text = _hp[me] + " / " + _maxHp[me];
            SetBar(_myBar, _maxHp[me] > 0 ? (float)_hp[me] / _maxHp[me] : 0f);
        }

        private static void SetBar(RectTransform fill, float ratio)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.offsetMax = Vector2.zero;
        }

        private void HandlePosition(Team team, Column column)
        {
            if (_spectated.HasValue) RefreshSpectatedPosition();
            else if (team == Local) PaintPosition(column == Column.Left ? 0 : column == Column.Center ? 1 : 2);
        }

        /// <summary>OnPositionChanged 의 열은 내 시점이라, 관전 중에는 보고 있는 사람 시점으로 다시 구한다</summary>
        private void RefreshSpectatedPosition()
        {
            var s = _session.Events.Latest;
            if (s != null) PaintPosition((int)TeamUtil.ToLocalColumn(Viewed, s.Players[(int)Viewed].WorldColumn));
        }

        private void PaintPosition(int index)
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = i == index;
                _posCells[i].color = on ? UiTheme.Cyan : UiTheme.Alpha(UiTheme.Purple, 0.6f);
                _posLabels[i].color = on ? Color.white : Dim;
            }
        }

        /// <summary>레이(PC 마우스)가 맞는 스킬 카드 (빈 슬롯 제외) — SkillGuideView</summary>
        public bool TryGetSlotOnRay(Ray ray, out int slot, out int spellId)
        {
            slot = -1;
            spellId = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                ref var v = ref _slots[i];
                if (v.Card == null || !v.Card.gameObject.activeSelf || v.Empty) continue;
                var rt = v.Card.rectTransform;
                if (!new Plane(rt.forward, rt.position).Raycast(ray, out float d)) continue;
                Vector2 local = rt.InverseTransformPoint(ray.GetPoint(d));
                Vector2 half = rt.rect.size * 0.5f;
                if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y) continue;
                slot = i;
                spellId = _session.LocalDeck[i];
                return true;
            }
            return false;
        }

        /// <summary>스킬창 판 (SkillGuideView 가 포인터를 그 위에 그린다)</summary>
        public RectTransform CanvasRect => _canvasRt;

        public bool IsInHand(int slot) => _rotation[slot] < PlayerState.HandSize;

        /// <summary>레이가 스킬창 판에 닿으면 그 점(캔버스 로컬)과 가장 가까운 카드 (빈 슬롯 제외). 판 밖이면 false</summary>
        public bool TryPointAtSlots(Ray ray, out Vector2 local, out int slot, out int spellId)
        {
            local = default;
            slot = -1;
            spellId = 0;
            if (_canvasRt == null || !new Plane(_canvasRt.forward, _canvasRt.position).Raycast(ray, out float d)) return false;
            local = _canvasRt.InverseTransformPoint(ray.GetPoint(d));
            if (Mathf.Abs(local.x) > CanvasWidth * 0.5f || Mathf.Abs(local.y) > CanvasHeight * 0.5f) return false;
            float best = float.MaxValue;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Card == null || !_slots[i].Card.gameObject.activeSelf || _slots[i].Empty) continue;
                float dist = (local - _slotPos[i]).sqrMagnitude;
                if (dist >= best) continue;
                best = dist;
                slot = i;
                spellId = _session.LocalDeck[i];
            }
            return slot >= 0;
        }

        /// <summary>포인터가 가리키는 카드를 살짝 키운다 (-1 = 없음)</summary>
        public void HighlightSlot(int slot)
        {
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i].Card != null) _slots[i].Card.rectTransform.localScale = Vector3.one * (i == slot ? 1.08f : 1f);
        }

        private void HandleSlotState(int slot, SlotState state)
        {
            if (slot < 0 || slot >= _slots.Length) return;
            _slots[slot].State = state;
            RefreshSlot(slot);
        }

        private void RefreshSlot(int i)
        {
            ref var s = ref _slots[i];
            Color fill, border, nameColor;
            string info;
            switch (s.State)
            {
                case SlotState.Ready:
                    fill = s.High ? UiTheme.Hex(0x493c2e) : Slate;
                    border = s.High ? Brass : ManaColor;
                    nameColor = UiTheme.Text;
                    info = "사용 가능";
                    break;
                case SlotState.Queued:
                    fill = UiTheme.Hex(0x1b2424);
                    border = UiTheme.Hex(0x48524f);
                    nameColor = Dim;
                    info = "";
                    break;
                case SlotState.InsufficientMana:
                    fill = UiTheme.Hex(0x283030);
                    border = UiTheme.Hex(0x596962);
                    nameColor = UiTheme.Text2;
                    info = "마나 부족";
                    break;
                default:
                    fill = UiTheme.Hex(0x191d1d);
                    border = UiTheme.Hex(0x343b3b);
                    nameColor = Dim;
                    info = s.Empty ? "" : "비활성";
                    break;
            }
            if (!s.Empty) info = $"◆ {s.Cost}" + (info.Length > 0 ? "  ·  " + info : "");
            s.Card.sprite = UiTheme.Cut(fill, border, s.State == SlotState.Ready ? 10 : 0, 2);
            s.Name.color = nameColor;
            s.Info.text = info;
            if (s.UnavailableMask != null) s.UnavailableMask.fillAmount = s.State == SlotState.Disabled ? 0.65f : 0f;
        }

        private void HandleRejected(string reason)
        {
            if (reason == "Not in deck")
            {
                ShowMessage("이 스킬은 덱에 없습니다", UiTheme.Orange);
                return;
            }
            ShowMessage(reason, UiTheme.Orange);
        }

        private void HandleStatus(int target, string effectId, bool active, float remaining)
        {
            if (target != TeamUtil.PlayerId(Local)) return;
            if (effectId == "S08_Shield") _shieldEnd = active ? Time.time + remaining : 0f;
            else if (effectId == "S10_Focus") _focusOn = active;
            else if (effectId == "H04_Reflect") _reflectOn = active;
            _lastShieldSecond = int.MinValue; // 상태 글자 다시 그리기
        }

        private void HandleDefense(Team team, bool towerAlive, bool nexusAlive)
        {
            int t = (int)team;
            bool wasTower = _tower[t];
            bool wasNexus = _nexus[t];
            _tower[t] = towerAlive;
            _nexus[t] = nexusAlive;
            string who = Ffa ? TeamUtil.SeatNumber(team) + "번 " : "상대 ";
            if (Ffa && !Polygon) AnnounceLaneTowers(team);
            else if (wasTower && !towerAlive) ShowMessage(TeamUtil.Allied(team, Local) ? "내 타워가 무너졌습니다!" : who + "타워 파괴!", UiTheme.Amber);
            var s = _session.Events.Latest;
            bool eliminated = s != null && s.Players[t].Place != 0; // 탈락 알림을 덮지 않는다
            if (wasNexus && !nexusAlive && !eliminated) ShowMessage(TeamUtil.Allied(team, Local) ? "내 넥서스가 무너졌습니다!" : who + "넥서스 파괴!", UiTheme.Orange);
        }

        /// <summary>개인전: 무너진 레인 타워 알림 — 어느 상대와의 레인이 뚫렸는지까지 말한다</summary>
        private void AnnounceLaneTowers(Team team)
        {
            var s = _session.Events.Latest;
            if (s == null) return;
            for (int c = 0; c < TeamUtil.ColumnCount; c++)
            {
                int index = (int)team * TeamUtil.ColumnCount + c;
                bool alive = s.Tower(team, (Column)c).Alive != 0;
                bool was = _laneTower[index];
                _laneTower[index] = alive;
                if (!was || alive || s.Players[(int)team].Place != 0) continue;
                Team toward = _session.Arena.ColumnTarget(team, (Column)c);
                if (team == Local) ShowMessage("내 타워 파괴 — " + TeamUtil.SeatNumber(toward) + "번 공격이 100% 들어옵니다!", UiTheme.Enemy);
                else if (toward == Local) ShowMessage(TeamUtil.SeatNumber(team) + "번 타워 파괴! 내 공격이 100% 들어갑니다", UiTheme.Amber);
                else ShowMessage(TeamUtil.SeatNumber(team) + "번 타워 파괴!", UiTheme.Amber);
            }
        }

        private void HandleMatchTime(float seconds)
        {
            _matchTime = seconds;
            RefreshTimer();
        }

        private void HandleStage(int stage)
        {
            if (stage > _stage && stage > 0) ShowMessage("강화! " + stage + "단계 — 모든 공격이 세집니다", UiTheme.Green);
            _stage = stage;
            RefreshTimer();
        }

        private void RefreshTimer()
        {
            int total = Mathf.FloorToInt(_matchTime);
            float interval = _session.Rules.ScalingInterval;
            int next = interval > 0f ? Mathf.CeilToInt(interval - (_matchTime % interval)) : 0;
            _time.text = (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
            _stageText.text = "S" + _stage;
            _upText.text = (next / 60) + ":" + (next % 60).ToString("00");
            if (!Ffa) return;
            var s = _session.Events.Latest;
            if (s == null) return;
            int storm = Mathf.CeilToInt(s.Header.StormIn);
            _stormText.text = storm > 0 ? (storm / 60) + ":" + (storm % 60).ToString("00") : "폭풍!";
            if (storm == 30) ShowMessage("30초 뒤 마나 폭풍 — 구조물과 마법사가 깎입니다", UiTheme.Amber);
            if (storm == 0 && !_stormAnnounced)
            {
                _stormAnnounced = true;
                ShowMessage("마나 폭풍 시작!", UiTheme.Enemy);
            }
        }

        private bool _stormAnnounced;

        /// <summary>관전 중 안내 — 큰 "N위 탈락" 글자는 잠깐만 두고, 아래에 누구를 보고 있는지 계속 보여 준다.
        /// target: HUD 가 보여 줄 사람 (null 이면 지금 사람 유지 — 경기가 끝났을 때)</summary>
        public void SetSpectating(Team? target, string text)
        {
            if (_message == null) return;
            if (_centerUntil == float.MaxValue) _centerUntil = Time.time + 2.5f;
            if (target.HasValue)
            {
                _spectated = target;
                _myTitle.text = TeamUtil.SeatNumber(target.Value) + "번";
                RefreshHp();
                RefreshSpectatedPosition();
            }
            _spectateText = text;
            _message.text = text;
            _message.color = UiTheme.CyanLight;
            _messageUntil = float.MaxValue;
        }

        private void HandleEliminated(Team team, int place)
        {
            if (team == Local) return; // 내 탈락은 경기 종료 글자로 나온다
            ShowMessage(TeamUtil.SeatNumber(team) + "번 탈락 — " + place + "위", UiTheme.Amber);
        }

        private void HandleWave(float nextIn, bool isBrute)
        {
            _wave.text = "다음 웨이브 " + Mathf.CeilToInt(nextIn) + "초" + (isBrute ? "  +브루트" : "");
        }

        private void HandleAfk(float secondsLeft)
        {
            _afk.text = secondsLeft < 0f ? "" : "움직임이 없습니다!  " + Mathf.CeilToInt(secondsLeft) + "초 뒤 기권 처리";
        }

        private void HandleBreach(Team attacker)
        {
            ShowMessage(attacker == Local ? "돌파! 아군 유닛이 상대 마법사를 공격합니다" : "경고: 적 유닛이 돌파했습니다!", UiTheme.Enemy);
        }

        private void HandleMatchStarted(OpponentType opponent)
        {
            ShowCenter("FIGHT!", 1.5f);
            ShowMessage(Ffa ? "마지막까지 살아남으세요!" : opponent == OpponentType.Bot ? "상대: 봇" : "상대: 사람", UiTheme.CyanLight);
            _afk.text = "";
        }

        private void HandleMatchEnded(MatchResult result, MatchEndReason reason, float duration)
        {
            string title;
            switch (result)
            {
                case MatchResult.Win: title = "VICTORY"; break;
                case MatchResult.Lose: title = "DEFEATED"; break;
                case MatchResult.Draw: title = "DRAW"; break;
                default: title = "NO CONTEST"; break;
            }
            _center.color = result == MatchResult.Lose ? UiTheme.Enemy : result == MatchResult.Win ? UiTheme.PurplePale : UiTheme.Text;
            if (Ffa && result == MatchResult.Lose) title = _session.Events.LocalPlace + "위 탈락";
            ShowCenter(title, -1f);
            int t = Mathf.FloorToInt(duration);
            _message.text = ReasonText(reason) + "  ·  " + (t / 60) + ":" + (t % 60).ToString("00");
            _message.color = UiTheme.Text2;
            _messageUntil = float.MaxValue;
        }

        private static string ReasonText(MatchEndReason reason)
        {
            switch (reason)
            {
                case MatchEndReason.PlayerDeath: return "마법사 쓰러짐";
                case MatchEndReason.NexusDestroyed: return "넥서스 파괴";
                case MatchEndReason.Afk: return "장시간 무활동";
                case MatchEndReason.Disconnect: return "연결 끊김";
                case MatchEndReason.Draw: return "무승부";
                default: return "무효 경기";
            }
        }

        private void HandlePhase(MatchPhase phase, float timeLeft)
        {
            switch (phase)
            {
                case MatchPhase.WaitingForPlayers:
                    _center.font = UiTheme.Bold;
                    _center.fontSize = 44;
                    ShowCenter(Ffa ? "자리가 차기를 기다리는 중…" : "상대를 기다리는 중…", -1f);
                    _time.text = "대기";
                    break;
                case MatchPhase.Countdown:
                    _center.font = UiTheme.Display;
                    _center.fontSize = 84;
                    _center.color = UiTheme.Text;
                    ShowCenter(Mathf.Max(1, Mathf.CeilToInt(timeLeft)).ToString(), -1f);
                    break;
                case MatchPhase.Playing:
                    _center.font = UiTheme.Display;
                    _center.fontSize = 84;
                    break;
                case MatchPhase.Ended:
                    if (timeLeft > 0f) _afk.text = "다음 경기까지 " + Mathf.CeilToInt(timeLeft) + "초";
                    break;
            }
        }

        private void ShowMessage(string text, Color color)
        {
            _message.text = text;
            _message.color = color;
            _messageUntil = Time.time + 2.5f;
        }

        private void ShowCenter(string text, float seconds)
        {
            _center.text = text;
            _centerBack.SetActive(!string.IsNullOrEmpty(text));
            _centerUntil = seconds > 0f ? Time.time + seconds : float.MaxValue;
        }

        private void UpdateHand(MatchSnapshot snapshot)
        {
            if (snapshot == null || !_session.Events.HasLocalTeam || snapshot.Player(Local).Present == 0) return;
            for (int i = 0; i < _slots.Length; i++)
            {
                int position = snapshot.Slot(Local, i).RotationIndex;
                if (position == _rotation[i]) continue;
                _rotation[i] = position;
                _slots[i].Card.gameObject.SetActive(position < PlayerState.HandSize);
                _slotPos[i] = CardPosition(position);
                _slots[i].Card.rectTransform.anchoredPosition = _slotPos[i];
            }

            float mana = snapshot.Player(Local).Mana;
            for (int i = 0; i < _manaCells.Length; i++) _manaCells[i].fillAmount = Mathf.Clamp01(mana - i);
            int whole = Mathf.FloorToInt(mana);
            if (whole == _displayMana) return;
            _displayMana = whole;
            _mana.text = $"마나 {whole}/{PlayerState.MaxMana}";
        }

        private int _lastRespawnSecond;
        private bool _frozen;

        private void Update()
        {
            if (_session == null) return;
            float now = Time.time;
            UpdateHand(_session.Events.Latest);
            if (_ffa != null) _ffa.Tick(_session.Events.Latest, Viewed);
            if (_poly != null) _poly.Tick(_session.Events.Latest, Viewed);

            // 자유 이동전: 쓰러지면 부활까지 남은 초
            var latest = _session.Events.Latest;
            int respawn = latest != null && _session.Arena.IsFree ? latest.Players[(int)Local].RespawnIn : 0;
            if (respawn != _lastRespawnSecond)
            {
                _lastRespawnSecond = respawn;
                if (respawn > 0) ShowCenter("부활까지 " + respawn + "초", 1.1f);
            }
            bool frozen = latest != null && _session.Arena.IsFree && (latest.Players[(int)Local].Flags & PlayerFlags.Frozen) != 0;
            if (frozen && !_frozen) ShowMessage("빙결! 잠시 움직일 수 없습니다", UiTheme.CyanLight);
            _frozen = frozen;

            int shieldSecond = _shieldEnd > now ? Mathf.CeilToInt(_shieldEnd - now) : -1;
            if (shieldSecond != _lastShieldSecond)
            {
                _lastShieldSecond = shieldSecond;
                string status = shieldSecond > 0 ? "쉴드 " + shieldSecond + "초" : "";
                if (_reflectOn) status += (status.Length > 0 ? "  ·  " : "") + "반사 결계";
                if (_focusOn) status += (status.Length > 0 ? "  ·  " : "") + $"집중 ×{_session.Catalog.Get(SpellIds.S10_Focus)?.EffectRatio:0.##}";
                _status.text = status;
            }

            if (_message.text.Length > 0 && now > _messageUntil)
            {
                _message.text = _spectateText ?? "";
                _message.color = UiTheme.CyanLight;
                _messageUntil = float.MaxValue;
            }
            if (_center.text.Length > 0 && now > _centerUntil)
            {
                _center.text = "";
                _centerBack.SetActive(false);
            }
        }
    }
}
