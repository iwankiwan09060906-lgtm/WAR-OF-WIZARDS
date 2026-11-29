// C01 로그인 · 회원가입 — VR UI 프로토타입(Figma Make, 이식 후 삭제)의 LoginScreen.tsx · SignUpScreen.tsx 를 Unity로 옮김
//   가운데 카드 하나: 작은 머리말("VR MAGIC BATTLE" / "JOIN THE REALM") · Cinzel 제목(그라데이션) · 마름모 구분선 · 입력칸 · 보라 버튼
//   · "또는" · 아래 전환 링크. 회원가입은 배경이 청록으로 바뀌고 비밀번호 강도 막대(약함~매우 강함)가 붙는다.
//   "Google 계정으로 계속하기" = 기기 로그인(Device Flow, Backend/GoogleDeviceAuth): 코드가 미리 채워진 주소를
//   PC 는 브라우저로 바로 열고, Quest 는 QR 로 띄운다 (휴대폰으로 찍으면 끝). 유저가 계정을 고르면 게임 서버 토큰으로 바꾼다.
//   그 아래 게스트 입장(이름만으로 바로).
//   덧붙인 것: 데모 계정 · 서버 없이 오프라인 시작 · 서버 주소 바꾸기(Quest는 서버 PC의 IP가 필요) · 비밀번호 재설정 요청.

using System.Collections;
using System.Text.RegularExpressions;
using SpellboundVR.Backend;
using UnityEngine;
using UnityEngine.UI;

namespace SpellboundVR.UI
{
    public sealed class LoginScreen : MetaScreen
    {
        private static readonly Regex NickRule = new Regex("^[A-Za-z0-9가-힣_]{2,12}$");

        private readonly bool _signup;
        private bool? _serverOk;
        private bool _editServer;
        private bool _emailMode;   // 기본은 '바로 시작하기' 하나, 이메일 로그인은 눌렀을 때만 펼친다
        private Text _error;

        // Google 기기 로그인
        private bool _googleMode;
        private GoogleDeviceAuth _google;
        private string _googleStatus = "";
        private bool _googleBusy;
        private Texture2D _qr;
        private string _qrUrl;

        public LoginScreen(bool signup) => _signup = signup;

        public override string Title => null;
        public override bool ShowBackToLobby => false;
        public override Color Mood => _signup ? UiTheme.Cyan : UiTheme.Purple;
        public override float CircleAlpha => 0.2f;

        private bool _discovering;
        private static bool s_autoDiscovered;
        private string _discoverNote = "";

        protected override void OnOpen()
        {
            _serverOk = null;
            _emailMode = false;
            CheckServer();
        }

        /// <summary>같은 Wi-Fi에서 서버 PC를 찾아 주소를 자동으로 바꾼다 (헤드셋에서 IP를 칠 필요 없음)</summary>
        private void Discover()
        {
            if (_discovering) return;
            _discovering = true;
            _discoverNote = "같은 Wi-Fi에서 서버를 찾는 중… (최대 4초)";
            Redraw();
            BackendClient.Instance.DiscoverServer((ok, info) =>
            {
                _discovering = false;
                _discoverNote = ok ? "서버를 찾았습니다: " + info : info;
                _serverOk = null;
                if (IsOpen) Redraw();
                if (ok) CheckServer();
            });
        }

        protected override void OnClose() => StopGoogle();

        private void CheckServer()
        {
            BackendClient.Instance.Get<HealthDto>("/api/health", _ => { _serverOk = true; Redraw(); }, _ =>
            {
                _serverOk = false;
                Redraw();
                // 이 PC 의 서버가 꺼져 있으면 직접 켠다
                if (LocalServer.TryStart(BackendClient.Instance.ServerUrl))
                {
                    BackendClient.Instance.StartCoroutine(WaitForLocalServer());
                    return;
                }
                // 서버에 못 붙으면 앱을 켠 뒤 한 번 자동으로 찾아 본다
                if (!s_autoDiscovered && !_discovering) { s_autoDiscovered = true; Discover(); }
            });
        }

