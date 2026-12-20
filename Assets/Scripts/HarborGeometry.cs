using System.Collections.Generic;
using V = System.Numerics.Vector3;
using static System.Math;

// The same triangle stream drives the Scene preview, flight and offline review.
// 0 terrain, 1 solid architecture and paths, 2 small visual details.
public sealed class HarborGeometry
{
    public readonly List<(V a,V b,V c,int color,int layer)> faces = new List<(V,V,V,int,int)>();
    public readonly List<(int id,float x,float y,float z)> props = new List<(int,float,float,float)>();
    readonly HarborPlan p;

    public HarborGeometry(HarborPlan plan)
    {
        p=plan;
        Terrain();
        Streets();
        Town();
    }

    void Quad(V a,V b,V c,V d,int color,int layer=2)
    {
        faces.Add((a,b,c,color,layer));
        faces.Add((a,c,d,color,layer));
    }

    void Box(float x,float y,float z,float w,float h,float d,int color,int layer=2)
    {
        V a=new V(x-w/2,y-h/2,z-d/2), b=a+V.UnitX*w, c=b+V.UnitZ*d, e=a+V.UnitZ*d, t=V.UnitY*h;
        Quad(a,b,c,e,color,layer);
        Quad(a+t,e+t,c+t,b+t,color,layer);
        Quad(a,a+t,b+t,b,color,layer);
        Quad(b,b+t,c+t,c,color,layer);
        Quad(c,c+t,e+t,e,color,layer);
        Quad(e,e+t,a+t,a,color,layer);
    }

    void Terrain()
    {
        V Point(int i,int j)
        {
            float x=(i-52)*p.width/84, z=(j-48)*2.75f;
            return new V(x,p.Height(x,z),z);
        }
        for(int j=0;j<96;j++)
        for(int i=0;i<104;i++)
        {
            V a=Point(i,j), b=Point(i,j+1), c=Point(i+1,j+1), d=Point(i+1,j);
            int color=a.Y<.85f ? 0xe6c68d : a.Y<1.6f ? 0xc9b77a : a.Z>62 ? 0x899559 : 0x9ca967;
            Quad(a,b,c,d,color,0);
        }
    }

    void Streets()
    {
        // Adapted from HarborTownLayout.BuildTown at 2696595.
        float y=p.height, street=p.streetZ, deck=p.promenadeZ;
        Box(0,y+.045f,street,184,.09f,7.2f,0xbab19b,1);
        Box(0,y+.065f,street-11,49,.13f,18,0xc58a65,1);
        Box(0,y+.06f,deck,154,.12f,5.3f,0xa27954,1);
        for(int x=-76;x<=76;x+=2)
            Box(x,y+.125f,deck,.045f,.01f,5.28f,0x785844);
        for(int side=-1;side<=1;side+=2)
        for(int i=0;i<5;i++)
        {
            float x=side*(15+i*14);
            Box(x,y+.86f,deck-2.5f,10,.13f,.16f,0xaa7350);
            foreach(int s in new[]{-1,1}) Box(x+s*4.7f,y+.49f,deck-2.5f,.14f,.85f,.15f,0x604538);
            if (i%2==0) props.Add((64,x,y+.12f,deck+2.1f));
            Box(x,y+.36f,deck+4,3,.48f,.75f,0x815741,1);
            Box(x,y+.76f,deck+4.33f,3,.45f,.12f,0x975b38);
        }
        V Path(float z,float side) => new V(p.RouteX(z)+side*2.4f,p.Route(z),z);
        for(int i=-116;i<68;i++)
        {
            V a=Path(i,-1),b=Path(i+1,-1),c=Path(i+1,1),d=Path(i,1);
            int col=i<deck ? (i%2==0 ? 0xb88960 : 0xae805c) : 0xdbc59b;
            Quad(a,b,c,d,col,1);
            V t=V.UnitY*.23f;
            Quad(a-t,b-t,b,a,0x744632,1);
            Quad(c-t,d-t,d,c,0x744632,1);
            if (i>=-75 || i%5!=0) continue;
            foreach(int side in new[]{-1,1}) Box(p.landingX+side*2.25f,p.Route(i)-2,i,.28f,5,.28f,0x644638,1);
        }
        props.Add((149,p.landingX,.75f,-114.6f));
        Box(p.landingX,.62f,-115,17,.24f,3,0x9e714c,1);
        for(int i=0;i<2;i++) Boat(p.landingX+(i==0?-6:6),-121,i==0?0xba503c:0x397c7c);
        Box(p.bluffX,y+3,68,16,.4f,6,0xcdbb8e,1);
        for(int s=-1;s<=1;s+=2)
        {
            Box(p.bluffX+s*7.8f,y+4.1f,68,.14f,.15f,6,0x704c38);
            for(int j=-1;j<=1;j++) Box(p.bluffX+s*7.8f,y+3.65f,68+j*2.8f,.14f,1,.14f,0x704c38);
        }
    }

