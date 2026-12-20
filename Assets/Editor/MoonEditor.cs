using System.Collections.Generic;
using GraceLunarOrbit;
using OneillMoonPlanet;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(Moon))]
public sealed class MoonEditor : Editor
{
    GameObject template;
    void OnEnable() => template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cylinder.prefab");

    static bool IsAuthoringPrefab(GameObject template)
    {
        if (!template || !PrefabUtility.IsPartOfPrefabAsset(template) || !template.GetComponent<CylinderDesign>())
            return false;
        foreach (var component in template.GetComponentsInChildren<Component>(true))
            if (!(component is Transform) && component != template.GetComponent<CylinderDesign>()) return false;
        return true;
    }

    static string OverlapWarning(Moon moon)
    {
        var bounds = new List<(Vector3 center, double radius, string name)>();
        foreach (var entry in moon.cylinders)
        {
            if (!entry.spawn) continue;
            Vector3 p = entry.Evaluate(moon.startSeconds, entry.DisplayRadius).position;
            // The axis in the orbital plane gives the circumscribing sphere.
            double r = entry.cylinder.Extent(0);
            foreach (var other in bounds)
                if (Vector3.Distance(other.center, p) < other.radius + r)
                    return $"{other.name} and {entry.cylinder.name} may overlap at the start. Check their phases.";
            bounds.Add((p,r,entry.cylinder.name));
        }
        return null;
    }

    public override void OnInspectorGUI()
    {
        var moon = (Moon)target;
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (DrawDefaultInspector()) { Place(moon); MoonPreview.Clear(); }
            string problem = moon.ValidateLayout() ?? OverlapWarning(moon);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            template = (GameObject)EditorGUILayout.ObjectField("Cylinder prefab", template, typeof(GameObject), false);
            bool valid = IsAuthoringPrefab(template);
            if (template && !valid) EditorGUILayout.HelpBox("Use a CylinderDesign-only prefab. Assign cap meshes on the design.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button("Add cylinder from prefab")) Selection.activeGameObject = Add(moon, template).gameObject;
            if (GUILayout.Button("Frame Moon")) Frame(moon.transform.position, 1900000);
            foreach (var entry in moon.cylinders)
            {
                var c = entry.cylinder;
                if (!c || !entry.spawn) continue;
                EditorGUILayout.LabelField(c.name, $"Displayed altitude {(entry.DisplayRadius - LunarOrbitMath.MoonRadius)/1000:F2} km");
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Select and frame"))
                    {
                        Selection.activeGameObject = c.gameObject;
                        // Frame the actual swept hull, including the end attachments.
                        Frame(c.transform.position, (float)c.Extent(0));
                    }
                    if (GUILayout.Button(c == moon.flightCylinder ? "Flight target" : "Fly this cylinder"))
                    {
                        Undo.RecordObject(moon, "Choose flight cylinder");
                        moon.flightCylinder = c;
                        EditorUtility.SetDirty(moon);
                    }
                }
            }
        }
        if (Application.isPlaying) EditorGUILayout.HelpBox("Stop Play to change the flight target.", MessageType.Info);
    }

    public static CylinderDesign Add(Moon moon, GameObject prefab)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, moon.transform);
        Undo.RegisterCreatedObjectUndo(go, "Add cylinder");
        go.name = GameObjectUtility.GetUniqueNameForSibling(moon.transform, "Habitat");
        var design = go.GetComponent<CylinderDesign>();
        Undo.RecordObject(moon, "Register cylinder");
        moon.cylinders.Add(new HabitatOrbit { cylinder = design, phaseDegrees = 210 + moon.cylinders.Count * 3 });
        if (!moon.flightCylinder) moon.flightCylinder = design;
        Place(moon);
        Undo.CollapseUndoOperations(group);
        return design;
    }

    public static void Place(Moon moon)
    {
        if (Application.isPlaying || !moon || EditorUtility.IsPersistent(moon)) return;
        foreach (var e in moon.cylinders)
        {
            if (!e.cylinder || e.cylinder.transform.parent != moon.transform || !e.spawn) continue;
            var t = e.cylinder.transform;
            var pose = e.Evaluate(moon.startSeconds, e.DisplayRadius);
            Undo.RecordObject(t, "Place cylinder");
            t.localPosition = pose.position;
            t.localRotation = pose.rotation;
            t.localScale = Vector3.one;
            if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        SceneView.RepaintAll();
    }

    static void Frame(Vector3 centre, float size)
    {
        var view = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        view.Frame(new Bounds(centre, Vector3.one * size * 2), false);
    }

    [MenuItem("Tools/O'Neill/Frame editable Moon")]
    static void FrameMoon()
    {
        var moon = Object.FindObjectOfType<Moon>();
        if (!moon || Application.isPlaying) return;
        Selection.activeGameObject = moon.gameObject;
        Frame(moon.transform.position, 1900000);
    }
}

