using System;
using System.Linq;
using GraceLunarOrbit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class MoonChecks
{
    static void Require(bool test, string message)
    {
        if (!test) throw new InvalidOperationException(message);
    }

    // Run only in an isolated batch project. Never close an interactive user's scene.
    public static void Persistence()
    {
        Require(Application.isBatchMode && !Application.isPlaying, "Batch edit mode only");
        const string path = "Assets/TempMoonPersistence.unity";
        Require(!System.IO.File.Exists(path), "Refusing to overwrite an existing scene");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var moon = Object.FindObjectOfType<Moon>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cylinder.prefab");
        var a = MoonEditor.Add(moon, prefab);
        var b = MoonEditor.Add(moon, prefab);
        moon.cylinders[0].spawn = false;
        moon.flightCylinder = b;
        var first = moon.cylinders[1];
        var second = moon.cylinders[2];
        first.phaseDegrees = 207;
        second.phaseDegrees = 211;
        second.altitudeMetres = 150000;
        second.attitudeDegrees = new Vector3(45, 10, 0);
        second.spinPhaseDegrees = 17;
        Undo.IncrementCurrentGroup();
        Undo.RecordObject(b, "B only");
        b.length = 28000;
        b.endCaps.riseFraction = .35f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(b);
        Undo.FlushUndoRecordObjects();
        Undo.PerformUndo();
        Require(b.length == 32000 && b.endCaps.riseFraction == .2f, "Undo B");
        Undo.PerformRedo();
        Require(b.length == 28000 && b.endCaps.riseFraction == .35f, "Redo B");
        Require(a.length == 32000 && prefab.GetComponent<CylinderDesign>().length == 32000, "Prefab isolation");
        MoonEditor.Place(moon);
        EditorUtility.SetDirty(moon);
        Require(moon.ValidateLayout() == null && EditorSceneManager.SaveScene(scene, path), "Save");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.OpenScene(path);
        moon = Object.FindObjectOfType<Moon>();
        first = moon.cylinders[1];
        second = moon.cylinders[2];
        Require(moon.cylinders.Count == 3 && moon.Flight == second && moon.ValidateLayout() == null, "Flight reference");
        Require(first.phaseDegrees == 207 && second.phaseDegrees == 211 && second.altitudeMetres == 150000 &&
            second.attitudeDegrees.x == 45 && second.spinPhaseDegrees == 17, "Orbit and orientation");
        Require(first.cylinder.length == 32000 && second.cylinder.length == 28000 &&
            first.cylinder.endCaps.riseFraction == .2f && second.cylinder.endCaps.riseFraction == .35f, "Per-instance domes");
        Require(moon.GetComponentsInChildren<MeshFilter>(true).Length == 0, "Saved preview mesh");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        AssetDatabase.DeleteAsset(path);
        Debug.Log("MOON_PERSISTENCE_PASS");
    }

    [MenuItem("Tools/O'Neill/Check flight owner and companions")]
    public static void FlightOwner()
    {
        Require(Application.isPlaying, "Choose a cylinder and press Play");
        var layout = Object.FindObjectOfType<Moon>();
        var sky = Object.FindObjectsOfType<LunarOrbitSky>().Single();
        var shadows = Object.FindObjectsOfType<CylinderSunShadows>().Single();
        var world = Object.FindObjectsOfType<ONeillWorld>().Single();
        var manager = Object.FindObjectsOfType<CylinderChunkManager>().Single();
        var selected = layout.flightCylinder;
        Require(sky.FlightCylinder == selected && manager.design == selected && world.radius == selected.radius &&
            world.length == selected.length && shadows.world == world && sky.world == world, "Flight owner");
        int other = layout.cylinders.Count(e => e.spawn) - 1;
        Require(sky.CompanionCount == other, "Companion count");
        if (!selected.endCapPrefab)
        {
            var caps = manager.GetComponentsInChildren<CylinderEndCap>();
            Require(caps.Length == 2 && caps.All(cap =>
                Mathf.Abs(cap.AxialExtent - selected.endCaps.AxialEnvelope(selected.radius)) < .01f), "Dome envelope");
        }
        var before = RenderSettings.skybox;
        Color ambient = RenderSettings.ambientSkyColor;
        sky.habitatCamera.Render();
        Require(RenderSettings.skybox == before && RenderSettings.sun == shadows.sun && shadows.sun == sky.sunlight &&
            ambient == RenderSettings.ambientSkyColor && sky.LastCompanionDraws == other, "Sky or companion submission");
        if (sky.sunlight.intensity > 0)
        {
            Vector4 housing = Shader.GetGlobalVector("_CylinderHousingSize");
            Require(Shader.GetGlobalFloat("_CylinderHousingAvailable") == 1 && housing.x == selected.radius &&
                housing.y == selected.length / 2 && housing.z == selected.landStripes, "Wrong shadow housing");
        }
        Debug.Log($"MOON_OWNER_PASS {selected.name}, {other} companion submissions. Inspect pixels separately.");
    }
}
