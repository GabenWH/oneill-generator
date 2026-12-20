using System;
using System.IO;
using System.Linq;
using static System.Math;
static void Check(bool ok,string msg) { if (!ok) throw new Exception(msg); }
var p = new HarborPlan();
Check(p.Error(4000,32000,3)==null,"default placement");
Check(p.Error(4000,1200,3)!=null && p.Error(4000,32000,12)!=null,"cap and stripe constraints");
p.angle = 90;
Check(p.Error(4000,32000,3)!=null,"glass rejected");
p.angle = 30;
for(int i=0;i<=12;i++)
{
    p.width=280+5*i;
    p.height=1.8f+i*.05f;
    p.landingX=i-6; p.bluffX=6-i;
    Check(p.Height(0,0)>0 && p.Height(0,-112)<0 && p.Height(0,107)<0,"island water");
    Check(p.Height(0,67)>p.Height(0,0)+2,"bluff");
    for(float z=-116;z<67;z+=.25f)
    {
        float h=p.Route(z);
        Check(Abs(h-p.Route(z+.25f))/.25f < .081,"walk grade at "+z);
        Check(h>=p.Height(p.RouteX(z),z)-.015,"buried path at "+z);
        Check(h>.4f,"submerged path");
    }
    var a=p.Wrap(100,3,12,4000,32000);
    Check(Abs(Sqrt(a.X*a.X+a.Y*a.Y)-3997)<.001 && a.Z==16012-p.inset,"radial placement");
}
p=new HarborPlan();
var g=new HarborGeometry(p);
var h2=new HarborGeometry(p);
Check(g.faces.SequenceEqual(h2.faces) && g.props.SequenceEqual(h2.props),"repeatable geometry");
foreach(var f in g.faces)
{
    // A single 184 m straight chord would float a metre above the curved road.
    foreach(var edge in new[]{f.a-f.b,f.b-f.c,f.c-f.a})
        Check(Abs(edge.X)<=8.01f,"unsegmented curved cross-section");
}
Check(g.faces.Count>1000 && g.faces.Count<50000 && g.props.Count<=20,"budget");
int propUnique=1668+320+968;
int propPlaced=g.props.Sum(item=>item.id switch {33=>1668,64=>320,149=>968,_=>throw new Exception()});
Check(g.faces.Count+propUnique==39754 && g.faces.Count+propPlaced==48278 && g.props.Count+3==20,"geometry budget changed");
Check(g.props.Any(x=>x.id==33)&&g.props.Any(x=>x.id==64)&&g.props.Any(x=>x.id==149),"prop reuse");
Console.WriteLine($"PASS layout, water, route grades and deterministic regeneration. {g.faces.Count} triangles, {g.props.Count} shared prop placements");
foreach(var group in g.props.GroupBy(x=>x.id))Console.WriteLine($"{group.Key}: {group.Count()}");
foreach(var group in g.faces.GroupBy(x=>x.layer))Console.WriteLine($"layer {group.Key}: {group.Count()}");
if(args.Length>0)
{
    using var w=new BinaryWriter(File.Create(args[0]));
    w.Write(g.faces.Count);
    foreach(var f in g.faces) {
        foreach(var pt in new[]{f.a,f.b,f.c}){w.Write(pt.X);w.Write(pt.Y);w.Write(pt.Z);}
        w.Write(f.color);
    }
    foreach(var item in g.props){w.Write(item.id);w.Write(item.x);w.Write(item.y);w.Write(item.z);}
}