[CustomEditor(typeof(CylinderDesign))]
public sealed class CylinderDesignEditor : Editor
{
    bool hidden, previous;
    void OnEnable()
    {
        var c = (CylinderDesign)target;
        var moon = c.GetComponentInParent<Moon>();
        if (!moon || Application.isPlaying || !moon.cylinders.Exists(e => e.cylinder == c)) return;
        previous = Tools.hidden;
        hidden = Tools.hidden = true;
    }

    void OnDisable() { if (hidden) Tools.hidden = previous; }

    void OnSceneGUI()
    {
        if (!hidden || Application.isPlaying) return;
        var c = (CylinderDesign)target;
        var moon = c.GetComponentInParent<Moon>();
        var e = moon ? moon.cylinders.Find(x => x.cylinder == c && x.spawn) : null;
        if (e == null) return;
        var pose = e.Evaluate(moon.startSeconds, e.DisplayRadius);
        var root = moon.transform;
        Vector3 p = root.position + root.rotation * pose.position;
        EditorGUI.BeginChangeCheck();
        if (Tools.current == Tool.Rotate)
        {
            Quaternion rotation = Handles.RotationHandle(root.rotation * e.Attitude, p);
            if (!EditorGUI.EndChangeCheck()) return;
            Undo.RecordObject(moon, "Change cylinder attitude");
            e.attitudeDegrees = (Quaternion.Inverse(root.rotation) * rotation).eulerAngles;
        }
        else
        {
            Quaternion plane = root.rotation * e.Plane;
            Vector3 dragged = Handles.PositionHandle(p, plane);
            if (!EditorGUI.EndChangeCheck()) return;
            Vector3 local = Quaternion.Inverse(plane) * (dragged - root.position);
            double advance = LunarOrbitMath.Angle(0, LunarOrbitMath.AngularSpeed(
                LunarOrbitMath.MoonMu, e.PhysicalRadius), moon.startSeconds);
            Undo.RecordObject(moon, "Change orbital phase");
            e.phaseDegrees = Mathf.Repeat((Mathf.Atan2(local.y, local.x) - (float)advance) * Mathf.Rad2Deg, 360);
        }
        MoonEditor.Place(moon);
    }

    public override void OnInspectorGUI()
    {
        var c = (CylinderDesign)target;
        var moon = c.GetComponentInParent<Moon>();
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (DrawDefaultInspector() && moon)
            {
                MoonPreview.Invalidate(c);
                MoonEditor.Place(moon);
            }
            if (!moon) return;
            var port=c.GetComponentInChildren<HarborIsland>(true);
            if (GUILayout.Button(port ? "Edit harbor island" : "Add harbor island"))
            {
                port=HarborIslandEditor.Add(c);
                Selection.activeGameObject=port.gameObject;
                HarborIslandEditor.Frame(port,false);
            }
            if (!moon.cylinders.Exists(e => e.cylinder == c))
            {
                if (GUILayout.Button("Register with Moon"))
                {
                    Undo.RecordObject(moon, "Register cylinder");
                    moon.cylinders.Add(new HabitatOrbit { cylinder = c, phaseDegrees = 210 + 3 * moon.cylinders.Count });
                    MoonEditor.Place(moon);
                }
            }
            EditorGUILayout.HelpBox("Moon controls the root pose. Move changes orbital phase. Rotate sets inertial attitude. Spin follows surface gravity.", MessageType.Info);
            if (GUILayout.Button("Select Moon")) Selection.activeGameObject = moon.gameObject;
        }
    }
}

[InitializeOnLoad]
static class MoonPreview
{
    static Moon current;
    static Mesh globe;
    static Material surface, shell;
    static Texture2D albedo, heights;
    static readonly Dictionary<CylinderDesign, OrbitShell> shapes = new Dictionary<CylinderDesign, OrbitShell>();

    static readonly HashSet<CylinderDesign> submitted = new HashSet<CylinderDesign>();

    static MoonPreview()
    {
        SceneView.duringSceneGui += Draw;
        Undo.undoRedoPerformed += Clear;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.playModeStateChanged += _ => Clear();
        EditorApplication.hierarchyChanged += Clear;
        EditorApplication.projectChanged += Clear;
    }

    internal static OrbitShell ShapeFor(CylinderDesign c)
    {
        if (!shapes.TryGetValue(c, out var shape)) shapes[c] = shape = new OrbitShell(c);
        return shape;
    }

    internal static void Invalidate(CylinderDesign c)
    {
        if (shapes.TryGetValue(c, out var shape)) shape.Release();
        shapes.Remove(c);
    }

