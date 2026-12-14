# 7. PC 와 MediaPipe — 헤드셋 없이 손으로

자세히: [`MediaPipeHandInput.md`](../Input/MediaPipeHandInput.md) · [`ManualControlKeys.md`](../Bot/ManualControlKeys.md).

## 7.1 PC 버전

- 빌드: `Builds/PC/Spellbound.exe` (Unity `SpellboundBuildMenu.BuildPcClient`, Release). 배포는 폴더를 zip 으로 묶은 `SpellBound_PC.zip` 하나 (약 240MB).
- 받은 사람은 **압축을 풀고 exe 만 실행**하면 된다. Python · MediaPipe 를 따로 설치할 필요가 없다 (내장 Python 3.12 + mediapipe 를 같이 넣었다).
- 서버 주소는 빌드에 들어 있고(`http://192.168.0.2:8080`), 못 찾으면 같은 Wi-Fi 에서 자동으로 찾는다.
- Quest 와 똑같은 메뉴 · 경기 흐름이다. 랭킹전 · 친선전은 PC 게임 서버에서 Quest 와 같은 경기에 들어간다.

| 입력 | 조작 |
| --- | --- |
| **웹캠 손 (기본)** | 핀치로 룬 그리기 · 손 모양 19종 · 손을 움직여 조준 · 왼손 휘두르기로 이동 |
| 마우스 | 왼쪽 드래그로 룬 그리기 · `F` 인식 · `G` 조준 · 우클릭 취소 |
| 키보드 | `A` / `D` 이동 · `1`~`8` 슬롯 바로 시전 · `X` 취소 · `Esc` 메뉴 |

웹캠이 없거나 열 수 없으면 마우스가 조준을 맡는다. 설정 > 제스처 > "웹캠 손 입력"을 끄면 마우스 · 키보드만 쓴다.

## 7.2 MediaPipe 파이프라인

```text
 웹캠 ──▶ wow_hand_tracker.py ─────UDP 5065 (손 이벤트 JSON)────▶ Unity MediaPipeHandInput : IPlayerInput
          MediaPipe Hand Landmarker   ◀───UDP 5066 (지금 쓸 수 있는 룬 후보)───      │
          (양손 21점)                 ────UDP 5068 (내 모습 JPEG)─────▶ 오른쪽 아래 패널   ▼
          → 핀치 · 주먹 · 가리키기 · 손바닥                                     시전 상태 기계 (Quest 와 같다)
          → 손가락 패턴 19종 / 룬 인식
```

| 파일 | 역할 |
| --- | --- |
| `GestureTools/MediaPipe/wow_hand_tracker.py` | 웹캠 → MediaPipe → 손 이벤트 · 룬 인식 → UDP |
| `GestureTools/MediaPipe/hand_gestures.py` | 21점 → 핀치 · 주먹 · 가리키기 · 손바닥, 손가락 패턴 19종, 왼손 휘두르기 |
| `GestureTools/MediaPipe/wow_runes.py` | 룬 인식기 (Unity 와 같은 $P+ 방식, 백엔드도 같은 파일) |
| `Input/MediaPipe/WebcamTracker.cs` | **게임이 추적기를 창 없이 켜고 끈다** (전투 시작 · 끝) |
| `Input/MediaPipe/MediaPipeHandInput.cs` | UDP 를 받아 Quest 손 입력과 같은 `IPlayerInput` 으로 |
| `UI/C12_HUD/WebcamHandPanel.cs` | 화면 오른쪽 아래 내 모습 + 내 덱의 룬 / 손 모양 안내 |

설계 포인트:

- **입력 계약 하나** (`IPlayerInput`): Quest 손 · 웹캠 손 · 마우스 · 키보드가 모두 같은 인터페이스라, 시전 상태 기계와 서버 판정은 입력 종류를 모른다.
- **두 가지 웹캠 모드**: ① 핀치로 허공에 룬 그리기(기본, VR 과 같은 경험) ② 손가락 패턴 19종을 0.5초 유지(빠르고 쉬움). 설정 "웹캠으로 룬 그리기"로 바꾼다.
- 웹캠 궤적은 화면 비율 좌표라 추적기가 `aspect` 를 같이 보내고, Unity 가 곱해서 16:9 에서도 모양이 찌그러지지 않게 인식한다.
- 같은 모양을 계속 들고 있어도 한 번만 고르고, 손을 바꾸는 도중의 모양은 무시한다.
- 잘 잡히는 조건: 손바닥이 카메라를 향하게, 30~50cm, 밝은 곳.

## 7.3 배포에서 겪은 문제

| 문제 | 해결 |
| --- | --- |
| 받은 사람 PC 에 Python 이 없음 | 내장 Python(embeddable 3.12) + mediapipe 를 `GestureTools/MediaPipe/python/` 에 넣어 같이 배포. 추적기가 이것을 먼저 쓴다 |
| MediaPipe 가 전역 numpy 를 2.x 로 올려 다른 도구와 충돌 | 개발 PC 는 전용 가상환경(`.venv`) 사용 |
| tar 로 만든 zip 을 Windows 가 못 엶 | .NET `ZipFile` 로 다시 만듦 |
| zip 제외 규칙이 표준 라이브러리 `python312.zip` 까지 뺌 | 제외 규칙 수정 |
| 화면 왼쪽 아래 개발용 로그 창 | 배포 빌드에서 제거 (12-14) |
| Windows "PC 보호" 경고 | 서명하지 않은 exe 라 뜬다 → "추가 정보 → 실행" (README 에 안내) |

---

### 발표에서 말할 것

1. 헤드셋이 없어도 웹캠 손 인식(MediaPipe 21점)으로 같은 룬 그리기 · 조준 · 피하기를 한다. 손가락 패턴 19종으로 더 쉽게도 할 수 있다.
2. 모든 입력이 `IPlayerInput` 하나로 들어가서, 서버 판정은 Quest 인지 웹캠인지 모른다 → Quest 와 PC 가 같은 경기에 들어온다.
3. 받는 사람은 zip 을 풀고 exe 만 실행한다. Python 까지 같이 넣었다.
