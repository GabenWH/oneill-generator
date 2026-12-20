# Harbor Beach on the cylinder

This review branch starts at the saved-island startup repair `85c9e95`. Commit `59c0452` cherry-picks the complete cap-depth change `a76d3227ecd961ad1538dcf8147106a894991d7c`. The port leaves drone start, stop, controls, Ground Effect, flight dynamics, celestial rendering and physical orbit settings alone.

## Compare the views

The left images are original Beautification v2 stills. The right images are offline Blender views decoded from the Unity payload at the published eye, target and 54° vertical field of view. They use a studio sky, the source scenic water and simplified materials. Unity will supply its own cylinder, lighting and water. The [earlier compact market](../harbor/market.png) has a different street plan and camera.

| Source | Offline port |
|---|---|
| ![Quay source](quay.jpg) | ![Quay bake](quay.png) |
| ![Baths source](baths.jpg) | ![Baths bake](baths.png) |

| Cream A-05, default | Teal T01, optional |
|---|---|
| ![A-05 at Glasshouse](streetcar.png) | ![T01 at Glasshouse](local.png) |

## Try it in Unity 2022.3.62f3

1. In a disposable checkout open Assets/Scenes/SampleScene.unity. Select Harbor Island below Cylinder A. Leave **Waterfront district** enabled. **Frame harbor** looks over Lantern Quay. The second button frames Glasshouse. The selected preview uses transient meshes and shows scenic water. Deselect to release it.
2. Adjust angle, inset, quay along the axis and landing across the cylinder. The district moves as one unit. Expand **Garden Edits** to see labels within 160 m. Add an element with a unique slot 0–16 and move it up to 0.5 m along or inland, turn it, or hide it. Try slot 4 with inland 0.2. Inspect clearances after moving. The baked streets and building footprints remain fixed. Turn on **T01 instead of A-05** to compare vehicles. Undo, redo, save, close and reopen. Check placement and no generated children. Switch the district off to recover the compact island editor.
3. Start with Cylinder A selected for flight and Service Start at 136.25. Enter Play and press **F6** promptly for the Glasshouse platform, then **B** during the 16 s stop. The camera should ride above the front of the car. B during that dwell or while moving must keep you aboard. At approximately 70 s after starting, B should leave the camera beside Sail Loft. Watch the car continue. **F7** cycles platforms off the car. **F6** returns to flight. The drone remains live, including its inputs, so this observer is best used while safely stationary. The second camera adds rendering cost. It has no listener or control of the drone.
4. Off the car, **F8** cycles the west jetty, Lantern Quay market, baths and platform. Press **B** at the jetty, then F8 and B at market. Verify the parcel status changes. These are observer jumps between authored places. There is no walking avatar, continuous dock quest, physical passenger attachment, tram collision or shell hunt.
5. Run **Tools → O'Neill → Check harbor entry** after the first rendered frame. Expect HARBOR_ENTRY_PASS with a single current view, raycasts at the market, interchange and baths, dry terrain samples and a wet lagoon sample. Inspect the two terminal reversals, seams at cell boundaries and shore, depth, moving foliage, vehicle clearance and visibility in Game view. Check the Unity Profiler and Frame Debugger for CPU/GPU time, allocations, shadow passes and actual draws. Regenerate, then try a passive second cylinder. Only the active cylinder should have a detailed town.

## Source choices and provenance