    internal static void Clear()
    {
        foreach (var shape in shapes.Values) shape.Release();
        shapes.Clear();
        submitted.Clear();
        foreach (var item in new Object[] { globe, surface, shell, albedo, heights })
            if (item) Object.DestroyImmediate(item);
        current = null;
        SceneView.RepaintAll();
    }

    static void Open(Moon moon, WorldBootstrap source)
    {
        Clear();
        current = moon;
        globe = MoonTerrain.FlightGlobe();
        surface = new Material(source.lunarSurfaceShader);
        shell = new Material(moon.orbitShellShader);
        albedo = LunarOrbitSky.LoadMap(source.lunarColor, 2048, 1024, TextureFormat.RGB24, false);
        heights = LunarOrbitSky.LoadMap(source.lunarElevation, 1440, 720, TextureFormat.R16, true);
        if (albedo) surface.SetTexture("_MainTex", albedo);
        if (heights) surface.SetTexture("_Elevation", heights);
        foreach (var item in new Object[] { globe, surface, shell, albedo, heights })
            if (item) item.hideFlags = HideFlags.HideAndDontSave;
    }

    static void Draw(SceneView view)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
        var moon = Object.FindObjectOfType<Moon>();
        if (!moon || moon.gameObject.scene != SceneManager.GetActiveScene()) return;
        var source = moon.GetComponent<WorldBootstrap>();
        if (!source || !source.lunarSurfaceShader || !moon.orbitShellShader) return;
        if (moon != current || !globe) Open(moon, source);
        var root = moon.transform;
        var sun = root.rotation * moon.directionToSunInertial.normalized;
        var centre = root.position;
        bool repaint = Event.current.type == EventType.Repaint;
        if (repaint)
        {
            var rotation = root.rotation * Quaternion.AngleAxis(-175 + (float)(moon.startSeconds * 360 / 2360591.5), Vector3.forward)
                * Quaternion.AngleAxis(90, Vector3.right);
            surface.SetVector("_SunDir", Quaternion.Inverse(rotation) * sun);
            surface.SetPass(0);
            Graphics.DrawMeshNow(globe, Matrix4x4.TRS(centre, rotation, Vector3.one * 1000));
            shell.SetVector("_SunDir", sun);
        }
        Pick(view.camera, moon.gameObject, centre, (float)LunarOrbitMath.MoonRadius);
        submitted.Clear();
        foreach (var e in moon.cylinders)
        {
            var c = e.cylinder;
            // A duplicated inspector slot is invalid for Play. Don't submit
            // the same preview twice while the author is correcting it.
            if (!c || !e.spawn || c.transform.parent != root || !submitted.Add(c)) continue;
            var pose = e.Evaluate(moon.startSeconds, e.DisplayRadius);
            Vector3 p = centre + root.rotation * pose.position;
            Quaternion q = root.rotation * pose.rotation;
            if (repaint)
            {
                ShapeFor(c).Draw(Matrix4x4.TRS(p,q,Vector3.one), shell);
            }
            Pick(view.camera, c.gameObject, p, c.OuterRadius, q * Vector3.forward * (c.length / 2));
            if (Selection.activeGameObject == moon.gameObject || Selection.activeGameObject == c.gameObject)
            {
                using (new Handles.DrawingScope(new Color(.28f,.81f,1,.85f)))
                {
                    Handles.DrawWireDisc(centre, root.rotation * e.Plane * Vector3.forward, (float)e.DisplayRadius);
                    Handles.Label(p, c.name + (moon.flightCylinder == c ? " • Flight" : ""));
                }
            }
        }
    }

    // Selection uses the projected axis capsule. Give nearer cylinders priority over the globe.
    static void Pick(Camera camera, GameObject go, Vector3 centre, float radius, Vector3 half = default)
    {
        int id = GUIUtility.GetControlID(FocusType.Passive);
        var ev = Event.current;
        if (ev.type == EventType.Layout)
        {
            if (camera.WorldToViewportPoint(centre).z <= 0) return;
            float d = half == Vector3.zero ? HandleUtility.DistanceToCircle(centre, radius) :
                HandleUtility.DistanceToLine(centre-half, centre+half) -
                Vector2.Distance(HandleUtility.WorldToGUIPoint(centre),
                    HandleUtility.WorldToGUIPoint(centre + camera.transform.right * radius));
            if (d <= 3) HandleUtility.AddControl(id, half == Vector3.zero ? 2 : 1);
        }
        if (ev.type == EventType.MouseDown && ev.button == 0 && !ev.alt &&
            GUIUtility.hotControl == 0 && HandleUtility.nearestControl == id)
        {
            Selection.activeGameObject = go;
            ev.Use();
        }
    }
}
