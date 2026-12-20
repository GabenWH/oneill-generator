from pathlib import Path
import hashlib,re,struct
assets=Path("Assets")
scene=(assets/"Scenes/SampleScene.unity").read_text()
assert "m_Name: Harbor Island" in scene
for name in ("HarborIsland","HarborPlan","HarborGeometry","HarborView"):
    path = assets/f"Scripts/{name}.cs"
    assert path.exists() and path.with_suffix(".cs.meta").exists()
guid=re.search(r"guid: (\w+)",(assets/"Scripts/HarborIsland.cs.meta").read_text())[1]
assert scene.count(guid)==1
assert "HarborView.Build" in (assets/"Scripts/CylinderChunkManager.cs").read_text()
assert "Harbor" not in (assets/"Scripts/OrbitShell.cs").read_text()
assert "_Harbor" in (assets/"Water/Shaders/CylinderWater.shader").read_text()
assert "Undo.RegisterCreatedObjectUndo" in (assets/"Editor/HarborIslandEditor.cs").read_text()
data=(assets/"Resources/HarborProps.bytes").read_bytes()
assert hashlib.sha256(data).hexdigest()=="d1868669121ef53d9bc1e1c3eae7356d9db1150ef34de300e415b49df433e08b"
offset=0
for expected in [(33,1668),(64,320),(149,968)]:
    assert struct.unpack_from("<ii",data,offset)==expected
    offset+=8+40*expected[1]
assert offset==len(data)
print("PASS saved island, active-only wiring, shader, prop snapshot and triangle counts")
assert "GetComponentInParent<HarborView>" in (assets/"Scripts/DroneController.cs").read_text()
assert "CylinderHousingTransmission" in (assets/"Resources/HarborSurface.shader").read_text()
print("PASS ground effect and cylinder shadow receiver wiring")
