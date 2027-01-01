// 串に刺したイカ焼き。色は頂点に入れておき、焼き目とたれのつやはここで付ける。
// _Cut より上は、かじった所として消す。頂点の色の a が 0 の所(串)は、消さずに残す
Shader "Mascot/Snack"
{
    Properties { _Cut ("Cut", Float) = 9 }
    CGINCLUDE
    #include "UnityCG.cginc"
    float _Cut;
    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
    struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; fixed4 color : COLOR; };
    // かじった跡は、真ん中がへこんだ弓なりで、ふちに歯の跡が付く
    void bite(v2f i) { clip(lerp(1, _Cut + 4 * i.at.x * i.at.x + 0.0022 * abs(sin(i.at.x * 260)) - i.at.y, step(0.5, i.color.a))); }
    ENDCG
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        // ふちどり
        Pass
        {
            Cull Front ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            v2f vert(appdata v)
            {
                v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.at = v.vertex.xyz; o.pos = UnityObjectToClipPos(float4(v.vertex.xyz + v.normal * 0.0016, 1)); o.color = v.color; return o;
            }
            fixed4 frag(v2f i) : SV_Target { bite(i); return fixed4(0.045, 0.012, 0.006, 1); }
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            v2f vert(appdata v)
            {
                v2f o; o.at = v.vertex.xyz; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color;
                o.normal = UnityObjectToWorldNormal(v.normal); o.view = WorldSpaceViewDir(v.vertex); return o;
            }
            fixed4 frag(v2f i, fixed face : VFACE) : SV_Target
            {
                bite(i);
                float squid = step(0.5, i.color.a);
                // かじった中は白い身
                if (face < 0 && squid > 0) return fixed4(0.88, 0.78, 0.64, 1);
                float3 n = normalize(i.normal) * (face < 0 ? -1 : 1), v = normalize(i.view), l = normalize(float3(0.35, 0.75, 0.75));
                float3 c = i.color.rgb;
                // 胴だけに、ななめの焼き目
                float band = abs(frac((i.at.y + i.at.x * 0.35) / 0.036) - 0.5) * 2;
                float grill = squid * step(0.122, i.at.y) * smoothstep(0.62, 0.78, band);
                c = lerp(c, float3(0.115, 0.028, 0.010), 0.85 * grill);
                c *= lerp(0.62, 1.08, smoothstep(-0.12, 0.22, dot(n, l)));
                c += squid * float3(0.55, 0.42, 0.28) * smoothstep(0.93, 0.975, dot(n, normalize(l + v)));
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
