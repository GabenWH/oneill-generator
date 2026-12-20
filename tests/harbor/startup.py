"""Validate the saved scene graph and guard against child enable-order dependencies."""
from pathlib import Path
import re

scene=Path("Assets/Scenes/SampleScene.unity").read_text()
records=dict(re.findall(r"^--- !u!\d+ &(\d+)\n(.*?)(?=^--- |\Z)",scene,re.M|re.S))
def ref(record,name):
    return re.search(rf"{name}: \{{fileID: (\d+)\}}",record)[1]
def component(name):
    guid=re.search(r"guid: (\w+)",Path(f"Assets/Scripts/{name}.cs.meta").read_text())[1]
    (pair,)=((key,s) for key,s in records.items() if 'guid: '+guid in s)
    key,s=pair
    go=records[ref(s,"m_GameObject")]
    assert "m_Enabled: 1" in s and "m_IsActive: 1" in go
    assert f"component: {{fileID: {key}}}" in go
    return key,s,ref(go,"component")

_,moon,root=component("Moon")
_,bootstrap,parent=component("WorldBootstrap")
target,cylinder,c=component("CylinderDesign")
_,island,i=component("HarborIsland")
assert root==parent and ref(records[c],"m_Father")==root and ref(records[i],"m_Father")==c
for owner,child in [(root,c),(c,i)]:
    assert f"m_Children:\n  - {{fileID: {child}}}" in records[owner]
assert ref(moon,"flightCylinder")==target==ref(moon,"cylinder") and "spawn: 1" in moon
assert "m_Name: Cylinder A" in records[ref(cylinder,"m_GameObject")]
for value in ("angle: 30","inset: 780","landingX: -5","startAboveLanding: 1"):
    assert value in island
print("PASS saved Moon, enabled Bootstrap, flight target Cylinder A, active island and landing settings")
design=Path("Assets/Scripts/CylinderDesign.cs").read_text()
assert "isActiveAndEnabled" not in design, "Awake must not depend on HarborIsland.OnEnable"
assert "GetComponentsInChildren<HarborIsland>(true)" in design
checks=Path("Assets/Editor/HarborChecks.cs").read_text().split("public static void Entry()")[1]
assert "FindObjectsOfType<HarborView>().Single()" not in checks
assert "views.Length==1" in checks and "world.harbor" in checks
print("PASS activation-independent binding and strict entry guards")
