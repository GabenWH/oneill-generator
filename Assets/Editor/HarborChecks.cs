using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class HarborChecks
{
    static void Require(bool ok,string why)
    {
        if (!ok) throw new InvalidOperationException(why);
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
        port.plan.inset=950;
        port.plan.angle=32;
        port.plan.streetZ=-16;
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        Require(port.plan.width==312,"Undo footprint");
        Undo.PerformRedo();
        Require(port.plan.width==298 && first.plan.width==312,"Local override");
        Require(EditorSceneManager.SaveScene(scene,path),"Save island scene");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorSceneManager.OpenScene(path);
        var ports=Object.FindObjectsOfType<HarborIsland>();
        Require(ports.Length==2 && !Object.FindObjectOfType<HarborView>(),"Unexpected saved geometry");
        port=ports.Single(x=>x.plan.width==298);
        Require(port.plan.streetZ==-16 && port.plan.angle==32 && port.plan.inset==950 && port.Problem==null,
            "Saved anchor and placement");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        AssetDatabase.DeleteAsset(path);
        Debug.Log("HARBOR_PERSISTENCE_PASS");
    }

    [MenuItem("Tools/O'Neill/Check harbor entry")]
    public static void Entry()
    {
        Require(Application.isPlaying,"Play the default saved layout");
        var view=Object.FindObjectsOfType<HarborView>().Single();
        var world=view.GetComponentInParent<ONeillWorld>();
        var p=world.harbor;
        Require(p!=null && view.GetComponentsInChildren<MeshCollider>().Length==2,"Active island collision");
        var meshes=view.GetComponentsInChildren<MeshFilter>();
        int total=meshes.Sum(m=>m.sharedMesh.triangles.Length/3);
        int unique=meshes.Select(m=>m.sharedMesh).Distinct().Sum(m=>m.triangles.Length/3);
        Require(meshes.Length==20 && unique<40000 && total<50000,"Town budget");
        var water=world.GetComponent<CylinderWaterSimulation>();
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
