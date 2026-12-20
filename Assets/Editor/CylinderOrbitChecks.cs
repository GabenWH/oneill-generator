using System;
using GraceLunarOrbit;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class CylinderOrbitChecks
{
    [MenuItem("Tools/O'Neill/Check lunar lighting in Play Mode")]
    public static void Run()
    {
        Require(Application.isPlaying && SceneManager.GetActiveScene().path == "Assets/Scenes/SampleScene.unity",
            "Open SampleScene and press Play first.");
        var orbit = UnityEngine.Object.FindObjectOfType<LunarOrbitSky>();
        Require(orbit && orbit.enabled && orbit.habitatCamera == Camera.main, "Flight camera binding");
        var sun = orbit.sunlight;
        var shadows = sun.GetComponent<CylinderSunShadows>();
        Require(shadows && shadows.sun == sun && RenderSettings.sun == sun, "Shared Sun");
        Require(RenderSettings.skybox.shader == orbit.skyShader && orbit.skyShader.isSupported, "Sky shader");
        Require(orbit.earthMap && RenderSettings.skybox.GetTexture("_EarthMap") == orbit.earthMap &&
            orbit.earthMap.isDataSRGB, "Earth panorama");
        CheckImportedMap(orbit.lunarColor, "Albedo2048x1024", 2048, 1024, 3);
        CheckImportedMap(orbit.lunarElevation, "Lola1440x720", 1440, 720, 2);
        var map = RenderSettings.skybox.GetTexture("_MoonMap") as Texture2D;
        var heights = RenderSettings.skybox.GetTexture("_Elevation") as Texture2D;
        Require(map && map.width == 2048 && map.height == 1024 && map.mipmapCount == 12 &&
            map.format == TextureFormat.RGB24 && map.isDataSRGB && map.wrapModeU == TextureWrapMode.Repeat &&
            map.wrapModeV == TextureWrapMode.Clamp, "LROC albedo or wrapping");
        Require(heights && heights.width == 1440 && heights.height == 720 && heights.mipmapCount == 11 &&
            !heights.isDataSRGB && heights.format == TextureFormat.R16, "LOLA elevation");
        Require(sun.shadows != LightShadows.None && QualitySettings.shadows != ShadowQuality.Disable &&
            QualitySettings.shadowDistance > 0, "Enable real-time shadows for this check.");
        var world = orbit.world.transform;
        var localCamera = world.InverseTransformPoint(orbit.habitatCamera.transform.position);
        double original = orbit.simulationSeconds;
        Func<double, float> Sample = seconds =>
        {
            orbit.simulationSeconds = seconds;
            orbit.ApplyPose();
            orbit.habitatCamera.Render(); // exercise real pre-cull shadow refresh
            Vector3 direction = -sun.transform.forward;
            Vector3 disc = RenderSettings.skybox.GetVector("_SunDirection");
            Require(Vector3.Dot(disc, direction) > .99999f, "Disc and directional light disagree");
            Require(Mathf.Abs(RenderSettings.skybox.GetFloat("_SunVisibility") - orbit.SunVisibility) < .0001f, "Stale Sun halo");
            if (sun.intensity > 0)
            {
                Vector3 published = Shader.GetGlobalVector("_CylinderShadowSunDirection");
                Require(Vector3.Dot(direction, published) > .99999f, "Stale shadow direction");
                Require(sun.GetCommandBuffers(LightEvent.AfterShadowMap).Length > 0, "Missing atlas capture");
            }
            return shadows.HousingTransmission(world.position, direction);
        };
        try
        {
            Require(Sample(0) > .9f && sun.intensity > 1f, "Initial sunlight through glass");
            CheckEarth(false);
            Vector3 start = orbit.StationPositionKm;
            Vector3 moon = RenderSettings.skybox.GetVector("_MoonCenterKm");
            Vector3 offset = (orbit.habitatCamera.transform.position - world.position) / 1000f;
            Require(Math.Abs((moon + offset).magnitude * 1000 - orbit.SkyDistanceMetres) < 1, "Sky scale");
            Require(Math.Abs(start.magnitude * 1000 - orbit.OrbitRadius) < 1, "Physical orbit scale");
            Color day = RenderSettings.ambientSkyColor;
            Require(Sample(Math.PI / (3 * orbit.world.AngularVelocity)) == 0, "Land after 60 degrees of spin");
            Sample(orbit.OrbitPeriodSeconds / 2);
            CheckEarth(true);
            Require((start + orbit.StationPositionKm).magnitude < .01f, "Opposite orbital position");
            Require(sun.intensity == 0 && Shader.GetGlobalFloat("_CylinderHousingAvailable") == 0 &&
                sun.GetCommandBuffers(LightEvent.AfterShadowMap).Length == 0, "Eclipse shadow shutdown");
            Require(RenderSettings.ambientSkyColor.maxColorComponent < day.maxColorComponent, "Night ambient");
            Sample(orbit.OrbitPeriodSeconds);
            CheckEarth(false);
            Require((start - orbit.StationPositionKm).magnitude < .01f && sun.intensity > 1f, "Daylight recovery");
            Require((world.InverseTransformPoint(orbit.habitatCamera.transform.position) - localCamera).magnitude < .001f,
                "Orbit moved the flight camera relative to the cylinder");
            Debug.Log("SampleScene lunar orbit, glass/land transmission, eclipse and Sun recovery passed.");
        }
        finally
        {
            orbit.simulationSeconds = original;
            orbit.ApplyPose();
            shadows.Refresh();
        }
    }

    private static void CheckImportedMap(TextAsset asset, string name, int width, int height, int bytesPerPixel)
    {
        Require(asset && asset.name == name, $"Missing or incorrect lunar binding for {name}");
        int actual = asset.GetData<byte>().Length;
        int expected = width * height * bytesPerPixel;
        Require(actual == expected, $"{name}: imported {actual} bytes, expected {expected}");
        Debug.Log($"{name}: imported {actual} bytes ({width}x{height}, {bytesPerPixel} bytes/pixel, base level only).");
    }

    private static void CheckEarth(bool hidden)
    {
        var sky = RenderSettings.skybox;
        Vector3 moon = sky.GetVector("_MoonCenterKm"), earth = sky.GetVector("_EarthDirection");
        float radius = Mathf.Asin(sky.GetFloat("_EarthSinRadius")) * Mathf.Rad2Deg;
        float limb = Mathf.Asin(sky.GetFloat("_MoonRadiusKm") / moon.magnitude) * Mathf.Rad2Deg;
        float separation = Vector3.Angle(moon, earth);
        Require(radius > .93f && radius < .97f, "Earth angular radius");
        Require(hidden ? separation + radius < limb : separation - radius > limb, "Earth occultation geometry");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
