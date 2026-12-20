from pathlib import Path
import re

scene = Path("Assets/Scenes/SampleScene.unity").read_text()
assert "m_Name: Moon\n" in scene, "no saved Moon"
ids = re.findall(r"^--- !u!\d+ &(\d+)", scene, re.M)
assert len(ids) == len(set(ids))
assert scene.count("  - cylinder: {fileID:") == 1
target = re.search(r"flightCylinder: {fileID: (\d+)}", scene)[1]
assert target in ids and "  - cylinder: {fileID: "+target+"}" in scene
for key in ("altitudeMetres: 100000", "visualClearanceMetres: 4000", "inclinationDegrees: 20",
            "phaseDegrees: 210", "radius: 4000", "length: 32000"):
    assert key in scene
for name in ["Moon", "CylinderDesign", "WorldBootstrap"]:
    guid = re.search(r"guid: (\w+)", Path("Assets/Scripts/"+name+".cs.meta").read_text())[1]
    assert scene.count(guid) == 1
    if name == "CylinderDesign":
        assert guid in Path("Assets/Prefabs/Cylinder.prefab").read_text()
assert "Generated Cylinder" not in scene
print("PASS saved Moon, one flight reference, defaults and script GUIDs")
assert "endCaps:" in scene and "riseFraction: 0.2" in scene
assert "endCaps.AxialEnvelope(radius)" in Path("Assets/Scripts/CylinderDesign.cs").read_text()
assert "new EndCapGeometry(" in Path("Assets/Scripts/OrbitShell.cs").read_text()
print("PASS dome settings and shared factory bindings")
sky = Path('Assets/GraceLunarOrbit/Runtime/LunarOrbitSky.cs').read_text()
assert "entry.cylinder == FlightCylinder" in sky
assert "DrawCompanions(camera)" in sky
shell = Path('Assets/Scripts/OrbitShell.cs').read_text()
for forbidden in ("RenderSettings", "SetGlobal", "AddComponent", "Instantiate("):
    assert forbidden not in shell
print("PASS passive shell isolation and flight exclusion wiring")
editor = Path('Assets/Editor/MoonEditor.cs')
assert editor.exists(), "missing authoring inspector"
for hook in ('Undo.RegisterCreatedObjectUndo', 'PrefabUtility.InstantiatePrefab',
             'Undo.undoRedoPerformed', 'SceneView.duringSceneGui', 'AssemblyReloadEvents.beforeAssemblyReload'):
    assert hook in editor.read_text()
print("PASS editor lifecycle and prefab hooks")
assert "OverlapWarning" in editor.read_text()
assert "IsAuthoringPrefab" in editor.read_text()
print("PASS overlap warning and authoring-only prefab guard")
