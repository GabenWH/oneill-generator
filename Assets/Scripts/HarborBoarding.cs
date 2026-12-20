using UnityEngine;

// Owns the walk/board/start transition only; DroneController still owns flight.
public sealed class HarborBoarding : MonoBehaviour
{
    public enum Mode { Walking, Seated, Flying }
    public Mode Phase { get; private set; }
    public Rigidbody Drone { get; private set; }
    public DroneController Flight { get; private set; }
    public CylinderGravity Gravity { get; private set; }
    public DroneRig Rig { get; private set; }
    public Camera ActiveCamera { get; private set; }
    public Transform Walker { get; private set; }
    public FloatingOrigin Origin { get; private set; }
    public bool GearBound => gear != null;
    public bool GearRetracted => gear != null && gearPose == 0f;
    public float GearContactSpread => gear?.ContactSpread ?? float.PositiveInfinity;

    ONeillWorld world;
    Transform pad;
    Vector3 flightCameraPosition;
    Quaternion flightCameraRotation;
    float fanPower;
    float pitch;
    float gearPose = 1f;
    HarborLandingGear gear;
    bool startReleased;
    Waterfront town;
    readonly RaycastHit[] hits=new RaycastHit[32];
    const float Radius=.29f, Height=1.8f;
    public Transform Pad=>pad;
    public bool Riding=>town && town.Riding;
    const float PadSize = 12f, ChartZ = -73f, PadRaise = .08f;
    const float BoardRange = 3.4f;

