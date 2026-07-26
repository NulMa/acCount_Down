# itch.io 페이지 초안 — acCount Down

> 제출 전 복붙용. 플레이어 대면 텍스트는 **영어**(기획서 §8 언어 원칙).
> ⚠️ 페이지 이미지는 **실제 게임 스크린샷만**. 생성형 AI 배너 = 실격.

---

## Title
**acCount Down**

## Tagline (한 줄, itch "short description")
> Burn a dirty account down to **exactly zero** before the countdown gets there first.

## 배포 형태 (2026-07-24 확정)
**WebGL 브라우저 빌드 = 메인.** `Build/WebGL` (16.7MB, gzip + decompression fallback).
itch 업로드 시 **"This file will be played in the browser" 체크**, 뷰포트 1280x720.
Windows 스탠드얼론(`Build/Windows`, 104MB)은 **다운로드 옵션으로 병행 업로드**.

## Cover / 스크린샷 계획
- **Cover (630x500)**: 보드 전체 — BALANCE 크게, TURNS LEFT, 덱뷰 스트립까지 보이는 컷.
- Screenshot 1: 일반 플레이 (잔액 + 핸드 + STEER + 덱뷰)
- Screenshot 2: **카드 호버 미리보기**가 보이는 컷 (완전정보 어필)
- Screenshot 3: 아이템 오퍼 패널 (PICK A CORE, 카드 3장)
- Screenshot 4: 이벤트 노드 2지선다
> 전부 실제 게임 화면. 편집은 크롭/리사이즈만.
> ⚠️ 상단 무대의 캐릭터 슬롯이 비어 있으면 스샷에 회색 박스가 찍힌다.
> **아트를 넣은 뒤에 스샷을 찍을 것.**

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
Three audits, five accounts each — fifteen accounts, and the books get
uglier every audit. Each account is checked by a solver before you ever
see it: if it's on your screen, it can be cleared. Between audits you'll
pick up a **core** that bends the rules, or get cornered into a **two-way
choice** that bends them against you. Survive the third audit and the
detective still shows up — you just have nothing left to find.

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
- **Hover a card** to see exactly where it lands you — interest included.
  No mental arithmetic required.
- **STEER — DEF / RND / AGG** picks which half of the remaining deck you
  draw from next. It's a toggle; it stays where you put it.
- **Discard** arms a swap — then click the card you want gone.
- Hit **exactly 0** before **TURNS LEFT** hits 0. Going below 0 loses too.

There's a one-minute tutorial on the title screen, and it's offered the
first time you press START. You can turn the offer back on in Settings.

**Controls:** mouse only.

---

## Credits

> ⚠️ **Kevin MacLeod의 음악은 CC BY 4.0 — 저작자표시가 법적 의무다.**
> 아래 Music 줄은 itch 페이지에서 삭제하거나 축약하지 말 것.
> (2026-07-26 갱신: 이전 초안은 Kenney SFX만 적고 BGM 크레딧이 통째로 빠져 있었다.)

- **Music** — Kevin MacLeod (incompetech.com), licensed under
  Creative Commons: By Attribution 4.0.
  *Jazz Brunch · Spy Groove · Avant Jazz · Thinking Music · Spy Glass*
- **Sound effects** — Pixabay (Pixabay Content License) and
  **Kenney** Interface Sounds (CC0)
- **Paper texture** — ambientCG "Paper 003" (CC0)
- **Font** — neodgm by Eunbin Jeong / Dalgona (SIL Open Font License 1.1)
- **Art** — drawn by hand for this jam
- Code, design, everything else — solo, for GMTK Game Jam 2026
- **No generative AI was used for any art, audio, or page image.**

---

## Theme note (COUNT DOWN)
The countdown isn't a timer bolted onto a game — it *is* the fail state,
and so is the number you're counting down. Two counters race to zero and
you only win if they arrive together.

---

## 업로드 체크
- [ ] **"Kind of project" = HTML** (WebGL이 메인)
- [ ] WebGL zip = `Build/WebGL` 폴더 **내용물**을 압축 (`index.html`이 zip 최상단에 있어야 함.
      폴더째 압축하면 itch가 index.html을 못 찾는다)
- [ ] 해당 파일에 **"This file will be played in the browser"** 체크
- [ ] 뷰포트 **1280x720**, fullscreen 버튼 허용
- [ ] Windows zip 병행 업로드: `acCountDown.exe` + `acCountDown_Data/` + `UnityPlayer.dll`
      + `MonoBleedingEdge/` + `D3D12/` + dstorage dll
- [ ] **`*_BurstDebugInformation_DoNotShip` 폴더는 zip에서 제외**
- [ ] Platform = Windows 체크 (다운로드 파일 쪽)
- [ ] **브라우저에서 실제 플레이 테스트** — 로딩, 사운드, 씬 전환(메뉴→게임), 폰트
- [ ] 마감 전날 밤 업로드
