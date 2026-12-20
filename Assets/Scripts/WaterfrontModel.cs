using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

// Runtime and Scene view consume the same immutable, chart-space tile archive.
// Only ground and the low-detail skyline are decoded across the entire district.
public sealed class WaterfrontModel
{
    public sealed class Tile
    {
        public int level, count, offset, size;
        public Vector3 centre;
        public Mesh mesh;
        public MeshRenderer renderer;

        public bool Visible(Vector3 eye,bool preview)
        {
            float d=(eye-centre).sqrMagnitude;
            switch(level)
            {
                case 0: return d<2300*2300;
                case 1: return d<228*228;
                case 2: return d<140*140;
                case 3: return d>=228*228 && d<1900*1900;
                default: return preview;
            }
        }
    }

    public sealed class Batch
    {
        public Mesh mesh;
        public float range;
        public readonly List<Matrix4x4> poses=new List<Matrix4x4>();
        public readonly Matrix4x4[] visible=new Matrix4x4[1023];
        public int Cull(Matrix4x4 root,Vector3 eye)
        {
            int n=0;
            foreach(var pose in poses)
            {
                Vector3 d=(Vector3)pose.GetColumn(3)-eye;
                if(d.sqrMagnitude<range*range) visible[n++]=root*pose;
            }
            return n;
        }
    }