        private IEnumerator WaitForLocalServer()
        {
            _discoverNote = "이 PC 의 서버를 켜는 중…";
            Redraw();
            for (int i = 0; i < 30 && IsOpen && _serverOk != true; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                BackendClient.Instance.Get<HealthDto>("/api/health", _ => HandleLocalServerUp(), _ => { });
            }
            if (_serverOk == true) yield break;
            _discoverNote = "서버를 켜지 못했습니다. StartServer.bat 을 직접 실행해 보세요.";
            if (IsOpen) Redraw();
        }

        private void HandleLocalServerUp()
        {
            if (_serverOk == true) return;
            _serverOk = true;
            _discoverNote = "";
            if (IsOpen) Redraw();
            if (BackendClient.Instance.HasToken) AuthService.RestoreSession(_ => Enter(null), _ => { }); // 시작할 때 서버가 없어 못 한 자동 로그인
        }

        protected override void Build(RectTransform body)
        {
            var center = UiKit.Stretch(UiKit.HBox(body, 70, 0, TextAnchor.MiddleCenter, "Auth"));
            var lg = center.GetComponent<HorizontalLayoutGroup>();
            lg.childForceExpandWidth = false;
            lg.childForceExpandHeight = false;
            BuildLogo(center);
            var card = UiKit.Card(center, 44, _signup ? 10 : 12, "Card", UiTheme.Panel,
                                  UiTheme.Alpha(_signup ? UiTheme.Cyan : UiTheme.Purple, 0.32f));
            card.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(56, 56, _signup ? 34 : 40, _signup ? 30 : 34);
            UiKit.Size(card, 700, -1);

            UiKit.Heading(card, _signup ? "계정 만들기" : _emailMode ? "이메일 로그인" : "환영합니다");
            if (_googleMode) BuildGoogle(card);
            else if (_signup) BuildSignup(card);
            else BuildLogin(card);
            BuildServer(card);
        }

        // ── 로고 ───────────────────────────────────────────────

        private void BuildLogo(Transform card)
        {
            var logo = UiKit.VBox(card, 14, 8, TextAnchor.MiddleLeft, "Logo");
            UiKit.Size(logo, 460);
            UiKit.Display(logo, "Draw Your\nSpell", 70, UiTheme.Text, TextAnchor.MiddleLeft);
            var line = UiKit.Panel(logo, UiTheme.PlayHi);
            UiKit.Size(line, 82, 2);
            UiKit.Label(logo, "손으로 룬을 그려\n마법을 쏘는 마법사 대전", UiTheme.FontBody, UiTheme.Text2);
        }

        // ── 로그인 ─────────────────────────────────────────────

        private void BuildLogin(Transform card)
        {
            if (_emailMode) { BuildEmailLogin(card); return; }

            UiKit.Label(card, "처음이라면 아래 버튼 하나면 됩니다. 가입 없이 게스트로 바로 플레이해요.", UiTheme.FontSmall - 1, UiTheme.Text2);
            _error = UiKit.Label(card, "", UiTheme.FontSmall - 1, UiTheme.Enemy, false, TextAnchor.MiddleLeft, "Error");
            Button quick = null;
            quick = UiKit.Button(card, "바로 시작하기", BtnStyle.Play, () =>
            {
                Err("");
                var done = UiKit.Busy(quick, "입장 중…");
                AuthService.LoginAsGuest("Guest" + Random.Range(100, 1000), _ => Enter(done), er => { done(); Err(er); });
            }, -1, 84, UiTheme.FontTitle);

            Or(card);

            // Google 계정으로 계속하기 (옅은 판 + 보라 테두리 + 컬러 G)
            var gb = UiKit.Button(card, "", BtnStyle.Ghost, StartGoogle, -1, 60);
            gb.GetComponent<Image>().sprite = UiTheme.Cut(new Color(1f, 1f, 1f, 0.03f), UiTheme.Alpha(UiTheme.Purple, 0.3f), 0, 2);
            UiKit.Clear(gb.transform);
            var gRow = UiKit.Stretch(UiKit.HBox(gb.transform, 14, 0, TextAnchor.MiddleCenter, "Row"));
            gRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            UiKit.Label(gRow, "<color=#4285F4>G</color><color=#EA4335>o</color><color=#FBBC05>o</color><color=#4285F4>g</color><color=#34A853>l</color><color=#EA4335>e</color>",
                        UiTheme.FontTitle - 2, Color.white, true).horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Label(gRow, "계정으로 계속하기", UiTheme.FontBody, UiTheme.Text, true).horizontalOverflow = HorizontalWrapMode.Overflow;

            UiKit.Button(card, "이메일로 로그인", BtnStyle.Ghost, () => { _emailMode = true; Redraw(); }, -1, 60);
            Switcher(card, "계정이 없으신가요?", "회원가입", UiTheme.CyanLight, MetaScreenId.Signup);
        }

