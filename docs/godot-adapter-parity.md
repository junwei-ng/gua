# Godot C# adapter parity investigation

At upstream and fork `main` commit `4b1042bd964d97ce6ff345779650dc0827d540b0`, the C# sample can drive a real button, capture a viewport, and support managed click recording and replay. The first obstacle to broader UI automation is the gap between the actions its tree advertises and the actions its frame loop consumes. New .NET games can already use the recommended GDScript addon with C# game logic.

## Execution results

Both main scenes ran with the same Godot .NET binary. For the wider comparison, disposable copies inherited each sample's `Main.tscn` and added the same Godot controls under a child named `Form`. Only the sample's own adapter attached to the root. A WebSocket client collected the published descriptors, enqueued each action, polled its specific request ID for up to 1.5 seconds, and read the next UI tree. A normal button signal changed the fixture and a label reported whether the dialog and menu were actually open.

| Live check | GDScript addon | C# addon |
| --- | --- | --- |
| Control discovery and locators | 25 nodes. Direct-child query for the explicit ID `field` under `Form` returned one match. | 21 nodes. Found `field` by ID, but its descriptor omitted `parentId`. The same scoped query returned zero. |
| Identity and lifecycle | Root-relative paths and `gua_id` worked. A field kept its explicit ID after rename. A new label appeared on button press and disappeared after removal. | Same results. The four additional nodes in the GDScript tree were two list items and two tabs. |
| Title screen button | Role/name resolved `Start Game` to `start`. Click completed and the screen changed to `loading`. | Same result, including the correlated click. |
| LineEdit / TextEdit | Set both values. The published text and value reflected the edits. | Both described as `textbox` with caret and selection state. Text appeared in the label. Both set-value requests stayed pending and the contents stayed unchanged. |
| Focus and keys | Moved focus from a button to the field. Enter completed and the field's `text_submitted` handler received the new value. | Reflected the button's initial focus. Field focus and Enter stayed pending. Focus did not move and the handler did not fire. |
| Checkbox / OptionButton / TabContainer | Set checked state and selected the second option and tab. Published checked state and both selected indices. | Checkbox advertised `set_checked` but left it pending and omitted checked state. Option was a `button` and select returned `unsupported`. Tabs were a disabled `panel` and select returned `disabled`. Both retained selected index 0. |
| ItemList / Tree | Published `list` and indexed `listitem` children. Selecting `Form/Items$item:1` changed selected index to 1. The populated Godot `Tree` appeared as a panel without its row. | Reflected the list's selected index of −1 on a disabled panel. The derived item ID returned `node_not_found`. The populated `Tree` also lacked its row. |
| ScrollContainer / HSlider | Scrolling by 48 pixels changed `scrollY` from 0 to 48. Setting the slider to 12 changed `rangeValue` to 12. | Reflected scroll offsets/maxima and slider value/min/max. Both controls were disabled in the tree. The bridge rejected both actions as `disabled`. |
| AcceptDialog / PopupMenu | Both opened according to the fixture's Godot visibility witness. Neither the dialog body nor the menu entry appeared in the tree. | Same result. Both collectors recurse only into direct `Control` children. These windows and their contents need a separate mapping. |
| Screenshots | On-demand X11/OpenGL capture produced a decodable 960 × 640 PNG, a positive request ID and a newer frame. Headless capture returned the typed `Headless` outcome. | Same results. |
| Semantic snapshots | `Gua.Testing.Snapshots` approved a temporary title baseline, matched it on a second capture and reported a nonempty difference after the click. | Same results against its own baseline. Snapshot comparison preserves the differences in published fields and roles. |
| Managed recording / replay | `GuaRecorder` recorded one correlated `start` click. `GuaReplayer` replayed it in a fresh process, completed that request and showed the loading label. | Same results for that click recording. |
| Runtime inspection and Observe | Debug WebSocket version, status, UI tree and Observe snapshot worked. The stock Observe scene published typed enum changes through actual Inspector and stdio MCP clients. The headless smoke exercised local Debug and Player Observe clients. | Debug version, status, UI tree and empty Debug Observe snapshot worked. No equivalent owner-registration/Player fixture through the public Godot C# wrapper. |
| Desktop MCP | stdio MCP listed the live tree, recorded a correlated button click and replayed it successfully. | Tree, click and one-step recording worked. Replay performed the click and then reported a game-input timeout. Reproduced with a fresh main scene and no previous requests. |

