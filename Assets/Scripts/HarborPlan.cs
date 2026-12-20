using System;
using System.Numerics;
using static System.Math;

// Chart coordinates in metres: x runs around the cylinder, +y is inward,
// +z looks along the axis towards the positive end dome.
[Serializable]
public sealed class HarborPlan
{
    [Serializable]
    public struct GardenEdit
    {
        public int slot;
        public float along, inland, yaw;
        public bool hide;
    }
    public GardenEdit[] gardenEdits=Array.Empty<GardenEdit>();
    public bool waterfront, useT01;
    public float quayZ=-95, serviceSeconds=136.25f;
    public float ChartX(float s)=>81-s+landingX;
    public float ChartZ(float x)=>x-549+quayZ;

    public float angle = 30, inset = 780;
    public float width = 312, height = 2.2f;
    public float landingX = -5, promenadeZ = -55, streetZ = -18, bluffX = 4;
    public const float Depth = 110;

    public string Error(float radius, float length, int stripes)
    {
        foreach(float value in new[]{quayZ,serviceSeconds,angle,inset,width,height,landingX,promenadeZ,streetZ,bluffX})
            if (float.IsNaN(value) || float.IsInfinity(value)) return "Use finite island settings.";
        if (waterfront && gardenEdits!=null)
        {
            int used=0;
            foreach(var edit in gardenEdits)
            {
                if(edit.slot<0 || edit.slot>=17 || (used & (1<<edit.slot))!=0)
                    return "Use each garden slot 0–16 only once.";
                used|=1<<edit.slot;
                if(!(Abs(edit.along)<=.5f && Abs(edit.inland)<=.5f && Abs(edit.yaw)<=360))
                    return "Keep garden offsets within half a metre and yaw within ±360 degrees.";
            }
        }
        if (waterfront && (quayZ+771>inset-90 || quayZ-789<inset-length+90))
            return "Leave 90 m at each end of the Waterfront district.";
        if (width<280 || width>340 || height<1.8f || height>2.4f)
            return "Width must be 280–340 m and terrace height 1.8–2.4 m.";
        if (Abs(landingX)>8 || Abs(bluffX)>8 || promenadeZ< -60 || promenadeZ> -50 ||
            streetZ< -22 || streetZ> -14) return "Keep anchors inside the marked ranges.";
        if (inset<560 || length-inset<560 || inset>length/2)
            return "Keep at least 560 m from the positive cap and stay in its half.";
        float sector=180f/stripes;
        float local=(angle%(2*sector)+2*sector)%(2*sector);
        if (radius<1200 || Min(local,sector-local)*PI/180*radius<(waterfront?800:width/2+250))
            return "Place the island inside a land stripe, away from glazing and the rim.";
        return null;
    }

    public float Height(float x, float z)
    {
        float a=x/(width*.5f), b=z/Depth;
        float q=(float)Sqrt(Sqrt(a*a*a*a+b*b*b*b));
        float bluff=Min(3,Max(0,(z-12)*.055f));
        return Max(-14,Min(height+bluff, (.9f-q)*(q>.9f ? 58 : 22)));
    }

    public float RouteX(float z) => z<streetZ ? landingX :
        landingX+(bluffX-landingX)*Min(1,(z-streetZ)/(65-streetZ));

    public float Route(float z)
    {
        float y=height+.16f+Min(3,Max(0,(z-12)*.055f));
        return z< -92 ? .75f+(y-.75f)*Max(0,(z+116)/24) : y;
    }

    public Vector3 Wrap(float x,float y,float z,float radius,float length)
    {
        double theta=angle*PI/180+x/radius;
        return new Vector3((float)((radius-y)*Cos(theta)),(float)((radius-y)*Sin(theta)),length/2-inset+z);
    }
}