* [Waterfront v11](https://oneill-waterfront-review.grackathy.chatgpt.site) at `41b8e9c94af18a6a4855510dee6b5c59842eda89` supplies the exact 1,560 × 620 m town, Lantern Quay, streetcar-extension, ways and jetties. The SHA-256 of assets/town.json is `634c21f2b07136664e29359b9f5f3af1a880022d4a654937b12ed8cb930e3d49`, shared by v2 and the private harbor-beach-assets inventory. Source x maps to cylinder +Z and s to decreasing angle. The anchor (549,81) maps to (landingX,quayZ). Water is 0.47 m below the 7.18 m datum. The saved plan leaves 104 m to the positive end. The original flight launch is unchanged. The 1 m dry mask is rasterized from clipped ground triangles and shared by VWater CPU and shader queries.
* [Beautification v2](https://harbor-beach-town-review.grackathy.chatgpt.site) at `0872c67af01c61c25f90d74d97f397495b03c3b4` supplies live Three.js generators executed during baking. This includes 307 buildings, 274 detailed roofs, 16,580 façade openings, 81 public fixtures, the open baths in place of the old pavilion, rail wire and A-05 GLB. The streetcar uses its original palette, a static Glasshouse snapshot of the current collector, and the original ±3.6 m tangent calculation. Wire contact is approximate away from the station. The default model comes from the Site GLB, distinct from the catalog's approved wide-windshield FBX v3. The optional T01 is the catalog study.
* The v2 Ferns Forest geometry export (SHA-256 `2eceff55e26aa1c6a2910338d94cdc8284e195b530929e4a30e7084cbc32cfed`) supplies tree-1, tree-2 and wind grass with 1,603 trees and 3,857 grass candidates. The two tree species use paired trunk and canopy meshes. Wind uses simplified weighted sway. No separately identified tree or shrub mesh surfaced in the queried Supabase paths or bucket. Meadow noise, flutter, texture effects, bikes, crowds, regional train, tower context and the Fernbot cameo are outside this bake.
* Supabase oneill-deliveries v1 garden FBXs under Assets/HarborBeachDistrictLibrary/Models/Gardens are HB117_HerbTrough (452 triangles), HB118_ClayBowlReeds (424) and HB122_PoolPottedReeds (356). They replace 17 v2 herb or alternate planter spots while keeping the orchard tree basins. These current deliveries had no explicit review verdict in the retrieved records. The teal Unity_FBX/T01_Harbor_Local.fbx v1 (4,496 triangles) matches the file at `2696595:Assets/BeachTownPrototype/Models/T01_Harbor_Local.fbx` byte for byte. tools/port/pack.py pins all model hashes. No source record, high-resolution file or review status was changed. The separate catalog LOD work remains open.
* [Tideglass v1](https://oneill-beach-town.grackathy.chatgpt.site) at `b7af0a4073ac256ab6c2fb9d375ece98011937d9` has a 52-point loop linking Harbor Square and Beach Walk, with 7 s dwells. Its geometry conflicts with the long district. The port takes its 8 m boarding gate, departure lock, 4 m platform offset, 4.65 m ride height and dock/market interaction. B avoids the drone's E roll key. The local railway follows the 205-point Waterfront line, 1,416.152 m between outer stops, 16 s dwells, 10% acceleration/deceleration ramps, 547.116 s round trip. Orchard Courts → Bathing Lawn → Glasshouse Interchange → Sail Loft → Willow Terraces and back. Service time is independent of orbital time.

## Cost and checks

The default archive contains 952,932 unique runtime triangles counting alternative detail levels and one copy per shared mesh. It excludes preview water and the deselected T01. Compressed tiles decode on first use and remain cached until generation teardown. Ground is created up front. Whole buildings share a 120 m cell with their distant silhouette. The main and detail cutoff radii are 228 and 140 m from cell centres. Trees, grass and vessels use shared instancing within 106, 18 and 78 m. Vehicles disappear beyond 360 m. Popping and first-load stalls need native review.

Estimated enabled geometry at initial service time, before camera frustum, occlusion and GPU passes, using instancing. MeshRenderer counts exclude directly instanced plant batches.

| View | Submitted triangles | Enabled MeshRenderers | Total batches |
|---|---:|---:|---:|
| Launch | 321,608 | 133 | 137 |
| Quay | 358,333 | 133 | 139 |
| Baths | 291,882 | 131 | 138 |
| Glasshouse platform vicinity | 421,613 | 133 | 138 |

Offline validation exercises 559 reference poses, boarding/exit, route speed, wrapped station heights, land coverage, wet/dry samples, garden slots and the above budgets. C# parsing checks syntax only. Unity import, compilation, native rendering, input, riding, save/reopen and profiling still require the Editor.

```sh
dotnet run --project tests/port
python3 tests/port/check.py
python3 tests/harbor/startup.py
python3 tests/harbor/check.py
python3 tests/moon-editor/scene.py
dotnet run --project tests/vwater-original-unity/syntax -- $(find Assets -name '*.cs')
# Disposable checkout only. Each batch invocation exits after its check.
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod HarborChecks.Binding -logFile -
"$UNITY" -batchmode -quit -projectPath "$PWD" -executeMethod HarborChecks.Persistence -logFile -
```

Binding exercises three generations with a temporary camera, including boarding, movement, disembarking and remaining on the platform. Persistence uses a temporary scene and checks independent saved overrides.

Rebake from the three authorized read-only source exports and a scratch folder containing the three exact garden FBXs, T01.fbx and harbor-streetcar-pantograph.glb. No credentials or signed links are required at runtime.

```sh
node tools/port/bake.mjs "$WATER/dist" "$BEAUTY/dist" "$TIDE/dist" Assets/Resources
blender -b -t 2 -P tools/port/pack.py -- "$MODELS" Assets/Resources/HarborFleet.bytes
for view in quay baths streetcar local; do blender -b -t 6 -P tools/port/review.py -- "$view"; done
```
