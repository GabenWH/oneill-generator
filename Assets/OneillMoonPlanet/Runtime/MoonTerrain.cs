using System;
using UnityEngine;

namespace OneillMoonPlanet
{
    public static class MoonTerrain
    {
        public const float RadiusKm = 1737.4f;
        public const int DemWidth = 1440, DemHeight = 720, Grid = 16, MaxDepth = 6, PatchCap = 72;
        public static Vector3 Direction(int face, float u, float v)
        {
            Vector3 d;
            switch (face)
            {
                case 0: d = new Vector3(1, v, -u); break;
                case 1: d = new Vector3(-1, v, u); break;
                case 2: d = new Vector3(u, 1, -v); break;
                case 3: d = new Vector3(u, -1, v); break;
                case 4: d = new Vector3(u, v, 1); break;
                default: d = new Vector3(-u, v, -1); break;
            }
            return d.normalized;
        }
        public static Vector2 Map(Vector3 d)
        {
            return new Vector2(Mathf.Atan2(d.z,d.x)/(2*Mathf.PI)+.5f,
                .5f-Mathf.Asin(Mathf.Clamp(d.y,-1,1))/Mathf.PI);
        }
        public static float SampleWrapped(byte[] raw, Vector2 uv)
        {
            float x=Mathf.Repeat(uv.x,1)*DemWidth-.5f, y=Mathf.Clamp(uv.y*DemHeight-.5f,0,DemHeight-1);
            int xi=Mathf.FloorToInt(x), yi=Mathf.FloorToInt(y), yj=Mathf.Min(yi+1,DemHeight-1);
            int xa=(xi+DemWidth)%DemWidth, xb=(xa+1)%DemWidth;
            float a=Mathf.Lerp(Read(raw,xa,yi),Read(raw,xb,yi),x-xi);
            float b=Mathf.Lerp(Read(raw,xa,yj),Read(raw,xb,yj),x-xi);
            return (Mathf.Lerp(a,b,y-yi)-20000f)*.0005f;
        }
        static int Read(byte[] raw,int x,int y)
        {
            int p=(y*DemWidth+x)*2;
            return raw[p]+256*raw[p+1];
        }
        public static Vector3 Surface(Vector3 d, byte[] raw) => d * (RadiusKm + SampleWrapped(raw,Map(d)));
        public static Vector3 Normal(Vector3 d,byte[] raw)
        {
            Vector3 u=Vector3.Cross(Mathf.Abs(d.y)>.95f?Vector3.right:Vector3.up,d).normalized;
            Vector3 v=Vector3.Cross(d,u);
            const float e=.00436f;
            Vector3 a=Surface((d+u*e).normalized,raw)-Surface((d-u*e).normalized,raw);
            Vector3 b=Surface((d+v*e).normalized,raw)-Surface((d-v*e).normalized,raw);
            return Vector3.Cross(a,b).normalized;
        }
        public static bool CanSplit(int leaves,int depth) => leaves+3<=PatchCap && depth<MaxDepth;
        // Six matching faces for the flight globe. Keep the prototype's
        // displaced, skirted patches available for a separate close terrain pass.
        public static Mesh FlightGlobe()
        {
            var faces = new CombineInstance[6];
            for (int face = 0; face < faces.Length; face++)
                faces[face].mesh = Patch(face, -1, -1, 2, null, 128);
            var globe = new Mesh { name = "OneillMoonPlanet (km)",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            globe.CombineMeshes(faces, true, false);
            foreach (var face in faces)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(face.mesh);
                else UnityEngine.Object.DestroyImmediate(face.mesh);
            }
            globe.RecalculateBounds();
            return globe;
        }

        public static Mesh Patch(int face,float x,float y,float size,byte[] raw,int grid=Grid)
        {
            int n=grid+1, count=n*n, boundary=raw == null ? 0 : grid*4;
            var vertices=new Vector3[count+boundary];
            var normals=new Vector3[vertices.Length];
            for(int j=0;j<n;j++) for(int i=0;i<n;i++)
            {
                int p=j*n+i;
                var d=Direction(face,x+size*i/grid,y+size*j/grid);
                vertices[p]=raw == null ? d*RadiusKm : Surface(d,raw);
                normals[p]=raw == null ? d : Normal(d,raw);
            }
            var triangles=new int[grid*grid*6+boundary*6];
            int t=0;
            for(int j=0;j<grid;j++) for(int i=0;i<grid;i++)
            {
                int p=j*n+i;
                triangles[t++]=p; triangles[t++]=p+1; triangles[t++]=p+n;
                triangles[t++]=p+1; triangles[t++]=p+n+1; triangles[t++]=p+n;
            }
            if (raw == null)
                return new Mesh { vertices=vertices, normals=normals, triangles=triangles };
            var edge=new int[boundary];
            for(int i=0;i<grid;i++)
            {
                edge[i]=i; edge[i+grid]=i*n+grid;
                edge[i+grid*2]=grid*n+grid-i; edge[i+grid*3]=(grid-i)*n;
            }
            float drop=RadiusKm*size*size/(grid*grid)*2f+.18f;
            for(int i=0;i<boundary;i++)
            {
                int a=edge[i], b=edge[(i+1)%boundary], c=count+i, d=count+(i+1)%boundary;
                vertices[c]=vertices[a]-vertices[a].normalized*drop; normals[c]=normals[a];
                triangles[t++]=a; triangles[t++]=c; triangles[t++]=b;
                triangles[t++]=b; triangles[t++]=c; triangles[t++]=d;
            }
            var mesh=new Mesh {name="Moon terrain patch",vertices=vertices,normals=normals,triangles=triangles};
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
