using UnityEngine;

public class ONeillWorld : MonoBehaviour
{
    [Header("Cylinder")]
    public float radius = 4000f;
    public float length = 32000f;

    [Header("Surface")]
    [Min(0f)] public float terrainAmplitude = 250f;
    [Min(1f)] public float terrainDepth = 300f;
    [Min(.01f)] public float glassThickness = 20f;
    public float seaLevel;

    [System.NonSerialized] public HarborPlan harbor;
    public float HarborZ => length*.5f-harbor.inset;
    public float HarborX(float angle) => Mathf.DeltaAngle(harbor.angle,angle*Mathf.Rad2Deg)*Mathf.Deg2Rad*WaterRadius;

    public float WaterRadius => radius - seaLevel;
    public float OuterRadius => radius + Mathf.Max(terrainDepth, terrainAmplitude + glassThickness);

    public float SampleTerrainHeight(float angle, float z)
    {
        // Sampling on a circle makes noise periodic at the cylinder's angular seam.
        float x = Mathf.Cos(angle) * 3f + 100f;
        float y = Mathf.Sin(angle) * 3f + 100f;
        float noise = Mathf.PerlinNoise(x, y + z * .0005f);
        float natural=(noise * 2f - 1f) * terrainAmplitude;
        if (harbor==null) return natural;
        // Lower the coarse mesh under the fine colliding island. Include
        // a grid-cell margin so high neighbouring samples cannot cut through.
        float edge=Mathf.Max(Mathf.Abs(HarborX(angle))-harbor.width*.5f-135,
            Mathf.Abs(z-HarborZ)-330);
        if (harbor.waterfront)
            edge=Mathf.Max(Mathf.Abs(HarborX(angle)-harbor.ChartX(310))-445,
                Mathf.Abs(z-HarborZ-harbor.ChartZ(540))-970);
        return Mathf.Lerp(seaLevel-11,natural,Mathf.SmoothStep(0,1,edge/160));

    }

    [Header("Artificial Gravity")]
    [Tooltip("Surface gravity in m/s².")]
    public float surfaceGravity = 9.81f;

    [Header("Rotation")]
    public bool simulateCoriolis = true;

    public float AngularVelocity
    {
        get { return Mathf.Sqrt(surfaceGravity / radius); }
    }

    public float RPM
    {
        get { return AngularVelocity * 60f / (2f * Mathf.PI); }
    }

    public Vector3 GetCentrifugalAcceleration(Vector3 position)
    {
        Vector3 r = position - transform.position;

        // Cylinder axis is Z. Axial displacement contributes
        // nothing to centrifugal acceleration.
        r = Vector3.ProjectOnPlane(r, Vector3.forward);

        Vector3 omega = Vector3.forward * AngularVelocity;

        return -Vector3.Cross(
            omega,
            Vector3.Cross(omega, r)
        );
    }

    public Vector3 GetRotatingFrameAcceleration(
        Vector3 position,
        Vector3 velocity)
    {
        Vector3 centrifugal =
            GetCentrifugalAcceleration(position);

        if (!simulateCoriolis)
            return centrifugal;

        Vector3 omega =
            Vector3.forward * AngularVelocity;

        Vector3 coriolis =
            -2f * Vector3.Cross(omega, velocity);

        return centrifugal + coriolis;
    }

    public float GravityAtRadius(float r)
    {
        return AngularVelocity * AngularVelocity * r;
    }

    public float GravityFraction(Vector3 position)
    {
        Vector3 r = position - transform.position;
        r = Vector3.ProjectOnPlane(r, Vector3.forward);

        return GravityAtRadius(r.magnitude) / surfaceGravity;
    }

    private void Start()
    {
        Debug.Log(
            $"O'Neill Cylinder: Radius {radius:N0} m | " +
            $"Length {length:N0} m | " +
            $"Rotation {RPM:F3} RPM | " +
            $"Period {(60f / RPM):F1} seconds"
        );
    }
}
