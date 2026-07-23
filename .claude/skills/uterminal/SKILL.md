# UTerminal MCP Tools

You may have multiple Unity-capable MCP servers connected.

## Unity MCP Polling Priority

When a Unity task can be handled by more than one MCP server, try providers in this order:

1. **UTerminal MCP** (`uterminal-*`, `UTerminal.*` tools and bundled Unity tools)
2. **Most recently selected configured provider** from UTerminal's MCP menu
3. **Other configured providers** from `.mcp.json` or `.vscode/mcp.json`
4. **Detected package providers** such as Unity AI MCP, MCP for Unity, Coplay, or GladeKit

Only fall through to the next provider when the higher-priority provider is unavailable, returns no compatible tool, or fails to connect. For console reads, prefer UTerminal's `Unity.ReadConsole` first, then the selected configured provider's console tool.

## Usage Patterns

- **Unity Editor operations** -> Follow the Unity MCP polling priority above before choosing a tool.
- **Shell commands** → Use `UTerminal.Execute` (git, npm, dotnet, etc.)
- **Script creation** → Write file with Write tool, then `Unity.ManageScript` with action `compileCheck` to poll
- **After script writes** -> Poll `Unity.ManageScript` action `compileCheck` until `CompileStatus` is `ready`. If it returns `stoppingPlayMode`, keep polling; it already requested Play Mode stop.
- **Do not wait with shell sleep** -> Use `compileCheck` or `UTerminal.Command` with `ut wait ready` instead of raw sleep loops.
- **C# one-off code** → Use `Unity.RunCode` (requires UTERMINAL_CODE_EXECUTE define + Roslyn DLLs)

## Workflow: Adding a Permanent Script

1. Write the .cs file using the Write tool
2. Call `Unity.ManageScript` with action `compileCheck` — poll until `CompileStatus` is `ready`; `stoppingPlayMode` means Play Mode stop was requested and polling should continue
3. Call `Unity.ManageComponent` to attach the script to a GameObject

## Available Tool Categories

### Core Tools
- `Unity.ManageScene` — Load, save, create, list, hierarchy, build settings, frame, move between scenes
- `Unity.ManageGameObject` — Create, delete, find, rename, move, duplicate, lookAt GameObjects
- `Unity.ManageComponent` — Add, remove, inspect, modify components
- `Unity.ManageScript` — Create, read, delete, edit, validate scripts + SHA check + findInFile
- `Unity.ManageAsset` — Create, inspect, modify, delete, duplicate, move, rename assets + folders
- `Unity.ManagePrefab` — Instantiate, create, unpack, inspect, hierarchy, modify prefabs
- `Unity.ManageMaterial` — Create materials, set shader properties
- `Unity.ManageCamera` — Create, configure, screenshot cameras
- `Unity.ReadConsole` — Read Unity console log entries
- `Unity.EditorControl` — Execute menu items, play/pause/stop, refresh
- `Unity.EditorState` — Query selection, project info, tags, layers, windows
- `Unity.FindGameObjects` — Advanced search by name, tag, layer, component
- `Unity.BrowseResources` — List, read, find, search project files
- `Unity.Screenshot` — Capture game/scene/screen screenshots
- `Unity.RunTests` — Run Unity Test Framework tests
- `Unity.BatchExecute` — Execute multiple tool calls in sequence

### Specialized Tools
- `Unity.ManagePhysics` — Physics settings, materials, joints, raycasts, forces, rigidbody
- `Unity.ManageAnimation` — Animator, controllers, blend trees, clips, events
- `Unity.ManageBuild` — Build player, platform switching, build settings
- `Unity.ManagePackages` — Install, remove, search, embed packages + registries
- `Unity.ManageVfx` — Particle systems, VFX Graph, line/trail renderers
- `Unity.ManageGraphics` — Volumes, lighting, baking, skybox, render pipeline, stats
- `Unity.ManageTexture` — Create textures, patterns, gradients, noise, import settings
- `Unity.ManageShader` — Create, read, update, delete shaders
- `Unity.ManageProfiler` — Profiler sessions, frame timing, memory, frame debugger
- `Unity.ManageUI` — UXML/USS files, UIDocument, PanelSettings, visual tree
- `Unity.ManageScriptableObject` — Create and modify ScriptableObjects
- `Unity.ManageProBuilder` — ProBuilder shapes, mesh operations, UVs (requires ProBuilder)
- `Unity.Reflect` — Inspect types, search assemblies via reflection

### Terminal Tools (UTerminal Exclusive)
- `UTerminal.Execute` — Run shell commands (action: execute, command: "your command")
- `UTerminal.Execute` — Read terminal output (action: readOutput)
- `UTerminal.Execute` — Create new terminal tab (action: createSession)
- `UTerminal.Execute` — Send raw input (action: sendInput)
- `UTerminal.Execute` — List terminal sessions (action: listSessions)
- `UTerminal.Command` — Run Unity-aware commands such as `ut help`, `ut unity refresh`, `ut package list`, and `ut console errors`

## Common Pitfalls

- **Scripts need compilation** — After creating a .cs file, poll `Unity.ManageScript` compileCheck until `ready`
- **Play Mode can block compilation** -> If scripts changed during Play Mode, `compileCheck` requests Play Mode stop automatically and returns `stoppingPlayMode` until Unity exits Play Mode.
- **Scene changes need saving** — Call `Unity.ManageScene` save after modifications
- **Server disconnects during compile** — This is normal. Retry after a moment.
