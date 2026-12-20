using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class HarborChecks
{
    static void Require(bool ok,string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    // Exercise the real authoring data without relying on Play-mode OnEnable.
    // Run in a disposable batch worktree only. No scene is saved.
    public static void Binding()
    {
        Require(Application.isBatchMode && !Application.isPlaying,"Use a clean disposable batch checkout");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var moon=Object.FindObjectOfType<Moon>();
        Require(moon && moon.ValidateLayout()==null && moon.flightCylinder.name=="Cylinder A","Default flight setup");
        var target=moon.flightCylinder;
        var island=target.GetComponentInChildren<HarborIsland>(true);
        Require(island && island.startAboveLanding && island.Problem==null,"Default landing island");
        var root=new GameObject("Temporary binding check");
        try
        {
            var world=root.AddComponent<ONeillWorld>();
            island.enabled=false;
            Require(!target.Configure(world) && world.harbor==null,"Disabled component must opt out");
            island.enabled=true;
            island.gameObject.SetActive(false);
            Require(!target.Configure(world) && world.harbor==null,"Inactive island must opt out");
            island.gameObject.SetActive(true);
            Require(target.Configure(world)==island && world.harbor==island.plan,"Saved island binding");
            var p=world.harbor;
            var launch=HarborIsland.Point(p,world.WaterRadius,world.length,p.landingX,32,-156);
            Require(Mathf.Abs(launch.z-15064)<.01f &&
                Mathf.Abs(new Vector2(launch.x,launch.y).magnitude-3968)<.01f,"Landing launch");
            var manager=root.AddComponent<CylinderChunkManager>();
            manager.world=world;
            manager.design=target;
            manager.endCaps=target.endCaps;
            manager.landStripes=target.landStripes;
            var source=moon.GetComponent<WorldBootstrap>();
            manager.landMaterial=source.landMaterial;
            manager.glassMaterial=source.windowMaterial;
            manager.waterMaterial=source.waterMaterial;
            for(int generation=0;generation<3;generation++)
            {
                manager.GenerateWorld();
                var towns=root.GetComponentsInChildren<HarborView>(true);
                Require(manager.GenerationStage=="complete" && towns.Length==1 &&
                    towns[0].transform.parent==manager.GeneratedRoot.transform &&
                    (p.waterfront ? towns[0].GetComponent<Waterfront>() && towns[0].GetComponentsInChildren<MeshCollider>().Length>2 : towns[0].GetComponentsInChildren<MeshCollider>().Length==2),"Harbor regeneration "+generation);
                if(p.waterfront) Require(towns[0].GetComponent<Waterfront>().CheckRide(),
                    "Glasshouse board, travel, disembark and stay at Sail Loft");
            }
            Debug.Log("HARBOR_BINDING_PASS");
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void Persistence()
    {
        const string path="Assets/HarborCheckTemp.unity";
        Require(Application.isBatchMode && !Application.isPlaying &&
            !System.IO.File.Exists(path),"Use a clean disposable batch checkout");
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var first=Object.FindObjectOfType<HarborIsland>();
        var moon=Object.FindObjectOfType<Moon>();
        var second=MoonEditor.Add(moon,AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cylinder.prefab"));
        var port=HarborIslandEditor.Add(second);
        Undo.IncrementCurrentGroup();
        Undo.RecordObject(port,"Change second island");
        port.plan.width=298;
        port.plan.waterfront=true;
        port.plan.useT01=true;
        port.plan.gardenEdits=new[]{new HarborPlan.GardenEdit { slot=4, inland=.2f }};
        port.plan.inset=950;
        port.plan.angle=32;
        port.plan.streetZ=-16;
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        Require(port.plan.width==312 && !port.plan.waterfront && !port.plan.useT01,"Undo district");
        Undo.PerformRedo();
        Require(port.plan.width==298 && first.plan.width==312,"Local override");
        Require(EditorSceneManager.SaveScene(scene,path),"Save island scene");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorSceneManager.OpenScene(path);
        var ports=Object.FindObjectsOfType<HarborIsland>();
        Require(ports.Length==2 && !Object.FindObjectOfType<HarborView>(),"Unexpected saved geometry");
        port=ports.Single(x=>x.plan.width==298);
        Require(port.plan.waterfront && port.plan.useT01 && port.plan.gardenEdits.Length==1 &&
            port.plan.gardenEdits[0].slot==4 && Mathf.Approximately(port.plan.gardenEdits[0].inland,.2f),"Saved district override");
        Require(port.plan.streetZ==-16 && port.plan.angle==32 && port.plan.inset==950 && port.Problem==null,
            "Saved anchor and placement");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        AssetDatabase.DeleteAsset(path);
        Debug.Log("HARBOR_PERSISTENCE_PASS");
    }

    [MenuItem("Tools/O'Neill/Check harbor entry")]
    public static void Entry()
    {
        var scene=SceneManager.GetActiveScene();
        Require(Application.isPlaying,"Harbor entry requires Play Mode.");
        Require(scene.path=="Assets/Scenes/SampleScene.unity",
            $"Active scene '{scene.path}'. Open Assets/Scenes/SampleScene.unity before Play.");
        T[] InScene<T>() where T:Component => Object.FindObjectsOfType<T>(true)
            .Where(x=>x.gameObject.scene==scene).ToArray();

        var moons=InScene<Moon>();
        Require(moons.Length==1,$"Expected one saved Moon in {scene.path}, found {moons.Length}. Check scene version and missing scripts.");
        var moon=moons[0];
        var bootstrap=moon.GetComponent<WorldBootstrap>();
        Require(bootstrap && bootstrap.isActiveAndEnabled,"Moon has no active WorldBootstrap. Check its GameObject and component.");
        Require(Object.FindObjectsOfType<WorldBootstrap>().Length==1,"Multiple active bootstraps. Check additive scenes.");
        var target=moon.flightCylinder;
        Require(target,"Moon.flightCylinder is unassigned or failed to deserialize. Select Cylinder A before Play.");
        string label=$"Flight target '{target.name}'";
        Require(target.enabled && target.gameObject.activeInHierarchy,$"{label} is disabled or inactive.");
        Require(moon.cylinders!=null && moon.cylinders.Exists(e=>e!=null && e.cylinder==target),
            $"{label} has no saved Moon entry. Check the cylinder reference.");
        Require(moon.cylinders.Exists(e=>e!=null && e.cylinder==target && e.spawn),
            $"{label} has Spawn unchecked.");
        string problem=moon.ValidateLayout();
        Require(problem==null,$"{label} failed Moon validation. {problem}");
        var islands=target.GetComponentsInChildren<HarborIsland>(true);
        if (islands.Length==0)
        {
            var hosts=InScene<HarborIsland>().Select(x=>x.Design ? x.Design.name : "unparented").ToArray();
            int missing=target.GetComponentsInChildren<Transform>(true)
                .Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            throw new InvalidOperationException($"{label} has no HarborIsland component. Missing scripts below target: {missing}. "+
                (hosts.Length>0 ? "Islands found on: "+string.Join(", ",hosts)+". Choose the island cylinder before Play."
                                : "No island in this scene. Check the saved Harbor branch scene or add an island."));
        }
        var island=islands[0];
        Require(island.gameObject.activeInHierarchy && island.enabled,
            $"{label} / {island.name}: activeInHierarchy={island.gameObject.activeInHierarchy}, enabled={island.enabled}.");

        var managers=InScene<CylinderChunkManager>();
        Require(managers.Length==1,$"{label}: expected one runtime chunk manager, found {managers.Length}. Check the first WorldBootstrap.Awake error.");
        var manager=managers[0];
        Require(manager.design==target,$"{label} differs from the built cylinder '{(manager.design ? manager.design.name : "unassigned")}'. Stop Play and choose the target before restart.");
        var world=manager.world;
        Require(world && world.isActiveAndEnabled && manager.isActiveAndEnabled,$"{label}: inactive or unbound world/chunk manager.");
        var p=world.harbor;
        Require(p!=null,$"{label}: enabled island but the runtime harbor plan is missing. Check the [Harbor] startup log. Restart Play to rebind before regenerating.");
        Require(manager.GeneratedRoot && manager.GeneratedRoot.activeInHierarchy && manager.GenerationStage=="complete",
            $"{label}: generation stage '{manager.GenerationStage}'. Check earlier chunk, harbor or end-cap errors.");
        var views=InScene<HarborView>().Where(x=>x.isActiveAndEnabled).ToArray();
        Require(views.Length==1,$"{label}: expected one active HarborView, found {views.Length}. "+
            $"Total including inactive: {InScene<HarborView>().Length}. Generated Cylinder should contain Harbor Beach.");
        var view=views[0];
        Require(view.transform.parent==manager.GeneratedRoot.transform && view.GetComponentInParent<ONeillWorld>()==world,
            $"{label}: Harbor Beach belongs to a different world or an old generation.");
        if(p.waterfront)
        {
            var district=view.GetComponent<Waterfront>();
            var simulation=world.GetComponent<CylinderWaterSimulation>();
            Require(district && district.Draws>0 && district.Submitted>0,"Wait for Waterfront's first camera frame.");
            Require(simulation && simulation.TerrainReady,"Wait for the water terrain grid.");
            Physics.SyncTransforms();
            foreach(var anchor in new[]{new Vector2(536,143),new Vector2(536,276),new Vector2(185,182.3f)})
            {
                float across=p.ChartX(anchor.y);
                var pt=HarborIsland.Point(p,world.WaterRadius,world.length,across,3,p.ChartZ(anchor.x));
                var down=world.transform.TransformDirection(new Vector3(pt.x,pt.y,0).normalized);
                Require(Physics.Raycast(world.transform.TransformPoint(pt),down,out var hit,3.1f) &&
                    hit.collider.GetComponentInParent<HarborView>()==view,"District surface at "+anchor);
                Require(simulation.TerrainHeightAt(p.angle*Mathf.Deg2Rad+across/world.WaterRadius,
                    world.HarborZ+p.ChartZ(anchor.x))>world.seaLevel,"Dry district sample "+anchor);
            }
            Require(simulation.TerrainHeightAt(p.angle*Mathf.Deg2Rad+p.ChartX(10)/world.WaterRadius,
                world.HarborZ+p.ChartZ(500))<world.seaLevel,"Lagoon sample");
            Debug.Log($"HARBOR_ENTRY_PASS {district.Stop}, {district.Unique} unique triangles, {district.Submitted} submitted before frustum, {district.Renderers} enabled renderers, {district.Draws} total batches");
            return;
        }
        Require(view.GetComponentsInChildren<MeshCollider>().Length==2,"Expected island terrain and street colliders.");
        var meshes=view.GetComponentsInChildren<MeshFilter>();
        int total=meshes.Sum(m=>m.sharedMesh.triangles.Length/3);
        int unique=meshes.Select(m=>m.sharedMesh).Distinct().Sum(m=>m.triangles.Length/3);
        Require(meshes.Length==20 && unique<40000 && total<50000,"Town budget");
        var water=world.GetComponent<CylinderWaterSimulation>();
        Require(water && water.isActiveAndEnabled && water.TerrainReady,
            $"{label}: water terrain grid unavailable. Check Bootstrap water material and initialization errors.");
        Physics.SyncTransforms();
        for(int z=-112;z<=66;z+=2)
        {
            var v=HarborIsland.Point(p,world.WaterRadius,world.length,p.RouteX(z),p.Route(z)+2,z);
            Vector3 down=new Vector3(v.x,v.y,0).normalized;
            Require(Physics.Raycast(world.transform.TransformPoint(v),down,out var hit,2.35f) &&
                hit.collider.GetComponentInParent<HarborView>()==view,"Walk surface at "+z);
        }
        Require(water.TerrainHeightAt(p.angle*Mathf.Deg2Rad,world.HarborZ)>world.seaLevel &&
            water.TerrainHeightAt(p.angle*Mathf.Deg2Rad,world.HarborZ-115)<world.seaLevel,"Wet and dry samples");
        Debug.Log($"HARBOR_ENTRY_PASS {unique} unique triangles, {total} placed. Inspect camera and GPU separately.");
    }
}
