using System;
using UnityEngine;
using GraceLunarOrbit;

// Saved authoring data. Runtime systems are never attached to a preview.
[DisallowMultipleComponent]
public sealed class CylinderDesign : MonoBehaviour
{
    [Min(1)] public float radius = 4000, length = 32000;
    [Range(1, 32)] public int landStripes = 3;
    [Min(0)] public float terrainAmplitude = 250;
    [Min(1)] public float terrainDepth = 300;
    [Min(.01f)] public float glassThickness = 20;
    [Min(.01f)] public float surfaceGravity = 9.81f;
    public EndCapSettings endCaps = new EndCapSettings();
    [Tooltip("Static mesh prefab with its rim at the origin and outward axis +Z. Include attachments as children.")]
    public GameObject endCapPrefab;
    [Min(.01f)] public float capReferenceRadius = 4000;

    public float OuterRadius => radius + Mathf.Max(terrainDepth, terrainAmplitude + glassThickness);

    public void Configure(ONeillWorld world)
    {
        var island=GetComponentInChildren<HarborIsland>();
        world.harbor=island && island.isActiveAndEnabled && island.Problem==null ? island.plan : null;
        world.radius = radius;
        world.length = length;
        world.terrainAmplitude = terrainAmplitude;
        world.terrainDepth = terrainDepth;
        world.glassThickness = glassThickness;
        world.surfaceGravity = surfaceGravity;
    }

    public Matrix4x4 CapPose(int sign) => Matrix4x4.TRS(Vector3.forward * (sign * length / 2),
        sign > 0 ? Quaternion.identity : Quaternion.AngleAxis(180, Vector3.up),
        Vector3.one * (radius / capReferenceRadius));

    // Never instantiate arbitrary prefab behaviours. Use identical transforms
    // for static mesh rendering and for the swept clearance envelope.
    public void VisitCaps(Action<MeshFilter, MeshRenderer, Matrix4x4> visit)
    {
        if (!endCapPrefab) return;
        var root = endCapPrefab.transform;
        foreach (var filter in endCapPrefab.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
            bool visible = true;
            for (var t = filter.transform; t != root; t = t.parent) visible &= t.gameObject.activeSelf;
            if (!visible) continue;
            var child = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int side = -1; side <= 1; side += 2)
                visit(filter, renderer, CapPose(side) * child);
        }
    }

    public double Extent(double normalDot)
    {
        float halfLength = length / 2 + (endCapPrefab ? 0 : endCaps.AxialEnvelope(radius));
        double result = LunarOrbitMath.SweptExtent(OuterRadius, halfLength, normalDot);
        VisitCaps((filter, renderer, matrix) =>
        {
            var b = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; ++i)
            {
                var point = matrix.MultiplyPoint3x4(new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z));
                double r = Math.Sqrt(point.x * point.x + point.y * point.y);
                result = Math.Max(result, LunarOrbitMath.SweptExtent(r, Math.Abs(point.z), normalDot));
            }
        });
        return result;
    }
}
