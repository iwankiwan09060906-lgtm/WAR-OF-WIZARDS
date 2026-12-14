# SpellBound (스펠바운드)

Quest 3 핸드트래킹으로 허공에 룬을 그려 마법을 쓰는 실시간 대전 게임. **다인전(3~6명, 정N각형 전장)** · 4인 개인전 · 2대2 팀전 · 1:1 · 자유 이동전을 랭킹전 · 친선전 · 봇전으로 할 수 있고, 빈자리는 AI 가 채운다. 레인 위에서 미니언 · 소환수가 싸우고, 플레이어는 스킬 19종(일반 13 · 고위력 6) 중 8장으로 덱을 짜서 마나와 손패 4장으로 싸운다. 헤드셋 없는 PC 는 웹캠 손 인식(MediaPipe)이나 마우스로 플레이하고, Quest 와 같은 경기에 들어온다.

- **발표 자료 · 프로젝트 전체 정리: [`Docs/Presentation/`](Docs/Presentation/README.md)**
- **시연 순서: 아래 [시연 순서](#시연-순서-6명-다인전)**
- 구현 현황: [`Docs/ProjectStatus.md`](Docs/ProjectStatus.md)

## 폴더

| 폴더 | 내용 |
| --- | --- |
| `UnityClient/` | Unity 6 (6000.3.10f1) 프로젝트. 게임 코드는 `Assets/_Project/`, 씬은 `Assets/Scenes/Client/04_Battle.unity` 하나. 1:1 · 4인 개인전 ([`Docs/Battle/Ffa4.md`](Docs/Battle/Ffa4.md)) |
| `Backend/` | Python 웹 서버 (`wow_server.py`) · 웹 UI (`static/`) · AI (`wow_ai.py` · `wow_board.py` · `wow_learn.py`) — 로그인 · 마법서(덱) · 랭킹 · 매칭 · VLM · 학습 |
| `GestureTools/MediaPipe/` | 웹캠 손 추적 → Unity 입력 (MediaPipe). 게임이 직접 켜고 끈다 |
| `Tools/BotLab/` | 실제 전투 코드로 봇끼리 대전 — 승률 · 경기 길이 측정, 규칙 검사 |
| `Docs/` | 분야별 문서 (아래) |
| `Builds/` | 빌드 출력 (저장소에는 `.keep`만) |

## 문서

| 문서 | 내용 |
| --- | --- |
| [`Docs/Presentation/`](Docs/Presentation/README.md) | **발표 자료** — 개요 · 연혁 · 대전 모드 · 스킬 인식 · AI · VLM · VR · PC/MediaPipe · UI/UX · 서버 · 시연 · 검증 |
| [`Docs/ProjectStatus.md`](Docs/ProjectStatus.md) | **구현 현황** — AI · 맵 · 서버 · 입력이 어디까지 됐고 무엇을 확인했는지, 남은 일 |
| [`Docs/GameDesign/Spellbound_VR_Master_Prompt_v6.0.md`](Docs/GameDesign/Spellbound_VR_Master_Prompt_v6.0.md) | 게임 규칙 · 스킬 19종 수치표(§14.3) · 서버 권한 구조 — **1:1 기준 문서** |
| [`Docs/Battle/Ffa4.md`](Docs/Battle/Ffa4.md) | 4인 개인전 규칙 · 라인별 타워 · 관전 · AI 채우기 · 서버 실행 |
| [`Docs/Input/ArenaCoordinateSpec.md`](Docs/Input/ArenaCoordinateSpec.md) | **전장 맵** — 좌표 기준 · 1:1 · 4인 전장 구현 · 시야 · 맵 바꾸는 법 |
| [`Docs/GameDesign/VrTestGuide.md`](Docs/GameDesign/VrTestGuide.md) | **Quest로 처음부터 끝까지 테스트** — 빌드(★ VR 전체 흐름 APK) · 설치 · 헤드셋 조작 · 체크리스트 · 문제 해결 |
| [`Docs/GameDesign/GameFlow.md`](Docs/GameDesign/GameFlow.md) | 게임 전체 진행 방식 — 로그인 → 로비 → 대전 모드 → 전투 3단계 → 결과, 한 판 예시 |
| [`Docs/MANUAL_TODO.md`](Docs/MANUAL_TODO.md) | 사람이 직접 해야 할 일, 에디터에서 바로 해보기, 확인 체크리스트 |
| [`Docs/Meeting/Spellbound_VR_Weekly_Roadmap_v3.0.md`](Docs/Meeting/Spellbound_VR_Weekly_Roadmap_v3.0.md) | 8주 주차별 계획 |
| [`Docs/Backend/BACKEND_INTEGRATION.md`](Docs/Backend/BACKEND_INTEGRATION.md) | 백엔드 · 웹 UI 통합 안내 |
| [`Docs/Art/AssetIntegrationGuide.md`](Docs/Art/AssetIntegrationGuide.md) | 룬 · 스킬 VFX · 모델 에셋 규칙, 에셋 빌더, 에셋 정리 규칙 |
| [`Docs/Art/Licenses.md`](Docs/Art/Licenses.md) | 외부 에셋 팩 출처 · 사용처 |
| [`Docs/Backend/`](Docs/Backend/) | 웹 디자인 · 제품 · 서버 API |
| [`Docs/Backend/MultiplayerAi.md`](Docs/Backend/MultiplayerAi.md) | 개인전 2~4명 매칭 · 공식 팀 계정(1조~4조) · AI 전략 코치(VLM) · 서버 MediaPipe |
| [`Docs/Backend/AiLearning.md`](Docs/Backend/AiLearning.md) | AI 가 게임을 배우게 하기 — 경험 수집 · 판 결과로 자동 학습 · VLM 미세조정 |
| [`Docs/Bot/ManualControlKeys.md`](Docs/Bot/ManualControlKeys.md) | 키보드 조작 · 봇 수동 조종 키 |
| [`Docs/Bot/AiStrategyBot.md`](Docs/Bot/AiStrategyBot.md) | AI 전략 봇 (랜덤 봇 대신, 같은 시전 속도에서 승률 90%) · 서버 학습 연결 · 승률 측정기 BotLab |
| [`Docs/Input/MediaPipeHandInput.md`](Docs/Input/MediaPipeHandInput.md) | PC 웹캠 입력 — **손 모양 19종 표** · 추적기 · 메시지 형식 · 19종 룬 안내표 (그림: `GestureTools/MediaPipe/rune_sheet.png`) |

## 빠르게 실행

1. Unity Hub에서 `UnityClient/`를 열고 `04_Battle` 씬에서 Play — 서버가 꺼져 있으면 게임이 켠다. 헤드셋 없는 PC 는 웹캠 손동작으로 조작한다 (환경설정에서 끄면 키보드 · 마우스).
2. 서버는 `StartServer.bat` 하나만 켠다 — 백엔드(로그인 · 매칭 · 기록)를 켜고, **경기가 매칭될 때마다 그 경기 전용 게임 서버**를 켰다가 경기가 끝나면 끈다 (모든 모드 항상 가능). 게임 서버 exe 를 따로 켜지 않는다. PC 를 켤 때 저절로 켜지게 하려면 `ServerAutostart.bat` 을 한 번 실행한다.

자세한 순서는 `Docs/MANUAL_TODO.md` 1장.

## 시연 순서 (6명 다인전)

구성: **서버 겸 테스트 PC 1대 + 테스트 PC 4대 + Quest 3 1대 = 6명**이 공유기(ipTIME, Wi-Fi `Spellbound_5G`) 하나에 붙어 다인전 한 판을 한다. 발표 대본 · 문제 해결까지 있는 판: [`Docs/Presentation/10_Demo.md`](Docs/Presentation/10_Demo.md).

### 0. 시연 전날

1. **파일 전달:** `SpellBound_PC.zip`(약 240MB) 하나만 USB · 구글 드라이브로 미리 준다. 받은 사람은 **압축을 푼 뒤**(오른쪽 클릭 → "모두 압축 풀기") 폴더 안의 `Spellbound.exe` 를 실행한다 (zip 안에서 바로 실행하면 안 된다). 폴더 안 `README.txt` 에 사용법이 있다.
2. **챙길 것:** 공유기 + 전원 어댑터, 현장 벽 단자까지 닿는 긴 랜선, 충전한 Quest.
3. **서버 PC 절전 끄기:** 설정 → 전원 → 화면 · 절전 "안 함". 서버 PC 가 잠들면 6명 모두 끊긴다.

### 1. 현장에서 공유기 설치

1. 공유기 전원을 꽂고 **WAN 포트(노란색)** 를 인터넷에 연결한다 — 벽의 랜 단자, 또는 그곳에 있는 기존 공유기의 LAN 포트.
2. 2분쯤 뒤 휴대폰을 `Spellbound_5G` 에 연결하고 웹사이트를 열어 본다. **열리면 성공** (게임 매칭이 인터넷을 쓰므로 필수).
   안 열리면: 다른 벽 단자 → 학교 전산실에 "개인 공유기 연결 · 인증 필요 여부" 문의 → 기존 공유기의 LAN 포트에 꽂기.
3. `Spellbound_5G` 가 안 보이는 노트북은 5GHz 미지원일 수 있다 → 공유기 관리 페이지(`192.168.0.1`)에서 2.4GHz Wi-Fi 도 켠다.

공유기 설정(Wi-Fi 이름 · 비밀번호 · 서버 PC 고정 주소 192.168.0.2)은 공유기에 저장돼 있어서 장소를 옮겨도 다시 하지 않는다.

### 2. 서버 PC

1. `Spellbound_5G` 에 연결 → PowerShell `ipconfig` 로 IPv4 가 **192.168.0.2** 인지 확인 → Wi-Fi 속성이 "개인 네트워크"인지 확인.
2. **`StartServer.bat` 만 실행한다.** 경기 서버는 매칭될 때 자동으로 켜진다.
3. 휴대폰 브라우저로 `http://192.168.0.2:8080` 이 열리면 준비 끝.

### 3. 테스트 PC 4대

1. `Spellbound_5G` 에 연결 → 압축을 푼 폴더의 `Spellbound.exe` 실행 ("Windows의 PC 보호" → 추가 정보 → 실행, 방화벽 창 → 허용).
2. 로그인 화면에서 서버 연결 확인. 못 붙으면 자동으로 한 번 찾고, 그래도 안 되면 "같은 Wi-Fi에서 자동 찾기".
3. **모두 서로 다른 계정으로** 로그인 — PC 마다 게스트, 또는 `group1@wow.dev` / `1111` ~ `group4@wow.dev` / `4444`.

### 4. Quest

Quest 설정 → Wi-Fi → `Spellbound_5G` → SpellBound 실행 → 다른 계정으로 로그인.

### 5. 다인전 6명 (친선전 방 추천)

1. **서버 PC (방장):** 시작하기 → **다인전** → **친선전** → **"다인전 룸 생성"** → 6자리 코드.
2. **나머지 5명:** 시작하기 → 다인전 → 친선전 → **코드로 입장** → **준비 완료** (Quest 는 화면 키보드로 코드 입력).
3. **6 / 6** 이 되면 방장이 **대전 시작** → 카운트다운에 6자리 확인 → 정육각형 전장에서 바로 시작.

다른 방법: 6명이 모두 다인전 → 랭킹전을 **30초 안에** 누르면 6명이 모이는 순간 시작한다. 첫 사람이 누른 지 30초가 지나면 모인 사람만으로 시작하므로, 시연에는 친선전 방이 안전하다.

### 문제가 생기면

| 증상 | 해결 |
| --- | --- |
| 로그인 화면에서 서버를 못 찾음 | 그 기기가 `Spellbound_5G` 에 연결됐는지 → "같은 Wi-Fi에서 자동 찾기" |
| 매칭 후 "경기 서버 준비 중"에서 오래 멈춤 | 서버 PC 의 `StartServer.bat` 창이 켜져 있는지 |
| Wi-Fi 는 되는데 매칭이 안 됨 | 공유기 인터넷 문제 → 1단계 2번 다시 |
| 서버 PC 주소가 192.168.0.2 가 아님 | 기기가 자동 찾기로 찾는다. 서버 PC 를 유선으로 바꾸면 주소가 달라지니 Wi-Fi 그대로 |

공유기 관리자 비밀번호 · 게임 서버 비밀값은 기본값이다. **같은 Wi-Fi 안에서만** 쓴다.
