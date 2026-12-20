using System;
using System.IO;

// Waterfront's sampled track and phase table. Times are seconds on the local
// service clock, independent of the cylinder's physical orbital clock.
public sealed class HarborRail
{
    public readonly struct Pose
    {
        public readonly float X,S;
        public readonly double Distance;
        public readonly int Stop,Direction,Next;
        public Pose(double x,double s,double distance,int stop,int direction,int next)
        {
            X=(float)x; S=(float)s; Distance=distance; Stop=stop; Direction=direction; Next=next;
        }
    }

    public sealed class Rider
    {
        public bool OnBoard { get; private set; }
        int boarded=-1;
        public bool CanLeave(Pose car)=>OnBoard && car.Stop>=0 && car.Stop!=boarded;
        public bool Act(Pose car,float metres)
        {
            if(car.Stop<0 || (OnBoard ? car.Stop==boarded : metres>=8)) return false;
            OnBoard=!OnBoard;
            boarded=OnBoard?car.Stop:-1;
            return true;
        }
        public void Tick(Pose car) { if(car.Stop<0) boarded=-1; }
    }

    readonly double[] x,s,arc,stops;
    public readonly string[] Names;
    readonly (double end,int from,int to,int direction)[] phases;

    public HarborRail(byte[] bytes)
    {
        using var r=new BinaryReader(new MemoryStream(bytes));
        int n=r.ReadInt32();
        x=new double[n]; s=new double[n]; arc=new double[n];
        for(int i=0;i<n;i++) { x[i]=r.ReadDouble(); s[i]=r.ReadDouble(); arc[i]=r.ReadDouble(); }
        n=r.ReadInt32();
        Names=new string[n]; stops=new double[n];
        for(int i=0;i<n;i++) { Names[i]=new string(r.ReadChars(r.ReadInt32())); stops[i]=r.ReadDouble(); }
        phases=new (double,int,int,int)[r.ReadInt32()];
        for(int i=0;i<phases.Length;i++)
            phases[i]=(r.ReadDouble(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
    }

    public Pose Station(int i)=>Along(stops[i],i,1,i);

    public Pose Along(double distance,int stop=-1,int direction=1,int next=-1)
    {
        double d=Math.Max(0,Math.Min(arc[arc.Length-1],distance));
        int lo=1,hi=arc.Length-1;
        while(lo<hi) { int mid=(lo+hi)/2; if(arc[mid]<d) lo=mid+1; else hi=mid; }
        double t=(d-arc[lo-1])/(arc[lo]-arc[lo-1]);
        return new Pose(x[lo-1]+(x[lo]-x[lo-1])*t,s[lo-1]+(s[lo]-s[lo-1])*t,d,stop,direction,next);
    }

    public Pose At(double time)
    {
        double period=phases[phases.Length-1].end;
        double t=(time%period+period)%period;
        int i=0;
        while(i<phases.Length-1 && t>=phases[i].end) i++;
        var p=phases[i];
        double start=i==0?0:phases[i-1].end;
        double u=(t-start)/(p.end-start);
        double ease=u<.1?u*u/.18:u>.9?1-(1-u)*(1-u)/.18:(u-.05)/.9;
        return Along(stops[p.from]+(stops[p.to]-stops[p.from])*ease,p.from==p.to?p.from:-1,p.direction,p.to);
    }
}
