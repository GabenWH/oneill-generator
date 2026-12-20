using System;
using System.Collections.Generic;
using GraceLunarOrbit;
using UnityEngine;

[Serializable]
public sealed class HabitatOrbit
{
    public CylinderDesign cylinder;
    public bool spawn = true;
    [Header("Physical circular orbit")]
    [Min(1)] public float altitudeMetres = 100000;
    public float inclinationDegrees = 20, nodeDegrees, phaseDegrees = 210;
    [Tooltip("Fixed inertial attitude before local +Z spin")]
    public Vector3 attitudeDegrees;
    [Tooltip("Rate comes from cylinder surface gravity and radius")]
    public float spinPhaseDegrees;
    [Header("Presentation only")]
    public bool closeMoon = true;
    [Min(1)] public float visualClearanceMetres = 4000;

    public Quaternion Plane => Quaternion.AngleAxis(nodeDegrees, Vector3.forward) *
        Quaternion.AngleAxis(inclinationDegrees, Vector3.right);
    public Quaternion Attitude => Quaternion.Euler(attitudeDegrees);
    public double Extent => cylinder.Extent(Vector3.Dot(Plane * Vector3.forward, Attitude * Vector3.forward));
    public double PhysicalRadius => LunarOrbitMath.MoonRadius + altitudeMetres;
    public double DisplayRadius => closeMoon ? LunarOrbitMath.MoonRadius + visualClearanceMetres + Extent : PhysicalRadius;

    public static Vector3 Position(Quaternion plane, double angle, double radiusMetres)
    {
        return plane * new Vector3((float)(radiusMetres * Math.Cos(angle)),
            (float)(radiusMetres * Math.Sin(angle)), 0);
    }

    public Pose Evaluate(double seconds, double displayRadius)
    {
        double phase = LunarOrbitMath.Angle(phaseDegrees * Math.PI / 180,
            LunarOrbitMath.AngularSpeed(LunarOrbitMath.MoonMu, PhysicalRadius), seconds);
        double spin = LunarOrbitMath.Angle(spinPhaseDegrees * Math.PI / 180,
            LunarOrbitMath.SpinRate(cylinder.surfaceGravity, cylinder.radius), seconds);
        return new Pose(Position(Plane, phase, displayRadius),
            Attitude * Quaternion.AngleAxis((float)(spin * 180 / Math.PI), Vector3.forward));
    }
}

[DisallowMultipleComponent]
public sealed class Moon : MonoBehaviour
{
    public List<HabitatOrbit> cylinders = new List<HabitatOrbit>();
    public CylinderDesign flightCylinder;
    public Vector3 directionToSunInertial = new Vector3(-.8660254f, -.5f, .25f);
    [Range(0,1)] public float nightAmbient = .18f;
    [Range(0,.2f)] public float moonFill = .04f;
    public double startSeconds;
    public Shader orbitShellShader;

    public HabitatOrbit Flight => cylinders.Find(e => e.spawn && e.cylinder == flightCylinder);

    public string ValidateLayout()
    {
        var seen = new HashSet<CylinderDesign>();
        foreach (var e in cylinders)
        {
            var c = e.cylinder;
            if (!c || c.transform.parent != transform) return "Each entry needs a direct cylinder child of this Moon.";
            if (!seen.Add(c)) return "Duplicate cylinder reference. Create a new instance for each slot.";
            if (!e.spawn) continue;
            var islands=c.GetComponentsInChildren<HarborIsland>();
            if (islands.Length>1) return "Only one harbor island per cylinder.";
            if (islands.Length==1 && islands[0].enabled && islands[0].Problem!=null) return islands[0].Problem;
            if (c.radius <= c.terrainAmplitude || c.length <= 0 || c.surfaceGravity <= 0 ||
                c.capReferenceRadius <= 0 || e.altitudeMetres <= 0 || e.visualClearanceMetres <= 0)
                return "Check positive dimensions, gravity, altitude and clearance. Terrain must fit inside the radius.";
            if (c.endCapPrefab && (c.endCapPrefab.scene.IsValid() ||
                c.endCapPrefab.GetComponentsInChildren<MeshFilter>(true).Length == 0))
                return "Select an end-cap prefab asset containing static meshes.";
            if (!e.closeMoon && e.altitudeMetres <= e.Extent) return "Physical orbit intersects the swept shell envelope.";
        }
        if (!flightCylinder || Flight == null) return "Choose an enabled flight cylinder before Play.";
        if (cylinders.FindAll(e => e.spawn).Count > 1 && !orbitShellShader) return "Missing orbit shell shader.";
        return null;
    }
}