On both stock main scenes, the desktop Inspector client also resolved the title tree and completed an empty Debug Observe snapshot, subscribe, poll and unsubscribe cycle.

The C# control run ended with five pending requests, zero in flight, and the field's set-value request first in the queue. GDScript completed the same sequence with an empty queue. In both examples `get_version` advertised `semantic_actions_v2` and `observe_v1`. Those strings describe runtime facilities. They cannot serve as evidence that a particular Godot control implements an action or has an observation owner.

## Where the implementations differ

The shared core owns frame publication, selector matching, action validation and request IDs. The native runtime and WebSocket bridge serve both adapters. The GDScript path calls that runtime through the GDExtension's `GuaContext`. Its collector publishes parentage, widget state, derived items and exposure metadata. Its update loop consumes typed requests, applies them to Godot, reports results and samples Observe owners. Item and tab IDs embed indices, so stability across insertion or reordering needs a separate contract.

The C# path uses `Gua.Runtime` and `Gua.Core` through P/Invoke. `RegisterReflectedNode` already supplies useful detailed state, including known zero values. Its role switch, enabled calculation and omitted descriptor fields explain the scoped-selector and selection results. `SyncAttachedTree` pumps the clock, rebuilds the tree, dispatches button clicks and services screenshots. The core derives several other actions from roles. The managed bindings already have `TryConsumeAction`, `EmitActionResult`, `GuaAgentPolicy` and Observe owner/client APIs. The Godot wrapper would need to connect them to actual scene objects and their lifetimes.

The C# click path emits its completion before emitting the Godot signal. GDScript emits its correlated result after the signal handler returns. This ordering comes from source inspection. A successful receipt and a later visible UI transition do not measure the ordering within the signal. The C# collector also reads edit contents into labels and does not apply the GDScript collector's sensitive-field metadata rules. Account for that when extending its descriptors.

MCP's `replayRecording` runs `release_all_game_inputs` in its cleanup path even for a recording containing just one UI click. The C# adapter has no game-input pump. On a fresh title screen the replay returned `Timed out waiting for Gua game input request 1.`, while `get_ui_tree` already reported `loading`. Managed replay of the same operation succeeded. A caller retrying the entire MCP operation could repeat a completed UI action.

