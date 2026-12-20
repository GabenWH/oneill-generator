using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// Mesh assets are shared by all placements of a prop. One palette shader,
// no lights, cameras, property publishers or imported scripts.
public sealed class HarborView : MonoBehaviour
{
    public sealed class Model
    {
        public readonly List<(Mesh mesh,Matrix4x4 pose,int level)> parts =
            new List<(Mesh,Matrix4x4,int)>();
        readonly List<Mesh> owned = new List<Mesh>();
        public readonly Material surface;

        Mesh MeshFor(string name,List<Vector3> vertices,List<Color32> colors)
        {
            var mesh=new Mesh { name=name, hideFlags=HideFlags.HideAndDontSave,
                indexFormat=vertices.Count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var indices=new int[vertices.Count];
            for(int i=0;i<indices.Length;i++) indices[i]=i;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            owned.Add(mesh);
            return mesh;
        }

        static Color32 Tint(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        public Model(HarborPlan plan,float radius,float length,bool preview)
        {
            var geometry=new HarborGeometry(plan);
            surface=new Material(Resources.Load<Shader>("HarborSurface")) { hideFlags=HideFlags.HideAndDontSave };
            surface.SetFloat("_Preview",preview?1:0);
            Vector3 Map(System.Numerics.Vector3 pt) =>
                HarborIsland.Point(plan,radius,length,pt.X,pt.Y,pt.Z);
            for(int layer=0;layer<3;layer++)
            {
                var vertices=new List<Vector3>();
                var colors=new List<Color32>();
                foreach(var f in geometry.faces)
                {
                    if (f.layer!=layer) continue;
                    vertices.Add(Map(f.a)); vertices.Add(Map(f.b)); vertices.Add(Map(f.c));
                    for(int k=0;k<3;k++) colors.Add(Tint(f.color));
                }
                parts.Add((MeshFor(new[]{"Island terrain","Harbor streets","Town details"}[layer],vertices,colors),
                    Matrix4x4.identity,layer));
            }
            if (preview)
            {
                var sea=new List<Vector3>();
                for(int i=-260;i<260;i+=4)
                {
                    Vector3 Sea(float x,float z) => HarborIsland.Point(plan,radius,length,x,0,z);
                    sea.Add(Sea(i,-190)); sea.Add(Sea(i,190)); sea.Add(Sea(i+4,190));
                    sea.Add(Sea(i,-190)); sea.Add(Sea(i+4,190)); sea.Add(Sea(i+4,-190));
                }
                parts.Add((MeshFor("Sea level",sea,new List<Color32>(System.Linq.Enumerable.Repeat(Tint(0x327e82),sea.Count))),
                    Matrix4x4.identity,0));
            }
            using(var reader=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("HarborProps").bytes)))
            while(reader.BaseStream.Position<reader.BaseStream.Length)
            {
                int id=reader.ReadInt32(), count=reader.ReadInt32();
                var vertices=new List<Vector3>();
                var colors=new List<Color32>();
                for(int i=0;i<count;i++)
                {
                    for(int j=0;j<3;j++)
                        vertices.Add(new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()));
                    var color=Tint(reader.ReadInt32());
                    for(int j=0;j<3;j++) colors.Add(color);
                }
                var prop=MeshFor("HB"+id.ToString("000"),vertices,colors);
                foreach(var item in geometry.props)
                {
                    if (item.id!=id) continue;
                    var point=HarborIsland.Point(plan,radius,length,item.x,item.y,item.z);
                    parts.Add((prop,Matrix4x4.TRS(point,HarborIsland.Facing(point),Vector3.one),3));
                }
            }
        }

        public void Release()
        {
            foreach(var mesh in owned)
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            if (Application.isPlaying) Destroy(surface); else DestroyImmediate(surface);
        }
    }

    Model model;
    readonly List<(Renderer renderer,float range)> visibility=new List<(Renderer,float)>();
    Transform cameraTransform;
    Vector3 centre;

    public static void Build(Transform parent,ONeillWorld world)
    {
        if (world.harbor==null) return;
        var view=new GameObject("Harbor Beach").AddComponent<HarborView>();
        view.transform.SetParent(parent,false);
        view.centre=HarborIsland.Point(world.harbor,world.WaterRadius,world.length,0,0,0);
        if (world.harbor.waterfront)
        {
            view.gameObject.AddComponent<Waterfront>().Build(world);
            return;
        }
        view.model=new Model(world.harbor,world.WaterRadius,world.length,false);
        foreach(var part in view.model.parts)
        {
            var go=new GameObject(part.mesh.name);
            go.transform.SetParent(view.transform,false);
            go.transform.localPosition=part.pose.GetColumn(3);
            go.transform.localRotation=part.pose.rotation;
            go.AddComponent<MeshFilter>().sharedMesh=part.mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=view.model.surface;
            if (part.level<=1) go.AddComponent<MeshCollider>().sharedMesh=part.mesh;
            if (part.level>=2)
            {
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                view.visibility.Add((renderer,part.level==3?220:520));
            }
        }
    }

    void LateUpdate()
    {
        if (model==null) return;
        if (!cameraTransform && Camera.main) cameraTransform=Camera.main.transform;
        if (!cameraTransform) return;
        foreach(var item in visibility)
        {
            Vector3 pos=item.range==220 ? item.renderer.transform.position : transform.TransformPoint(centre);
            item.renderer.enabled=(pos-cameraTransform.position).sqrMagnitude<item.range*item.range;
        }
    }

    void OnDestroy() => model?.Release();
}
