using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Only attached below the generated flight cylinder. The observation camera
// never takes ownership of the drone, its listener, or the origin tracker.
public sealed class Waterfront : MonoBehaviour
{
    WaterfrontModel model;
    readonly List<MeshRenderer> cars=new List<MeshRenderer>();
    readonly HarborRail.Rider rider=new HarborRail.Rider();
    Camera observer,flight;
    HarborRail.Pose car;
    double clock;
    int station=2,view;
    bool parcel,delivered;
    public int Submitted {get;private set;}
    public int Renderers {get;private set;}
    public int Draws {get;private set;}
    public int Unique=>model.Unique;
    public string Stop=>car.Stop<0?"Next "+model.rail.Names[car.Next]:model.rail.Names[car.Stop];

    MeshRenderer Add(Mesh mesh,bool collision)
    {
        var go=new GameObject(mesh.name);
        go.transform.SetParent(transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=model.material;
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        if(collision) go.AddComponent<MeshCollider>().sharedMesh=mesh;
        return renderer;
    }

    public void Build(ONeillWorld world)
    {
        model=new WaterfrontModel(world.harbor,world.WaterRadius,world.length,false);
        clock=world.harbor.serviceSeconds;
        foreach(var mesh in model.vehicle) cars.Add(Add(mesh,false));
        foreach(var tile in model.tiles)
            if(tile.level==0) tile.renderer=Add(model.Get(tile),true);
        Move();
    }

    void Move()
    {
        car=model.rail.At(clock);
        rider.Tick(car);
        var pose=model.Car(car);
        foreach(var renderer in cars)
        {
            renderer.transform.localPosition=pose.GetColumn(3);
            renderer.transform.localRotation=pose.rotation;
        }
    }

    void LateUpdate()
    {
        if(model==null) return;
        clock+=Time.deltaTime;
        Move();
        if(!flight) flight=Camera.main;
        if(!flight) return;
        if(Input.GetKeyDown(KeyCode.F6))
        {
            if(!observer)
            {
                observer=new GameObject("Harbor observer").AddComponent<Camera>();
                observer.transform.SetParent(transform,false);
                observer.CopyFrom(flight);
                observer.depth=flight.depth+1;
                observer.clearFlags=CameraClearFlags.Skybox;
                observer.nearClipPlane=.08f;
                observer.fieldOfView=54;
            }
            else observer.enabled=!observer.enabled;
        }
        bool observing=observer && observer.enabled;
        if(observing) Observe(Input.GetKeyDown(KeyCode.F7),Input.GetKeyDown(KeyCode.F8),Input.GetKeyDown(KeyCode.B));
        var camera=observing?observer:flight;
        Vector3 eye=transform.InverseTransformPoint(camera.transform.position);
        Submitted=Draws=0;
        foreach(var tile in model.tiles)
        {
            bool show=tile.Visible(eye,false);
            // Keep collision in the drone's neighbourhood while observing a distant stop.
            bool solid=tile.level==1 && tile.Visible(transform.InverseTransformPoint(flight.transform.position),false);
            if(!tile.renderer && (show||solid)) tile.renderer=Add(model.Get(tile),tile.level==1);
            if(!tile.renderer) continue;
            tile.renderer.enabled=show;
            if(show) { Submitted+=tile.count; Draws++; }
        }
        foreach(var renderer in cars)
        {
            renderer.enabled=(renderer.transform.localPosition-eye).sqrMagnitude<360*360;
            if(renderer.enabled) { Submitted+=(int)renderer.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3; Draws++; }
        }
        Renderers=Draws;
        foreach(var batch in model.batches)
        {
            int n=batch.Cull(transform.localToWorldMatrix,eye);
            if(n==0) continue;
            if(SystemInfo.supportsInstancing)
                Graphics.DrawMeshInstanced(batch.mesh,0,model.material,batch.visible,n,null,
                    ShadowCastingMode.Off,false,0,camera,LightProbeUsage.Off);
            else for(int i=0;i<n;i++) Graphics.DrawMesh(batch.mesh,batch.visible[i],model.material,0,camera);
            Submitted+=n*(int)batch.mesh.GetIndexCount(0)/3;
            Draws+=SystemInfo.supportsInstancing?1:n;
        }
    }

    void Observe(bool platformKey,bool tourKey,bool act)
    {
        if(!rider.OnBoard)
        {
            if(platformKey) { station=(station+1)%model.rail.Names.Length; view=0; }
            if(tourKey) view=(view+1)%4;
        }
        var platform=model.Car(model.rail.Station(station));
        Vector3 at=platform.MultiplyPoint3x4(new Vector3(-4,1.8f,0));
        Vector3 look=platform.MultiplyPoint3x4(new Vector3(0,1.6f,1));
        if(view==0 && act)
        {
            float distance=Vector3.Distance(at,cars[0].transform.localPosition);
            if(rider.Act(car,distance) && !rider.OnBoard)
            {
                station=car.Stop;
                platform=model.Car(car);
                at=platform.MultiplyPoint3x4(new Vector3(-4,1.8f,0));
                look=platform.MultiplyPoint3x4(new Vector3(0,1.6f,1));
            }
        }
        if(rider.OnBoard)
        {
            var pose=model.Car(car);
            at=pose.MultiplyPoint3x4(new Vector3(0,4.65f,car.Direction*3));
            look=pose.MultiplyPoint3x4(new Vector3(0,3.2f,car.Direction*22));
        }
        else if(view==1)
        {
            at=model.Point(500,40,2.5f); look=model.Point(514,64,1.8f);
            if(!delivered && act) parcel=true;
        }
        else if(view==2)
        {
            at=model.Point(536,143,2.5f); look=model.Point(544,178,3.87f);
            if(parcel && act) { parcel=false; delivered=true; }
        }
        else if(view==3)
        {
            at=model.Point(185,182.3f,3.07f); look=model.Point(209,193,1.41f);
        }
        observer.transform.localPosition=at;
        observer.transform.localRotation=Quaternion.LookRotation(look-at,HarborIsland.Facing(at)*Vector3.up);
    }

#if UNITY_EDITOR
    // For HarborChecks.Binding on a disposable, generated world only.
    public bool CheckRide()
    {
        if(Application.isPlaying || !Application.isBatchMode || observer) return false;
        observer=new GameObject("Temporary observer").AddComponent<Camera>();
        observer.enabled=false;
        observer.transform.SetParent(transform,false);
        void Sample(double time,bool act)
        {
            clock=time;
            Move();
            Observe(false,false,act);
        }
        Sample(137,true);
        if(!rider.OnBoard || car.Stop!=2) return false;
        Vector3 first=observer.transform.localPosition;
        Sample(138,true);
        if(!rider.OnBoard) return false;
        Sample(180,true);
        if(!rider.OnBoard || car.Stop!=-1 || Vector3.Distance(first,observer.transform.localPosition)<100 ||
            Vector3.Distance(cars[0].transform.localPosition,observer.transform.localPosition)>6) return false;
        Sample(210,true);
        if(rider.OnBoard || station!=3 || car.Stop!=3) return false;
        var last=observer.transform.localPosition;
        Sample(250,false);
        return Vector3.Distance(last,observer.transform.localPosition)<.01f &&
            Vector3.Distance(last,cars[0].transform.localPosition)>50;
    }
#endif

    void OnGUI()
    {
        if(!observer || !observer.enabled) return;
        string place=rider.OnBoard?"Riding • B exits at next stop":view==0?model.rail.Names[station]+" • B boards during dwell":
            view==1?"West jetty • B collects parcel":view==2?"Lantern Quay • B delivers parcel":"Bathing Lawn";
        GUI.Box(new Rect(10,Screen.height-80,570,70),place+"   |   Tram • "+Stop+
            "\nF6 return to flight    F7 platforms    F8 dock / market / baths / platform"+
            (parcel?"\nCarrying parcel":delivered?"\nParcel delivered":""));
    }

    void OnDestroy()=>model?.Release();
}
