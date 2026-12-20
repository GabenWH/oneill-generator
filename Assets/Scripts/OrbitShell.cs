using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Geometry only. Never creates a second world, light, camera or global publisher.
public sealed class OrbitShell
{
    readonly Mesh shell;
    readonly List<Mesh> owned = new List<Mesh>();
    readonly List<Part> caps = new List<Part>();
    readonly struct Part
    {
        public readonly Mesh mesh;
        public readonly Matrix4x4 matrix;
        public readonly int index;
        public readonly Material material;
        public Part(Mesh mesh, Matrix4x4 matrix, int index, Material material)
        {
            this.mesh = mesh;
            this.matrix = matrix;
            this.index = index;
            this.material = material;
        }
    }

    public OrbitShell(CylinderDesign c)
    {
        shell = Build(c);
        if (!c.endCapPrefab)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var settings = c.endCaps;
                var geometry = new EndCapGeometry(c.radius, c.radius * settings.riseFraction,
                    settings.radialResolution, c.landStripes * 32, c.landStripes * 2, sign < 0);
                var mesh = new Mesh { name = "Dome preview", hideFlags = HideFlags.HideAndDontSave,
                    indexFormat = IndexFormat.UInt32 };
                owned.Add(mesh);
                mesh.SetVertices(geometry.vertices);
                mesh.subMeshCount = 3;
                mesh.SetTriangles(geometry.glass, 0);
                mesh.SetTriangles(geometry.white, 1);
                mesh.SetTriangles(geometry.graphite, 2);
                mesh.RecalculateNormals();
                var pose = Matrix4x4.Translate(Vector3.forward * (sign * c.length / 2));
                caps.Add(new Part(mesh, pose, 0, null));
                caps.Add(new Part(mesh, pose, 1, settings.white ? settings.white : Resources.Load<Material>("EndCapWhite")));
                caps.Add(new Part(mesh, pose, 2, settings.graphite ? settings.graphite : Resources.Load<Material>("EndCapGraphite")));
            }
        }
        c.VisitCaps((filter, renderer, pose) =>
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < filter.sharedMesh.subMeshCount; ++i)
                caps.Add(new Part(filter.sharedMesh, pose, i, i < materials.Length ? materials[i] : null));
        });
    }

    static Mesh Build(CylinderDesign c)
    {
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        var colors = new List<Color>();
        int n = c.landStripes * 32;
        float z = c.length / 2;
        Vector3 Rim(int i, float end, float radius)
        {
            float theta = 2 * Mathf.PI * i / n;
            return new Vector3(radius * Mathf.Cos(theta), radius * Mathf.Sin(theta), end);
        }
        void Face(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color color)
        {
            int k = vertices.Count;
            vertices.AddRange(new[]{a,b,d,e});
            indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            for (int j = 0; j < 4; j++) colors.Add(color);
        }
        for (int i = 0; i < n; i++)
        {
            bool land = i % 32 < 16;
            float r = land ? c.OuterRadius : c.radius + c.glassThickness;
            Face(Rim(i,-z,r), Rim(i+1,-z,r), Rim(i+1,z,r), Rim(i,z,r),
                land ? new Color(.8f,.83f,.85f) : new Color(.14f,.32f,.49f));
            if (i % 16 == 0)
            {
                float inner = c.radius + c.glassThickness;
                Face(Rim(i,-z,inner), Rim(i,-z,c.OuterRadius), Rim(i,z,c.OuterRadius), Rim(i,z,inner), Color.gray);
            }
        }
        var mesh = new Mesh { name = "Orbit shell", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

    public void Draw(Matrix4x4 root, Material material, CommandBuffer pass = null)
    {
        if (pass == null)
        {
            material.SetColor("_Tint", Color.white);
            material.SetPass(0);
            Graphics.DrawMeshNow(shell, root);
        }
        else pass.DrawMesh(shell, root, material, 0, 0);
        foreach (var p in caps)
        {
            Color tint = p.material && p.material.HasProperty("_Color") ? p.material.color :
                new Color(.21f, .38f, .49f);
            if (pass == null)
            {
                material.SetColor("_Tint", tint);
                material.SetPass(0);
                Graphics.DrawMeshNow(p.mesh, root * p.matrix, p.index);
            }
            else
            {
                properties.SetColor("_Tint", tint);
                pass.DrawMesh(p.mesh, root * p.matrix, material, p.index, 0, properties);
            }
        }
    }

    public void Release()
    {
        owned.Add(shell);
        foreach (var mesh in owned)
        {
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
        owned.Clear();
    }
}
