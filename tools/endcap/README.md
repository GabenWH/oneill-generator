# Shallow outward end caps

Open **Assets/Scenes/SampleScene.unity** in Unity 2022.3.62f3, Built-in, then press Play. Select **EndCap_A** or **EndCap_B** under **ONeillWorld / Cylinder Chunks / Generated Cylinder**. Each cap has one renderer, with independent glass, white and graphite material slots. Two opposed render surfaces use the existing backface-culled glass shader. Only the inward pane participates in collision, as before. Trim is decorative. There is no structural qualification.

## Per-cylinder use

Set **End Caps** on WorldBootstrap before Play, or assign a separate `new EndCapSettings()` to each CylinderChunkManager before calling `GenerateWorld()`. No global shader or scene edits are required. Material overrides are optional. Use the existing glass material or a backface-culled equivalent. The number of main rib pairs tracks the number of land/glass boundaries. Outer glazing returns tangentially to the cylinder. Ground below the attachment plane's nominal radius gets graphite infill at the land edges only.

At the sample radius of 4,000 m, 0.2 rise fraction gives a glazing rise of 800 m per end. The shell stays 32,000 m long. The shallow quarter ellipse and the white collar at radius 518 m give an outermost reach of **841.264 m per end**, including trim. Overall axial length is approximately **33,682.528 m**. The 429 m clear centre radius is glazed as in the source study. This scene has no separate docking port, hardware or open hole. New attachments must contribute their own bounds.

For placement, use `manager.world.length * .5f + manager.endCaps.AxialEnvelope(manager.world.radius)` as the cylinder-local half-length and `manager.world.OuterRadius` as radial extent. After generation each cap exposes its measured `AxialExtent`. For a tilted cylinder project both radial and axial extents onto the separation direction before testing clearance. Transform the bounds with each cylinder's own rotation and scale. The cap does not change orbit timing or impose a clearance rule.

## Verification

In a temporary project checkout, run the existing SampleScene Play smoke test without passing -quit. Check the log for two CYLINDER_CAP_PASS lines. Inspect both faces, the rim return, transparency order and selection in Scene view. The harness checks the placement envelope, binding, shell coordinates and index counts.

```sh
Unity -batchmode -projectPath "$PWD" -executeMethod CylinderPlayChecks.Run -logFile "$PWD/cap-play.log"
```

To regenerate the editable review model and views, run from the repository root using Mono and Blender 4.3. The standalone test compiles the production geometry source with vector storage and scalar math substitutes. It checks winding, mirrored vertices, rim coordinates, land infill cases and clear centre with several resolutions. The Blender script reads the exported triangles and uses a schematic cylinder, approximate lights and materials. It omits the second glazing surface because Cycles already sees both sides. This does not reproduce Unity terrain noise, collision, shader behaviour or Play mode.

```sh
mkdir -p ../dome
mcs -out:../dome/Check.exe Assets/Scripts/EndCapGeometry.cs tools/endcap/Check.cs
mono ../dome/Check.exe ../dome
blender -b --factory-startup --python-exit-code 1 -P tools/endcap/preview.py -- ../dome
```

The prior white study remains at `ff84fdc75723fb8fde71b32cf5168623fddb2e90`. The separate review delivery is `oneill-deliveries / handoff/Endcap-domes.blend`. The runtime uses generated meshes and does not import this Blender file.
