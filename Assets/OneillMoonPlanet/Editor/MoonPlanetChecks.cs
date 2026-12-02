using System;
using UnityEditor;
using UnityEngine;

namespace OneillMoonPlanet
{
    public static class MoonPlanetChecks
    {
        const string ScenePath="Assets/OneillMoonPlanet/Scenes/MoonPlanetPrototype.unity";
        static void Require(bool value,string problem) { if(!value)throw new InvalidOperationException(problem); }
        [MenuItem("Tools/O'Neill/Moon Planet/Validate Prototype")]
        public static void Run()
        {
            var scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Require(scene!=null,"Scene missing");
            Shader shader=Shader.Find("Oneill/MoonPlanetSurface");
            Require(shader!=null && !ShaderUtil.ShaderHasError(shader),"Moon shader is missing or failed to compile");
            var dem=Resources.Load<TextAsset>("OneillMoon/Lola1440x720");
            var rgb=Resources.Load<TextAsset>("OneillMoon/Albedo2048x1024");
            Require(dem!=null&&rgb!=null&&rgb.bytes.Length==2048*1024*3,"Missing raster assets");
            var bytes=dem.bytes;
            Require(bytes.Length==1440*720*2,"Bad DEM size");
            SharedFaceEdges(bytes);
            PatchWinding(bytes);
            DetailBudget();
            Require(Mathf.Abs(MoonTerrain.SampleWrapped(bytes,new Vector2(0,.58f))-
                MoonTerrain.SampleWrapped(bytes,new Vector2(1,.58f)))<.00001f,"Longitude seam");
            Debug.Log("Moon Planet: sphere seams, winding, detail budget, data and shader checks passed.");
        }
        static void SharedFaceEdges(byte[] bytes)
        {
            for(int j=0;j<=MoonTerrain.Grid;j++)
            {
                float v=-1+2f*j/MoonTerrain.Grid;
                Require((MoonTerrain.Direction(0,-1,v)-MoonTerrain.Direction(4,1,v)).sqrMagnitude<1e-10f,
                    "Equatorial face boundary mismatch");
                Require((MoonTerrain.Direction(0,v,1)-MoonTerrain.Direction(2,1,v)).sqrMagnitude<1e-10f,
                    "Polar face boundary mismatch");
            }
            float h=(MoonTerrain.Surface(Vector3.right,bytes).magnitude-MoonTerrain.RadiusKm);
            Require(h>-10 && h<11,"Unexpected radial elevation");
        }
        static void PatchWinding(byte[] bytes)
        {
            for(int f=0;f<6;f++)
            {
                var m=MoonTerrain.Patch(f,-1,-1,2,bytes);
                try {
                    var v=m.vertices; var t=m.triangles; var n=m.normals;
                    Require(v.Length==353&&t.Length==1920,"Unexpected topology");
                    for(int i=0;i<MoonTerrain.Grid*MoonTerrain.Grid*6;i+=3)
                    {
                        var a=v[t[i]]; var b=v[t[i+1]]; var c=v[t[i+2]];
                        Require(Vector3.Dot(a,Vector3.Cross(b-a,c-a))>0,"Inward triangle");
                    }
                    for(int i=0;i<289;i++)Require(Vector3.Dot(v[i].normalized,n[i])>.5f,"Bad normal");
                } finally { UnityEngine.Object.DestroyImmediate(m); }
            }
        }
        static void DetailBudget()
        {
            Require(MoonTerrain.CanSplit(69,5)&&!MoonTerrain.CanSplit(70,5)&&!MoonTerrain.CanSplit(6,6),
                "LOD budget or depth enforcement regressed");
        }
    }
}
