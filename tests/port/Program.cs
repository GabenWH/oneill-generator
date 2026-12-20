using System;
using System.IO;
using System.Globalization;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
var rail=new HarborRail(File.ReadAllBytes("Assets/Resources/HarborRail.bytes"));
int samples=0;
foreach(var row in File.ReadLines("tests/port/schedule.tsv")){
    var fields=row.Split('\t');
    var car=rail.At(double.Parse(fields[0]));
    if(Math.Abs(car.X-double.Parse(fields[1]))>.001 || Math.Abs(car.S-double.Parse(fields[2]))>.001 ||
        car.Stop!=int.Parse(fields[3]) || car.Direction!=int.Parse(fields[4]))throw new Exception(row);
    samples++;
}
var ride=new HarborRail.Rider();
var start=rail.At(137);
if(start.Stop!=2 || ride.Act(start,8) || !ride.Act(start,4) || ride.Act(start,4) ||
   ride.Act(rail.At(180),0) || !ride.Act(rail.At(210),0) || ride.OnBoard) throw new Exception("Ride");
Console.WriteLine($"Passed {samples} source poses and boarding sequence");
var plan=new HarborPlan{waterfront=true};
if(plan.Error(4000,32000,3)!=null || plan.ChartZ(1320)>plan.inset-90 ||
   plan.ChartX(81)!=plan.landingX)throw new Exception("district placement");
plan.quayZ=0;
if(plan.Error(4000,32000,3)==null)throw new Exception("cap clearance");
plan.quayZ=-95;
double last=0;
for(int i=0;i<5;i++){
    var stop=rail.Station(i);
    var pt=plan.Wrap(plan.ChartX(stop.S),.59f,plan.ChartZ(stop.X),4000,32000);
    if(stop.Distance<last || Math.Abs(Math.Sqrt(pt.X*pt.X+pt.Y*pt.Y)-3999.41)>.001)
        throw new Exception("Station "+i);
    Console.WriteLine($"{rail.Names[i]} {stop.X}, {stop.S}");
    last=stop.Distance;
}
if(Math.Abs(last-rail.Station(0).Distance-1416.152256)>.001)throw new Exception("length");
for(int i=0;i<54800;i++){
    var pose=rail.At(i*.01);
    var next=rail.At(i*.01+.01);
    if(Math.Abs(pose.Distance-next.Distance)>.087)throw new Exception("speed");
}
plan.gardenEdits=new[]{new HarborPlan.GardenEdit{slot=4,inland=.2f}};
if(plan.Error(4000,32000,3)!=null)throw new Exception("valid garden");
plan.gardenEdits=new[]{plan.gardenEdits[0],plan.gardenEdits[0]};
if(plan.Error(4000,32000,3)==null)throw new Exception("duplicate garden");
