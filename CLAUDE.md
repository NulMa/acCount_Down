# CLAUDE.md — acCount Down

GMTK Jam 2026 entry · solo dev · Unity **6000.5.4f1**, C#.
(Project was created in 6000.3.10f1 and upgraded to 6000.5.4f1 — stick to one version.)

## What this game is
Turn-based **deckbuilding roguelite puzzle**. Theme = **"COUNT DOWN"**.
You must empty a bank account to **exactly 0** before the **turn countdown** hits zero.
Name = **acCount Down** (account + count down). Interest grows the balance each turn, so overshooting to negative also loses.

Design docs: `Docs/기획서.md` (design), `Docs/기술스택.md` (libraries + art/audio assets).

## Jam constraints (do not violate)
- **Deadline: 2026-07-26.** Scope minimally — MVP core loop first, then items.
- **No generative-AI art/audio** (jam rule). Use Kenney / Game-Icons / sfxr / BeepBox (CC assets).
- Must run on Windows, keyboard/mouse, ≤ 1GB.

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
before the jam deadline. Rationale in `Docs/기술스택.md`.

## Commands
- Open in Unity Hub with editor `6000.5.4f1`. No CLI build/test wired yet (jam scope).
