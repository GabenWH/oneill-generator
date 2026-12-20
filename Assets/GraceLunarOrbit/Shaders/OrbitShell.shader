Shader "Oneill/OrbitShell"
{
    Properties
    {
        _Tint ("Finish", Color) = (1,1,1,1)
        _Pane ("Two-sided preview glazing", Float) = 0
        _SunDir ("Sun", Vector) = (1,0,0,0)
        _MoonKm ("Moon from eye and radius", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local __ COMPANION_DEPTH
            #include "UnityCG.cginc"
            float _Pane;
            float4 _Tint, _SunDir, _MoonKm;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct Output
            {
                float4 pos:SV_POSITION;
                float3 ray:TEXCOORD0;
                float3 color:COLOR;
                float2 light:TEXCOORD1;
            };
            Output vert(Input v)
            {
                Output o;
                // Subtract the eye from the object origin before adding local
                // detail. Avoid rounding every vertex to lunar world precision.
                float3 origin = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz - _WorldSpaceCameraPos;
                o.ray = origin + mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                o.pos = mul(UNITY_MATRIX_P, float4(mul((float3x3)UNITY_MATRIX_V, o.ray), 1));
                o.color = _Tint.rgb * v.color.rgb;
                float ndl = dot(UnityObjectToWorldNormal(v.normal), normalize(_SunDir.xyz));
                o.light = .18 + .82*saturate(float2(ndl,-ndl));
                return o;
            }
            float4 frag(Output i, float face:VFACE
                #if defined(COMPANION_DEPTH)
                    , out float depth:SV_Depth
                #endif
            ):SV_Target
            {
                #if defined(COMPANION_DEPTH)
                    // The scaled Moon writes no depth. Reject hidden sight lines.
                    float t = saturate(dot(i.ray,_MoonKm.xyz)/max(dot(i.ray,i.ray),1e-8));
                    clip(length(i.ray*t - _MoonKm.xyz) - _MoonKm.w);
                    // Private 24-bit buffer in km. Keep sub-metre precision even
                    // at the far limb without changing the flight projection.
                    float range = length(i.ray);
                    #if defined(UNITY_REVERSED_Z)
                        depth = 2048.0 / (2048.0 + range);
                    #else
                        depth = range / (2048.0 + range);
                    #endif
                #endif
                float light = _Pane > .5 && face < 0 ? i.light.y : i.light.x;
                return float4(i.color * light,1);
            }
            ENDCG
        }

        // Composite the resolved companions at sky depth only. Flight terrain
        // stays in front and the normal window/water passes still run afterward.
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            Texture2D<float4> _OneillCompanionLayer;
            float4 vert(uint id:SV_VertexID):SV_POSITION
            {
                float2 xy = float2((id << 1) & 2, id & 2) * 2.0 - 1.0;
                #if defined(UNITY_REVERSED_Z)
                    return float4(xy,0,1);
                #else
                    return float4(xy,1,1);
                #endif
            }
            float4 frag(float4 pos:SV_POSITION):SV_Target
            {
                float4 sampleColor = _OneillCompanionLayer.Load(int3(pos.xy,0));
                clip(sampleColor.a - .5);
                return sampleColor;
            }
            ENDCG
        }
    }
}
