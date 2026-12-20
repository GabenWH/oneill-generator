Shader "Oneill/HarborSurface"
{
    Properties { _Preview ("Scene preview", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "../Water/Shaders/CylinderShadows.cginc"
            float _Preview;
            struct Input {float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 wind:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output {float4 pos:SV_POSITION; float3 tint:COLOR; float3 normal:TEXCOORD0; float3 world:TEXCOORD2; SHADOW_COORDS(1)};
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                if (v.wind.x>0)
                {
                    float2 q=unity_ObjectToWorld._m03_m23;
                    float f=sin(_Time.y*1.4+dot(q,float2(.078,.043)))*.044+sin(_Time.y*.71+q.y*.026)*.041;
                    v.vertex.xz+=float2(-.42,-1)*f*v.wind.x*min(v.vertex.y,.9);
                }
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.tint=v.color.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.tint=GammaToLinearSpace(o.tint);
                #endif
                TRANSFER_SHADOW(o)
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                if (_Preview>.5) return float4(i.tint*(.62+.38*abs(dot(i.normal,normalize(float3(.5,.8,.3))))),1);
                float3 ambient=max(.065,ShadeSH9(float4(i.normal,1)));
                float sun=saturate(dot(i.normal,_WorldSpaceLightPos0.xyz))*SHADOW_ATTENUATION(i);
                sun*=CylinderHousingTransmission(i.world,_WorldSpaceLightPos0.xyz);
                return float4(i.tint*(ambient+sun*_LightColor0.rgb),1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
