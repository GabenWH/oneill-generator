using UnityEngine;
using UnityEngine.Rendering;

public class CylinderChunkManager : MonoBehaviour
{
    public ONeillWorld world;
    public CylinderDesign design;
    [Header("Chunking")]
    [Min(6)] public int angularChunks = 24;
    [Min(1)] public int longitudinalChunks = 16;
    [Min(1)] public int landStripes = 3;
    [Header("Mesh Resolution")]
    [Min(1)] public int angularResolution = 12;
    [Min(1)] public int longitudinalResolution = 12;
    [Header("Materials")]
    public Material landMaterial;
    public Material glassMaterial;
    public EndCapSettings endCaps = new EndCapSettings();
    public Material waterMaterial;
    public Color lowColor;
    public Color midColor;
    public Color highColor;
    private GameObject generatedRoot;
    public GameObject GeneratedRoot => generatedRoot;
    public string GenerationStage { get; private set; } = "not started";

    private void Start()
    {
        if (generatedRoot == null) GenerateWorld();
    }

    public bool IsLand(int angularIndex)
    {
        int index = ((angularIndex % angularChunks) + angularChunks) % angularChunks;
        return (index * (landStripes * 2) / angularChunks) % 2 == 0;
    }

    public ChunkEdges GetExposedEdges(int a, int z)
    {
        ChunkEdges edges = ChunkEdges.None;
        if (IsLand(a - 1) != IsLand(a)) edges |= ChunkEdges.AngularStart;
        if (IsLand(a + 1) != IsLand(a)) edges |= ChunkEdges.AngularEnd;
        if (z == 0) edges |= ChunkEdges.LengthStart;
        if (z == longitudinalChunks - 1) edges |= ChunkEdges.LengthEnd;
        return edges;
    }

    [ContextMenu("Regenerate World")]
    public void GenerateWorld()
    {
        if (world == null) world = FindObjectOfType<ONeillWorld>();
        if (world == null) { Debug.LogError("Cylinder chunk manager needs a world.", this); return; }
        GenerationStage = "building terrain and water chunks";
        landStripes = Mathf.Max(1, landStripes);
        int sectors = landStripes * 2;
        angularChunks = Mathf.Max(sectors, Mathf.CeilToInt(angularChunks / (float)sectors) * sectors);
        longitudinalChunks = Mathf.Max(1, longitudinalChunks);
        angularResolution = Mathf.Max(1, angularResolution);
        longitudinalResolution = Mathf.Max(1, longitudinalResolution);
        if (generatedRoot != null)
        {
            generatedRoot.SetActive(false);
            if (Application.isPlaying) Destroy(generatedRoot);
            else DestroyImmediate(generatedRoot);
        }
        generatedRoot = new GameObject("Generated Cylinder");
        generatedRoot.transform.SetParent(transform, false);
        for (int z = 0; z < longitudinalChunks; z++)
            for (int a = 0; a < angularChunks; a++)
            {
                bool land = IsLand(a);
                CylinderChunk chunk = land ? CreateChunk<LandChunk>($"Land_{a}_{z}", landMaterial)
                    : (CylinderChunk)CreateChunk<CylinderWindowChunk>($"Glass_{a}_{z}", glassMaterial);
                chunk.Generate(world, a, z, angularChunks, longitudinalChunks,
                    angularResolution, longitudinalResolution, GetExposedEdges(a, z));
                if (land && waterMaterial != null)
                {
                    var water = CreateChunk<CylinderWaterChunk>($"Water_{a}_{z}", waterMaterial);
                    water.Generate(world, a, z, angularChunks, longitudinalChunks,
                        angularResolution, longitudinalResolution, ChunkEdges.None);
                }
            }
        GenerationStage = "building harbor meshes";
        HarborView.Build(generatedRoot.transform,world);
        GenerationStage = "building end caps";
        if (design && design.endCapPrefab)
        {
            // Copy only static geometry. Keep nested transforms, including
            // nonuniform scales, without activating scripts on the source.
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var cap = CopyGeometry(design.endCapPrefab.transform, generatedRoot.transform);
                var pose = design.CapPose(sign);
                cap.localPosition = pose.GetColumn(3);
                cap.localRotation = pose.rotation;
                cap.localScale = pose.lossyScale;
            }
        }
        else
        {
            CreateEndCap("EndCap_A", world.length * .5f, false);
            CreateEndCap("EndCap_B", -world.length * .5f, true);
        }
        GenerationStage = "complete";
    }

    static Transform CopyGeometry(Transform source, Transform parent)
    {
        var copy = new GameObject(source.name).transform;
        copy.SetParent(parent, false);
        copy.localPosition = source.localPosition;
        copy.localRotation = source.localRotation;
        copy.localScale = source.localScale;
        var filter = source.GetComponent<MeshFilter>();
        var renderer = source.GetComponent<MeshRenderer>();
        if (filter && filter.sharedMesh && renderer && renderer.enabled)
        {
            copy.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            var collision = source.GetComponent<MeshCollider>();
            if (collision && collision.enabled && collision.sharedMesh)
                copy.gameObject.AddComponent<MeshCollider>().sharedMesh = collision.sharedMesh;
        }
        foreach (Transform child in source)
            if (child.gameObject.activeSelf) CopyGeometry(child, copy);
        return copy;
    }

    private T CreateChunk<T>(string name, Material material) where T : CylinderChunk
    {
        var go = new GameObject(name);
        go.transform.SetParent(generatedRoot.transform, false);
        var chunk = go.AddComponent<T>();
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        if (chunk is CylinderWindowChunk || chunk is CylinderWaterChunk)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = chunk is CylinderWaterChunk;
        }
        return chunk;
    }

    private void CreateEndCap(string name, float z, bool facesPositiveZ)
    {
        var go = new GameObject(name);
        go.transform.SetParent(generatedRoot.transform, false);
        go.transform.localPosition = Vector3.forward * z;
        var cap = go.AddComponent<CylinderEndCap>();
        go.GetComponent<MeshRenderer>().sharedMaterial = glassMaterial;
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var options = endCaps ?? new EndCapSettings();
        cap.Generate(world.radius, Mathf.Clamp(options.radialResolution, 16, 128),
            angularChunks * angularResolution, world.radius * Mathf.Clamp(options.riseFraction, .05f, .5f),
            facesPositiveZ, landStripes * 2, options, this);
    }
}
