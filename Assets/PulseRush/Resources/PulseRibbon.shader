Shader "Pulse Rush/Ribbon"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Input { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct Output { float4 pos : SV_POSITION; fixed4 color : COLOR; };

            Output vert(Input v)
            {
                Output o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag(Output i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
