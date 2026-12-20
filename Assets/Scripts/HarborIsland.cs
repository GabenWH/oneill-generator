using UnityEngine;

// Data only. The generated mesh hierarchy never owns the layout.
[DisallowMultipleComponent]
public sealed class HarborIsland : MonoBehaviour
{
    public HarborPlan plan = new HarborPlan();
    [InspectorName("Start Landed at Harbor")]
    public bool startAboveLanding = true;
    public CylinderDesign Design => transform.parent ? transform.parent.GetComponent<CylinderDesign>() : null;
    public string Problem => !Design ? "Parent the island directly to a cylinder." :
        plan == null ? "The serialized island plan is missing." :
        plan.Error(Design.radius, Design.length, Design.landStripes);

    public static Vector3 Point(HarborPlan p,float radius,float length,float x,float h,float z)
    {
        var v=p.Wrap(x,h,z,radius,length);
        return new Vector3(v.X,v.Y,v.Z);
    }

    public static Quaternion Facing(Vector3 point) =>
        Quaternion.LookRotation(Vector3.forward,new Vector3(-point.x,-point.y,0).normalized);
}
