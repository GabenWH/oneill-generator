using System;
using System.Linq;
using UnityEngine;

// The shipped 50-wide FBX contains these pivots, but no imported clip.
// Reuse its meshes and the axes recorded for the earlier GearDeploy animation.
public sealed class HarborLandingGear
{
    readonly Transform[] hinges;
    readonly Quaternion[] folded;
    readonly Vector3[] axes;
    readonly float[] travel = new float[3];
    readonly (Transform mesh, Vector3[] corners)[][] samples;
    readonly Transform craft;
    public float RestFloor { get; private set; }
    public float ContactSpread { get; private set; }

    public static HarborLandingGear Bind(Transform craft)
    {
        var all = craft.GetComponentsInChildren<Transform>(true);
        var hinges = new[] { "LandingGearHinge_Left", "LandingGearHinge_Right", "SculptedArm_Tail" }
            .Select(name => all.FirstOrDefault(t => t.name == name || t.name.StartsWith(name + ".", StringComparison.Ordinal))).ToArray();
        if (hinges.Any(t => !t || t.childCount == 0)) return null;
        var gear = new HarborLandingGear(craft, hinges);
        if (gear.Fit()) return gear;
        gear.Pose(0f);
        return null;
    }

    HarborLandingGear(Transform craft, Transform[] hinges)
    {
        this.craft = craft;
        this.hinges = hinges;
        folded = hinges.Select(t => t.localRotation).ToArray();
        samples = hinges.Select(t => t.GetComponentsInChildren<MeshFilter>()
            .Where(m => m.sharedMesh && m.sharedMesh.isReadable)
            .Select(m => (m.transform, m.sharedMesh.vertices)).ToArray()).ToArray();
        // Recover FBX handedness from the named pivots instead of assuming an importer axis preset.
        Vector3 x = craft.InverseTransformDirection(hinges[1].position - hinges[0].position);
        x.y = 0; x.Normalize();
        Vector3 y = craft.InverseTransformDirection((hinges[0].position + hinges[1].position) * .5f - hinges[2].position);
        y.y = 0; y = Vector3.ProjectOnPlane(y, x).normalized;
        float handedness = Mathf.Sign(Vector3.Dot(Vector3.Cross(x, y), Vector3.up));
        Vector3[] basis = { x - .45f * y, x + .45f * y, x };
        axes = basis.Select((v, i) => Quaternion.Inverse(hinges[i].rotation) *
            craft.TransformDirection(v.normalized * -handedness)).ToArray();
    }

    void Set(int i, float angle) =>
        hinges[i].localRotation = folded[i] * Quaternion.AngleAxis(angle, axes[i]);

    float Floor(int i)
    {
        float floor = float.PositiveInfinity;
        foreach (var part in samples[i])
        {
            Matrix4x4 toCraft = craft.worldToLocalMatrix * part.mesh.localToWorldMatrix;
            foreach (Vector3 v in part.corners)
                floor = Mathf.Min(floor, toCraft.MultiplyPoint3x4(v).y);
        }
        return floor;
    }

    bool Fit()
    {
        if (samples.Any(meshes => meshes.Length == 0)) return false;
        Set(0, 55f);
        Set(1, 55f);
        RestFloor = (Floor(0) + Floor(1)) * .5f;
        for (int i = 0; i < 3; i++)
        {
            Set(i, 0);
            if (Floor(i) < RestFloor + .01f) return false;
            Set(i, 85);
            if (Floor(i) > RestFloor) return false;
            float low = 0f, high = 85f;
            for (int j = 0; j < 17; j++)
            {
                float middle = (low + high) * .5f;
                Set(i, middle);
                if (Floor(i) > RestFloor) low = middle;
                else high = middle;
            }
            travel[i] = (low + high) * .5f;
            Set(i, travel[i]);
        }
        ContactSpread = Mathf.Max(Floor(0), Mathf.Max(Floor(1), Floor(2))) -
            Mathf.Min(Floor(0), Mathf.Min(Floor(1), Floor(2)));
        return ContactSpread < .03f;
    }

    public void Pose(float deployed)
    {
        for (int i = 0; i < 3; i++) Set(i, travel[i] * deployed);
    }
}
