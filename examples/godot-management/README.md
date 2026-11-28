# Automating a Godot .NET allocation desk

The desk uses the recommended GDScript addon with ordinary C# application code. Selecting options, assigning an item, rebuilding the queue and opening windows all execute C# handlers. The only project SDK dependency is Godot.NET.Sdk. The .NET test process and MCP server communicate with the running game over the existing WebSocket bridge.

## Integrating the addon

1. Install the GDScript addon at `res://addons/gua` with its GDExtension binary for the target OS, architecture and build variant. Keep its licence notices. For local development, enable remote automation in the native build.
2. Build your Control hierarchy in C#. Set `gua_id` from durable application identity. Here the composite row and its button get IDs such as `row-2` and `assign-2`. Both survive reconstruction. Duplicate displayed button labels can be resolved within a row.
3. Instantiate `gua_auto_adapter.gd` once, retain its instance, call `attach` on the root Control, then `update` each frame. The addon owns reflection and action dispatch. Call `dispose` when the scene exits. [Working startup and shutdown](Desk.cs)
4. Use Godot button signals for UI operations. For a named game operation, publish its action description with `configure_game_input_actions` and connect `game_input_action_changed`. Pass a C# `Godot.Collections.Array<Godot.Collections.Dictionary>` for GDScript's `Array[Dictionary]`. An untyped Array failed Godot's argument check during development. The desk's button action pulses true and returns to its neutral value. Its handler acts on the true transition.
5. Publish world entities by adding Node2D/Node3D instances to `gua_world_object` and assigning `gua_world_id`. Use `gua_sensitive` for edit contents and `gua_agent_exposure` for Player projection. The development Inspector connection reads Debug data. The projection check explicitly reads both local views.

## Running the Linux investigation

