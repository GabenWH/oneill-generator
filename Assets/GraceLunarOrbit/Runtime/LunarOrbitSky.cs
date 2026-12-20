using System;
using UnityEngine;

namespace GraceLunarOrbit
{
    // After FloatingOrigin, before CylinderSunShadows (1400). Keep physics in the
    // co-rotating frame. Only the external sky and incident sunlight change.
    [DefaultExecutionOrder(1350), DisallowMultipleComponent]
    public sealed class LunarOrbitSky : MonoBehaviour
    {
        public ONeillWorld world;
        public Camera habitatCamera;
        public Light sunlight;
        public Shader skyShader;
        public Texture2D starfield;
        public Texture2D earthMap;
        // Illustrative Moon-to-Earth bearing, fixed over a flight. No ephemeris.
        private static readonly Vector3 EarthCenterInertialKm =
            new Vector3(-0.8660254f, 0.5f, -0.10f).normalized * 384400f;
        public TextAsset lunarColor, lunarElevation;
        private Texture2D albedo, elevation;

        // OneillMoonPlanet stores raw rows north first. Upload unchanged and
        // flip latitude in the shader. Only the LROC color data is sRGB.
        private static Texture2D LoadMap(TextAsset source, int width, int height, TextureFormat format, bool linear)
        {
            int bytesPerPixel = format == TextureFormat.RGB24 ? 3 : 2; // R16
            int expected = width * height * bytesPerPixel;
            if (!source || !SystemInfo.SupportsTextureFormat(format))
            {
                Debug.LogWarning($"Lunar {format} map missing or unsupported ({width}x{height}, {expected} bytes).");
                return null;
            }

            Texture2D texture = null;
            try
            {
                var bytes = source.GetData<byte>();
                if (bytes.Length != expected)
                {
                    Debug.LogWarning($"{source.name}: imported {bytes.Length} bytes, expected {expected} for {width}x{height} {format}.", source);
                    return null;
                }
                texture = new Texture2D(width, height, format, true, linear);
                texture.name = source.name;
                texture.wrapModeU = TextureWrapMode.Repeat;
                texture.wrapModeV = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                // Both raw assets contain only mip zero. Apply generates the rest.
                texture.SetPixelData(bytes, 0);
                texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
                return texture;
            }
            catch (Exception error) when (error is UnityException || error is ArgumentException ||
                                          error is InvalidOperationException)
            {
                if (texture) Destroy(texture);
                Debug.LogWarning($"Could not upload {source.name} ({format}): {error.Message}", source);
                return null;
            }
        }

        [Header("Circular orbit and inertial Sun")]
        [Min(1)] public float altitudeMetres = 100000f;
        public float inclinationDegrees = 20f;
        public float initialOrbitDegrees = 210f;
        public Vector3 directionToSunInertial = new Vector3(-0.8660254f, -0.5f, 0.25f);
        public double simulationSeconds;
        [Header("Close Moon presentation only")]
        [Tooltip("Minimum gap in metres from the projected outer shell to the smooth Moon. Disable for physical orbital distance.")]
        public bool closeMoon = true;
        [Tooltip("Show a wider swath of the real Moon within its apparent limb. Disable for literal local surface sampling.")]
        public bool showLunarGlobe = true;
        [Min(1)] public float visualClearanceMetres = 4000f;

        // Bound the shell's radial projection over every orbital phase. The
        // maximum axial component in the inclined plane is |sin(inclination)|.
        public double SkyDistanceMetres => closeMoon
            ? LunarOrbitMath.MoonRadius + visualClearanceMetres +
                LunarOrbitMath.ProjectedExtent(world.OuterRadius, world.length / 2, inclinationDegrees)
            : OrbitRadius;

        [Header("Artistic ambient response")]
        [Range(0, 1)] public float nightAmbient = 0.18f;
        [Range(0, 0.2f)] public float moonFill = 0.04f;

        public const double SunRadiusRadians = 0.533 * Math.PI / 360;
        public double OrbitRadius => LunarOrbitMath.OrbitRadius(LunarOrbitMath.MoonRadius, altitudeMetres);
        public double OrbitPeriodSeconds => LunarOrbitMath.OrbitalPeriod(LunarOrbitMath.MoonMu, OrbitRadius);
        public Vector3 StationPositionKm { get; private set; }
        public float SunVisibility { get; private set; }

        private Material sky, previousSky;
        private Light previousSun;
        private float dayIntensity;
        private Quaternion previousRotation;
        private Color daySky, dayEquator, dayGround;
        private bool started;

        private void Start()
        {
            started = true;
            Initialize();
        }

        private void OnEnable()
        {
            if (started) Initialize();
        }

        private void Initialize()
        {
            if (!world || !habitatCamera || !sunlight || !skyShader || !skyShader.isSupported)
            {
                Debug.LogError("Lunar sky requires the cylinder, flight camera, Sun and supported sky shader.", this);
                enabled = false;
                return;
            }
            previousSky = RenderSettings.skybox;
            previousSun = RenderSettings.sun;
            dayIntensity = sunlight.intensity;
            previousRotation = sunlight.transform.rotation;
            daySky = RenderSettings.ambientSkyColor;
            dayEquator = RenderSettings.ambientEquatorColor;
            dayGround = RenderSettings.ambientGroundColor;
            sky = new Material(skyShader) { name = "Lunar Orbit Sky (runtime)" };
            sky.SetTexture("_Stars", starfield);
            if (earthMap) sky.SetTexture("_EarthMap", earthMap);
            albedo = LoadMap(lunarColor, 2048, 1024, TextureFormat.RGB24, false);
            elevation = LoadMap(lunarElevation, 1440, 720, TextureFormat.R16, true);
            if (albedo) sky.SetTexture("_MoonMap", albedo);
            if (elevation) sky.SetTexture("_Elevation", elevation);
            sky.SetFloat("_MoonRadiusKm", (float)(LunarOrbitMath.MoonRadius / 1000));
            sky.SetFloat("_SunChord", (float)(2 * Math.Sin(SunRadiusRadians / 2)));
            RenderSettings.skybox = sky;
            RenderSettings.sun = sunlight;
            ApplyPose();
        }