    public bool Park(ONeillWorld habitat, GameObject drone, Camera cam, FloatingOrigin floating)
    {
        world = habitat;
        Drone = drone.GetComponent<Rigidbody>();
        Flight = drone.GetComponent<DroneController>();
        Gravity = drone.GetComponent<CylinderGravity>();
        Rig = drone.GetComponent<DroneRig>();
        ActiveCamera = cam;
        Origin = floating;
        var hull = drone.GetComponent<BoxCollider>();
        if (!Drone || !Flight || !Gravity || !hull) return false;
        var p = world.harbor;
        town=world.GetComponentInChildren<Waterfront>();
        if(p.waterfront && !town) return false;
        float x=p.waterfront?p.ChartX(112):p.landingX+10;
        float z=p.waterfront?p.ChartZ(522):ChartZ;
        // The Quay square has overlapping stone and path layers at 0.352–0.511 m.
        float top=p.waterfront ? .56f : p.Height(x,z)+PadRaise;
        Vector3 pt(float across,float along) => world.transform.TransformPoint(
            HarborIsland.Point(p,world.WaterRadius,world.length,across,top,along));
        Vector3 point=pt(x,z);
        Vector3 up=InteriorUp(point);
        Quaternion orientation=Quaternion.LookRotation(world.transform.forward,up);
        Physics.SyncTransforms();
        // Check the actual collider, including the centre and all four edges.
        for(int i=-6;i<=6;i++)
        for(int j=-6;j<=6;j++)
        {
            var probe=pt(x+i,z+j);
            if(!Support(probe,out var floorPoint) || Vector3.Dot(floorPoint-point,up)>.005f)
            {
                Debug.LogWarning($"Harbor pad support failed at {i},{j} near {probe}",this);
                return false;
            }
        }

        Flight.enabled = false;
        Gravity.enabled = false;
        Drone.isKinematic = true;
        if (Rig) { fanPower = Rig.fanPower; Rig.fanPower = 0f; }

        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "Harbor Landing Pad";
        pad = block.transform;
        pad.SetParent(world.transform, true);
        pad.SetPositionAndRotation(point - up * .5f, orientation);
        pad.localScale = new Vector3(PadSize, 1f, PadSize);
        var padColor = new MaterialPropertyBlock();
        padColor.SetColor("_Color", new Color(.45f, .47f, .46f));
        block.GetComponent<Renderer>().SetPropertyBlock(padColor);
        drone.transform.SetPositionAndRotation(point, orientation);
        gear = HarborLandingGear.Bind(drone.transform);
        if (gear == null) Debug.LogWarning("Harbor gear did not bind: expected three readable Drone50Updated gear meshes. Parking on hull clearance.", drone);
        float floor = Mathf.Min(hull.center.y - hull.size.y * .5f, gear?.RestFloor ?? 0f);
        drone.transform.position = point + up * (.012f - floor);

        var person = new GameObject("Harbor Player");
        Vector3 feet = point - orientation * Vector3.right * 5f + up * .015f;
        person.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(orientation * Vector3.right, up));
        Walker = person.transform;
        flightCameraPosition = cam.transform.localPosition;
        flightCameraRotation = cam.transform.localRotation;
        cam.transform.SetParent(person.transform, false);
        cam.transform.localPosition = Vector3.up * 1.64f;
        cam.transform.localRotation = Quaternion.identity;
        Origin.player = person.transform;
        Physics.SyncTransforms();
        return true;
    }

    Vector3 InteriorUp(Vector3 at)
    {
        Vector3 delta = world.transform.InverseTransformPoint(at);
        return world.transform.TransformDirection(new Vector3(-delta.x, -delta.y, 0).normalized);
    }

    bool Support(Vector3 feet,out Vector3 surface)
    {
        Vector3 up=InteriorUp(feet);
        int n=Physics.RaycastNonAlloc(feet+up*.30f,-up,hits,.63f,Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        float best=float.PositiveInfinity;
        surface=default;
        for(int i=0;i<n;i++)
        {
            var hit=hits[i];
            if(hit.distance>=best || (hit.transform!=pad && !hit.collider.GetComponentInParent<HarborView>())) continue;
            Vector3 v=world.transform.InverseTransformPoint(hit.point);
            float dry=world.WaterRadius-new Vector2(v.x,v.y).magnitude;
            if(!HarborStride.Support(dry,Vector3.Dot(hit.point-feet,up),Vector3.Dot(hit.normal,up))) continue;
            best=hit.distance;
            surface=hit.point;
        }
        return best<float.PositiveInfinity;
    }

    // Explicit radial capsule endpoints avoid any dependency on world-Y controller
    // grounding. Raise the lower end by one legal step during the forward sweep.
    bool Travel(Vector3 step)
    {
        var feet=Walker.position;
        Vector3 up=InteriorUp(feet);
        float distance=step.magnitude;
        if(distance<.0001f) return false;
        var dir=step/distance;
        Vector3 bottom=feet+up*(Radius+.26f),top=feet+up*(Height-Radius);
        if(Physics.CapsuleCast(bottom,top,Radius,dir,out var obstacle,distance+.015f,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
        {
            distance=Mathf.Min(distance,obstacle.distance-.015f);
            if(distance<.0001f) return false;
        }
        return Stand(feet+dir*distance);
    }

    bool Stand(Vector3 at)
    {
        if(!Support(at,out var ground)) return false;
        var up=InteriorUp(ground);
        var feet=ground+up*.015f;
        if(Physics.CheckCapsule(feet+up*(Radius+.26f),feet+up*(Height-Radius),Radius,
            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
        Walker.position=feet;
        return true;
    }

    public bool Advance(bool w,bool a,bool s,bool d,float frame)
    {
        if(Phase!=Mode.Walking || Riding) return false;
        var up=InteriorUp(Walker.position);
        System.Numerics.Vector3 V(Vector3 v)=>new System.Numerics.Vector3(v.x,v.y,v.z);
        var step=HarborStride.Step(V(up),V(Walker.forward),w,a,s,d,Mathf.Min(.05f,frame));
        var v=new Vector3(step.X,step.Y,step.Z);
        if(Travel(v)) return true;
        if((w!=s) && (a!=d))
            return Travel(Vector3.Project(v,Walker.forward)) || Travel(Vector3.Project(v,Walker.right));
        return false;
    }

    bool CanBoard()
    {
        Vector3 delta = Drone.position - Walker.position;
        if (delta.sqrMagnitude > BoardRange * BoardRange) return false;
        Vector3 eye = ActiveCamera.transform.position;
        delta = Drone.position - eye;
        return !Physics.Raycast(eye, delta.normalized, out var hit, delta.magnitude, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) || hit.rigidbody == Drone;
    }

    void Walk()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (Cursor.lockState != CursorLockMode.Locked && !Riding) return;

        if(world.harbor.waterfront && !town) town=world.GetComponentInChildren<Waterfront>();
        bool act=Input.GetKeyDown(KeyCode.B);
        if(town && town.Visit(Walker,ActiveCamera.transform,Stand,act))
        {
            pitch=0;
            return;
        }
        if(Input.GetKeyDown(KeyCode.Home))
        {
            if(Stand(pad.position+pad.up*.5f-pad.right*5))
                Walker.rotation=Quaternion.LookRotation(pad.right,pad.up);
            pitch=0;
        }
        Transform person = Walker;
        Vector3 up = InteriorUp(person.position);
        Vector3 forward = Vector3.ProjectOnPlane(person.forward, up).normalized;
        forward = Quaternion.AngleAxis(2f * Input.GetAxis("Mouse X"), up) * forward;
        person.rotation = Quaternion.LookRotation(forward, up);
        pitch = Mathf.Clamp(pitch - 2f * Input.GetAxis("Mouse Y"), -80, 80);
        ActiveCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        Advance(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow),
            Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow),
            Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow),
            Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow),Time.deltaTime);
        if (CanBoard() && Input.GetKeyDown(KeyCode.F))
        {
            ActiveCamera.transform.SetParent(Drone.transform, false);
            Walker.gameObject.SetActive(false);
            ActiveCamera.transform.localPosition = flightCameraPosition;
            ActiveCamera.transform.localRotation = flightCameraRotation;
            Origin.player = Drone.transform;
            Phase = Mode.Seated;
        }
    }

    void Update()
    {
        if (Phase == Mode.Walking) { Walk(); return; }
        if (Phase == Mode.Seated)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (!Input.GetKey(KeyCode.Space)) startReleased = true;
            if (!startReleased || Cursor.lockState != CursorLockMode.Locked || !Input.GetKeyDown(KeyCode.Space)) return;
            Drone.isKinematic = false;
            Gravity.enabled = true;
            Flight.enabled = true;
            if (Rig) Rig.fanPower = fanPower;
            Phase = Mode.Flying;
        }
        // Reference pad in its floating-origin scene, not a stale world coordinate.
        if (gear != null && gearPose > 0 && (gearPose < 1f ||
            Vector3.Dot(Drone.position - pad.position, pad.up) > 3.5f))
        {
            gearPose = Mathf.MoveTowards(gearPose, 0f, Time.deltaTime);
            gear.Pose(Mathf.SmoothStep(0f, 1f, gearPose));
        }
    }

    void OnGUI()
    {
        if(Riding) return;
        string prompt = Phase == Mode.Walking ?
            (CanBoard() ? "F: board drone" : "WASD: walk to the drone") :
            Phase == Mode.Seated ? "Space: start and lift off" : null;
        if (prompt != null) GUI.Box(new Rect((Screen.width - 240f) * .5f, Screen.height - 68f, 240f, 29f), prompt);
    }
}
