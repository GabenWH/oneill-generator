using System.Numerics;

// Positive X is look-relative right. Reproject every frame as local up rotates.
public static class HarborStride
{
    public static Vector3 Step(Vector3 up,Vector3 heading,bool w,bool a,bool s,bool d,float seconds)
    {
        var forward=Vector3.Normalize(heading-up*Vector3.Dot(heading,up));
        var right=Vector3.Cross(up,forward);
        var v=forward*((w?1:0)-(s?1:0))+right*((d?1:0)-(a?1:0));
        return v*(3.4f*seconds/System.Math.Max(1,v.Length()));
    }

    public static bool Support(float aboveSea,float rise,float normalDot)
        =>aboveSea>.06f && rise>=-.32f && rise<=.26f && normalDot>=.72f;
}
