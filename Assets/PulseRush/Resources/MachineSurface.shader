Shader "PulseRush/Afterlight Surface"
{
 SubShader { Tags { "RenderType"="Opaque" } Cull Off ZWrite On
 Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct appdata { float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0; };
 struct v2f { float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 world:TEXCOORD1;float4 color:COLOR;float2 uv:TEXCOORD2; };
 v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.color=v.color;o.uv=v.uv;return o;}
 fixed4 frag(v2f i):SV_Target
 {
  float3 n=normalize(i.normal),l=normalize(float3(-.5,.8,-1.25)),v=normalize(_WorldSpaceCameraPos-i.world);
  float diffuse=.25+.75*saturate(dot(n,l));
  float spec=pow(saturate(dot(n,normalize(l+v))),38)*.18;
  float rim=pow(1-saturate(dot(n,v)),3)*.11;
  float3 result=i.color.rgb*(diffuse+rim)+spec*float3(.55,.83,.86);
  result=lerp(result,i.color.rgb,i.uv.y);
  return fixed4(result,1);
 }
 ENDCG }
 }
}
