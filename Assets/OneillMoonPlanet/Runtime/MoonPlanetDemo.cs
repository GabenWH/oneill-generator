using System.Collections.Generic;
using UnityEngine;

namespace OneillMoonPlanet
{
    // Self-contained review scene. No gameplay, collider, or global lighting hooks.
    public sealed class MoonPlanetDemo : MonoBehaviour
    {
        [SerializeField] Shader surfaceShader;
        const float Orbit=3200, Low=4, High=5000;
        float longitude=-24, latitude=12, altitude=Orbit, from,to, transition=1;
        bool oblique, hadMouse;
        Vector3 previousMouse;
        Camera cam;
        Transform patchRoot;
        Material material;
        Texture2D albedo;
        byte[] samples;
        readonly List<Tile> leaves=new List<Tile>();
        bool ready;
        public int ActivePatches => leaves.Count;

        sealed class Tile
        {
            public int face, depth;
            public float x,y,size;
            public Vector3 center;
            public Tile parent;
            public Tile[] children;
            public GameObject go;
            public Mesh mesh;
        }
        void Start()
        {
            var dem=Resources.Load<TextAsset>("OneillMoon/Lola1440x720");
            var rgb=Resources.Load<TextAsset>("OneillMoon/Albedo2048x1024");
            if(!surfaceShader||!dem||!rgb) { Debug.LogError("Moon Planet: shader or NASA data missing.",this); return; }
            samples=dem.bytes;
            if(samples.Length!=1440*720*2||rgb.bytes.Length!=2048*1024*3)
                {Debug.LogError("Moon Planet: unexpected raster size.",this);return;}
            albedo=new Texture2D(2048,1024,TextureFormat.RGB24,false);
            albedo.wrapModeU=TextureWrapMode.Repeat;
            albedo.wrapModeV=TextureWrapMode.Clamp;
            albedo.filterMode=FilterMode.Bilinear;
            albedo.LoadRawTextureData(rgb.bytes);
            albedo.Apply(false,true);
            material=new Material(surfaceShader);
            material.SetTexture("_MainTex",albedo);
            material.SetVector("_SunDir",new Vector4(1,.48f,-.2f,0));
            patchRoot=new GameObject("Moon patches · kilometers").transform;
            patchRoot.SetParent(transform,false);
            for(int face=0;face<6;face++) leaves.Add(Create(face,0,-1,-1,2,null));
            cam=new GameObject("Moon review camera").AddComponent<Camera>();
            cam.transform.SetParent(transform,false);
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.005f,.007f,.015f);
            cam.fieldOfView=48; cam.farClipPlane=10000;
            ready=true; PositionCamera();
        }
        Tile Create(int face,int depth,float x,float y,float size,Tile parent)
        {
            var node=new Tile {face=face,depth=depth,x=x,y=y,size=size,parent=parent,
                center=MoonTerrain.Surface(MoonTerrain.Direction(face,x+size/2,y+size/2),samples)};
            node.go=new GameObject("Face "+face+" · detail "+depth);
            node.go.transform.SetParent(patchRoot,false);
            node.mesh=MoonTerrain.Patch(face,x,y,size,samples);
            node.go.AddComponent<MeshFilter>().sharedMesh=node.mesh;
            node.go.AddComponent<MeshRenderer>().sharedMaterial=material;
            return node;
        }
        float Distance(Tile node)
        {
            return Vector3.Distance(cam.transform.localPosition,node.center);
        }
        float Span(Tile node) => node.size*MoonTerrain.RadiusKm;
        void Refine()
        {
            // Hysteresis prevents rapid toggling. Build at most four new meshes per frame.
            for(int i=leaves.Count-1;i>=0;i--)
            {
                Tile p=leaves[i].parent;
                if(p==null || Distance(p)<Span(p)*1.8f) continue;
                bool all=true;
                foreach(Tile c in p.children) all &= c.children==null;
                if(!all) continue;
                p.go.SetActive(true);
                foreach(Tile c in p.children)
                {
                    c.go.SetActive(false);
                    leaves.Remove(c);
                    Destroy(c.mesh); Destroy(c.go);
                }
                p.children=null; leaves.Add(p);
                break;
            }

            Tile best=null; float score=1.35f;
            foreach(Tile node in leaves)
            {
                if(!MoonTerrain.CanSplit(leaves.Count,node.depth)) continue;
                float d=Distance(node)/Span(node);
                Vector3 ray=node.center.normalized;
                // Horizon margin permits adjacent visible patches without refining the far side.
                if(Vector3.Dot(ray,cam.transform.localPosition.normalized)<.50f) continue;
                if(d<score) {best=node;score=d;}
            }
            if(best==null) return;
            float h=best.size/2;
            best.children=new Tile[4];
            for(int i=0;i<4;i++) best.children[i]=Create(best.face,best.depth+1,
                best.x+(i%2)*h,best.y+(i/2)*h,h,best);
            leaves.AddRange(best.children);
            leaves.Remove(best);
            best.go.SetActive(false);
        }
        void PositionCamera()
        {
            float x=longitude*Mathf.Deg2Rad,y=latitude*Mathf.Deg2Rad;
            Vector3 up=new Vector3(Mathf.Cos(y)*Mathf.Cos(x),Mathf.Sin(y),Mathf.Cos(y)*Mathf.Sin(x));
            Vector3 north=(Vector3.up-up*up.y).normalized;
            Vector3 surface=MoonTerrain.Surface(up,samples);
            Vector3 view=oblique ? (-up*.48f+north*.88f).normalized : -up;
            cam.transform.localPosition=surface+up*altitude;
            cam.transform.localRotation=Quaternion.LookRotation(view,north);
            cam.nearClipPlane=Mathf.Max(.013f,altitude*.02f);
            Refine();
        }
        void FlyTo(float target)
        {
            from=altitude; to=target; transition=0;
        }
        void Update()
        {
            if(!ready) return;
            if(Input.GetKeyDown(KeyCode.Space)) FlyTo(altitude>70?Low:Orbit);
            if(Input.GetKeyDown(KeyCode.V)) oblique=!oblique;
            if(Input.GetKeyDown(KeyCode.T)) {longitude=-11.2f;latitude=-43.3f;FlyTo(14);}
            if(Input.GetKeyDown(KeyCode.R)) {longitude=-24;latitude=12;oblique=false;FlyTo(Orbit);}
            if(Input.GetMouseButton(1))
            {
                Vector3 m=Input.mousePosition;
                if(hadMouse)
                {
                    float scale=Mathf.Lerp(.006f,.18f,Mathf.InverseLerp(0,Orbit,altitude));
                    longitude=Mathf.Repeat(longitude+(m.x-previousMouse.x)*scale+180,360)-180;
                    latitude=Mathf.Clamp(latitude-(m.y-previousMouse.y)*scale,-88,88);
                }
                previousMouse=m;hadMouse=true;
            }
            else hadMouse=false;
            float scroll=Input.mouseScrollDelta.y;
            if(scroll!=0) {transition=1;altitude=Mathf.Clamp(altitude*Mathf.Exp(-scroll*.22f),Low,High);}
            if(transition<1)
            {
                transition=Mathf.Min(1,transition+Time.unscaledDeltaTime*.55f);
                altitude=Mathf.Exp(Mathf.Lerp(Mathf.Log(from),Mathf.Log(to),Mathf.SmoothStep(0,1,transition)));
            }
            PositionCamera();
        }
        void OnGUI()
        {
            if(!ready)return;
            GUI.Box(new Rect(14,14,352,111),"O’NEILL  /  MOON PLANET PROTOTYPE");
            GUI.Label(new Rect(25,42,335,20),$"{altitude:F1} km above sampled terrain · {ActivePatches}/{MoonTerrain.PatchCap} patches");
            GUI.Label(new Rect(25,62,335,20),$"{latitude:F2}° lat  /  {longitude:F2}° lon   ·   NASA LRO");
            GUI.Label(new Rect(25,82,335,20),"RMB drag • Scroll • V oblique • T Tycho • R reset");
            if(GUI.Button(new Rect(14,132,179,27), altitude>70?"Descend  (Space)":"Return to orbit  (Space)"))
                FlyTo(altitude>70?Low:Orbit);
        }
        void OnDestroy()
        {
            // Ancestors retain their meshes only while their detail subtree is active.
            var seen=new HashSet<Tile>();
            foreach(var leaf in leaves)
                for(Tile t=leaf;t!=null && seen.Add(t);t=t.parent)
                    if(t.mesh)Destroy(t.mesh);
            if(material)Destroy(material);
            if(albedo)Destroy(albedo);
        }
    }
}
