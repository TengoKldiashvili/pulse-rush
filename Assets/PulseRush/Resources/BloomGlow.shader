Shader "PulseRush/Afterlight Local Glow"
{
 Properties { _Gain ("Local brightness",Float)=1 }
 SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" } Blend SrcAlpha One ZWrite Off Cull Off
 Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct appdata {float4 vertex:POSITION;fixed4 color:COLOR;};
 struct v2f {float4 pos:SV_POSITION;fixed4 color:COLOR;};
 v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.color=v.color;return o;}
 float _Gain;
 fixed4 frag(v2f i):SV_Target{return fixed4(i.color.rgb,i.color.a*_Gain);}
 ENDCG }
 }
}