        private void BuildEmailLogin(Transform card)
        {
            var email = UiKit.Field(card, "이메일", "wizard@example.com", false, 80);
            email.contentType = InputField.ContentType.EmailAddress;
            var pw = UiKit.Field(card, "비밀번호", "6자 이상", true, 64);
            Peek(pw);

            _error = UiKit.Label(card, "", UiTheme.FontSmall - 1, UiTheme.Enemy, false, TextAnchor.MiddleLeft, "Error");
            Button submit = null;
            submit = UiKit.Button(card, "로그인", BtnStyle.Play, () =>
            {
                Err("");
                string e = email.text.Trim(), p = pw.text;
                if (!e.Contains("@")) { Err("올바른 이메일 주소를 입력해주세요."); return; }
                if (p.Length < 6) { Err("비밀번호는 6자 이상이어야 합니다."); return; }
                var done = UiKit.Busy(submit, "주문 시전 중…");
                AuthService.Login(e, p, _ => Enter(done), er => { done(); Err(er); });
            }, -1, 70, UiTheme.FontTitle - 2);

            var links = UiKit.HBox(card, 0, 0, TextAnchor.MiddleCenter, "Links");
            links.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            SmallLink(links, "← 다른 방법", UiTheme.PurpleLight, () => { _emailMode = false; Redraw(); });
            UiKit.Spacer(links);
            Button demo = null;
            demo = SmallLink(links, "데모 계정", UiTheme.Text3, () =>
            {
                var done = UiKit.Busy(demo, "입장 중…");
                AuthService.Login("demo@wow.dev", "demo1234", _ => Enter(done), er => { done(); Err(er); });
            });
            Button forgot = null;
            forgot = SmallLink(links, "비밀번호 찾기", UiTheme.Text3, () =>
            {
                string e = email.text.Trim();
                if (!e.Contains("@")) { Err("재설정할 계정의 이메일을 먼저 입력해주세요."); return; }
                var done = UiKit.Busy(forgot, "요청 중…");
                AuthService.RequestPasswordReset(e, msg => { done(); Err(""); MetaUiRoot.Toast(msg, Tone.Cyan); }, er => { done(); Err(er); });
            });
        }

        // ── Google 기기 로그인 (Device Flow) ───────────────────

        private void StartGoogle()
        {
            Err("");
            _googleMode = true;
            _googleBusy = false;
            _googleStatus = "Google에 로그인 코드를 요청하는 중…";
            if (_google == null)
            {
                _google = new GameObject("[GoogleDeviceAuth]").AddComponent<GoogleDeviceAuth>();
                _google.OnStatus += m => { _googleStatus = m; };
                _google.OnCodeIssued += code =>
                {
                    if (!Application.isMobilePlatform) Application.OpenURL(code.PrefilledUrl); // PC: 코드가 채워진 브라우저를 바로 연다
                    Redraw();
                };
                _google.OnFailed += m => { _googleStatus = m; Redraw(); };
                _google.OnSucceeded += HandleGoogleTokens;
            }
            _google.Begin();
            Redraw();
        }

