# SpellBound (스펠바운드) — 발표 자료 모음

프로젝트를 처음 시작한 2026-10-03 부터 마지막 커밋(2026-12-14)까지 한 일을 발표용으로 정리한 문서 묶음이다.
문서마다 끝에 **"발표에서 말할 것"** 을 3줄로 적어 두었다. 슬라이드 한두 장에 해당한다.

## 한 문단 요약

**SpellBound** 는 허공에 룬(마법 문양)을 그려 마법을 쓰는 실시간 대전 게임이다. Meta Quest 3 에서는 핸드트래킹으로, 헤드셋이 없는 PC 에서는 웹캠 손 인식(MediaPipe)이나 마우스로 플레이한다.
경기 모드는 1:1 · 4인 개인전 · 다인전(최대 6명, 정N각형 전장) · 2대2 팀전 · 자유 이동전 다섯 가지다. 덱에 넣은 스킬 8장(19종 중 고름)을 마나를 써서 시전한다. 빈자리는 AI 봇이 채우고, 봇은 Unity 안의 빠른 두뇌와 서버의 VLM(그림을 읽는 언어 모델)이 함께 움직인다.
판정은 PC 의 전용 게임 서버(Photon Fusion 2)가 맡는다. 로그인 · 덱 · 전적 · 매칭은 Python 백엔드 하나가 맡고, 경기가 매칭될 때마다 그 경기 전용 게임 서버를 자동으로 켰다가 끈다.

## 숫자로 보기

| 항목 | 값 |
| --- | --- |
| 개발 기간 | 2026-10-03 ~ 2026-12-14 (약 10주, 커밋 22개) |
| 팀 | 4명 (메타 UI · 아트/VFX · 인터랙션/클라이언트 · 서버/권한) |
| 플랫폼 | Meta Quest 3 (핸드트래킹) · Windows PC (웹캠 / 마우스) · 웹 브라우저 (관리 · 보조 화면) |
| 경기 모드 | 5종 — 1:1 · 4인 개인전 · 다인전(3~6명) · 2대2 팀전 · 자유 이동전 |
| 스킬 | 19종 (일반 13 · 고위력 6), 덱 8장, 손패 4장 순환 + 마나 |
| 입력 | Quest 손 · PC 웹캠 손 모양 19종 / 웹캠 룬 그리기 · 마우스 룬 그리기 · 키보드 |
| 화면 | 메타 UI 13개(C01~C13) + 인트로 영상 · 튜토리얼, 웹 UI(같은 흐름 + 관리자 콘솔), 소리 77개 |
| AI | 봇 두뇌(0.25초) + VLM 작전(Qwen2.5-VL-3B) + 판 결과 학습 + 사람용 코치 |
| 검증 | 백엔드 API 검사 147개 통과, BotLab 시뮬레이션(봇 대전 수백 판), 경기 서버 자동 실행 검사 |

## 문서 목록 (발표 순서)

| # | 문서 | 내용 |
| --- | --- | --- |
| 1 | [01_Overview.md](01_Overview.md) | 게임 소개 · 팀 · 기술 스택 · **개발 연혁(커밋 타임라인)** · 설계가 바뀐 지점 |
| 2 | [02_GameModes.md](02_GameModes.md) | 공통 전투 규칙 · 대전 모드 5종 비교 · 랭킹전/친선전/봇전 |
| 3 | [03_Skills_Recognition.md](03_Skills_Recognition.md) | 스킬 19종 · 마나와 손패 · 시전 흐름 · **룬 인식기** · 맵 밖 스킬 · 상대 시전 표시 |
| 4 | [04_AI_Bot.md](04_AI_Bot.md) | AI 봇 두뇌 · 하이브리드 구조 · BotLab 측정 · 판 결과 학습 · AI 코치 |
| 5 | [05_VLM.md](05_VLM.md) | VLM 이 무엇이고 어떻게 쓰는지 · 전장 지도 그림 · 작전(orders) · 측정값 |
| 6 | [06_VR.md](06_VR.md) | Quest 3 핸드트래킹 조작 · VR 메뉴 · 멀미 대책 · 스토어 빌드 |
| 7 | [07_PC_MediaPipe.md](07_PC_MediaPipe.md) | 헤드셋 없는 PC 플레이 · MediaPipe 손 인식 파이프라인 · 배포 |
| 8 | [08_UIUX.md](08_UIUX.md) | 화면 흐름 · 디자인 시스템 · 전투 HUD · 접근성 · 사운드 · 다듬은 점 |
| 9 | [09_Server_Network.md](09_Server_Network.md) | 백엔드 · 전용 게임 서버 · 경기별 서버 자동 실행 · 공유기 구성 |
| 10 | [10_Demo.md](10_Demo.md) | **시연 순서** (공유기 설치 → 6명 다인전) · 발표 중 시연 대본 · 문제 해결 |
| 11 | [11_Verification.md](11_Verification.md) | 무엇을 어떻게 확인했나 · 측정값 · 한계와 남은 일 |

