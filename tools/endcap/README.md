# Endcap study · design review

This Blender study addresses “Preview a clearer cylinder endcap design”. The board requests feedback before a Unity port. Everything here runs outside Unity. No scene, runtime, collider or catalog changes are needed for this review.

From the project root, use Blender 4.3 in background mode with an empty output directory.

```sh
blender -b --factory-startup --python-exit-code 1 -P tools/endcap/preview.py -- ../cap-review
```

Append `--model-only` to validate and save the editable study without rendering. The full run also produces eight matched PNGs. Open the saved model in camera view and render with F12 for the interior proposal. All dimensions use metres.

## Reading the views

The baseline follows `SampleScene.unity` → `WorldBootstrap.Awake` → `CylinderChunkManager.GenerateWorld` → `CylinderEndCap.Generate`. The script checks the scene binding and defaults, then reconstructs the existing 16-ring, 288-segment fan and 100 m parabolic rise. Both glass surfaces still meet the 4 km radius at ±16 km. The near baseline pane is hidden in exterior views to approximate GlassShader backface culling.

- **A interior** shows six paired white spars extending from the land and glass boundaries. A small glazed centre preserves the view down the axis.
- **B exterior** shows the proposed two-sided glazing and a segmented collar. Its 24 pale sections follow the angular chunks. Three lighter divisions between each pair of main spars help show scale.
- **A oblique** shows the stepped rim profile, with a white inlay and graphite gray backing visible between neighbouring sections.
- **B join** looks across the first land and glass boundary. Check whether the collar depth and seam width feel right from this distance.

The two proposals are mirrored vertex for vertex. Frame parts fit inside the existing radius and length. Render comparisons use identical camera positions, lighting and shell geometry per pair. The shell is schematic, with constant-radius land and glass strips. Cycles materials and lights approximate the style. Terrain noise, water, Unity shadows, glass sorting, collision and performance require a later Play check in Unity 2022.3.62f3. This model uses overlapping trim sections for design review and is not an import-ready mesh.
