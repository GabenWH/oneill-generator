using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Local-space cap. Positive height is outward at either end.
/// The frame dimensions are the white study's metres at 4 km radius.</summary>
public sealed class EndCapGeometry
{
    public readonly List<Vector3> vertices = new List<Vector3>();
    public readonly List<int> glass = new List<int>();
    public readonly List<int> white = new List<int>();
    public readonly List<int> graphite = new List<int>();
    public readonly int paneVertices;
    public readonly int paneIndices;
    readonly float rise, scale, sign;
    readonly int around;

    public EndCapGeometry(float radius, float rise, int rows, int around, int bands, bool facesPositiveZ,
        bool duplicateGlassBack = true)
    {
        if (radius <= 0 || rise <= 0 || rows < 2 || around < 3 || bands < 1)
            throw new ArgumentException("Invalid dome dimensions or tessellation.");
        this.rise = rise;
        this.around = around;
        sign = facesPositiveZ ? -1f : 1f;
        scale = radius / 4000f;

        // Equal parameter steps on a quarter ellipse concentrate samples at
        // the return into the shell. Pin the last row to CylinderChunk's grid.
        vertices.Add(new Vector3(0, 0, sign * rise));
        for (int j = 1; j <= rows; j++)
        {
            float a = j * (Mathf.PI * .5f / rows);
            float r = j == rows ? radius : radius * Mathf.Sin(a);
            float z = j == rows ? 0 : sign * rise * Mathf.Cos(a);
            for (int i = 0; i < around; i++)
            {
                float angle = i * (Mathf.PI * 2f / around);
                vertices.Add(new Vector3(r * Mathf.Cos(angle), r * Mathf.Sin(angle), z));
                int p = 1 + (j - 1) * around + i;
                int q = 1 + (j - 1) * around + (i + 1) % around;
                if (j == 1) Triangle(glass, 0, q, p);
                else Quad(glass, p - around, q - around, q, p);
            }
        }
        // Inward triangles alone form the physics surface. The glass shader
        // culls backs, so give the outside its own vertices and opposite normals.
        paneVertices = vertices.Count;
        paneIndices = glass.Count;
        if (duplicateGlassBack)
        {
            for (int i = 0; i < paneVertices; i++) vertices.Add(vertices[i]);
            for (int i = paneIndices - 1; i >= 0; i--) glass.Add(glass[i] + paneVertices);
        }

        // Sample the curved lip on both sides so its backing cannot cut
        // across the white panels when seen from inside.
        float[] lip = { 3830, 3860, 3900, 3950, 3980, 3995, 4000 };
        Sweep(graphite, around, true, (i, k) =>
        {
            bool inside = k < lip.Length;
            float r = lip[inside ? k : 2*lip.Length - 1 - k];
            // End exactly at the shell plane. Extending the vertical
            // return inward by 47 m duplicates the inner window wall.
            float offset = inside ? (r == 4000 ? 0 : -47) : 47;
            return Point(i * (Mathf.PI * 2f / around), r, 0, offset);
        }, 2*lip.Length);
        Ring(white, 3848, 3860, 54);
        int bays = bands * 4;
        for (int i = 0; i < bays; i++)
        {
            float angle = i * (Mathf.PI * 2f / bays);
            Crown(angle, Mathf.PI * 2f / bays);
            if (i % 4 == 0)
            {
                Rib(angle, -1);
                Rib(angle, 1);
            }
            else Rib(angle, 0);
        }
        Ring(graphite, 443, 537, 42);
        Ring(white, 518, 562, 48);
        Ring(white, 429, 447, 38);
        Ring(white, 1491, 1509, 11);
        Ring(graphite, 2484, 2516, 19);
        Ring(white, 2523, 2537, 22);
        Ring(white, 3272, 3288, 10);
    }

