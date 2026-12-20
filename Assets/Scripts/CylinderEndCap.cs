using System;
using UnityEngine;
using UnityEngine.Rendering;

[Serializable]
public sealed class EndCapSettings
{
    [Tooltip("Outward rise as a fraction of shell radius, per end.")]
    [Range(.05f, .5f)] public float riseFraction = .2f;
    [Range(16, 128)] public int radialResolution = 48;
    [Tooltip("Optional per-cylinder material overrides. Shared assets are never modified.")]
    public Material white;
    public Material graphite;

    // Pre-generation clearance for placement tools. In the allowed range
    // the highest frame vertex is on one of the two white hub rings.
    public float AxialEnvelope(float radius)
    {
        float rise = radius * Mathf.Clamp(riseFraction, .05f, .5f);
        float scale = radius / 4000f;
        return Mathf.Max(rise, Mathf.Max(
            rise * Mathf.Sqrt(1f - (518f/4000f)*(518f/4000f)) + 48f * scale,
            rise * Mathf.Sqrt(1f - (429f/4000f)*(429f/4000f)) + 38f * scale));
    }
}

[SelectionBase]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class CylinderEndCap : MonoBehaviour
{
    Mesh generatedMesh, collisionMesh;

    /// <summary>Furthest generated vertex beyond the shell end in local metres.</summary>
    public float AxialExtent { get; private set; }

    public void Generate(float radius, int radialRes, int resolution, float depth, bool facesPositiveZ,
        int bands = 6, EndCapSettings settings = null, CylinderChunkManager shell = null)
    {
        var renderer = GetComponent<MeshRenderer>();
        Material glazing = renderer.sharedMaterial;
        var frame = new EndCapGeometry(radius, depth, Mathf.Max(2, radialRes), resolution, bands, facesPositiveZ);
        if (shell != null)
        {
            float step = Mathf.PI * 2f / resolution;
            float z = transform.localPosition.z;
            for (int i = 0; i < resolution; i++)
                if (shell.IsLand(i / shell.angularResolution))
                    frame.JoinLand(i, shell.world.SampleTerrainHeight(i * step, z),
                        shell.world.SampleTerrainHeight(((i + 1) % resolution) * step, z));
        }
        ReleaseMeshes();
        foreach (var p in frame.vertices)
            AxialExtent = Mathf.Max(AxialExtent, facesPositiveZ ? -p.z : p.z);
        generatedMesh = NewMesh("CylinderEndCap", frame.vertices.Count);
        generatedMesh.SetVertices(frame.vertices);
        generatedMesh.subMeshCount = 3;
        generatedMesh.SetTriangles(frame.glass, 0);
        generatedMesh.SetTriangles(frame.white, 1);
        generatedMesh.SetTriangles(frame.graphite, 2);
        generatedMesh.RecalculateNormals();
        generatedMesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = generatedMesh;
        renderer.sharedMaterials = new[]
        {
            glazing,
            settings?.white != null ? settings.white : Resources.Load<Material>("EndCapWhite"),
            settings?.graphite != null ? settings.graphite : Resources.Load<Material>("EndCapGraphite")
        };

        // Preserve the original single inward collision surface. Frame trim
        // is visual only and does not snag the drone or duplicate contacts.
        collisionMesh = NewMesh("EndCap collision", frame.paneVertices);
        collisionMesh.SetVertices(frame.vertices, 0, frame.paneVertices);
        collisionMesh.SetTriangles(frame.glass, 0, frame.paneIndices, 0);
        var collider = GetComponent<MeshCollider>();
        if (collider == null) collider = gameObject.AddComponent<MeshCollider>();
        collider.sharedMesh = collisionMesh;
    }

    static Mesh NewMesh(string label, int count) => new Mesh
    {
        name = label,
        indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16
    };

    void ReleaseMeshes()
    {
        if (generatedMesh == null && collisionMesh == null) return;
        var collider = GetComponent<MeshCollider>();
        if (collider != null) collider.sharedMesh = null;
        var filter = GetComponent<MeshFilter>();
        if (filter != null) filter.sharedMesh = null;
        Release(generatedMesh);
        Release(collisionMesh);
        generatedMesh = collisionMesh = null;
        AxialExtent = 0f;
    }

    static void Release(Mesh mesh)
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    void OnDestroy() => ReleaseMeshes();
}