    public readonly List<Tile> tiles=new List<Tile>();
    public readonly List<Batch> batches=new List<Batch>();
    public readonly List<Vector3> gardens=new List<Vector3>();
    public readonly Material material;
    public readonly HarborRail rail;
    public readonly List<Mesh> vehicle=new List<Mesh>();
    public int Unique {get;private set;}
    readonly List<Mesh> meshes=new List<Mesh>();
    readonly byte[] archive;
    readonly HarborPlan plan;
    readonly float radius,length;
    static byte[] Load(string name)=>Resources.Load<TextAsset>("Harbor"+name).bytes;
    static BinaryReader Read(string name)=>new BinaryReader(new MemoryStream(Load(name)));
    static Vector3 Triple(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

    public Vector3 Point(float x,float s,float h)=>
        HarborIsland.Point(plan,radius,length,plan.ChartX(s),h,plan.ChartZ(x));

    public Matrix4x4 Car(HarborRail.Pose car)
    {
        Vector3 Track(HarborRail.Pose p)=>Point(p.X,p.S,.59f);
        var v=Track(car);
        var up=HarborIsland.Facing(v)*Vector3.up;
        var tangent=Track(rail.Along(car.Distance+3.6))-Track(rail.Along(car.Distance-3.6));
        return Matrix4x4.TRS(v,Quaternion.LookRotation(Vector3.ProjectOnPlane(tangent,up),up),Vector3.one);
    }

    public WaterfrontModel(HarborPlan p,float r,float len,bool preview)
    {
        plan=p; radius=r; length=len;
        material=new Material(Resources.Load<Shader>("HarborSurface"))
            {hideFlags=HideFlags.HideAndDontSave,enableInstancing=true};
        material.SetFloat("_Preview",preview?1:0);
        rail=new HarborRail(Load("Rail"));
        archive=Load("District");
        using(var src=new BinaryReader(new MemoryStream(archive)))
        while(src.BaseStream.Position<archive.Length)
        {
            var t=new Tile { level=src.ReadInt32(),count=src.ReadInt32(),size=src.ReadInt32() };
            var mid=(Triple(src)+Triple(src))*.5f;
            t.centre=Point(mid.x,mid.y,mid.z);
            t.offset=(int)src.BaseStream.Position;
            src.BaseStream.Position+=t.size;
            if(t.level==4 && !preview) continue;
            tiles.Add(t);
            Unique+=t.count;
        }
        using(var f=Read("Ferns"))
        while(f.BaseStream.Position<f.BaseStream.Length)
        {
            int range=f.ReadInt32(),count=f.ReadInt32(),rows=f.ReadInt32();
            var batch=new Batch{range=range,mesh=Decode(f,count,"Ferns Forest",false,true)};
            batches.Add(batch);
            Unique+=count;
            for(int i=0;i<rows;i++)
            {
                var row=Triple(f);
                var at=Point(row.x,row.y,row.z);
                var turn=Quaternion.Euler(0,f.ReadSingle(),0);
                batch.poses.Add(Matrix4x4.TRS(at,HarborIsland.Facing(at)*turn,Triple(f)));
            }
        }
        var pots=new Dictionary<int,Batch>();
        foreach(var name in new[]{"Fleet","Collector"})
        using(var f=Read(name))
        while(f.BaseStream.Position<f.BaseStream.Length)
        {
            int id=f.ReadInt32(),count=f.ReadInt32();
            if(id<10 && (id==1)!=p.useT01) { f.BaseStream.Position+=40*count; continue; }
            var mesh=Decode(f,count,id==1?"T01 Harbor Local":id<10?"A-05":"HB"+id,false,false);
            Unique+=count;
            if(id<10) vehicle.Add(mesh);
            else pots[id]=new Batch{range=78,mesh=mesh};
        }
        using(var f=Read("Pots"))
        while(f.BaseStream.Position<f.BaseStream.Length)
        {
            var batch=pots[f.ReadInt32()];
            var row=Triple(f);
            var change=new HarborPlan.GardenEdit();
            if(plan.gardenEdits!=null)
                foreach(var edit in plan.gardenEdits)
                    if(edit.slot==gardens.Count) change=edit;
            var point=Point(row.x+change.along,row.y+change.inland,.495f);
            gardens.Add(point);
            if(change.hide) continue;
            var size=batch.mesh.bounds.size;
            float scale=Mathf.Min(1,(row.z-.15f)*2/Mathf.Sqrt(size.x*size.x+size.z*size.z));
            var rotation=HarborIsland.Facing(point)*Quaternion.Euler(0,change.yaw,0);
            batch.poses.Add(Matrix4x4.TRS(point,rotation,Vector3.one*scale));
        }
        batches.AddRange(pots.Values);
    }

    public Mesh Get(Tile tile)
    {
        if(tile.mesh) return tile.mesh;
        using var src=new MemoryStream(archive,tile.offset,tile.size,false);
        using var reader=new BinaryReader(new BufferedStream(new GZipStream(src,CompressionMode.Decompress)));
        return tile.mesh=Decode(reader,tile.count,"Waterfront "+tile.level,true,false);
    }

    Mesh Decode(BinaryReader reader,int count,string name,bool chart,bool wind)
    {
        int n=count*3;
        var vertices=new Vector3[n];
        var colors=new Color32[n];
        var indices=new int[n];
        var weights=wind?new Vector2[n]:null;
        for(int i=0;i<n;i+=3)
        {
            for(int j=i;j<i+3;j++)
            {
                vertices[j]=chart?Point(reader.ReadInt32()*.001f,reader.ReadInt32()*.001f,
                    reader.ReadInt32()*.001f):Triple(reader);
                indices[j]=j;
            }
            uint rgb=reader.ReadUInt32();
            for(int j=i;j<i+3;j++)
            {
                colors[j]=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                if(wind) weights[j]=new Vector2((rgb>>24)/255f,0);
            }
        }
        var mesh=new Mesh{name=name,hideFlags=HideFlags.HideAndDontSave,
            indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16};
        mesh.vertices=vertices;
        mesh.colors32=colors;
        if(wind) mesh.uv=weights;
        mesh.triangles=indices;
        mesh.RecalculateNormals();
        meshes.Add(mesh);
        return mesh;
    }

    public void Preview(Matrix4x4 root,Vector3 eye)
    {
        material.SetPass(0);
        foreach(var tile in tiles) if(tile.Visible(eye,true)) Graphics.DrawMeshNow(Get(tile),root);
        foreach(var batch in batches)
        {
            int n=batch.Cull(root,eye);
            for(int i=0;i<n;i++) Graphics.DrawMeshNow(batch.mesh,batch.visible[i]);
        }
        var car=root*Car(rail.At(plan.serviceSeconds));
        foreach(var mesh in vehicle) Graphics.DrawMeshNow(mesh,car);
    }

    public void Release()
    {
        foreach(var mesh in meshes) Dispose(mesh);
        Dispose(material);
    }

    static void Dispose(Object o)
    {
        if(Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }
}