        private void StopGoogle()
        {
            _googleMode = false;
            _googleBusy = false;
            if (_google != null) Object.Destroy(_google.gameObject);
            _google = null;
            if (_qr != null) Object.Destroy(_qr);
            _qr = null;
            _qrUrl = null;
        }

        private void HandleGoogleTokens(GoogleDeviceAuth.GoogleTokens tokens)
        {
            _googleBusy = true;
            _googleStatus = "Google 승인 완료 — 게임 서버에 로그인하는 중…";
            Redraw();
            AuthService.LoginWithGoogle(tokens.id_token, tokens.access_token,
                user =>
                {
                    MetaUiRoot.Toast($"{user.nickname} 마법사님, 환영합니다!", Tone.Play);
                    Enter(StopGoogle);
                },
                er =>
                {
                    _googleBusy = false;
                    _googleStatus = "게임 서버 로그인 실패: " + er;
                    if (_google != null) _google.Cancel();
                    Redraw();
                });
        }

        private void BuildGoogle(Transform card)
        {
            var dc = _google != null ? _google.Current : null;
            bool waiting = dc != null && _google.IsRunning;
            bool pc = !Application.isMobilePlatform;

            var box = UiKit.Card(card, 26, 10, "Device", new Color(0f, 0f, 0f, 0.35f), UiTheme.Alpha(UiTheme.Cyan, 0.4f));
            box.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            UiKit.Kicker(box, "Google Login", UiTheme.CyanLight, TextAnchor.MiddleCenter, 14);
            UiKit.Label(box, pc ? "열린 브라우저에서 Google 계정을 고르면 바로 로그인됩니다" : "휴대폰 카메라로 QR 을 찍고 Google 계정을 고르세요",
                        UiTheme.FontSmall, UiTheme.Text2, false, TextAnchor.MiddleCenter);
            if (!pc && dc != null) BuildQr(box, dc.PrefilledUrl);
            UiKit.Spacer(box, 0, 6);
            UiKit.Label(box, "코드를 직접 넣을 때", UiTheme.FontSmall - 4, UiTheme.Text3, false, TextAnchor.MiddleCenter);
            var url = UiKit.Label(box, dc != null ? dc.Url : "…", UiTheme.FontSmall, UiTheme.CyanLight, true, TextAnchor.MiddleCenter);
            url.horizontalOverflow = HorizontalWrapMode.Overflow;
            var code = UiKit.Display(box, dc != null ? dc.user_code : "- - - -", 36, UiTheme.Text, TextAnchor.MiddleCenter, true);
            UiKit.Size(code, -1, 50);
            var expiry = UiKit.Label(box, waiting ? GoogleDeviceAuth.FormatExpiry(Mathf.CeilToInt(_google.SecondsLeft)) : " ",
                                     UiTheme.FontSmall, UiTheme.Amber, true, TextAnchor.MiddleCenter);

            var status = UiKit.Label(card, _googleStatus, UiTheme.FontSmall - 1,
                                     waiting || _googleBusy ? UiTheme.PurpleLight : UiTheme.Enemy, false, TextAnchor.MiddleCenter, "Status");
            if (_google != null)
            {
                // GoogleDeviceAuth 가 남은 시간 · 진행 문구를 직접 갱신한다
                _google.urlText = url;
                _google.userCodeText = code;
                _google.expiryText = waiting ? expiry : null;
                _google.statusText = status;
            }

            var row = UiKit.HBox(card, 10, 0, TextAnchor.MiddleCenter, "Actions");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            if (!waiting && !_googleBusy)
                UiKit.Size(UiKit.Button(row, "새 코드 받기", BtnStyle.Info, StartGoogle, -1, 58), -1, -1, 1);
            if (waiting && pc)
                UiKit.Size(UiKit.Button(row, "브라우저 다시 열기", BtnStyle.Info, () => Application.OpenURL(dc.PrefilledUrl), -1, 58), -1, -1, 1);
            UiKit.Size(UiKit.Button(row, "취소", BtnStyle.Ghost, () => { StopGoogle(); Redraw(); }, -1, 58), -1, -1, 1);
            UiKit.Label(card, "처음 로그인하는 Google 계정은 마법사 계정이 자동으로 만들어집니다.", UiTheme.FontSmall - 4, UiTheme.Text3, false, TextAnchor.MiddleCenter);
        }

