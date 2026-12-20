# Dome depth regression

## What to check

The Moon and Harbor editors both use OrbitShell. Its opaque, two-sided shader formerly received the flight window's two coincident windings. Opposite normals gave different brightness at equal depth. Submit a single surface and use the face orientation for its lighting. The flight window still needs both windings because GlassShader culls backs. The graphite return previously extended 47 m along the flight window at sample scale. It now stops on the last shell row. The white and gray trim sections still intersect intentionally at connections.

The saved authoring objects have no generated renderers. MoonPreview draws only in edit mode. The flight manager disables the prior generated root before deferred destruction. Other habitats are command-buffer draws. The previous companion shader placed all their triangles at sky depth with writes disabled. Resolve them together in a temporary color and depth buffer before compositing at sky depth. This costs one additional full-resolution color/depth target and composite when companions are present. Flight clip planes, Moon occlusion, spin, clearance and lighting inputs are unchanged.

## Checks from a disposable checkout

Run these from the project root. Use Unity 2022.3.62f3 Built-in with a graphics device and default domain and scene reloads. The last command exits itself. It opens SampleScene, adds one unsaved companion, exercises the preview cache, enters Play, renders through the existing camera, regenerates the active cylinder and returns to edit mode. Look for MOON_CAP_LIFECYCLE_PASS. Batch mode does not run the interactive Scene GUI.

```sh
python3 tests/moon-editor/scene.py
mcs -out:../caps.exe Assets/Scripts/EndCapGeometry.cs tools/endcap/Check.cs
mono ../caps.exe ../cap-mesh
Unity -batchmode -projectPath "$PWD" -executeMethod MoonCapChecks.Run -logFile "$PWD/cap-check.log"
```

Run the visual checks separately with the same Scene camera pose before and after the patch.

1. Select Moon, then Select and frame. Orbit both ends from outside and inside. Scrub slowly across the glass, hub, panel rims, spoke crossings and land/window seams. Compare close, whole-cylinder and Moon scale. Test perspective and orthographic views. Check handle picking and Undo after changing the dome rise.
2. In a disposable scene add another habitat at a distinct phase. Enter Play, inspect the flight cap and turn toward the companion. The near frame should hide its far one, the Moon should still hide distant companions and the flight terrain must remain in front. Check for a vertical flip in the companion composite on the target graphics API. Check a one-cylinder layout has no companion buffer.
3. Regenerate, stop Play and inspect the edit preview again. Repeat with the other flight owner. On Harbor also inspect from the bluff lookout. Check the Frame Debugger for one pane submission per preview end. A single flight renderer includes multiple material draws.

Offline triangle and draw-order checks cannot establish Unity pixel stability. Record GPU, graphics API, Scene camera clip settings, selection and distance for any remaining shimmer.