    void Boat(float x,float z,int color)
    {
        Box(x,.28f,z,2.7f,.7f,7,color,1);
        Box(x,.67f,z,2.85f,.12f,7.2f,0xfce3ae);
        Box(x,1.24f,z+1,2,1.2f,2.5f,0xf4dfbc);
        Box(x,1.53f,z+1,2.04f,.46f,2.55f,0x305967);
        Box(x,1.93f,z+1,2.4f,.2f,2.9f,color);
        Box(x,2.96f,z+1,.08f,2.2f,.08f,0x674936);
    }

    void Town()
    {
        int[] plaster={0xd6a16c,0xc7b28b,0x789b85,0xc5927c,0xe1cea2,0xabb67b};
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=0;i<5;i++)
            {
                float x=side*(20+14*i);
                Building(x,p.streetZ+8,12,5.1f,plaster[(i+1+side)%6],i%2==0?0xa85542:0x5a8070,true);
                if (i%2==0) props.Add((64,x,p.height+.09f,p.streetZ-3.2f));
            }
            for(int i=0;i<2;i++) props.Add((33,side*(13+i*5),p.height+.13f,p.streetZ-12));
            for(int j=0;j<2;j++)
            for(int i=0;i<5;i++)
            {
                float x=side*(21+16*i), z=14+j*19+(i%2)*2;
                Building(x,z,7,3.3f,plaster[(i+j)%6],i%2==0?0x976548:0x76634e,false);
                Tree(x+5,z+4,4+i%3);
                Box(x,p.Height(x,z)-.12f,z-5.4f,10,.37f,.18f,0xe3d2ad);
            }
            for(int j=0;j<10;j++)
            {
                Tree(side*(27+j*6),p.promenadeZ+10+j%3,4+j%4);
                Tree(side*(15+j*6),50+j%4,4+j%3);
            }
        }
    }

    void Building(float x,float z,float w,float h,int body,int trim,bool shop)
    {
        float y=p.Height(x,z), f=z-3.5f;
        Box(x,y+h/2-.2f,z,w,h+.4f,7,body,1);
        Box(x,y+1.1f,f-.05f,1.2f,2.2f,.11f,0x434b45);
        for(int s=-1;s<=1;s+=2)
        {
            float u=x+s*w*.27f;
            Box(u,y+1.55f,f-.04f,w*.32f,1.61f,.1f,0xf4e2bc);
            Box(u,y+1.55f,f-.105f,w*.29f,1.39f,.055f,0x45645e);
            Box(u,y+1.55f,f-.15f,.09f,1.4f,.04f,0xf4e2bc);
        }
        if(shop)
        {
            Box(x,y+h+.13f,z,w+.3f,.26f,7.3f,trim,1);
            Box(x,y+2.85f,f-.65f,w-.17f,.22f,1.38f,trim);
            for(float i=-w/2+.35f;i<w/2-.2f;i+=.82f)
                Box(x+i,y+2.972f,f-.65f,.36f,.04f,1.38f,0xe8d4a6);
            Box(x,y+3.82f,f-.1f,6,.8f,.25f,trim);
            for(int k=-3;k<=3;k++) Box(x+k*.65f,y+3.82f,f-.26f,.38f,.4f,.09f,0xffedc6);
            return;
        }
        V a=new V(x-w/2-.35f,y+h,z-4), b=a+V.UnitX*(w+.7f), t=V.UnitZ*8;
        V peak=new V(x,y+h+1.6f,z-4);
        Quad(a,a+t,peak+t,peak,trim,1);
        Quad(peak,peak+t,b+t,b,trim,1);
        faces.Add((a,peak,b,body,1)); faces.Add((a+t,b+t,peak+t,body,1));
        Box(x+1.8f,y+h+1,z+1,.65f,1.95f,.7f,0x99553a);
    }

    void Tree(float x,float z,float size)
    {
        float y=p.Height(x,z);
        Box(x,y+size*.3f,z,.33f,size*.65f,.33f,0x795436);
        for(int i=0;i<7;i++)
        {
            V Rim(int k)=>new V(x+size*.35f*(float)Cos(k*2*PI/7),y+size*.57f,z+size*.35f*(float)Sin(k*2*PI/7));
            int green=i%2==0?0x637e42:0x829551;
            faces.Add((Rim(i),new V(x,y+size,z),Rim(i+1),green,2));
            faces.Add((Rim(i+1),new V(x,y+size*.32f,z),Rim(i),0x476841,2));
        }
    }
}
