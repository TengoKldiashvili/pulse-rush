Shader "PulseRush/Road Surface"
{
    Properties { _MainTex ("Asphalt aggregate", 2D) = "gray" {} }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off ZWrite On
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _RoadTravel;
            struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float4 color:COLOR; float2 uv:TEXCOORD2; };
            v2f vert(appdata v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal); o.color=v.color; o.uv=v.uv; return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 uv=float2(i.world.x+_RoadTravel,i.world.y)*.32;
                float grain=dot(tex2D(_MainTex,uv).rgb,float3(.25,.5,.25));
                float textureLight=lerp(1,clamp(grain*3.5,.55,1.25),i.uv.x);
                float illumination=.55+.45*saturate(dot(normalize(i.normal),normalize(float3(-.35,.45,-1))));
                return fixed4(i.color.rgb*textureLight*illumination,1);
            }
            ENDCG
        }
    }
}
