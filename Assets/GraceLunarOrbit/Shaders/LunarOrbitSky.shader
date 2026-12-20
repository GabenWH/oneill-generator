Shader "Grace/Lunar Orbit Sky"
{
    Properties
    {
        _EarthMap ("Earth sRGB panorama", 2D) = "black" {}
        _EarthDirection ("Observer to Earth", Vector) = (1,0,0,0)
        _EarthSinRadius ("Earth sine angular radius", Float) = 0
        _EarthTurns ("Earth sidereal turns", Float) = 0
        _Stars ("Star panorama", 2D) = "black" {}
        _MoonMap ("Moon equirectangular albedo", 2D) = "gray" {}
        _Elevation ("LOLA elevation", 2D) = "gray" {}
        _MoonCenterKm ("Moon center relative to camera", Vector) = (-1837.4,0,0,0)
        _MoonRadiusKm ("Moon radius km", Float) = 1737.4
        _SunDirection ("Direction to Sun", Vector) = (1,0,0,0)
        _SunChord ("Solar limb chord", Float) = 0.0046513
        _SunVisibility ("Visible solar fraction", Float) = 1
        _GlobeProjection ("Wider lunar surface projection", Float) = 3
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 vertex : SV_POSITION; float3 direction : TEXCOORD0; };
            sampler2D _MoonMap, _Stars, _EarthMap;
            float3 _EarthDirection;
            float _EarthSinRadius, _EarthTurns;
            sampler2D_float _Elevation;
            float4 _Elevation_TexelSize;
            float3 _MoonCenterKm, _SunDirection;
            float _MoonRadiusKm, _SunChord, _SunVisibility, _GlobeProjection;
            float4x4 _WorldToMoon, _WorldToInertial;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.direction = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float3 ray = normalize(i.direction);
                float3 sun = normalize(_SunDirection);
                float b = dot(ray, _MoonCenterKm);
                float c = dot(_MoonCenterKm,_MoonCenterKm) - _MoonRadiusKm*_MoonRadiusKm;
                float discriminant = b*b-c;
                if (discriminant >= 0 && b > 0)
                {
                    float t = b - sqrt(discriminant);
                    if (t > 0)
                    {
                        float3 n = normalize(ray*t-_MoonCenterKm);
                        // Widen the sampled surface for globe readability only after
                        // testing the actual limb. No effect on light or occultation.
                        float3 mapN = mul((float3x3)_WorldToMoon,normalize(n-ray*_GlobeProjection));
                        // +Z north, -Y east when viewed from +X in Unity.
                        // Both source rasters start at the north pole (v=0).
                        float2 uv = float2(0.5-atan2(mapN.y,mapN.x)/(2*UNITY_PI),
                            0.5-asin(clamp(mapN.z,-1,1))/UNITY_PI);
                        float2 dx = ddx(uv), dy = ddy(uv);
                        dx.x -= round(dx.x);
                        dy.x -= round(dy.x);
                        float3 albedo = tex2Dgrad(_MoonMap,uv,dx,dy).rgb;

                        // LOLA is R16, 0.5 m per count. The constant datum
                        // cancels in central differences. Preserve the round limb.
                        float2 du = float2(_Elevation_TexelSize.x,0);
                        float2 dv = float2(0,_Elevation_TexelSize.y);
                        float eastRise = tex2Dgrad(_Elevation,uv+du,dx,dy).r - tex2Dgrad(_Elevation,uv-du,dx,dy).r;
                        float northRise = tex2Dgrad(_Elevation,uv-dv,dx,dy).r - tex2Dgrad(_Elevation,uv+dv,dx,dy).r;
                        float equator = max(length(mapN.xy),0.001);
                        float3 east = float3(mapN.y,-mapN.x,0)/equator;
                        float3 north = cross(east,mapN);
                        float scale = 32.7675/(2*UNITY_PI*_MoonRadiusKm*dv.y);
                        float3 normal = normalize(mapN - scale*(east*eastRise/max(equator,0.08)+north*northRise));
                        float3 localSun = mul((float3x3)_WorldToMoon,sun);
                        float daylight = saturate(dot(normal,localSun))*smoothstep(-0.015,0.015,dot(mapN,localSun));
                        return float4(albedo * (0.018 + 0.982*daylight),1);
                    }
                }
                // Draw only after the nearer Moon. Unit-distance closest approach
                // avoids subtracting two squared distances of ~384,400 km.
                float along = dot(ray,_EarthDirection);
                float3 miss = ray*along - _EarthDirection;
                float depthSq = _EarthSinRadius*_EarthSinRadius - dot(miss,miss);
                if (along > 0 && depthSq > 0)
                {
                    float3 earthNormal = normalize(miss - ray*sqrt(depthSq));
                    float3 body = mul((float3x3)_WorldToInertial,earthNormal);
                    float2 uv = float2(0.5-atan2(body.y,body.x)/(2*UNITY_PI)-_EarthTurns,
                        0.5+asin(clamp(body.z,-1,1))/UNITY_PI);
                    float2 dx = ddx(uv), dy = ddy(uv);
                    dx.x -= round(dx.x);
                    dy.x -= round(dy.x);
                    float3 surface = tex2Dgrad(_EarthMap,uv,dx,dy).rgb;
                    float incidence = dot(earthNormal,sun);
                    float rim = pow(1-saturate(dot(earthNormal,-ray)),3);
                    float3 atmosphere = float3(0.10,0.40,0.85)*rim*smoothstep(-0.12,0.25,incidence);
                    return float4(surface*(0.008+saturate(incidence)) + atmosphere,1);
                }
                // Chord distance remains precise at sub-degree angles. The
                // Moon intersection above masks the actual solar disc per ray.
                float distanceToSun = length(ray-sun);
                float aa = max(0.5*fwidth(distanceToSun),1e-6);
                float disc = 1-smoothstep(_SunChord-aa,_SunChord+aa,distanceToSun);
                float glow = _SunVisibility * (0.45*exp(-distanceToSun*120)+0.065*exp(-distanceToSun*24));
                float3 inertialRay = mul((float3x3)_WorldToInertial,ray);
                // Same panoramic mapping as the original Built-in skybox.
                float2 starsUV = float2(0.5-atan2(inertialRay.z,inertialRay.x)/(2*UNITY_PI),
                    0.5+asin(clamp(inertialRay.y,-1,1))/UNITY_PI);
                float3 stars = tex2D(_Stars,starsUV).rgb;
                return float4(stars + float3(1,0.91,0.72)*(3.5*disc+glow),1);
            }
            ENDCG
        }
    }
    Fallback Off
}
