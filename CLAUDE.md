# CLAUDE.md — acCount Down

> 🔴 **세션을 시작하면 `Docs/작업_인계.md`를 먼저 읽을 것.** 현재 상태, 다음 할 일, 사용자 결정 대기 항목이 거기 있다.

Originally a GMTK Jam 2026 entry · solo dev · Unity **6000.5.7f1**, C#.
(Created in 6000.3.10f1, upgraded through 6000.5.4f1 to 6000.5.7f1 — stick to one version.)

**현재 단계: 잼 이후 상용화 작업.** 잼 마감은 지났고 목표는 판매 가능한 수준이다.
따라서 아래 "Jam constraints"의 마감 항목은 더 이상 적용되지 않는다 — 다만
**생성형 AI 아트/오디오 금지는 계속 유효하다**(크레딧과 스토어 페이지가 그걸 명시한다).

## What this game is
Turn-based **deckbuilding roguelite puzzle**. Theme = **"COUNT DOWN"**.
You must empty a bank account to **exactly 0** before the **turn countdown** hits zero.
Name = **acCount Down** (account + count down). Interest grows the balance each turn, so overshooting to negative also loses.

Design docs: `Docs/기획서.md` (design), `Docs/기술스택.md` (libraries + art/audio assets).

## Constraints (do not violate)
- **No generative-AI art/audio.** Started as a jam rule, now a shipping claim — `Docs/CREDITS.md`
  and the store page both state it. Use Kenney / sfxr / BeepBox (CC assets).
  (Game-Icons was considered and **never used** — verified 2026-09-04, no credit needed.)
- Must run on Windows, keyboard/mouse, ≤ 1GB. Mouse, touch and ESC-to-pause all work;
  gamepad and key rebinding do not.
- ~~Deadline 2026-07-26~~ — passed. Scope is now "sellable", not "submittable".

## The promise the code keeps
**Every account that ships is provably clearable.** `AccountGenerator` samples an account,
`AccountSolver` verifies it against the current loadout, and it resamples until one passes.
Three separate bugs have quietly broken this (inverted win band, an unverified fallback, and
mods applied at generation but not at play). If you add a new path that builds an
`AccountConfig`, or a new effect that changes one: use `RunManager.CurrentMods`, and settle
every value **before** the solver check. See `Docs/작업_인계.md` §6 and `Docs/무작위_효과_검증.md`.

## Absolute rules
- **Never hand-edit Unity-serialized assets**: `.unity .prefab .meta .anim .controller .mat`. A PreToolUse hook blocks this, and it still stands — these files are not text to be patched.
- **Scenes ARE built by Claude**, through the Unity MCP `Unity_RunCommand` (arbitrary C# against the editor API). That goes through Unity's own serialization, so it does not conflict with the rule above. Approved by the user 2026-07-23; the older "scenes are human work" rule is retired.
- **Art stays human**: sprites and audio are drawn/sourced by the user. Claude wires the slots (e.g. `StageTop`'s Frog/Snake/Detective `Image`s) so assets drop straight in.
- **Agents parallelize on pure C# only**, separated by asmdef. Keep game logic (`Core`) decoupled from `UnityEngine` where reasonable so it's testable and parallel-safe.
- No new packages/dependencies without explicit approval. Multiplayer packages (netcode/relay/lobby) are intentionally excluded — single-player only.

## Intended architecture (asmdef modules)
- `Core` — pure C# game logic (balance/interest/turn/card/item math). No scene deps. Unit-testable.
- `Data` — ScriptableObject definitions (cards, items, levels).
- `UI` — presentation, DOTween juice.
- `App` — bootstrap, scene glue.
(These may not all exist yet — check the Assets/ tree.)

## UI convention
- **Build UI inside the scene, not spawned at runtime.** Lay out UI in-scene so it renders and can be inspected/adjusted in the **Editor without entering Play mode**. Avoid UI that only exists once Play mode instantiates it. This keeps layout, sizing, and juice tweakable directly in the Scene/Game view during authoring.

## Harness (`.claude/`)
- Agents: `planner` (read-only architect), `implementer` (C# edits), `reviewer` (read-only diff review).
- Safety hook: `.claude/hooks/block-unity-assets.ps1`.

## Libraries actually installed
**DOTween Pro** (in Assets, not UPM) + Unity Input System + TextMesh Pro. That is all.

UniTask, UnityHFSM, IngameDebugConsole, JSAM and SaintsField were *considered and never
installed* — they are not in `Packages/manifest.json`, so referencing them breaks the build.
Audio goes through `BoardSfx` (a thin AudioSource wrapper), not JSAM. Don't add packages
without asking. Rationale in `Docs/기술스택.md`.

## Commands
- **Tests**: `cd Tools/CoreTests && dotnet test` — 191 xUnit tests over `Assets/Scripts/Core/*.cs`,
  no Unity needed, ~10s. Run these after any Core change; they are the safety net.
- **Build**: no CLI wrapper. Both targets build through Unity MCP `BuildPipeline.BuildPlayer`
  (Windows ~50s, WebGL ~570s). Outputs land in `Build/`, which is gitignored.
- Open in Unity Hub with editor `6000.5.7f1`.