        /// <summary>코드가 채워진 로그인 주소의 QR — 흰 여백 4칸 (스캐너가 요구한다)</summary>
        private void BuildQr(Transform parent, string url)
        {
            const int Margin = 4;
            if (_qrUrl != url)
            {
                bool[,] modules = QrCode.Encode(url);
                int n = modules.GetLength(0);
                if (_qr != null) Object.Destroy(_qr);
                _qr = new Texture2D(n + Margin * 2, n + Margin * 2, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[_qr.width * _qr.height];
                for (int y = 0; y < _qr.height; y++)
                    for (int x = 0; x < _qr.width; x++)
                    {
                        int mx = x - Margin, my = n - 1 - (y - Margin); // 텍스처는 아래가 0
                        bool dark = mx >= 0 && my >= 0 && mx < n && my < n && modules[my, mx];
                        pixels[y * _qr.width + x] = dark ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
                    }
                _qr.SetPixels32(pixels);
                _qr.Apply(false);
                _qrUrl = url;
            }
            var row = UiKit.HBox(parent, 0, 0, TextAnchor.MiddleCenter, "Qr");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var go = new GameObject("Code", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(row, false);
            var image = go.GetComponent<RawImage>();
            image.texture = _qr;
            image.raycastTarget = false;
            UiKit.Size(image, 240, 240);
        }

        // ── 회원가입 ───────────────────────────────────────────

        private void BuildSignup(Transform card)
        {
            var nick = UiKit.Field(card, "마법사 이름 (닉네임)", "Arcane_Wizard", false, 12);
            var nickHint = UiKit.Label(card, "2~12자, 한글·영문·숫자·_ 사용 가능", UiTheme.FontSmall - 3, UiTheme.Text3, false, TextAnchor.MiddleLeft, "NickHint");
            nick.onEndEdit.AddListener(v =>
            {
                v = v.Trim();
                if (v.Length == 0) return;
                if (!NickRule.IsMatch(v)) { nickHint.color = UiTheme.Enemy; nickHint.text = "닉네임은 2~12자, 한글·영문·숫자·_ 만 사용할 수 있습니다."; return; }
                AuthService.CheckNickname(v, ok =>
                {
                    if (nickHint == null) return;
                    nickHint.color = ok ? UiTheme.Green : UiTheme.Enemy;
                    nickHint.text = ok ? $"'{v}' 은(는) 쓸 수 있는 이름입니다." : "이미 사용 중인 닉네임입니다.";
                });
            });
            var email = UiKit.Field(card, "이메일", "wizard@example.com", false, 80);
            email.contentType = InputField.ContentType.EmailAddress;

            var pw = UiKit.Field(card, "비밀번호", "6자 이상 · '보기'로 확인", true, 64);
            Peek(pw);

            var tRow = UiKit.HBox(card, 12, 0, TextAnchor.MiddleLeft, "Terms");
            var terms = UiKit.Switch(tRow, false, null, UiTheme.Cyan);
            UiKit.Label(tRow, $"<color={UiKit.Hex(UiTheme.PurplePale)}>[필수]</color> <color={UiKit.Hex(UiTheme.CyanLight)}>이용약관</color> 및 <color={UiKit.Hex(UiTheme.CyanLight)}>개인정보처리방침</color>에 동의합니다.",
                        UiTheme.FontSmall - 1, UiTheme.PurpleLight);

            _error = UiKit.Label(card, "", UiTheme.FontSmall - 1, UiTheme.Enemy, false, TextAnchor.MiddleLeft, "Error");
            Button submit = null;
            submit = UiKit.Button(card, "가입하고 시작하기", BtnStyle.Play, () =>
            {
                Err("");
                string n = nick.text.Trim(), e = email.text.Trim(), p = pw.text;
                if (!NickRule.IsMatch(n)) { Err("닉네임은 2~12자, 한글·영문·숫자·_ 만 사용할 수 있습니다."); return; }
                if (!e.Contains("@")) { Err("올바른 이메일 주소를 입력해주세요."); return; }
                if (p.Length < 6) { Err("비밀번호는 6자 이상이어야 합니다."); return; }
                if (!terms.isOn) { Err("필수 약관에 동의해주세요."); return; }
                var done = UiKit.Busy(submit, "계정 생성 중…");
                AuthService.Register(e, p, n, user => { MetaUiRoot.Toast($"{user.nickname} 마법사님, 환영합니다!", Tone.Play); Enter(done); }, er => { done(); Err(er); });
            }, -1, 70, UiTheme.FontTitle - 2);


            Switcher(card, "이미 계정이 있으신가요?", "로그인", UiTheme.PurpleLight, MetaScreenId.Login);
        }

        // ── 서버 상태 · 주소 (Quest에서는 서버 PC의 IP로 바꿔야 한다) ──

        private void BuildServer(Transform card)
        {
            var status = UiKit.HBox(card, 10, 0, TextAnchor.MiddleCenter, "Server");
            status.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            UiKit.Dot(status, _serverOk == null ? UiTheme.Amber : _serverOk.Value ? UiTheme.Green : UiTheme.Enemy, 10);
            UiKit.Label(status, _serverOk == null ? "서버 확인 중…" : _serverOk.Value ? "서버 연결됨" : "서버에 연결할 수 없어요",
                        UiTheme.FontSmall - 4, UiTheme.Text3).horizontalOverflow = HorizontalWrapMode.Overflow;
            SmallLink(status, _editServer ? "닫기" : "서버 설정", UiTheme.CyanLight, () => { _editServer = !_editServer; Redraw(); });
            if (!string.IsNullOrEmpty(_discoverNote)) UiKit.Label(card, _discoverNote, UiTheme.FontSmall - 4, _discovering ? UiTheme.Amber : UiTheme.Text2, false, TextAnchor.MiddleCenter);
            if (_serverOk == false)
            {
                UiKit.Label(card, "PC에서 StartServer.bat 을 켜고 Quest와 같은 Wi-Fi인지 확인하세요.\n(처음 한 번 Backend/open-firewall.bat 을 관리자 권한으로 실행)", UiTheme.FontSmall - 4, UiTheme.Text3, false, TextAnchor.MiddleCenter);
                UiKit.Button(card, "서버 없이 연습하기 (봇전)", BtnStyle.Info, () => MetaFlow.Instance?.StartOffline(), -1, 54, UiTheme.FontSmall);
            }
            if (!_editServer) return;
            UiKit.Label(card, BackendClient.Instance.ServerUrl, UiTheme.FontSmall - 4, UiTheme.Text3, false, TextAnchor.MiddleCenter);
            var r = UiKit.HBox(card, 10, 0, TextAnchor.MiddleLeft, "ServerUrl");
            var url = UiKit.Input(r, "서버 PC IP (예: 192.168.0.10)", false, 80, 52);
            url.text = BackendClient.Instance.ServerUrl;
            UiKit.Size(url, -1, -1, 1);
            UiKit.Button(r, "저장", BtnStyle.Default, () =>
            {
                BackendClient.Instance.SetServerUrl(url.text); // IP만 넣어도 http:// · :8080 을 붙인다, 비우면 빌드 기본 주소
                _editServer = false;
                _serverOk = null;
                Redraw();
                CheckServer();
            }, 110, 52);
            var more = UiKit.HBox(card, 10, 0, TextAnchor.MiddleCenter, "ServerMore");
            more.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            SmallLink(more, "같은 Wi-Fi에서 자동 찾기", UiTheme.CyanLight, Discover);
            SmallLink(more, "서버 없이 시작", UiTheme.CyanLight, () => MetaFlow.Instance?.StartOffline());
        }

        // ── 작은 부품 ──────────────────────────────────────────

        /// <summary>"또는" 가로줄</summary>
        private static void Or(Transform card)
        {
            var row = UiKit.HBox(card, 16, 0, TextAnchor.MiddleCenter, "Or");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            UiKit.Size(UiKit.Panel(row, UiTheme.Alpha(UiTheme.Purple, 0.3f)), -1, 1, 1);
            UiKit.Label(row, "또는", UiTheme.FontSmall - 3, UiTheme.Text3, false, TextAnchor.MiddleCenter).horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Size(UiKit.Panel(row, UiTheme.Alpha(UiTheme.Purple, 0.3f)), -1, 1, 1);
        }

        /// <summary>"계정이 없으신가요? 회원가입" — 앞은 흐린 글, 뒤는 링크</summary>
        private void Switcher(Transform card, string lead, string link, Color linkColor, MetaScreenId to)
        {
            var row = UiKit.HBox(card, 8, 0, TextAnchor.MiddleCenter, "Switch");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            UiKit.Label(row, lead, UiTheme.FontSmall - 1, UiTheme.Text3, false, TextAnchor.MiddleCenter).horizontalOverflow = HorizontalWrapMode.Overflow;
            SmallLink(row, link, linkColor, () => Ui.Go(to), UiTheme.FontSmall - 1, true);
        }

        private static Button SmallLink(Transform parent, string text, Color color, UnityEngine.Events.UnityAction onClick, int size = UiTheme.FontSmall - 3, bool bold = false)
        {
            var b = UiKit.Button(parent, text, BtnStyle.Text, onClick, -1, 40, size);
            var t = b.GetComponentInChildren<Text>();
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            if (!bold) t.font = UiTheme.Regular;
            UiKit.Size(b, t.preferredWidth + 16, 40);
            UiKit.Stretch(t.rectTransform, 8, 0, 8, 0);
            return b;
        }

        /// <summary>비밀번호 칸 오른쪽 "보기 / 숨김" (프로토타입 눈 아이콘)</summary>
        private static void Peek(InputField input)
        {
            var rt = (RectTransform)input.transform;
            var b = UiKit.Button(rt, "보기", BtnStyle.Text, null, 78, 44, UiTheme.FontSmall - 3);
            var t = b.GetComponentInChildren<Text>();
            t.color = UiTheme.PurpleLight;
            var brt = (RectTransform)b.transform;
            var le = b.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 0.5f);
            brt.pivot = new Vector2(1f, 0.5f);
            brt.anchoredPosition = new Vector2(-6f, 0f);
            brt.sizeDelta = new Vector2(78f, 44f);
            ((RectTransform)input.textComponent.transform).offsetMax = new Vector2(-88f, -4f);
            b.onClick.AddListener(() =>
            {
                bool hidden = input.contentType == InputField.ContentType.Password;
                input.contentType = hidden ? InputField.ContentType.Standard : InputField.ContentType.Password;
                input.ForceLabelUpdate();
                t.text = hidden ? "숨김" : "보기";
            });
        }


        private void Err(string message)
        {
            if (_error != null) _error.text = message ?? "";
        }

        private void Enter(System.Action done)
        {
            MetaState.Offline = false;
            MetaState.LoadPlayer(() =>
            {
                done?.Invoke();
                if (IsOpen) MetaFlow.Instance.ShowEntry();
            });
        }
    }
}