Tested against fork base `db3109d8` on Debian 13.7 x86-64 with GCC 14.2, CMake 3.31.10, Godot .NET 4.7 stable (`5b4e0cb0f`), .NET SDK 10.0.404, Bun 1.3.14 and Python 3.12. Set `GODOT_EXECUTABLE` to the absolute path of the extracted official Linux x86-64 **.NET** binary. Put the SDK, CMake, Python and Bun on PATH. Dependency restore needs the NuGet and Bun dependencies and the pinned godot-cpp source, or populated caches. The GDExtension contains the native runtime for this route. The game itself does not load Gua through P/Invoke. [Pinned engine archive and optional shorter native build](../../docs/godot-adapter-parity.md#reproduction)

Run from the repository root in Bash. Use writable Godot user data and .NET CLI directories. Stage sources and the binary together each time either changes.

```bash
cmake -S . -B build/desk -DCMAKE_BUILD_TYPE=Debug \
  -DGUA_DISTRIBUTION_FLAVOR=development -DGUA_ENABLE_REMOTE_AUTOMATION=ON \
  -DGUA_STAGE_IN_SAMPLE=ON
cmake --build build/desk --target gua-godot --parallel 4
project=examples/godot-management
mkdir -p "$project/addons/gua"
cp -R examples/godot-gdscript/addons/gua/. "$project/addons/gua/"
cp LICENSE native/gua-godot/godot-cpp.LICENSE.txt "$project/addons/gua/"
dotnet build "$project/Management.csproj"
bun install --frozen-lockfile
"$GODOT_EXECUTABLE" --headless --path "$project" -- --check-projection
python3 "$project/mcp_smoke.py"
GUA_MANAGEMENT_TEST=1 dotnet test bindings/dotnet/tests/Gua.Godot.Visual.Integration.Tests \
  --filter FullyQualifiedName~ManagementDeskTests --logger trx --results-directory build/desk-results
```

For manual inspection, run `"$GODOT_EXECUTABLE" --path "$project"` and point Inspector at `ws://127.0.0.1:8765`. Set `GUA_BRIDGE_PORT` to choose another port. The automated clients reserve local ports. The MCP script starts both Godot and the repository's stdio server, checks the revised queue, clicks Close desk, and waits for successful engine exit. It requires Python 3.11+ and uses only the standard library.

For the rendered case, set `DISPLAY` to an X11 server with GLX, `LIBGL_ALWAYS_SOFTWARE=1`, and `GUA_MANAGEMENT_RENDERED=1` alongside `GUA_MANAGEMENT_TEST=1`. On the Cloud image we ran the following unattended with the image's installed Xorg dummy display configuration and Mesa llvmpipe. A host with Xvfb and software GLX can supply its own display. Allow up to 60 seconds for software-renderer startup.

```bash
set -e
/usr/lib/xorg/Xorg :97 -noreset -nolisten tcp -logfile /tmp/desk-Xorg.log &
display_pid=$!
trap 'kill "$display_pid" 2>/dev/null || true' EXIT
export DISPLAY=:97 LIBGL_ALWAYS_SOFTWARE=1 GUA_MANAGEMENT_RENDERED=1 GUA_MANAGEMENT_TEST=1
for pass in 1 2; do
  cmake --build build/desk --target gua-godot --parallel 4
  dotnet build "$project/Management.csproj"
  "$GODOT_EXECUTABLE" --headless --path "$project" -- --check-projection || exit 1
  python3 "$project/mcp_smoke.py" || exit 1
  dotnet test bindings/dotnet/tests/Gua.Godot.Visual.Integration.Tests \
    --filter FullyQualifiedName~ManagementDeskTests --logger trx \
    --results-directory "build/desk-results-$pass" || exit 1
done
```

The NUnit attachments contain the two PNGs and the complete published trees with the confirmation and contextual menu open. A fresh temporary baseline per test measures repeatability across fresh processes. A team using this as a visual regression gate would keep reviewed baselines per renderer. The plain headless run explicitly skips the rendered case and asserts the typed headless screenshot outcome.

## Capabilities and boundaries

| Capability | Result and evidence | Responsible component |
| --- | --- | --- |
| C# controls, nested custom rows and stable scoped locators | Passing. Five identical Assign labels belong to separately identified rows. Revising removes 1, reverses survivors, adds 6 and reconstructs the row instances. Scoped lookup in row 2 still reaches its C# handler. | Standard Godot controls, C# identity metadata and addon parent mapping |
| Form actions and synchronization | Passing. External focus, text edits, checkbox, option, tab and slider operations produce the expected values in the assignment summary. ItemList selection updates a C# status label. The progress bar moves to 4. A request-specific completion is followed by a wait for the next published state. | Addon dispatch runs after frame publication. C# application code owns the model update. |
| Offscreen controls | Passing for semantic activation. The last button's top is below the scroll viewport when clicked. Scrolling also changes the published offset. Viewport clipping and physical pointer reachability are separate from the published visible flag. | Godot visibility and addon semantic activation |
| Range and hierarchy | ProgressBar exposes range state under the generic panel role. Tree with a Region parent, Depot child and numeric second column exposes a panel. Its rows, cell values and selection/expand/collapse targets are missing. | Addon's Control collector has explicit derived items for ItemList and TabContainer. TreeItem is a Godot object outside that traversal. |
| Confirmation and popup | Opening passes. Godot visibility signals update the C# status to “Confirmation open” or “Menu open”. Corresponding tree attachments lack the dialog body, menu entry and actionable window children. Confirming, cancelling, and choosing a contextual item through those targets lack implementation. | Window descendants and PopupMenu item data need addon-owned discovery and active-window routing. This affects both application languages. |
| Sensitive fields and Player exposure | Passing. Local Debug contains the private label, Player omits it and includes a public assignment control. The synthetic PIN marker is absent from both trees. | C# metadata passes through Godot to the addon's descriptors and shared projection. This tests semantic data, not image masking. |
| World and custom commands | Passing. External MCP finds exactly the registered warehouse. Pressing the host-declared revise_queue action invokes C#, changes queue order and swaps row IDs. Arbitrary per-Control action verbs are outside the current UI action catalog by design. | Existing world registration, game action map, GDExtension and MCP |
| Snapshots, recording and pixels | Passing. Semantic baseline matches at rest and differs after revision. Fresh-process click replay reproduces the same order. Real viewport captures after revision match across launches at 800 × 760 with zero pixel tolerance. Headless PNG readback is unsupported by design. | Existing managed libraries and renderer |
| Disposal after rebuilding rows | Supported but defective on the fork base. Godot logged “Trying to cast a freed object” in `_disconnect_buttons`. The engine exited zero. The included validity check precedes the cast, and MCP smoke checks stderr on exit. | Shared GDScript addon lifecycle |
| Other environments | Windows/macOS, exports, WebMCP and physical input were not tested. Rendered execution needs a display with GLX on this Linux configuration. | Platform and renderer validation |

A disposable build replaced the increment in `Assign` with a zero increment. The form test still received its successful, correlated click and the expected status text. Its progress assertion failed with expected 4, actual 0. Reproduce in a scratch checkout by changing `_allocated.Value += _units.Value` to `_allocated.Value += 0`, rebuilding the fixture and filtering the NUnit run to `Name=FormValuesReachReconstructedRowHandler`.

## Recorded Linux results

Two unattended runs each completed the projection check, the stdio MCP smoke and all six NUnit cases (zero skips with rendering enabled). The original GDScript smoke also passed after the disposal fix. In the second run the two 800 × 760 PNG attachments both had SHA-256 `1524700c001a82a7b6c6c1d5697e888b8af53ea3f3862a1378204bb3e4c25e33`. This identifies the observed images on this renderer. The test compares freshly captured pixels.

The window attachments each contained 41 nodes. The `status` label recorded the open window, and `outline` had role `panel`. Neither tree contained the Region/Depot rows or the corresponding window action. These diagnostic cases assert the window lifecycle witness and retain the tree so future implementations can expose additional nodes.

Replaying the MCP smoke with only the original addon file from the base commit restored made the new stderr assertion fail in `GuaAutoAdapter._disconnect_buttons`. The renderer initially exceeded the test host's default startup deadline. The rendered tests passed with a longer startup budget and a client disconnect before waiting for graceful process exit.

[External conformance tests](../../bindings/dotnet/tests/Gua.Godot.Visual.Integration.Tests/ManagementDeskTests.cs) · [MCP workflow](mcp_smoke.py) · [Collector, role mapping and window traversal boundary](../godot-gdscript/addons/gua/gua_auto_adapter.gd)

## Follow-up PRs

1. **Active dialogs and menus.** Modal confirmation blocks a common management workflow. Start with one AcceptDialog and one PopupMenu, use the existing fixture to open them, target only the active window, and verify confirm/cancel and disabled-item behavior through C# handlers. The shared addon should own Godot window traversal and item mapping. Review modal targeting semantics with upstream before changing the protocol.
2. **Tree rows and columns.** Managers need to select and expand nested entities. Start with the two-column outline here. Define stable row identity, cell representation and collapsed visibility, then verify selection by ID across reorder and expansion. Prototype in the shared addon, with upstream agreement on any new protocol roles/actions before stabilizing them.
3. **Viewport and collection semantics.** Offscreen semantic clicks work. Agents that need to prove a person can see an item require a distinct clipping/scroll-into-view contract. Test clipped, partly visible and nested rows in both render modes. ItemList derived IDs also use indices, so use app-owned row Controls when identity must survive reorder. This is a shared adapter/selector design discussion.

All three improvements benefit GDScript and C# games. For the tested workflows, using the recommended addon directly from C# supplied the necessary runtime features. Maintaining a second collector and action dispatcher would duplicate the work on windows and Tree without addressing either limitation in the recommended path.
