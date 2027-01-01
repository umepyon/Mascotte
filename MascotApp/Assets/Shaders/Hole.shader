// 突き刺さったときの穴。決まった色で塗るだけ
Shader "Mascot/Hole"
{
    Properties { _Color ("Color", Color) = (0,0,0,1) }
    SubShader
    {
        Tags { "Queue"="Geometry-90" "RenderType"="Opaque" }
        Pass
        {
            ZWrite On Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            fixed4 frag() : SV_Target { return _Color; }
            ENDCG
        }
    }
}
