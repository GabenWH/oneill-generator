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
        Require(start.ActiveCamera.transform.IsChildOf(start.Walker.transform) &&
            start.Origin.player == start.Walker.transform, "Camera or floating origin follows the wrong actor.");
        CheckView();
        Debug.Log("HARBOR_LANDED_PASS");
    }

    [MenuItem("Tools/O'Neill/Check boarded Harbor start")]
    public static void Boarded()
    {
        var start = UnityEngine.Object.FindObjectOfType<HarborBoarding>();
        Require(Application.isPlaying && start && start.Phase == HarborBoarding.Mode.Seated,
            "First walk to the craft and press F without starting it.");
        Require(start.Drone.isKinematic && !start.Flight.enabled && !start.Walker.enabled &&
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
        Require(Camera.allCameras.Count(c => c.CompareTag("MainCamera") && c.isActiveAndEnabled)==1 &&
            UnityEngine.Object.FindObjectsOfType<AudioListener>().Count(a => a.isActiveAndEnabled)==1,
            "Expected exactly one active gameplay camera and audio listener.");
    }
}
