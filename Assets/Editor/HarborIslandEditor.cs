using UnityEditor;
using UnityEngine;

// Only the selected island owns a preview cache. No scene objects, colliders,
// prefab mutations or global shader changes are needed to inspect the town.
[CustomEditor(typeof(HarborIsland))]
public sealed class HarborIslandEditor : Editor
{
    HarborView.Model preview;
    WaterfrontModel district;
    bool wasHidden;
    string key;

    public static HarborIsland Add(CylinderDesign design)
    {
        var existing=design.GetComponentInChildren<HarborIsland>(true);
        if (existing) return existing;
        var go=new GameObject("Harbor Island");
        Undo.RegisterCreatedObjectUndo(go,"Add harbor island");
        Undo.SetTransformParent(go.transform,design.transform,"Parent harbor island");
        go.transform.localPosition=Vector3.zero;
        go.transform.localRotation=Quaternion.identity;
        var island=Undo.AddComponent<HarborIsland>(go);
        island.plan.angle=90f/design.landStripes;
        return island;
    }

    void OnEnable()
    {
        wasHidden=Tools.hidden;
        Tools.hidden=true;
        Undo.undoRedoPerformed+=Clear;
        AssemblyReloadEvents.beforeAssemblyReload+=Clear;
        EditorApplication.playModeStateChanged+=Mode;
    }

    void Mode(PlayModeStateChange state)=>Clear();
    void Clear()
    {
        district?.Release();
        district=null;
        preview?.Release();
        preview=null;
        SceneView.RepaintAll();
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed-=Clear;
        AssemblyReloadEvents.beforeAssemblyReload-=Clear;
        EditorApplication.playModeStateChanged-=Mode;
        Tools.hidden=wasHidden;
        Clear();
    }

    public override void OnInspectorGUI()
    {
        var island=(HarborIsland)target;
        using(new EditorGUI.DisabledScope(Application.isPlaying))
        {
            serializedObject.Update();
            var plan=serializedObject.FindProperty("plan");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("startAboveLanding"));
            EditorGUILayout.LabelField("Curved placement", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(plan.FindPropertyRelative("angle"),new GUIContent("Around cylinder (°)"));
            EditorGUILayout.PropertyField(plan.FindPropertyRelative("inset"),new GUIContent("From +Z dome (m)"));
            var mode=plan.FindPropertyRelative("waterfront");
            EditorGUILayout.PropertyField(mode,new GUIContent("Waterfront district"));
            if (mode.boolValue)
            {
                EditorGUILayout.PropertyField(plan.FindPropertyRelative("quayZ"),new GUIContent("Quay along (m)"));
                EditorGUILayout.Slider(plan.FindPropertyRelative("landingX"),-8,8,"Landing across");
                EditorGUILayout.Slider(plan.FindPropertyRelative("serviceSeconds"),0,547.116f,"Service start (s)");
                EditorGUILayout.PropertyField(plan.FindPropertyRelative("gardenEdits"),true);
                EditorGUILayout.PropertyField(plan.FindPropertyRelative("useT01"),new GUIContent("T01 instead of A-05"));
            }
            else
            {
                EditorGUILayout.Slider(plan.FindPropertyRelative("width"),280,340,"Width (m)");
                EditorGUILayout.Slider(plan.FindPropertyRelative("height"),1.8f,2.4f,"Terrace (m)");
                EditorGUILayout.LabelField("Town anchors in metres", EditorStyles.boldLabel);
                EditorGUILayout.Slider(plan.FindPropertyRelative("landingX"),-8,8,"Landing across");
                EditorGUILayout.Slider(plan.FindPropertyRelative("promenadeZ"),-60,-50,"Promenade along");
                EditorGUILayout.Slider(plan.FindPropertyRelative("streetZ"),-22,-14,"Main street along");
                EditorGUILayout.Slider(plan.FindPropertyRelative("bluffX"),-8,8,"Bluff across");
            }
            if (serializedObject.ApplyModifiedProperties()) Clear();
            if (island.Problem!=null) EditorGUILayout.HelpBox(island.Problem,MessageType.Warning);
            else
            {
                if (GUILayout.Button("Frame harbor")) Frame(island,false);
                if (GUILayout.Button(island.plan.waterfront?"Frame Glasshouse Interchange":"Look from bluff toward dome")) Frame(island,true);
                if (GUILayout.Button("Rebuild preview")) Clear();
            }
        }
    }

    public static void Frame(HarborIsland island,bool lookout)
    {
        if (!island || island.Problem!=null) return;
        var d=island.Design;
        var p=island.plan;
        var local=HarborIsland.Point(p,d.radius,d.length,lookout?p.bluffX:0,lookout?p.height+4.9f:0,lookout?68:0);
        if (p.waterfront) local=HarborIsland.Point(p,d.radius,d.length,p.ChartX(lookout?276:143),2,p.ChartZ(536));
        var point=d.transform.TransformPoint(local);
        var rotation=d.transform.rotation*HarborIsland.Facing(local);
        var view=SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
        view.orthographic=false;
        if (lookout && !p.waterfront)
        {
            var direction=Quaternion.LookRotation(d.transform.TransformPoint(Vector3.forward*(d.length/2))-point,
                rotation*Vector3.up);
            view.LookAtDirect(point+direction*Vector3.forward*10,direction,5);
        }
        else view.LookAtDirect(point,rotation*Quaternion.Euler(54,0,0),p.waterfront?65:175);
    }

    void OnSceneGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var island=(HarborIsland)target;
        if (!island || island.Problem!=null || !island.isActiveAndEnabled) return;
        var d=island.Design;
        var p=island.plan;
        if (Event.current.type==EventType.Repaint)
        {
            string next=JsonUtility.ToJson(p)+"/"+d.radius+"/"+d.length;
            if (p.waterfront)
            {
                if (district==null || key!=next)
                {
                    Clear();
                    key=next;
                    district=new WaterfrontModel(p,d.radius,d.length,true);
                }
                var eye=d.transform.InverseTransformPoint(SceneView.currentDrawingSceneView.camera.transform.position);
                district.Preview(d.transform.localToWorldMatrix,eye);
                if (serializedObject.FindProperty("plan").FindPropertyRelative("gardenEdits").isExpanded)
                    for(int i=0;i<district.gardens.Count;i++)
                    {
                        var pt=district.gardens[i];
                        if(Vector3.Distance(pt,eye)<160)
                            Handles.Label(d.transform.TransformPoint(pt+HarborIsland.Facing(pt)*Vector3.up),"Garden "+i);
                    }
                return;
            }
            if (preview==null || key!=next)
            {
                Clear();
                key=next;
                preview=new HarborView.Model(p,d.radius,d.length,true);
            }
            preview.surface.SetPass(0);
            foreach(var part in preview.parts)
                Graphics.DrawMeshNow(part.mesh,d.transform.localToWorldMatrix*part.pose);
        }
        if (p.waterfront) return;
        void Marker(float x,float z,string label)
        {
            var local=HarborIsland.Point(p,d.radius,d.length,x,Mathf.Max(1,p.Height(x,z))+1,z);
            Handles.Label(d.transform.TransformPoint(local),label);
        }
        Marker(p.landingX,-114,"Landing");
        Marker(0,p.promenadeZ,"Promenade");
        Marker(0,p.streetZ,"Market");
        Marker(p.bluffX,68,"Dome lookout");
    }
}
