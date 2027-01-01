// ジュースと煮干し。色は頂点に入れておく。頂点の色の a で、物を分ける(Treats.cs)
//   1 かじれる物(_Cut より上は消す)  0 そのままの物  0.75 コップ(_Cut は残り)  0.5 ジュースの面
// 半分すける物は、窓の透明と混ざってしまうので使わない。コップの空いた所は、手前を抜いて奥の壁だけを見せる
Shader "Mascot/Food"
{
    Properties { _Cut ("Cut", Float) = 9 }
    CGINCLUDE
    #include "UnityCG.cginc"
    float _Cut;
    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; };
    struct v2f { float4 pos : SV_POSITION; float3 at : TEXCOORD0; float3 normal : TEXCOORD1; float3 view : TEXCOORD2; float4 color : COLOR; };
    bool is(float a, float k) { return abs(a - k) < 0.1; }
    float top() { return -0.054 + 0.098 * saturate(_Cut); }
    void bite(v2f i) { if (is(i.color.a, 1)) clip(_Cut + 6 * i.at.x * i.at.x + 0.0018 * abs(sin(i.at.x * 420)) - i.at.y); }
    v2f make(appdata v, float grow)
    {
        v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o); float3 p = v.vertex.xyz;
        // ジュースの面は、残りに合わせて上げ下げする
        if (is(v.color.a, 0.5)) { p.y = top(); p.xz *= lerp(0.0290, 0.0358, (p.y + 0.06) / 0.12); }
        o.at = p; o.pos = UnityObjectToClipPos(float4(p + v.normal * grow, 1)); o.color = v.color;
        o.normal = UnityObjectToWorldNormal(v.normal); o.view = WorldSpaceViewDir(float4(p, 1)); return o;
    }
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
            v2f vert(appdata v) { return make(v, 0.0014); }
            float4 frag(v2f i) : SV_Target { bite(i); if (is(i.color.a, 0.5)) clip(-1); return float4(is(i.color.a, 0.75) ? float3(0.10, 0.14, 0.20) : float3(0.03, 0.03, 0.05), 1); }
            ENDCG
        }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            v2f vert(appdata v) { return make(v, 0); }
            float4 frag(v2f i, fixed face : VFACE) : SV_Target
            {
                bite(i);
                float3 n = normalize(i.normal) * (face < 0 ? -1 : 1), v = normalize(i.view), l = normalize(float3(0.35, 0.75, 0.75)); float3 c = i.color.rgb; float a = i.color.a;
                float shine = smoothstep(0.93, 0.975, dot(n, normalize(l + v)));
                if (is(a, 0.5)) return float4(c, 1);
                if (is(a, 0.75))
                {
                    float wet = step(i.at.y, top()), side = 1 - abs(dot(n, v)), rim = step(0.0565, i.at.y);
                    if (face < 0) return float4(wet > 0 ? float3(0.42, 0.01, 0.03) : lerp(c, 1, 0.55), 1);
                    // 手前の壁。空いた所は、口のふちと、光のすじだけ残す
                    float glint = step(abs(n.x + 0.45), 0.09) * step(-0.045, i.at.y);
                    if (wet < 0.5) { clip(max(max(rim, glint), step(0.86, side)) - 0.5); return float4(1, 1, 1, 1); }
                    float3 juice = lerp(float3(0.62, 0.015, 0.045), float3(0.28, 0.004, 0.02), smoothstep(0.35, 0.95, side));
                    return float4(lerp(juice, float3(1, 0.72, 0.72), 0.75 * glint), 1);
                }
                if (face < 0 && is(a, 1)) return float4(0.55, 0.42, 0.30, 1);
                c *= lerp(0.62, 1.08, smoothstep(-0.12, 0.22, dot(n, l)));
                c += step(0.5, a) * 0.6 * shine;
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