    // LandChunk's end wall starts at the noisy ground. Fill only the part
    // below the nominal rim, clipping exactly where the two chords intersect.
    public void JoinLand(int i, float heightA, float heightB)
    {
        if (heightA >= 0 && heightB >= 0) return;
        Vector3 a = vertices[paneVertices - around + i];
        Vector3 b = vertices[paneVertices - around + (i + 1) % around];
        float r = 4000f * scale;
        Vector3 outerA = new Vector3(a.x * (1 - heightA/r), a.y * (1 - heightA/r), 0);
        Vector3 outerB = new Vector3(b.x * (1 - heightB/r), b.y * (1 - heightB/r), 0);
        if (heightA >= 0 || heightB >= 0)
        {
            float t = heightA * (r - heightB) / (r * (heightA - heightB));
            Vector3 crossing = new Vector3(a.x + t*(b.x-a.x), a.y + t*(b.y-a.y), 0);
            if (heightA >= 0) a = outerA = crossing;
            else b = outerB = crossing;
        }
        // Independent vertices keep the pane's shading smooth at the seam.
        int first = vertices.Count;
        for (int side = 0; side < 2; side++)
        {
            vertices.Add(a);
            vertices.Add(outerA);
            vertices.Add(outerB);
            vertices.Add(b);
        }
        if (heightA < 0)
        {
            Triangle(graphite, first, first+1, first+2);
            Triangle(graphite, first+4, first+6, first+5);
        }
        if (heightB < 0)
        {
            Triangle(graphite, first, first+2, first+3);
            Triangle(graphite, first+4, first+7, first+6);
        }
    }

    void Triangle(List<int> dst, int a, int b, int c)
    {
        dst.Add(a);
        dst.Add(sign > 0 ? b : c);
        dst.Add(sign > 0 ? c : b);
    }

    void Quad(List<int> dst, int a, int b, int c, int d)
    {
        Triangle(dst, a, b, c);
        Triangle(dst, a, c, d);
    }

    Vector3 Point(float a, float r, float lateral, float dz)
    {
        float x = Mathf.Cos(a), y = Mathf.Sin(a);
        float u = r / 4000f;
        float height = rise * Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
        return new Vector3((r*x - lateral*y) * scale, (r*y + lateral*x) * scale,
            sign * (height + dz * scale));
    }

    // Separate the faces at the corners for hard section edges. Share
    // vertices along the sweep, including the wrap, for smooth highlights.
    void Sweep(List<int> dst, int steps, bool closed, Func<int, int, Vector3> corner, int sides = 4)
    {
        int count = closed ? steps : steps + 1;
        int start = vertices.Count;
        for (int k = 0; k < sides; k++)
        {
            int offset = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                vertices.Add(corner(i, k));
                vertices.Add(corner(i, (k + 1) % sides));
                int a = offset + 2*i, b = offset + 2*((i + 1) % count);
                if (i < steps) Quad(dst, a, b, b+1, a+1);
            }
        }
        if (closed) return;
        if (sides != 4) throw new ArgumentException("Open sweeps require rectangular ends.");
        for (int end = 0; end < 2; end++)
        {
            int p = vertices.Count;
            for (int k = 0; k < 4; k++) vertices.Add(vertices[start + 2*(k*count + end*steps)]);
            if (end == 0) Quad(dst, p, p+1, p+2, p+3);
            else Quad(dst, p, p+3, p+2, p+1);
        }
    }

    void Ring(List<int> dst, float inner, float outer, float halfHeight)
    {
        Sweep(dst, around, true, (i, k) => Point(i * (Mathf.PI * 2f / around),
            k == 0 || k == 3 ? inner : outer, 0, k < 2 ? -halfHeight : halfHeight));
    }

    void Crown(float angle, float pitch)
    {
        // One narrow graphite seam per panel. Follow the curved return
        // rather than bridging the rim with a flat plate.
        Sweep(white, 11, false, (i, k) => Point(angle + pitch * i / 12f,
            k == 0 || k == 3 ? 3870 : 3980, 0, k < 2 ? -65 : 65));
    }

    void Rib(float angle, int side)
    {
        Sweep(side == 0 ? graphite : white, 48, false, (i, k) =>
        {
            float t = i / 48f;
            float width = side == 0 ? 8 : 14 + 19*t;
            float center = side * (width + 6 + 22*t);
            float lateral = center + (k == 0 || k == 3 ? width : -width);
            return Point(angle, 510 + 3350*t, lateral, (k < 2 ? -1.1f : 1.1f) * width);
        });
    }
}
