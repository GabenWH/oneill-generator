using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class HarborBoardingChecks
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [MenuItem("Tools/O'Neill/Check landed Harbor start")]
    public static void Parked()
    {
        Require(Application.isPlaying, "Open SampleScene and enter Play Mode.");
        HarborChecks.Entry();
        var start = UnityEngine.Object.FindObjectOfType<HarborBoarding>();
        Require(start && start.Phase == HarborBoarding.Mode.Walking, "Expected landed Harbor start.");
        Require(start.Drone.isKinematic && !start.Flight.enabled &&
            !start.Gravity.enabled && start.Rig.fanPower == 0, "Parked physics or fans enabled.");
        Require(start.GearBound, "The current prefab's three landing gear hinges did not bind.");
        Require(start.GearContactSpread < .03f, "Gear must touch the same support plane.");
        Require(start.ActiveCamera.transform.IsChildOf(start.Walker) &&
            start.Origin.player == start.Walker, "Camera or floating origin follows the wrong actor.");
        CheckView();
        Debug.Log("HARBOR_LANDED_PASS");
    }

    [MenuItem("Tools/O'Neill/Check radial Harbor walking")]
    public static void Walking()
    {
        Parked();
        var start=UnityEngine.Object.FindObjectOfType<HarborBoarding>();
        Require(!start.Riding,"Disembark before checking the pad.");
        var walker=start.Walker;
        var pose=new Pose(walker.position,walker.rotation);
        var pad=start.Pad;
        Vector3 spawn=pad.position+pad.up*.515f-pad.right*5;
        try
        {
            Physics.SyncTransforms();
            foreach(int angle in new[]{0,45,90,180,270})
            foreach(char key in "wasd")
            {
                var heading=Quaternion.AngleAxis(angle,pad.up)*pad.right;
                walker.SetPositionAndRotation(spawn,Quaternion.LookRotation(heading,pad.up));
                Vector3 axis=key=='w'?walker.forward:key=='s'?-walker.forward:key=='d'?walker.right:-walker.right;
                for(int i=0;i<12;i++)
                    Require(start.Advance(key=='w',key=='a',key=='s',key=='d',1f/60),
                        $"Blocked {key} at yaw {angle}, step {i}");
                Require(Vector3.Dot(walker.position-spawn,axis)>.64f &&
                    Mathf.Abs(Vector3.Dot(walker.position-spawn,pad.up))<.02f,
                    $"Unexpected displacement {key}, yaw {angle}");
            }
            walker.SetPositionAndRotation(spawn,Quaternion.LookRotation(pad.right,pad.up));
            for(int i=0;i<36;i++) Require(start.Advance(false,false,true,false,1f/60),"Cannot leave pad");
            Require(Vector3.Dot(walker.position-spawn,pad.right)<-1.95f,"Pad edge veto");
            for(int i=0;i<36;i++) Require(start.Advance(true,false,false,false,1f/60),"Cannot step onto pad");
            Require(Vector3.Distance(walker.position,spawn)<.08f,"Step return mismatch");
            for(int i=0;i<90;i++) start.Advance(true,false,false,false,1f/60);
            float travelled=Vector3.Dot(walker.position-spawn,pad.right);
            Require(travelled>2 && travelled<3.5f,$"Expected stop at drone hull, travelled {travelled}");
        }
        finally { walker.SetPositionAndRotation(pose.position,pose.rotation); }
        Debug.Log("HARBOR_WALK_PASS");
    }

    [MenuItem("Tools/O'Neill/Check boarded Harbor start")]
    public static void Boarded()
    {
        var start = UnityEngine.Object.FindObjectOfType<HarborBoarding>();
        Require(Application.isPlaying && start && start.Phase == HarborBoarding.Mode.Seated,
            "First walk to the craft and press F without starting it.");
        Require(start.Drone.isKinematic && !start.Flight.enabled && !start.Walker.gameObject.activeSelf &&
            start.ActiveCamera.transform.IsChildOf(start.Drone.transform) &&
            start.Origin.player == start.Drone.transform, "Boarding failed to hand off control or armed too soon.");
        CheckView();
        Debug.Log("HARBOR_BOARDED_PASS");
    }

    [MenuItem("Tools/O'Neill/Check airborne Harbor drone")]
    public static void Airborne()
    {
        var start = UnityEngine.Object.FindObjectOfType<HarborBoarding>();
        Require(Application.isPlaying && start && start.Phase == HarborBoarding.Mode.Flying,
            "Board and use Space to lift off, then clear the pad and allow one second for retraction.");
        Require(!start.Drone.isKinematic && start.Flight.enabled && start.Gravity.enabled &&
            start.ActiveCamera.transform.IsChildOf(start.Drone.transform) &&
            start.Origin.player == start.Drone.transform && start.GearRetracted,
            "Expected normal flight control, existing camera and origin, and gear retracted.");
        CheckView();
        Debug.Log("HARBOR_AIRBORNE_PASS");
    }

    static void CheckView()
    {
        Require(UnityEngine.Object.FindObjectsOfType<FloatingOrigin>().Length==1 &&
            Camera.allCameras.Count(c => c.CompareTag("MainCamera") && c.isActiveAndEnabled)==1 &&
            UnityEngine.Object.FindObjectsOfType<AudioListener>().Count(a => a.isActiveAndEnabled)==1,
            "Expected exactly one active gameplay camera and audio listener.");
    }
}