See the [protocol contract](../protocol/specs/protocol.md), [GDScript collector](../examples/godot-gdscript/addons/gua/gua_auto_adapter.gd), [C# collector](../examples/dotnet-godot/addons/gua/GuaGodotRuntime.cs), [managed runtime](../bindings/dotnet/src/Gua.Runtime/GuaRuntime.cs), [Observe transport contract](../protocol/specs/observe-transport-v1.md) and [MCP replay](../packages/mcp/src/index.ts).

## Reproduction

Tested on Debian 13.7 x86-64, GCC 14.2.0, CMake 3.31.10, .NET SDK 10.0.404, Godot.NET.Sdk 4.7.0, and Bun 1.3.14. The engine was `4.7.stable.mono.official.5b4e0cb0f`. The Linux .NET archive SHA-256 was `69e855001e34b108eb8124ff1eae8445026b2a30a83b6e6314f705ae963d0fe1`. Rendered probes used Xorg and Mesa 25.0.7 llvmpipe with the compatibility renderer. Native libraries used the remote-enabled development Debug configuration. Both libraries in the managed process must come from the same build. [Godot 4.7 release](https://github.com/godotengine/godot-builds/releases/tag/4.7-stable)

With the pinned tools on PATH, run from the repository root. Set `GODOT_EXECUTABLE` to the extracted .NET binary. CMake pins godot-cpp at `ba0edfed90512ec64aba51d4295a3e7e30112f86`. The investigation supplied that exact source with `FETCHCONTENT_SOURCE_DIR_GODOT-CPP` and used the following trimmed godot-cpp binding profile to shorten compilation.

```sh
mkdir -p build/parity
echo '{"enabled_classes":["JSON","RefCounted","OS","FileAccess","Image","WorkerThreadPool","XMLParser"]}' > build/parity/profile.json
cmake -S . -B build/parity -DCMAKE_BUILD_TYPE=Debug \
  -DGUA_DISTRIBUTION_FLAVOR=development -DGUA_ENABLE_REMOTE_AUTOMATION=ON \
  -DGUA_STAGE_IN_SAMPLE=ON -DGODOTCPP_BUILD_PROFILE="$PWD/build/parity/profile.json"
cmake --build build/parity --target gua gua-runtime gua-godot --parallel 4
mkdir -p examples/dotnet-godot/addons/gua/bin
cp build/parity/native/gua-runtime/libgua_runtime.so examples/dotnet-godot/addons/gua/bin/
export GUA_NATIVE_DIR="$PWD/build/parity/native/gua-core"
dotnet build examples/dotnet-godot/GuaGodotSample.csproj

"$GODOT_EXECUTABLE" --headless --path examples/godot-gdscript res://GuaSmoke.tscn
GUA_GODOT_ADAPTER_TEST=1 dotnet test bindings/dotnet/tests/Gua.Godot.Visual.Integration.Tests \
  --filter FullyQualifiedName~GodotAdapterConformanceTests
```

The new opt-in NUnit test launches each existing main scene headlessly on its own port. It checks role/name resolution, the initial hidden loading label, a successful click completion with a positive request ID and the expected action/target, and the resulting screen and visibility changes. Both cases passed. In a disposable copy, leaving the loading label hidden in the pressed handler made the GDScript case fail specifically on the visibility wait after the click completed.

To repeat the typed Observe client check, start the fixture and client in separate terminals with the same port. The final command below separately runs the managed core/transport checks (53 passed here).

```sh
bun install --frozen-lockfile
GUA_BRIDGE_PORT=18751 "$GODOT_EXECUTABLE" --headless --path examples/godot-gdscript res://GuaObserve.tscn
GUA_OBSERVE_BRIDGE_URL=ws://127.0.0.1:18751 bun scripts/run-observe-client-smoke.ts
dotnet test bindings/dotnet/tests/Gua.Selector.Tests --filter 'FullyQualifiedName~ObserveTests|FullyQualifiedName~ObserveTransportTests'
```

### Minimal control and replay examples

Save this scene as `Probe.tscn` in a disposable copy of each built project. It adds controls to the existing sample, so the sample still owns adapter startup and frame dispatch.

```ini
[gd_scene load_steps=2 format=3]
[ext_resource type="PackedScene" path="res://Main.tscn" id="1"]
[node name="Main" instance=ExtResource("1")]
[node name="Form" type="Control" parent="."]
[node name="Field" type="LineEdit" parent="Form"]
text = "First"
metadata/gua_id = "field"
[node name="Scroll" type="ScrollContainer" parent="Form"]
offset_right = 100.0
offset_bottom = 80.0
[node name="Content" type="Control" parent="Form/Scroll"]
custom_minimum_size = Vector2(600, 600)
```

Run one project at a time with `"$GODOT_EXECUTABLE" --headless --path "$project" res://Probe.tscn`. Send these JSON messages on one connection to `ws://127.0.0.1:8765`. Use the positive ID from the set-value response in the poll and poll across subsequent frames. Response IDs distinguish replies from snapshot pushes.

```jsonl
{"id":1,"type":"query_nodes","selectorId":"field","parentId":"Form","directChild":1}
{"id":2,"type":"set_value","nodeId":"field","value":"Second"}
{"id":3,"type":"poll_events","requestId":1}
{"id":4,"type":"get_context_status"}
{"id":5,"type":"scroll","nodeId":"Form/Scroll","deltaX":0,"deltaY":48,"scrollUnit":0}
{"id":6,"type":"get_ui_tree"}
```

For selection, substitute a two-item OptionButton under `Form` and send `{"id":7,"type":"select","nodeId":"Form/Choice","value":"Beta"}`. For the shared discovery limits, add a populated `Tree` (`create_item().set_text(0, "Outline row")`), an `AcceptDialog` with `dialog_text`, or a `PopupMenu` with one item. Open each window in Godot and inspect the parent's tree while it is visible.

For the MCP cleanup case, launch an unmodified main scene at its initial title screen and run `bun packages/mcp/src/cli.ts mcp`. Send the following lines over stdin and keep the server open for the responses. On the C# sample the second call shows the already-applied transition.

```jsonl
{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"replay_recording","arguments":{"recording":{"schemaVersion":2,"steps":[{"action":"click","target":{"id":"start"},"relativeMilliseconds":0,"preRevision":0,"postRevision":0,"sensitive":false}]},"timeoutMs":1500}}}
{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"get_ui_tree","arguments":{}}}
```

Send the second line after the first response.

## Contribution order and maintenance

1. **Keep one engine-level contract per behavior.** Start with the parameterized NUnit title test in this branch. Extend it using one ordinary Godot scene shared by both projects and small project-specific startup code. Reuse `GodotSceneTestHost`, locators, request-ID waits and fixtures from the existing smoke/visual tests. Track known differences in the investigation until an implementation can meet each assertion. Dedicated unit tests still belong with the component that owns the behavior.
2. **Align descriptors and click semantics.** Prioritize parent IDs, semantic roles, enabled/checked state, text/value and sensitive metadata together. Cover a scoped lookup and the order of host effects and completion. Keep explicit IDs stable across scene changes. Exercise button reattachment and teardown before relying on cached callbacks.
3. **Connect supported actions to the C# host.** Use the existing typed consume/complete bindings, starting with text, focus and key input. Follow with checking, selection, derived item/tab targets and scrolling. Assert each receipt, matching completion and resulting host state. Cover one rejected or unavailable target per relevant control. Investigate MCP's UI-only replay cleanup independently, preserving cleanup for recordings that acquire game input.
4. **Add owner-bound observation and profile coverage.** Reuse native registration and sampling from the managed bindings. Decide which Debug/Player, World and input capabilities the C# sample should own. Test populated and empty observations, removal and profile projection through that adapter. Decide separately whether multi-window traversal and Tree rows merit shared protocol semantics.
5. **Budget for two engine integrations.** Each Godot/API upgrade would require both a matching .NET SDK/native pair and a matching GDExtension build, one headless contract run per adapter, and renderer-specific screenshot checks. A shared wire-level suite reduces duplicated assertions. It leaves signals, lifecycle, projection and packaging as distinct integration work. Keeping C# experimental and using the GDScript addon in managed games remains the lower-maintenance choice if upstream wants only one full adapter.

Existing protocol fixtures and native/managed tests cover core behavior, while `GuaSmoke.tscn`, the desktop/Web acceptance scripts, and the opt-in Windows visual integration fixture exercise the recommended addon. The existing visual fixture selects the GDScript project. Its coverage does not establish C# engine parity. This investigation ran Linux desktop and headless development builds. Windows/macOS, packaged exports, WebMCP, full Inspector GUI, real hardware keyboard input, the Windows visual baseline suite, and C# Player observations in a live game remain unverified.
