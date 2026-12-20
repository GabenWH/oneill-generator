using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The walker carries the same camera and floating-origin ownership on the tram.
[DefaultExecutionOrder(-50)]
public sealed class Waterfront : MonoBehaviour
{
    WaterfrontModel model;
    readonly List<MeshRenderer> cars=new List<MeshRenderer>();
    readonly HarborRail.Rider rider=new HarborRail.Rider();
    Camera flight;
    public bool Riding=>rider.OnBoard;
    string hint;
    int hintFrame;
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

    void Update()
    {
        if(model==null) return;
        clock+=Time.deltaTime;
        Move();
    }

    void LateUpdate()
    {
        if(model==null) return;
        if(!flight) flight=Camera.main;
        if(!flight) return;
        var camera=flight;
        Vector3 eye=transform.InverseTransformPoint(camera.transform.position);
        Submitted=Draws=0;
        foreach(var tile in model.tiles)
        {
            bool show=tile.Visible(eye,false);
            if(!tile.renderer && show) tile.renderer=Add(model.Get(tile),tile.level==1);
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

    Vector3 Platform(int index)=>model.Car(model.rail.Station(index)).MultiplyPoint3x4(new Vector3(-4,0,0));

    bool Ride(Transform person,Transform lens,System.Func<Vector3,bool> stand,bool act)
    {
        var pose=model.Car(car);
        if(act && car.Stop>=0)
        {
            if(Riding)
            {
                if(rider.CanLeave(car) && stand(transform.TransformPoint(Platform(car.Stop))))
                {
                    rider.Act(car,0);
                    station=car.Stop;
                    person.rotation=transform.rotation*pose.rotation*Quaternion.Euler(0,90,0);
                    lens.localPosition=Vector3.up*1.64f;
                    lens.localRotation=Quaternion.identity;
                    return true;
                }
            }
            else rider.Act(car,Vector3.Distance(person.position,transform.TransformPoint(pose.GetColumn(3))));
        }
        if(!Riding) return false;
        var feet=pose.MultiplyPoint3x4(new Vector3(0,0,car.Direction*3));
        person.SetPositionAndRotation(transform.TransformPoint(feet),
            transform.rotation*pose.rotation*Quaternion.Euler(0,car.Direction>0?0:180,0));
        lens.localPosition=Vector3.up*4.65f;
        lens.localRotation=Quaternion.Euler(4,0,0);
        return true;
    }

    // Only HarborBoarding calls this, and only while the drone is parked.
    public bool Visit(Transform person,Transform lens,System.Func<Vector3,bool> stand,bool act)
    {
        hintFrame=Time.frameCount;
        hint="F6 Glasshouse    F7 next platform    F8 dock / market    Home drone";
        if(Ride(person,lens,stand,act))
        {
            hint=Riding?(rider.CanLeave(car)?"B to step onto platform":"Riding Harbor Local"):"Back on foot";
            return true;
        }
        var near=transform.InverseTransformPoint(person.position);
        var dock=model.Point(500,40,.585f);
        var market=model.Point(536,143,.494f);
        if(Vector3.Distance(near,cars[0].transform.localPosition)<8 && car.Stop>=0)
            hint="B to board Harbor Local";
        else if(!parcel && !delivered && Vector3.Distance(near,dock)<6)
        {
            hint="B to collect the dock parcel";
            if(act) parcel=true;
        }
        else if(parcel && Vector3.Distance(near,market)<6)
        {
            hint="B to deliver at Lantern Quay";
            if(act) { parcel=false; delivered=true; }
        }
        Vector3 dest,look;
        if(Input.GetKeyDown(KeyCode.F6)||Input.GetKeyDown(KeyCode.F7))
        {
            station=Input.GetKeyDown(KeyCode.F6)?2:(station+1)%model.rail.Names.Length;
            dest=Platform(station);
            look=model.Car(model.rail.Station(station)).GetColumn(3);
        }
        else if(Input.GetKeyDown(KeyCode.F8))
        {
            view=1-view;
            dest=view==1?dock:market;
            look=view==1?model.Point(514,64,.47f):model.Point(544,178,.47f);
        }
        else return false;
        if(stand(transform.TransformPoint(dest)))
        {
            person.rotation=transform.rotation*Quaternion.LookRotation(look-dest,HarborIsland.Facing(dest)*Vector3.up);
            lens.localRotation=Quaternion.identity;
        }
        else hint="No safe ground at destination";
        return true;
    }

#if UNITY_EDITOR
    public bool CheckRide()
    {
        if(Application.isPlaying || !Application.isBatchMode) return false;
        var person=new GameObject("Test passenger").transform;
        person.SetParent(transform,false);
        person.localPosition=Platform(2);
        var lens=new GameObject("Camera mount").transform;
        lens.SetParent(person,false);
        bool Stand(Vector3 p) { person.position=p; return true; }
        void Sample(double time,bool act)
        {
            clock=time;
            Move();
            Ride(person,lens,Stand,act);
        }
        Sample(137,true);
        if(!Riding || car.Stop!=2) return false;
        Vector3 first=lens.position;
        Sample(138,true);
        if(!Riding) return false;
        Sample(180,true);
        if(!Riding || car.Stop!=-1 || Vector3.Distance(first,lens.position)<100 ||
            Vector3.Distance(cars[0].transform.position,lens.position)>6) return false;
        Sample(210,true);
        if(Riding || station!=3 || car.Stop!=3) return false;
        var last=lens.position;
        Sample(250,false);
        return Vector3.Distance(last,lens.position)<.01f && Vector3.Distance(last,cars[0].transform.position)>50;
    }
#endif

    void OnGUI()
    {
        if(hintFrame!=Time.frameCount || hint==null) return;
        GUI.Box(new Rect(10,10,580,55),hint+"\nTram • "+Stop+
            (parcel?"   Carrying parcel":delivered?"   Parcel delivered":""));
    }

    void OnDestroy()=>model?.Release();
}
