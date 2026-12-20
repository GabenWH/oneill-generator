using System;
using static GraceLunarOrbit.LunarOrbitMath;
static void Check(bool ok) { if (!ok) throw new Exception("unsafe envelope or clock regression"); }
double period = OrbitalPeriod(MoonMu, OrbitRadius(MoonRadius, 100000));
Check(Math.Abs(period - 7066) < 1);
foreach (double tilt in new[]{0d, 20, 45, 89, 90, 135, 180})
{
    double t = tilt * Math.PI / 180;
    double bound = SweptExtent(4300, 16000, Math.Cos(t));
    Check(Math.Abs(bound - ProjectedExtent(4300,16000,tilt)) < 1e-6);
    if (tilt == 20) Check(Math.Abs(bound + 4000 - 13513) < 5);
    double cap = SweptExtent(5700, 19800, Math.Cos(t));
    Check(cap > bound);
    for (int i = 0; i < 3600; i++)
    {
        double z = Math.Abs(Math.Sin(t)*Math.Sin(i*Math.PI/1800));
        double radial = Math.Sqrt(1-z*z);
        Check(cap + 1e-6 >= radial*5700 + z*19800);
        Check(bound + 1e-6 >= radial*4300 + z*16000);
    }
}
Console.WriteLine("PASS swept shells and cap attachment bounds at 25,200 poses, 100 km clock");
