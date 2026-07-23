# acCount Down — UI/UX 설계

> 2026-07-23 · 방법론 출처: Game-UI-Reference-Cli(MIT)의 설계문서 구조(와이어프레임+상태매트릭스+데이터바인딩) 채택.
> 레퍼런스: **Into the Breach**(완전정보 퍼즐), **Slay the Spire**(핸드/의도예고), **Balatro**(쥬시한 숫자).

## 0. UX 원칙
우리 게임은 **완전정보**(덱 공개 + 결정적 스티어)라 "한눈에 계획 가능"이 최우선.
- **정보 위계:** 잔액(최대 강조) > 카운트다운 > 승리밴드/이자예고 > 덱뷰/스티어 > 핸드(주 상호작용).
- **클릭 최소화:** 스티어=지속 토글(기본 Random, 바꿀 때만 클릭). 버리기=예산 표시+2클릭.
- **즉각 피드백:** 모든 행동에 juice. 위험 가독성(잔액 주황=안전한 수 없음, 카운트다운 빨강=턴≤2) 유지.
- **읽어야 플레이되면 실패**(기획§8): 텍스트 최소, 색/위치/크기로 전달.

## 1. 보드 화면 (와이어프레임)
```
[ACCOUNT 2/5]            acCount Down                      TURNS LEFT
                    Burn it to EXACTLY 0                        3   (≤2=빨강)

                          BALANCE
                            31                interest +2 next  (빨강 예고)
                     win: land on 0            (밴드 아이템 시 "within ±2")

   ┌ DECK (remaining) ─ threshold 10 ──────────────────────────┐
   │  DEFENSIVE ≤10:  2 3 4 8 9        AGGRESSIVE >10:  11 12 20 │
   └────────────────────────────────────────────────────────────┘

          [ -7 ]   [ -3 ]   [ -12 ]   [ -9 ]        ← 핸드(클릭=플레이)

   STEER: [Def] [Random] [Agg]     [ Discard · 2 left ]        [ Next ]
```
- **덱뷰**가 스티어 풀을 임계선으로 좌(Def)·우(Agg)로 갈라 보여줌 → 스티어가 뭘 뽑을지 **시각적으로 자명**. (Into the Breach식 완전정보)
- 잔액 아래 **승리밴드 라벨**: 기본 "land on 0", 밴드 아이템 시 "within ±2".

## 2. 새 컨트롤 상세
| 컨트롤 | 동작 | 상태 표시 |
|---|---|---|
| **STEER 3토글** | Def/Random/Agg 중 택1(지속). 다음 플레이·버리기의 드로우 풀 결정 | 활성 버튼 하이라이트(금색) |
| **DISCARD** | 클릭→핸드 카드 클릭→그 카드 버리고 현재 스티어로 교체 드로우. 턴·이자·잔액 불변 | "Discard · N left" (N=DiscardsLeftThisAccount, 0이면 비활성/회색) |
| **덱뷰** | `session.DrawPile`을 임계값 기준 2그룹으로 정렬 표시 | 플레이/드로우마다 갱신 |

## 3. 상태 매트릭스 (승리/패배/노드)
| 상태 | 잔액색 | 컨텍스트 버튼 | 모달 |
|---|---|---|---|
| Playing | 흰색(위험 시 주황) | 숨김/Restart | — |
| Won(계좌, 다음=이벤트) | 초록 | 숨김 | **이벤트 패널** |
| Won(계좌, 다음=아이템) | 초록 | 숨김 | **아이템 오퍼 패널** |
| Won(마지막 계좌) | 초록 | New Run | 런클리어 연출 |
| Lost(오버슈팅/턴소진) | 빨강 | New Run | — |

## 4. 모달 (일관 스타일: 불투명 dim + 카드)
- **아이템 오퍼**: "PICK A CORE" + 카드 3장. **카드 3단 = 이름(상)/이미지(중, placeholder)/효과+플레이버(하).** `ItemDefinition.Sprite` 필드로 실제 아트 대비.
- **이벤트 노드**: 이름 + 플레이버 + 2지선다 버튼(Label 상 / Detail 하).

## 5. 데이터 바인딩 (GameBoardView ↔ Core)
| UI | 소스 |
|---|---|
| 잔액/턴/상태 | Balance / TurnsLeft / Status |
| 이자 예고 | ProjectedInterest (>0일 때만) |
| 승리밴드 라벨 | WinLow/WinHigh |
| 덱뷰 | DrawPile + DrawThreshold |
| 핸드 | Hand |
| 스티어 | GameBoardView 로컬 상태 → PlayCard(i, mode)/DiscardCard(i, mode) |
| 버리기 예산 | DiscardsLeftThisAccount / CanDiscard |
| 진행 | RunManager.AccountNumber/AccountsPerRun |

## 6. 최적화 메모
- 덱뷰·스티어는 텍스트 라벨 위주(가벼움, 아트 불필요). 아트는 개구리/경찰/뱀 훅에만 집중.
- 모달은 스크린 재사용(패널 1개 재바인딩)으로 씬 오브젝트 최소화.
- 색 시스템 통일: 금색=액션/이름, 흰=중립, 초록=성공, 빨강=위험, 주황=경고.
