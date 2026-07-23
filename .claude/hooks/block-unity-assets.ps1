# acCount Down — Unity safety hook (PreToolUse)
# Blocks agents/sessions from hand-editing Unity-serialized assets.
# These files don't merge and hand-edits corrupt scenes/prefabs/GUID refs.
# Scenes/prefabs/materials/anim = HUMAN work in the Unity Editor.
#
# Reads the tool-call JSON from stdin, checks the target file extension,
# and blocks (exit 2) with a message fed back to Claude if it's a blocked type.

$ErrorActionPreference = 'Stop'

try {
    $raw = [Console]::In.ReadToEnd()
    if ([string]::IsNullOrWhiteSpace($raw)) { exit 0 }
    $data = $raw | ConvertFrom-Json
} catch {
    # If we can't parse input, fail open (never block legit work on a hook bug).
    exit 0
}

$path = $null
if ($data.tool_input) {
    if ($data.tool_input.file_path)     { $path = $data.tool_input.file_path }
    elseif ($data.tool_input.notebook_path) { $path = $data.tool_input.notebook_path }
}
if ([string]::IsNullOrWhiteSpace($path)) { exit 0 }

$blocked = @('.unity', '.prefab', '.meta', '.anim', '.controller', '.mat', '.mixer', '.physicmaterial')
$ext = [System.IO.Path]::GetExtension($path).ToLowerInvariant()

if ($blocked -contains $ext) {
    $msg = @"
BLOCKED: '$path' is a Unity-serialized asset ($ext).
Agents must NOT hand-edit these - they don't merge and edits corrupt scenes/prefabs/GUID references.
Do this instead:
  - Scene/prefab/material/animation changes -> describe exactly what the HUMAN should do in the Unity Editor, then stop.
  - Logic/data changes -> edit the C# script or a ScriptableObject (.cs) class instead.
"@
    [Console]::Error.WriteLine($msg)
    exit 2   # exit 2 = block the tool call; stderr is shown to Claude
}

exit 0
