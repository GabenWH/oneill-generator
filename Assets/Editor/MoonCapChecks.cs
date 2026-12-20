using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Run in an isolated project with -batchmode -executeMethod MoonCapChecks.Run
// (without -quit). The second cylinder is temporary. Never save the scene.
[InitializeOnLoad]
public static class MoonCapChecks
{
    const string Stage = "Oneill.MoonCapChecks.Stage";
    static double deadline;
    static int startFrame;

    static MoonCapChecks()
    {
        if (SessionState.GetInt(Stage, 0) != 0) Watch();
    }

    static void Watch()
    {
        deadline = EditorApplication.timeSinceStartup + 180;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static Mesh[] Proxies() => Resources.FindObjectsOfTypeAll<Mesh>()
        .Where(m => m.name == "Dome preview" && (m.hideFlags & HideFlags.DontSaveInEditor) != 0).ToArray();

    static void CheckEdit()
    {
        var moon = Object.FindObjectOfType<Moon>();
        Require(!Application.isPlaying && Object.FindObjectsOfType<CylinderEndCap>().Length == 0, "Flight caps in edit");
        Require(Proxies().Length == 0, "Stale proxy meshes");
        foreach (var entry in moon.cylinders)
        {
            var c = entry.cylinder;
            var shape = MoonPreview.ShapeFor(c);
            Require(ReferenceEquals(shape, MoonPreview.ShapeFor(c)), "Second preview allocated on repaint");
            MoonPreview.Invalidate(c);
            MoonPreview.ShapeFor(c);
        }
        var meshes = Proxies();
        Require(meshes.Length == 4, "Expected two proxy domes per cylinder");
        Require(meshes.All(m => m.GetIndexCount(0) == 96 * 95 * 3), "Proxy must submit one pane winding");
    }

    public static void Run()
    {
        Require(Application.isBatchMode && !Application.isPlaying, "Isolated batch editor only");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var moon = Object.FindObjectOfType<Moon>();
        MoonEditor.Add(moon, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cylinder.prefab"));
        Require(moon.ValidateLayout() == null, "Invalid two-cylinder fixture");
        CheckEdit();
        SessionState.SetInt(Stage, 1);
        Watch();
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Cap lifecycle timeout");
            int stage = SessionState.GetInt(Stage, 0);
            if (stage == 3)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
                CheckEdit();
                MoonPreview.Clear();
                Require(Proxies().Length == 0, "Proxy release");
                Debug.Log("MOON_CAP_LIFECYCLE_PASS");
                Finish(0);
                return;
            }
            if (!Application.isPlaying || Time.frameCount < 5) return;
            if (stage == 2 && Time.frameCount < startFrame + 3) return;
            MoonChecks.FlightOwner();
            Require(Proxies().Length == 2, "Only the companion owns proxy domes in Play");
            var caps = Object.FindObjectsOfType<CylinderEndCap>();
            Require(caps.Length == 2 && caps.All(c => c.GetComponents<MeshRenderer>().Length == 1)
                && caps[0].transform.localPosition.z * caps[1].transform.localPosition.z < 0,
                "Expected one flight renderer per end");
            if (stage == 1)
            {
                Object.FindObjectOfType<CylinderChunkManager>().GenerateWorld();
                Require(caps.All(c => !c.gameObject.activeInHierarchy), "Old cap still active after regeneration");
                startFrame = Time.frameCount;
                SessionState.SetInt(Stage, 2);
                return;
            }
            SessionState.SetInt(Stage, 3);
            EditorApplication.isPlaying = false;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(1);
        }
    }

    static void Finish(int result)
    {
        EditorApplication.update -= Tick;
        SessionState.EraseInt(Stage);
        EditorApplication.Exit(result);
    }
}