        private void LateUpdate()
        {
            simulationSeconds += Time.deltaTime;
            ApplyPose();
        }

        public void ApplyPose()
        {
            if (!sky || !world || !habitatCamera || !sunlight) return;
            double r = OrbitRadius;
            double orbit = LunarOrbitMath.Angle(initialOrbitDegrees * Math.PI / 180,
                LunarOrbitMath.AngularSpeed(LunarOrbitMath.MoonMu, r), simulationSeconds);
            StationPositionKm = Quaternion.AngleAxis(inclinationDegrees, Vector3.right) *
                new Vector3((float)(LunarOrbitMath.OrbitX(r, orbit) / 1000),
                            (float)(LunarOrbitMath.OrbitY(r, orbit) / 1000), 0);

            double spin = LunarOrbitMath.Angle(0, world.AngularVelocity, simulationSeconds);
            Quaternion inertialToWorld = world.transform.rotation *
                Quaternion.AngleAxis((float)(-spin * 180 / Math.PI), Vector3.forward);
            Vector3 cameraOffsetKm = (habitatCamera.transform.position - world.transform.position) / 1000f;
            // Keep the orbit clock and SI trajectory independent of the sky.
            // Disc, phase and observer eclipse must all use the same visible limb.
            Vector3 visualStationKm = StationPositionKm * (float)(SkyDistanceMetres / r);
            Vector3 moon = inertialToWorld * -visualStationKm - cameraOffsetKm;
            Vector3 sun = inertialToWorld * (directionToSunInertial.sqrMagnitude > 1e-6f
                ? directionToSunInertial.normalized : Vector3.right);

            // One eclipse sample at the observer for the whole directional light.
            double moonAngle = Math.Asin(Math.Min(1, LunarOrbitMath.MoonRadius / (1000.0 * moon.magnitude)));
            double separation = Vector3.Angle(moon, sun) * Math.PI / 180;
            SunVisibility = (float)LunarOrbitMath.SunVisibility(separation, moonAngle, SunRadiusRadians);
            sunlight.intensity = dayIntensity * SunVisibility;
            sunlight.transform.rotation = Quaternion.LookRotation(-sun,
                Mathf.Abs(sun.y) > 0.99f ? Vector3.right : Vector3.up);

            // Indirect fill never drives the direct light or the shadow atlas.
            float fill = moonFill * (float)LunarOrbitMath.MoonFillWeight(moonAngle, -Vector3.Dot(moon.normalized, sun));
            float ambient = Mathf.Lerp(nightAmbient, 1, SunVisibility) + fill;
            RenderSettings.ambientSkyColor = daySky * ambient;
            RenderSettings.ambientEquatorColor = dayEquator * ambient;
            RenderSettings.ambientGroundColor = dayGround * ambient;

            // Physical station parallax stays independent of the close Moon projection.
            Vector3 earth = inertialToWorld * (EarthCenterInertialKm - StationPositionKm) - cameraOffsetKm;
            sky.SetVector("_EarthDirection", earth.normalized);
            sky.SetFloat("_EarthSinRadius", earthMap ? 6371f / earth.magnitude : 0f);
            sky.SetFloat("_EarthTurns", (float)(LunarOrbitMath.Angle(0, 2 * Math.PI / 86164.1,
                simulationSeconds) / (2 * Math.PI)));
            sky.SetVector("_MoonCenterKm", moon);
            sky.SetFloat("_GlobeProjection", showLunarGlobe ? 3f : 0f);
            sky.SetVector("_SunDirection", sun);
            sky.SetFloat("_SunVisibility", SunVisibility);
            Quaternion worldToInertial = Quaternion.Inverse(inertialToWorld);
            double lunarRotation = LunarOrbitMath.Angle(0, 2 * Math.PI / 2360591.5, simulationSeconds);
            // Choose an opening longitude over the near-side maria.
            Quaternion inertialToMoon = Quaternion.AngleAxis(175f + (float)(-lunarRotation * 180 / Math.PI), Vector3.forward);
            sky.SetMatrix("_WorldToMoon", Matrix4x4.Rotate(inertialToMoon * worldToInertial));
            sky.SetMatrix("_WorldToInertial", Matrix4x4.Rotate(worldToInertial));
        }

        private void OnDisable()
        {
            if (!sky) return;
            if (RenderSettings.skybox == sky)
            {
                RenderSettings.skybox = previousSky;
                RenderSettings.ambientSkyColor = daySky;
                RenderSettings.ambientEquatorColor = dayEquator;
                RenderSettings.ambientGroundColor = dayGround;
            }
            if (RenderSettings.sun == sunlight) RenderSettings.sun = previousSun;
            if (sunlight)
            {
                sunlight.intensity = dayIntensity;
                sunlight.transform.rotation = previousRotation;
            }
            if (albedo) Destroy(albedo);
            if (elevation) Destroy(elevation);
            Destroy(sky);
            sky = null;
        }
    }
}
