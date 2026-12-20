// Standalone Mono harness outside Assets. Only vector storage and scalar
// trigonometry are substituted. The mesh builder is the Unity source file.
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x=x; this.y=y; this.z=z; }
    }
    static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Max(float a, float b) => Math.Max(a,b);
    }
}

class Check
{
    static void Require(bool valid)
    {
        if (!valid) throw new InvalidOperationException("Dome geometry check failed.");
    }

    static void Test(int around, int rows, float radius, float rise, int bands, string output = null)
    {
        var a = new EndCapGeometry(radius, rise, rows, around, bands, false);
        var b = new EndCapGeometry(radius, rise, rows, around, bands, true);
        Require(a.vertices[0].z == rise && a.paneVertices == 1 + rows*around);
        for (int i=0; i<a.vertices.Count; i++)
        {
            Vector3 p=a.vertices[i], q=b.vertices[i];
            Require(p.x==q.x && p.y==q.y && p.z==-q.z);
            Require(p.x*p.x + p.y*p.y <= radius*radius*1.00001f);
            if (i >= 2*a.paneVertices) Require(p.x*p.x+p.y*p.y > .011f*radius*radius);
        }
        for (int i=0; i<around; i++)
        {
            var p=a.vertices[a.paneVertices-around+i];
            float angle=i*(Mathf.PI*2f/around);
            Require(p.z==0 && p.x==radius*Mathf.Cos(angle) && p.y==radius*Mathf.Sin(angle));
        }
        for (int i=0; i<a.paneIndices; i++)
            Require(a.glass[i]+a.paneVertices==a.glass[a.glass.Count-1-i]);
        foreach (var mesh in new[]{a,b})
        {
            foreach (var list in new[]{mesh.glass, mesh.white, mesh.graphite})
            for (int j=0; j<list.Count; j+=3)
            {
                var p=mesh.vertices[list[j]];
                var q=mesh.vertices[list[j+1]];
                var r=mesh.vertices[list[j+2]];
                double u=(q.y-p.y)*(r.z-p.z)-(q.z-p.z)*(r.y-p.y);
                double v=(q.z-p.z)*(r.x-p.x)-(q.x-p.x)*(r.z-p.z);
                double w=(q.x-p.x)*(r.y-p.y)-(q.y-p.y)*(r.x-p.x);
                Require(u*u+v*v+w*w>0);
                if (list==mesh.glass) Require((w<0)==((mesh==a)==(j<mesh.paneIndices)));
            }
            if (output==null) continue;
            using (var file=new StreamWriter(Path.Combine(output,mesh==a?"A.obj":"B.obj")))
            {
                foreach (var p in mesh.vertices) file.WriteLine("v {0:R} {1:R} {2:R}", p.x,p.y,p.z);
                foreach (var list in new[]{mesh.glass,mesh.white,mesh.graphite})
                {
                    file.WriteLine("g "+(list==mesh.glass?"Glazing":list==mesh.white?"White":"Graphite"));
                    // Cycles sees both sides of a pane. Export a single skin.
                    int count=list==mesh.glass ? mesh.paneIndices : list.Count;
                    for (int i=0;i<count;i+=3)
                        file.WriteLine("f {0} {1} {2}", list[i]+1,list[i+1]+1,list[i+2]+1);
                }
            }
        }
        int renderVertices = a.vertices.Count;
        int renderTriangles = (a.glass.Count+a.white.Count+a.graphite.Count)/3;
        int start = a.graphite.Count;
        a.JoinLand(0, 1, 20);
        Require(a.graphite.Count == start);
        a.JoinLand(0, -1, -2);
        a.JoinLand(around-1, -10, 10);
        a.JoinLand(1, 25, -10);
        Require(a.graphite.Count == start + 24);
        Console.WriteLine("PASS ±{0} rise, {1}x{2}, {3} vertices and {4} render triangles per cap",
            rise,around,rows,renderVertices,renderTriangles);
    }

    static void TestPreview(int around, bool positive)
    {
        var proxy = new EndCapGeometry(4000, 800, 48, around, 6, positive, duplicateGlassBack: false);
        Require(proxy.glass.Count == proxy.paneIndices && proxy.paneIndices == 3*around*95);
        var unique = new HashSet<Tuple<int,int,int>>();
        for (int i=0; i<proxy.glass.Count; i+=3)
        {
            int[] f = proxy.glass.GetRange(i,3).ToArray();
            Array.Sort(f);
            Require(f[2] < proxy.paneVertices && unique.Add(Tuple.Create(f[0],f[1],f[2])));
        }
        int rim = 0;
        float extent = 0;
        foreach (var p in proxy.vertices)
        {
            float z = positive ? -p.z : p.z;
            extent = Math.Max(extent, z);
            // No full-radius return inside the window wall.
            if (p.x*p.x + p.y*p.y > 3999.99f*3999.99f)
            {
                Require(z >= 0);
                if (z == 0) rim++;
            }
        }
        Require(rim >= around && Math.Abs(extent-841.26355f) < .001f);
        Console.WriteLine("PASS {0} single-skin pane triangles, ±{1} samples, no window overlap", unique.Count, around);
    }

    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Directory.CreateDirectory(args[0]);
        foreach (bool positive in new[]{false,true})
        {
            TestPreview(96,positive);
            TestPreview(288,positive);
        }
        Test(288,48,4000,800,6,args[0]);
        Test(48,16,4000,200,6);
        Test(512,128,100,50,8);
    }
}
