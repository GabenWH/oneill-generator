using System;
using UnityEngine;
using UnityEngine.Rendering;
using OneillMoonPlanet;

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
        public static Texture2D LoadMap(TextAsset source, int width, int height, TextureFormat format, bool linear)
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
                if (texture && Application.isPlaying) Destroy(texture);
                else if (texture) DestroyImmediate(texture);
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
        [Min(1)] public float visualClearanceMetres = 4000f;

        Moon layout;
        Quaternion attitude = Quaternion.identity;
        Quaternion plane = Quaternion.identity;
        Quaternion inertialToWorld;
        double extent;
        float spinPhase;
        public CylinderDesign FlightCylinder { get; private set; }
        public int CompanionCount => companions.Count;
        public int LastCompanionDraws { get; private set; }
        sealed class Companion
        {
            public HabitatOrbit orbit;
            public OrbitShell shell;
            public double distance;
            public Pose pose;
        }
        readonly System.Collections.Generic.List<Companion> companions =
            new System.Collections.Generic.List<Companion>();
        Material companionMaterial;
        static readonly int CompanionLayer = Shader.PropertyToID("_OneillCompanionLayer");

        public void Bind(Moon moon)
        {
            layout = moon;
            var entry = moon.Flight;
            FlightCylinder = entry.cylinder;
            altitudeMetres = entry.altitudeMetres;
            inclinationDegrees = entry.inclinationDegrees;
            initialOrbitDegrees = entry.phaseDegrees;
            plane = entry.Plane;
            attitude = entry.Attitude;
            spinPhase = entry.spinPhaseDegrees;
            extent = entry.Extent;
            closeMoon = entry.closeMoon;
            visualClearanceMetres = entry.visualClearanceMetres;
            simulationSeconds = moon.startSeconds;
            directionToSunInertial = moon.directionToSunInertial;
            nightAmbient = moon.nightAmbient;
            moonFill = moon.moonFill;
        }

        void BuildCompanions()
        {
            if (!layout) return;
            foreach (var entry in layout.cylinders)
            {
                if (!entry.spawn || entry.cylinder == FlightCylinder) continue;
                companions.Add(new Companion { orbit = entry, distance = entry.DisplayRadius,
                    shell = new OrbitShell(entry.cylinder) });
            }
            if (companions.Count == 0) return;
            companionMaterial = new Material(layout.orbitShellShader);
            companionMaterial.EnableKeyword("COMPANION_DEPTH");
        }

        void DrawCompanions(Camera camera)
        {
            LastCompanionDraws = 0;
            if (!companionMaterial) return;
            Vector3 moon = MoonFromCameraKm;
            companionMaterial.SetVector("_MoonKm", new Vector4(moon.x, moon.y, moon.z, MoonTerrain.RadiusKm));
            companionMaterial.SetVector("_SunDir", -sunlight.transform.forward);
            foreach (var c in companions)
            {
                var pose = c.orbit.Evaluate(simulationSeconds, c.distance);
                c.pose = new Pose(moon + inertialToWorld * (pose.position * .001f), inertialToWorld * pose.rotation);
            }
            // Triangle order cannot resolve a dome's near and far surfaces.
            // Render companions together with their own depth, never into the
            // flight depth buffer. No allocation for single-cylinder layouts.
            scaledPass.GetTemporaryRT(CompanionLayer, -1, -1, 24, FilterMode.Point,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            scaledPass.SetRenderTarget(CompanionLayer);
            scaledPass.ClearRenderTarget(true, true, Color.clear);
            foreach (var c in companions)
            {
                c.shell.Draw(Matrix4x4.TRS(camera.transform.position + c.pose.position,
                    c.pose.rotation, Vector3.one * .001f), companionMaterial, scaledPass);
                LastCompanionDraws++;
            }
            scaledPass.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            scaledPass.DrawProcedural(Matrix4x4.identity, companionMaterial, 1, MeshTopology.Triangles, 3);
            scaledPass.ReleaseTemporaryRT(CompanionLayer);
        }

        public double SkyDistanceMetres => closeMoon
            ? LunarOrbitMath.MoonRadius + visualClearanceMetres +
                (layout ? extent : LunarOrbitMath.ProjectedExtent(world.OuterRadius, world.length / 2, inclinationDegrees))
            : OrbitRadius;

        [Header("Artistic ambient response")]
        [Range(0, 1)] public float nightAmbient = 0.18f;
        [Range(0, 0.2f)] public float moonFill = 0.04f;

        public const double SunRadiusRadians = 0.533 * Math.PI / 360;
        public double OrbitRadius => LunarOrbitMath.OrbitRadius(LunarOrbitMath.MoonRadius, altitudeMetres);
        public double OrbitPeriodSeconds => LunarOrbitMath.OrbitalPeriod(LunarOrbitMath.MoonMu, OrbitRadius);
        public Vector3 StationPositionKm { get; private set; }
        public float SunVisibility { get; private set; }

        public Shader surfaceShader;
        public MeshRenderer MoonBody { get; private set; }
        public Vector3 MoonFromCameraKm => (MoonBody.transform.position - habitatCamera.transform.position) / 1000f;
        private Mesh globe;
        private Material surface, scaledSurface;
        private CommandBuffer scaledPass;
        private int bodyMask;
        private bool wasVisible;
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
            if (!surfaceShader || !surfaceShader.isSupported || LayerMask.NameToLayer("LunarBody") < 0 ||
                !world || !habitatCamera || !sunlight || !skyShader || !skyShader.isSupported)
            {
                Debug.LogError("Lunar sky requires the cylinder, flight camera, Sun and LunarBody layer and both supported shaders.", this);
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
            CreateMoon();
            BuildCompanions();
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
            if (!sky || !MoonBody || !world || !habitatCamera || !sunlight) return;
            double r = OrbitRadius;
            double orbit = LunarOrbitMath.Angle(initialOrbitDegrees * Math.PI / 180,
                LunarOrbitMath.AngularSpeed(LunarOrbitMath.MoonMu, r), simulationSeconds);
            var orbitPlane = layout ? plane : Quaternion.AngleAxis(inclinationDegrees, Vector3.right);
            StationPositionKm = HabitatOrbit.Position(orbitPlane, orbit, r / 1000);
            double spin = LunarOrbitMath.Angle(spinPhase * Math.PI / 180, world.AngularVelocity, simulationSeconds);
            inertialToWorld = world.transform.rotation *
                Quaternion.AngleAxis((float)(-spin * 180 / Math.PI), Vector3.forward) * Quaternion.Inverse(attitude);
            Vector3 cameraOffsetKm = (habitatCamera.transform.position - world.transform.position) / 1000f;
            // Keep the orbit clock and SI trajectory independent of the sky.
            // Disc, phase and observer eclipse must all use the same visible limb.
            Vector3 visualStationKm = StationPositionKm * (float)(SkyDistanceMetres / r);
            // One actual body in the habitat metre frame, parented for rebases.
            MoonBody.transform.position = world.transform.position - inertialToWorld * visualStationKm * 1000f;
            Vector3 moon = MoonFromCameraKm;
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
            sky.SetVector("_SunDirection", sun);
            sky.SetFloat("_SunVisibility", SunVisibility);
            Quaternion worldToInertial = Quaternion.Inverse(inertialToWorld);
            double lunarRotation = LunarOrbitMath.Angle(0, 2 * Math.PI / 2360591.5, simulationSeconds);
            // Choose an opening longitude over the near-side maria.
            Quaternion inertialToMoon = Quaternion.AngleAxis(175f + (float)(-lunarRotation * 180 / Math.PI), Vector3.forward);
            // Original MoonTerrain uses +Y north and +Z east. Flight uses +Z north and -Y east.
            Quaternion orientation = Quaternion.Inverse(inertialToMoon * worldToInertial)
                * Quaternion.AngleAxis(90f, Vector3.right);
            MoonBody.transform.rotation = orientation;
            Vector3 localSun = Quaternion.Inverse(orientation) * sun;
            surface.SetVector("_SunDir", localSun);
            scaledSurface.SetVector("_SunDir", localSun);
            PrepareFlightPass(habitatCamera);
            sky.SetMatrix("_WorldToInertial", Matrix4x4.Rotate(worldToInertial));
        }

        private void CreateMoon()
        {
            int layer = LayerMask.NameToLayer("LunarBody");
            bodyMask = 1 << layer;
            wasVisible = (habitatCamera.cullingMask & bodyMask) != 0;
            habitatCamera.cullingMask &= ~bodyMask;

            var body = new GameObject("Moon") { layer = layer };
            body.transform.SetParent(world.transform, false);
            body.transform.localScale = Vector3.one * 1000f;
            globe = MoonTerrain.FlightGlobe();
            body.AddComponent<MeshFilter>().sharedMesh = globe;
            MoonBody = body.AddComponent<MeshRenderer>();
            MoonBody.shadowCastingMode = ShadowCastingMode.Off;
            MoonBody.receiveShadows = false;
            MoonBody.lightProbeUsage = LightProbeUsage.Off;
            MoonBody.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface = new Material(surfaceShader) { name = "LROC and LOLA (scene)" };
            if (albedo) surface.SetTexture("_MainTex", albedo);
            if (elevation) surface.SetTexture("_Elevation", elevation);
            MoonBody.sharedMaterial = surface;
            scaledSurface = new Material(surface) { name = "LROC and LOLA (flight)" };
            scaledSurface.SetFloat("_Scaled", 1);
            scaledSurface.SetFloat("_WriteDepth", 0);
            scaledPass = new CommandBuffer { name = "Moon in camera-relative kilometres" };
            habitatCamera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, scaledPass);
            Camera.onPreCull += PrepareFlightPass;
        }

        private void PrepareFlightPass(Camera camera)
        {
            if (camera != habitatCamera || scaledPass == null) return;
            scaledPass.Clear();
            if (!MoonBody || !MoonBody.enabled || !MoonBody.gameObject.activeInHierarchy) return;
            // Same mesh and angular size, translated about the eye in km.
            // No extra camera, scene proxy, colliders or changes to flight clip planes.
            var matrix = Matrix4x4.TRS(camera.transform.position + MoonFromCameraKm,
                MoonBody.transform.rotation, Vector3.one);
            scaledPass.DrawMesh(globe, matrix, scaledSurface, 0, 0);
            DrawCompanions(camera);
        }

        private void OnDisable()
        {
            if (!sky) return;
            Camera.onPreCull -= PrepareFlightPass;
            if (habitatCamera)
            {
                if (wasVisible) habitatCamera.cullingMask |= bodyMask;
                habitatCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, scaledPass);
            }
            scaledPass?.Release();
            scaledPass = null;
            foreach (var c in companions) c.shell.Release();
            companions.Clear();
            if (companionMaterial) Destroy(companionMaterial);
            if (MoonBody) Destroy(MoonBody.gameObject);
            if (surface) Destroy(surface);
            if (scaledSurface) Destroy(scaledSurface);
            if (globe) Destroy(globe);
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