## 발표 슬라이드 구성 예시 (15~20분)

```text
1. 표지 — SpellBound, 팀원
2. 한 줄 소개 + 플레이 영상 (UI/Resources/Intro.mp4 · 시연 녹화)          ← 01
3. 개발 연혁 타임라인 (MVP → 4인 → 다인전 → 팀전 · 자유 이동 → 서버)       ← 01
4. 전투 규칙 한 장 (HP · 방어 3단계 · 웨이브 · 마나/손패)                   ← 02
5. 대전 모드 5종 표 + 다인전 정N각형 그림                                    ← 02
6. 스킬 19종 + 시전 흐름 (그리기 → 인식 → 조준)                              ← 03
7. 룬 인식기 ($P+ 점구름, 후보를 손패로 좁힘)                                 ← 03
8. AI 구조 4층 (두뇌 · VLM · 학습 · 코치) + 승률 99%                          ← 04
9. VLM: 전장 지도 그림 → 작전                                                ← 05
10. VR: 손 조작 표 · 검은 메뉴 배경 · 스토어 업로드                           ← 06
11. PC: 웹캠 손 모양 19종 · MediaPipe 파이프라인                               ← 07
12. UI/UX: 화면 흐름 · 디자인 토큰 · HUD                                      ← 08
13. 서버 구조도: 백엔드 + 경기별 게임 서버 + 공유기                            ← 09
14. 라이브 시연: 6명 다인전                                                    ← 10
15. 검증 · 한계 · 배운 점                                                      ← 11
```

## 기존 상세 문서

이 묶음은 요약이다. 자세한 규칙 · 코드 위치는 아래 문서에 있다.

- 규칙: [`GameFlow.md`](../GameDesign/GameFlow.md) · [`Ffa4.md`](../Battle/Ffa4.md) · [`Polygon.md`](../Battle/Polygon.md) · [`PolygonFilledMap.md`](../Battle/PolygonFilledMap.md) · [`OffMapSkills.md`](../Battle/OffMapSkills.md)
- 입력: [`MediaPipeHandInput.md`](../Input/MediaPipeHandInput.md) · [`ArenaCoordinateSpec.md`](../Input/ArenaCoordinateSpec.md) · [`ManualControlKeys.md`](../Bot/ManualControlKeys.md)
- AI: [`AiStrategyBot.md`](../Bot/AiStrategyBot.md) · [`AiLearning.md`](../Backend/AiLearning.md) · [`MultiplayerAi.md`](../Backend/MultiplayerAi.md)
- 서버 · 웹: [`WebUiServer.md`](../Backend/WebUiServer.md) · [`BACKEND_INTEGRATION.md`](../Backend/BACKEND_INTEGRATION.md) · [`WebDesign.md`](../Backend/WebDesign.md)
- 아트 · 소리: [`AssetIntegrationGuide.md`](../Art/AssetIntegrationGuide.md) · [`Licenses.md`](../Art/Licenses.md) · [`Sound.md`](../Sound.md)
- 처음 설계: [`Spellbound_VR_Master_Prompt_v6.0.md`](../GameDesign/Spellbound_VR_Master_Prompt_v6.0.md) · [`Spellbound_VR_Weekly_Roadmap_v3.0.md`](../Meeting/Spellbound_VR_Weekly_Roadmap_v3.0.md)
- 현황: [`ProjectStatus.md`](../ProjectStatus.md)
