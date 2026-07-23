# itch.io 페이지 초안 — acCount Down

> 제출 전 복붙용. 플레이어 대면 텍스트는 **영어**(기획서 §8 언어 원칙).
> ⚠️ 페이지 이미지는 **실제 게임 스크린샷만**. 생성형 AI 배너 = 실격.

---

## Title
**acCount Down**

## Tagline (한 줄, itch "short description")
> Burn a dirty account down to **exactly zero** before the countdown gets there first.

## Cover / 스크린샷 계획
- **Cover (630x500)**: 보드 전체 — BALANCE 크게, TURNS LEFT 빨강, 덱뷰 스트립까지 보이는 컷.
- Screenshot 1: 일반 플레이 (잔액 + 핸드 + STEER)
- Screenshot 2: 아이템 오퍼 패널 (PICK A CORE, 카드 3장)
- Screenshot 3: 이벤트 노드 2지선다
- Screenshot 4: 승리 순간 (초록 0)
> 전부 실제 게임 화면. 편집은 크롭/리사이즈만.

---

## Description (본문)

You run a very successful frog. You also run a very successful problem:
one bank account, far too much money in it, and inspectors on the way.

Wash it out. Spend it down. Land it on **exactly 0** before the turn
counter does — because interest keeps quietly *adding* to the pile, and
overshooting into the red means you now owe people considerably scarier
than you.

**acCount Down** is a turn-based deckbuilding puzzle roguelite where the
whole board is face-up. No hidden information, no bad luck to blame:
every remaining card in your deck is listed, and you choose which half of
it you draw from. If you lose, it's because you counted wrong.

### A run
Five accounts. Each one is checked by a solver before you ever see it —
if it's on your screen, it can be cleared. Between accounts you'll pick
up a **core** that bends the rules, or get cornered into a **two-way
choice** that bends them against you.

### What makes it tick
- **Land on zero exactly.** Not "under". Not "close". Zero.
- **Interest works against you.** The account grows every turn you leave it alive.
- **Steer your draw.** Every remaining card is shown, split into a low pile
  (DEF) and a high pile (AGG). Pick which one feeds your next draw.
- **Discard when the math is wrong.** Twice per account, swap a card for a
  fresh one — free, no turn spent.
- **Cores and events.** Twelve items that widen the win band, buy turns,
  cut interest, or grow your hand. Four events that make you choose your poison.

---

## How to play (짧게, 페이지 하단)
- **Click a card** to spend it. Your balance drops by that amount.
- **STEER — DEF / RND / AGG** picks which half of the remaining deck you
  draw from next. It's a toggle; it stays where you put it.
- **Discard** arms a swap — then click the card you want gone.
- Hit **exactly 0** before **TURNS LEFT** hits 0. Going below 0 loses too.

**Controls:** mouse only.

---

## Credits
- Font — **neodgm** by Eunbin Jeong / Dalgona (SIL Open Font License 1.1)
- SFX — **Kenney Interface Sounds** (CC0)
- Code, design, everything else — solo, for GMTK Game Jam 2026
- **No generative AI was used for any art, audio, or page image.**

---

## Theme note (COUNT DOWN)
The countdown isn't a timer bolted onto a game — it *is* the fail state,
and so is the number you're counting down. Two counters race to zero and
you only win if they arrive together.

---

## 업로드 체크
- [ ] zip에 `acCountDown.exe` + `acCountDown_Data/` + `UnityPlayer.dll` + `MonoBleedingEdge/` + `D3D12/` + dstorage dll
- [ ] **`*_BurstDebugInformation_DoNotShip` 폴더는 zip에서 제외**
- [ ] "Kind of project" = Downloadable (WebGL 모듈 설치 시 HTML로 변경)
- [ ] Platform = Windows 체크
- [ ] 마감 전날 밤 업로드
