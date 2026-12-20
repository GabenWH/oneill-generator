Shader "Oneill/OrbitShell"
{
    Properties
    {
        _Tint ("Finish", Color) = (1,1,1,1)
        _Scaled ("Camera-relative kilometres", Float) = 0
        _WriteDepth ("Scene depth", Float) = 1
        _SunDir ("Sun", Vector) = (1,0,0,0)
        _MoonKm ("Moon from eye and radius", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite [_WriteDepth] ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Scaled;
            float4 _Tint, _SunDir, _MoonKm;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; float3 color:COLOR; };
            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                if (_Scaled > .5)
                {
                    #if defined(UNITY_REVERSED_Z)
                        o.pos.z = 0;
                    #else
                        o.pos.z = o.pos.w;
                    #endif
                }
                o.ray = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                o.color = _Tint.rgb * v.color.rgb * (.18 + .82*saturate(dot(UnityObjectToWorldNormal(v.normal),normalize(_SunDir.xyz))));
                return o;
            }
            float4 frag(Output i):SV_Target
            {
                // The scaled Moon deliberately writes no depth. Reject sight lines
                // whose segment to this fragment intersects the lunar sphere.
                if (_Scaled > .5)
                {
                    float t = saturate(dot(i.ray,_MoonKm.xyz)/max(dot(i.ray,i.ray),1e-8));
                    clip(length(i.ray*t - _MoonKm.xyz) - _MoonKm.w);
                }
                return float4(i.color,1);
            }
            ENDCG
        }
    }
}
