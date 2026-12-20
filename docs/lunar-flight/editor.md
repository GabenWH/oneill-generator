# Editing the lunar system

Use Unity 2022.3.62f3, Built-in rendering. Open Assets/Scenes/SampleScene.unity. For validation, use an isolated worktree with its own Library.

1. Stay out of Play and use **Tools → O'Neill → Frame editable Moon**. Enable Dynamic Clipping in Scene view. The saved Moon owns the list and the existing Bootstrap references. Select **Cylinder A** in the Hierarchy or use **Select and frame** in the Moon Inspector. Expect a 4,000 m radius, 32,000 m length, three land stripes and two outward white/graphite domes.
2. Select Moon. Use **Add cylinder from prefab** with Assets/Prefabs/Cylinder.prefab. Rename the new instance B. Click its shell or select B in the Hierarchy. Set Length to 28000, Terrain Amplitude to 180 and End Caps → Rise Fraction to 0.35. Undo the rise, expect 0.2, then Redo. A and the source prefab should still have 32000 length and 0.2 rise. Leave End Cap Prefab empty to use the procedural domes. The White and Graphite fields accept independent material overrides.
3. On Moon, expand Cylinders. Leave A at altitude 100000, inclination 20°, phase 210°. Set B to altitude 150000, inclination 20°, phase 213°, attitude (15,10,0) and spin phase 17°. Keep Close Moon enabled. Move (W) changes orbital phase in the plane. Rotate (E) changes the fixed inertial attitude. The root transform follows those settings. Spin about local +Z uses surface gravity and radius. Start Seconds previews a common epoch. Select and frame each cylinder and verify the changes. Check the warning by setting two entries to identical positions, then undo.
4. Save, close and reopen. Confirm two enabled entries, two saved cylinder objects, distinct shapes, poses and finishes and no generated chunks. Disable Spawn on B to hide it, then restore it. Removing a list entry leaves the authored child intact. Select the child and use **Register with Moon** to give it a new orbit. Recompile scripts and confirm no duplicate shells.
5. Choose **Fly this cylinder** on A. Save and press Play. Run **Tools → O'Neill → Check flight owner and companions**. Expect MOON_OWNER_PASS naming A and one companion submission, one world, one directional Sun and one drone. Look through the glass toward the other orbit and inspect its moving shell and domes. Visibility depends on the window, the Moon and camera direction. A draw submission alone does not verify pixels. Stop, choose B, save and repeat. The chosen length, dome envelope and shader housing should switch. The other should remain visible when in sight. Repeat with Enter Play Mode Options disabling domain and scene reloads. No second sky, Sun, water simulation or camera should appear.
6. In a fresh default scene run **Check lunar lighting in Play Mode**. Inspect the Sun, Earth, eclipse and recovery, water, drone and rebase while crossing the 2 km threshold. The clock remains about 7,066 s. The 4 km gap uses a conservative envelope including 841.264 m of trim at each end, giving about 13.80 km displayed center altitude. Turning off Close Moon switches to the physical altitude.

The Scene and passive flight shells are exterior approximations. They use EndCapGeometry from design/endcap-ribs at 14613d3 with simplified shading. Only the flight target gets full resolution chunks, terrain joins, glass, dome collision and water. Static cap prefab replacements use a +Z outward rim origin and include enabled child mesh bounds. Supply MeshColliders on the mesh objects for collision. Prefab scripts never run. The clearance covers the smooth reference Moon and rendered cap geometry, not detailed lunar terrain or future collisions between orbits.

## Repeatable checks

Run from the repository root with .NET 8 and Python 3.

    python tests/moon-editor/scene.py
    dotnet run --project tests/moon-editor
    dotnet run --project tests/vwater-original-unity/syntax -- $(find Assets -name '*.cs')

The first checks serialized references and source wiring. The second tests the swept bound. The third parses C# syntax only. The tests below need Unity. Use a fresh disposable checkout because the persistence test opens and saves a temporary scene.

    Unity -batchmode -nographics -quit -projectPath "$PWD" -executeMethod MoonChecks.Persistence -logFile -

Expect MOON_PERSISTENCE_PASS. This uses two instances of the same prefab alongside the disabled migrated cylinder, changes B, exercises Undo/Redo, saves, closes, reopens and checks references and values. Run the interactive steps separately for selection, rendered appearance and GPU behavior.
