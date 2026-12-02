Shader "Oneill/MoonPlanetSurface"
{
    Properties { _MainTex ("LROC albedo",2D) = "gray" {} _SunDir ("Sun",Vector) = (1,.3,.4,0) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _SunDir;
            struct app {float4 vertex:POSITION; float3 normal:NORMAL;};
            struct vary {float4 pos:SV_POSITION; float3 body:TEXCOORD0; float3 normal:TEXCOORD1;};
            vary vert(app v)
            {
                vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.body=v.vertex.xyz;
                o.normal=v.normal;
                return o;
            }
            fixed4 frag(vary i):SV_Target
            {
                float3 d=normalize(i.body);
                float2 uv=float2(atan2(d.z,d.x)/6.2831853+.5, .5-asin(clamp(d.y,-1,1))/3.14159265);
                float3 a=tex2Dlod(_MainTex,float4(uv,0,0)).rgb;
                float light=saturate(dot(normalize(i.normal),normalize(_SunDir.xyz)));
                return fixed4(a*(.035+.98*light),1);
            }
            ENDCG
        }
    }
}
