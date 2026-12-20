# Harbor Island · first playable layout

Open Assets/Scenes/SampleScene.unity in Unity 2022.3.62f3, Built-in. The saved **Moon → Cylinder A → Harbor Island** uses the same authoring component as a newly added island.

![Offline island overview](overview.png)
![Offline approach from the promenade](market.png)

These Blender 4.3.2 renders use the generator's actual triangles, prop placements and 4 km radial curvature, with all details enabled. Lighting and water are illustrative. The surrounding cylinder, dome, flight camera and Unity shaders are outside these renders.

## Edit and enter

1. Before Play select **Cylinder A → Edit harbor island**, or select its Harbor Island child and click **Frame harbor**. Select a different cylinder and use **Add harbor island** for a separate layout. Only the selected island draws its edit preview. No preview objects are saved.
2. Change Around Cylinder from 30° to 32°, From +Z Dome from 780 to 950 m, Width from 312 to 298 m, and Terrace from 2.2 to 2 m. Move the landing across, main street along the axis, promenade and bluff independently. Undo, redo and rebuild the preview. Save, close, reopen and check those values and the other cylinder. A 90° placement on the three-band default must warn about glazing. A 300 m inset must warn about the cap.
3. Choose **Look from bluff toward dome**. The overlook sits 68 m closer to the +Z dome than the island center. Its camera faces the hub. A minimum 560 m inset reserves room for the shore and the submerged basin. Standard outward dome settings are assumed.
4. Select A as flight target on Moon and keep **Start Above Landing** selected. Play should start the normal drone 32 m over the water, 40 m seaward of the pier, pointing toward Main Street. Disabling this option restores the original central launch. Use the normal drone controls and check the first floating-origin shift, landing, water edge, storefronts and bluff. No walk controller is added.
5. Run **Tools → O'Neill → Check harbor entry** after startup. Expect HARBOR_ENTRY_PASS, two mesh colliders, a wet landing approach and dry plaza, and hits along the landing-to-bluff path. On the active Cylinder Chunks component choose **Regenerate World** twice and rerun the check after one frame. Expect one Harbor Beach under Generated Cylinder. Stop, choose another flight cylinder with no island and Play. Expect no HarborView and no extra island renderers. Run the existing flight owner check.
6. Profile renderer counts and GPU time in the target Unity project. The numbers below are static mesh counts, not Frame Debugger draws, visible pixel measurements or timing results.

## Diagnosing a missing town

Stop and restart Play after updating. A running world retains the plan it received at startup. **Regenerate World** rebuilds the active world from that plan. It does not change the flight target or bind a new layout.

The default Console line starts with `[Harbor] Flight cylinder Cylinder A, island Harbor Island`. Expect the drone at local Z 15,064 m and radial distance 3,968 m before the floating-origin shift. The view lives under **ONeillWorld → Cylinder Chunks → Generated Cylinder → Harbor Beach**. Building chunks, the harbor and the caps is synchronous. A missing plan will not resolve by waiting. The landing checkbox changes launch position only.

If the check names a different flight cylinder and lists Cylinder A as the island host, choose A on Moon before Play. If Cylinder A has an enabled island but no runtime plan, capture the startup line and the first Console error. If the check names an incomplete generation stage, inspect the first exception from that stage. A missing or duplicate view always fails the check.

## Additional active-cylinder geometry

| Mesh group | Unique triangles | Placed triangles | Renderers |
| --- | ---: | ---: | ---: |
| Island surface | 19,968 | 19,968 | 1 |
| Structures, decks and paths | 4,724 | 4,724 | 1 |
| Small details | 12,106 | 12,106 | 1 |
| Four HB033 kiosks | 1,668 | 6,672 | 4 |
| Twelve HB064 lamps | 320 | 3,840 | 12 |
| One HB149 ramp | 968 | 968 | 1 |
| **Total** | **39,754** | **48,278** | **20** |

All placements share one material. One mesh per catalog model is reused. Each prop renderer turns off beyond 220 m from its own anchor. With all props culled the ceiling is 36,798 triangles in three renderers. Beyond 520 m from town center the details turn off, leaving 24,692 triangles in two renderers. Passive flight cylinders contribute zero town renderers. This is distance-based removal of detail, not an authored replacement LOD chain. Wind motion, doors, interiors, residents, moving craft, prop collision, exterior ports and pressure systems are outside the slice. The two colliders cover terrain and primary structures. The water cutoff uses the continuous height profile, so the tessellated beach can differ slightly near shore. Decorative side lanes are not a tested navigation mesh.

## Reuse and provenance

Adapted the 7.2 m street, 5.3 m timber promenade, storefront proportions and striped awnings, sash windows, garden rows and palette from [HarborTownLayout.cs at 2696595](https://github.com/GabenWH/oneill-generator/blob/2696595b9c9de52c0e90ead80a93d916125823eb/Assets/BeachTownPrototype/HarborTownLayout.cs). The prototype has a flat slab, scenic cylinder, separate lighting and tram. The new layout instead wraps every terrain and building vertex onto the flight cylinder. No local prototype scene was imported.

Supabase source oneill-deliveries under Assets/HarborBeachDistrictLibrary/Models. Each active v1 FBX was fetched by hash, verified byte-for-byte and inspected in Blender. No named LOD meshes were present. The corresponding catalog search found no checked-in match in oneill-main.

| Asset path below Models | Bytes | Imported meshes | SHA-256 |
| --- | ---: | ---: | --- |
| Markets/HB033_HalfAwningKiosk.fbx | 57,884 | Body and Flexible | 516a7658583f18a5f747980032f1e326017ca079aef8a481d114b5bd9bccb486 |
| Cycleways/HB064_TwinHeadPromenade.fbx | 24,476 | Body | 7540ba537a0cf66bbd5940ff92b870d078f230d304083a0c5cba776ba0301e5c |
| Waterfront/HB149_BoatLandingFoldRamp.fbx | 32,364 | Body | 82058954abe97b3a0c9d021087e5afe27dbd5ecad5cb48e9ee1f09f76b1bb411 |

The packed static vertex-color snapshot preserves source triangle counts. Run Blender with tools/harbor/pack.py and a folder containing those exact FBXs to rebuild. Source revisions and the separate prop review and LOD task are untouched.

## Repeatable verification

From the root in a disposable worktree, use .NET 8 and Python 3. The Blender command is optional. The last two commands require Unity.

    python tests/harbor/check.py
    python tests/harbor/startup.py
    dotnet run --project tests/harbor -- /tmp/harbor.bin
    dotnet run --project tests/vwater-original-unity/syntax -- $(find Assets -name '*.cs')
    blender -b -t 6 -P tools/harbor/review.py -- /tmp/harbor.bin /tmp/harbor.png
    Unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod HarborChecks.Binding -logFile -
    Unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod HarborChecks.Persistence -logFile -

The standalone harness checks reproducibility, land versus glass, cap margin, radial coordinates, wet/dry samples, route grade under 8.1% across 13 parameter sets and maximum cross-cylinder edge span. The Python check reads the prop pack, scene and integration hooks. Neither exercises Unity. The binding check should log HARBOR_BINDING_PASS after testing opt-outs, placement and three builds. The persistence check should log HARBOR_PERSISTENCE_PASS after Undo/Redo and reopening a temporary two-island scene. Run the Play entry check separately with graphics.
