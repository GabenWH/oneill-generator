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
    public CharacterController Walker { get; private set; }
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
        float x = p.landingX + 10f;
        float ground = p.Height(x, ChartZ);
        Vector3 pt(float across, float elevation, float along) => world.transform.TransformPoint(
            HarborIsland.Point(p, world.WaterRadius, world.length, across, elevation, along));
        Vector3 point = pt(x, ground + PadRaise, ChartZ);
        Vector3 up = InteriorUp(point);
        Quaternion orientation = Quaternion.LookRotation(world.transform.forward, up);
        Physics.SyncTransforms();
        // All four corners must be dry, flat, and on the existing Harbor terrain, not a pier.
        foreach (int sx in new[] {-1, 1})
        foreach (int sz in new[] {-1, 1})
        {
            float u = x + sx * PadSize / 2f, v = ChartZ + sz * PadSize / 2f;
            if (p.Height(u, v) < 1f ||
                !Physics.Raycast(pt(u, ground + .4f, v), -up, out var hit, .65f) ||
                !hit.collider.GetComponentInParent<HarborView>()) return false;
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
        Vector3 feet = point - orientation * Vector3.right * 5f + up * .06f;
        person.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(orientation * Vector3.right, up));
        Walker = person.AddComponent<CharacterController>();
        Walker.height = 1.8f; Walker.radius = .29f;
        Walker.center = Vector3.up * .9f;
        Walker.stepOffset = .23f; Walker.minMoveDistance = 0;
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

    bool CanBoard()
    {
        Vector3 delta = Drone.position - Walker.transform.position;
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
        if (Cursor.lockState != CursorLockMode.Locked) return;

        Transform person = Walker.transform;
        Vector3 up = InteriorUp(person.position);
        Vector3 forward = Vector3.ProjectOnPlane(person.forward, up).normalized;
        forward = Quaternion.AngleAxis(2f * Input.GetAxis("Mouse X"), up) * forward;
        person.rotation = Quaternion.LookRotation(forward, up);
        pitch = Mathf.Clamp(pitch - 2f * Input.GetAxis("Mouse Y"), -80, 80);
        ActiveCamera.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        Vector3 walk = Vector3.ClampMagnitude(person.right * Input.GetAxisRaw("Horizontal") +
            person.forward * Input.GetAxisRaw("Vertical"), 1);
        float frame = Mathf.Min(.05f, Time.deltaTime);
        Vector3 step = 3.4f * frame * walk;
        // No swimming in v1; stop at the waterline, not an invisible boundary beside the pad.
        Vector3 next = world.transform.InverseTransformPoint(person.position + step);
        float angle = Mathf.Atan2(next.y, next.x);
        float across = Mathf.DeltaAngle(world.harbor.angle, angle * Mathf.Rad2Deg) * Mathf.Deg2Rad * world.WaterRadius;
        float along = next.z - world.HarborZ;
        if (world.harbor.Height(across, along) < .15f) step = Vector3.zero;
        Walker.Move(step - up * (3f * frame));
        if (CanBoard() && Input.GetKeyDown(KeyCode.F))
        {
            Walker.enabled = false;
            ActiveCamera.transform.SetParent(Drone.transform, false);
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
        string prompt = Phase == Mode.Walking ?
            (CanBoard() ? "F: board drone" : "WASD: walk to the drone") :
            Phase == Mode.Seated ? "Space: start and lift off" : null;
        if (prompt != null) GUI.Box(new Rect((Screen.width - 240f) * .5f, Screen.height - 68f, 240f, 29f), prompt);
    }
}
