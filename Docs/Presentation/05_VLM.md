# 5. VLM — 그림을 보고 작전을 정하는 AI

자세히: [`MultiplayerAi.md`](../Backend/MultiplayerAi.md) 4장 · [`AiLearning.md`](../Backend/AiLearning.md) · [`AiStrategyBot.md`](../Bot/AiStrategyBot.md).

## 5.1 VLM 이란

**VLM = Vision Language Model.** 그림과 글을 같이 읽고 글로 답하는 모델이다. (3D 아바타 형식 VRM 과는 다르다. 이 프로젝트는 VRM 을 쓰지 않는다.)

우리는 VLM 에게 **전장 지도 그림 + 상황 글**을 주고, "어느 레인에 집중하고, 공격할지 수비할지, 어떤 스킬을 먼저 쓸지"를 JSON 으로 받는다.

## 5.2 흐름

```text
 Unity 봇 (봇마다)                              서버 Backend/
 ─────────────────                              ──────────────────────────────────────────
 BotObservation (HP · 손패 · 레인 유닛 ·   ──▶  /api/ai/strategy
 투사체) + 두뇌 후보 3개 + 유닛 점                ├ wow_board.py : 384×512 전장 지도 PNG 를 그린다
                                                  │   (사진이 없을 때. 개인전은 위쪽에 상대 칸들)
                                                  ├ wow_learn.py : 이 상황에서 이긴 스킬 · 예시 3판
                                                  ├ wow_ai.py    : VLM 호출 (JSON 모양 고정)
                                                  │   └ 실패 · 바쁨 → 규칙 AI 답
                                                  └ 답 검사 : 못 쓰는 카드 · 덱 밖 · 닫힌 레인은 고친다
 작전(orders) + 한 수(cast)                 ◀──
 → 두뇌가 0.25초마다 점수에 곱한다
```

작전(orders) 예:

```json
{ "lane": 2, "stance": "push", "prefer": ["S11", "S03"], "hold": ["H02"], "seconds": 8,
  "focusColumn": 0 }
```

| 칸 | 뜻 |
| --- | --- |
| `lane` | 집중할 레인 |
| `stance` | defend · balanced · push |
| `prefer` / `hold` | 먼저 쓸 스킬 / 아껴 둘 스킬 |
| `seconds` | 이 작전을 유지할 시간 (3~15초) |
| `focusColumn` | 개인전 · 다인전에서 노릴 상대 |

## 5.3 어떤 모델을 쓰나

관리자 콘솔 설정 `ai.vlm_provider` (기본 `auto`) 순서대로 쓸 수 있는 것을 고른다.

| 순서 | 모델 | 어디서 | 비용 |
| --- | --- | --- | --- |
| 1 | Claude (API 키가 있을 때) | 클라우드 | 요청마다 요금 |
| 2 | **Qwen2.5-VL-3B** (Q4_K_M GGUF) | 이 PC 의 llama.cpp `llama-server` (127.0.0.1:8790, `--parallel 3`) | 무료, GPU |
| 3 | 규칙 AI | 서버 코드 | 무료, 항상 |

- 로컬 VLM 은 `Backend/run_server_vlm.bat` 이 같이 켠다. 모델 파일이 없으면 "llama.cpp 또는 모델 파일이 없습니다"라고 알리고 규칙 AI 로 돈다.
- 답 모양은 JSON 스키마로 고정한다 (로컬은 `json_schema`, Claude 는 structured outputs).
- 같은 플레이어 요청은 3초에 한 번까지 (`ai.vlm_min_interval`). 그 사이는 규칙 AI.

## 5.4 왜 그림을 쓰나

- 숫자만 주면 "레인 2에 적 4" 같은 목록이지만, 지도 그림은 **어디에 몰렸는지 · 어느 쪽이 밀리는지**를 한눈에 보여 준다.
- Unity 봇은 화면 사진을 보내지 않는다 (봇에게는 화면이 없고, 서버에 봇이 여럿이다). 대신 서버가 같은 정보를 그림으로 다시 그린다. 미세조정 데이터셋도 같은 그림을 쓴다.

## 5.5 측정과 한계

| 항목 | 값 |
| --- | --- |
| 하이브리드 봇끼리 10판 | VLM 답 727번, 평균 3.2초, 실패 0 (RTX 4060 노트북, 2026-10-29) |
| VLM 봇끼리 12판 학습 | 소환이 가장 강함 (S11 승률 71% · S12 58%) → 쿨타임 8초로 밸런스 조정 |

- **시연 PC 에는 로컬 VLM 모델이 설치돼 있지 않다** (`%USERPROFILE%\models` 없음). 그래서 시연 때 봇은 Unity 두뇌 + 규칙 AI 로 돈다. VLM 을 보여 주려면 모델을 받아 `run_server_vlm.bat` 으로 켠다 ([`AiLearning.md`](../Backend/AiLearning.md) 4-1).
- 6명이 모두 사람인 다인전에는 봇이 없으므로 VLM 이 쓰이지 않는다.
- 실제 판 데이터로 VLM 미세조정(LoRA)은 아직 하지 않았다. 스크립트(`Backend/ai_finetune/`)만 있다.

---

### 발표에서 말할 것

1. VLM 에게 서버가 그린 전장 지도를 보여 주고 "작전"을 JSON 으로 받는다 — 봇이 숫자가 아니라 그림으로 전장을 본다.
2. VLM 은 느리므로(평균 3.2초) 작전만 맡기고, 반응은 Unity 두뇌가 0.25초마다 한다.
3. Claude → 로컬 Qwen2.5-VL → 규칙 AI 순서로 쓸 수 있는 것을 쓰므로 모델이 없어도 게임은 돈다.
