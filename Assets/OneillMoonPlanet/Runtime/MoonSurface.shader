Shader "Oneill/MoonPlanetSurface"
{
    Properties
    {
        _MainTex ("LROC albedo",2D) = "gray" {}
        _Elevation ("LOLA",2D) = "gray" {}
        _SunDir ("Body-space Sun",Vector) = (1,.3,.4,0)
        _Scaled ("Scaled flight pass",Float) = 0
        _WriteDepth ("Write scene depth",Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Back ZWrite [_WriteDepth] ZTest LEqual
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D_float _Elevation;
            float4 _Elevation_TexelSize, _SunDir;
            float _Scaled;
            struct app {float4 vertex:POSITION; float3 normal:NORMAL;};
            struct vary {float4 pos:SV_POSITION; float3 body:TEXCOORD0; float3 normal:TEXCOORD1;};
            vary vert(app v)
            {
                vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                // Flight only: preserve opaque habitat depth. The scaled mesh
                // draws after the sky and before water, windows and spray.
                if (_Scaled > .5)
                {
                    #if defined(UNITY_REVERSED_Z)
                        o.pos.z = 0;
                    #else
                        o.pos.z = o.pos.w;
                    #endif
                }
                o.body=v.vertex.xyz;
                o.normal=v.normal;
                return o;
            }
            float4 frag(vary i):SV_Target
            {
                float3 d=normalize(i.body);
                float2 uv=float2(atan2(d.z,d.x)/6.2831853+.5, .5-asin(clamp(d.y,-1,1))/3.14159265);
                float2 dx=ddx(uv), dy=ddy(uv);
                dx.x-=round(dx.x);
                dy.x-=round(dy.x);
                float3 a=tex2Dgrad(_MainTex,uv,dx,dy).rgb;
                float2 du=float2(_Elevation_TexelSize.x,0), dv=float2(0,_Elevation_TexelSize.y);
                float riseE=tex2Dgrad(_Elevation,uv+du,dx,dy).r-tex2Dgrad(_Elevation,uv-du,dx,dy).r;
                float riseN=tex2Dgrad(_Elevation,uv-dv,dx,dy).r-tex2Dgrad(_Elevation,uv+dv,dx,dy).r;
                float latitudeScale=max(length(d.xz),.001);
                float3 east=float3(-d.z,0,d.x)/latitudeScale;
                float3 north=cross(east,d);
                float slope=32.7675/(2*UNITY_PI*1737.4*dv.y);
                float3 n=normalize(i.normal-slope*(east*riseE/max(latitudeScale,.08)+north*riseN));
                float3 sun=normalize(_SunDir.xyz);
                float light=saturate(dot(n,sun))*smoothstep(-.015,.015,dot(d,sun));
                return float4(a*(.018+.982*light),1);
            }
            ENDCG
        }
    }
}
