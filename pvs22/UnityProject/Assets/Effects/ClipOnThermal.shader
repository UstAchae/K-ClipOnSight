// The Trijicon UTC XII's picture, made from the shapes the scope camera draws and the people's body heat: a 640 x 480 sensor over 6 x 4.5 degrees, then its display, spread by the gain control.
// The display's greys and tint are measured on a video of the unit behind a 3-27x day scope, white hot and black hot.
Shader "UstAchae/ClipOn/Thermal"
{
    Properties { _MainTex ("source", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    float hash(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
    float gauss(float2 cell, float t) { return (hash(float3(cell, t)) + hash(float3(cell + 71.3, t)) + hash(float3(cell + 143.7, t)) - 1.5) * 2.0; }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        // 0: degrees above the air. The game's own method takes a surface's colour for its heat, so paint, print and
        // textures showed as in a grey photograph. A real one sees none of that: what stands in the same air is nearly
        // at one temperature. What little differs: a floor or the ground under the open sky is cooler and a ceiling
        // warmer, bare metal mirrors the cold, and patches a hand to a few metres wide differ a little. The people
        // are drawn by their parts' own warmth, bare skin 19 degrees over the air; what the game marks hot stays hot.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            sampler2D _ClipOnBody, _ClipOnNormals, _ClipOnSpecular;
            sampler2D_float _CameraDepthTexture;
            float4x4 _ClipOnToWorld;
            float4 _ClipOnEye;
            float corner(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.x + p.y) * p.z); }
            float patches(float3 p)
            {
                float3 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float2 e = float2(0, 1);
                float4 near = lerp(float4(corner(c), corner(c + e.xyx), corner(c + e.xxy), corner(c + e.xyy)), float4(corner(c + e.yxx), corner(c + e.yyx), corner(c + e.yxy), corner(c + e.yyy)), f.x);
                float2 v = lerp(near.xz, near.yw, f.y);
                return lerp(v.x, v.y, f.z) * 2.0 - 1.0;
            }
            float4 frag(v2f_img i) : SV_Target
            {
                float depth = tex2Dlod(_CameraDepthTexture, float4(i.uv, 0, 0)).r;
                if (depth <= 0.0) return -20.0;   // the sky
                float4 at = mul(_ClipOnToWorld, float4(i.uv.x * 2.0 - 1.0, 1.0 - i.uv.y * 2.0, depth, 1.0));
                float3 world = at.xyz / at.w;
                float3 n = tex2Dlod(_ClipOnNormals, float4(i.uv, 0, 0)).rgb * 2.0 - 1.0;
                n = dot(n, n) > 0.1 ? normalize(n) : float3(0, 0, 0);
                float3 spec = tex2Dlod(_ClipOnSpecular, float4(i.uv, 0, 0)).rgb;
                float t = 1.0 - (n.y > 0.0 ? 0.8 : 0.5) * n.y + 0.15 * dot(n.xz, float2(0.6, 0.8));
                t -= 0.7 * smoothstep(0.25, 0.7, max(spec.r, max(spec.g, spec.b)));
                t += 0.30 * patches(world / 1.7) + 0.12 * patches(world / 0.45 + 17.0);
                // (its walls and things lie under 0.3)
                t += 25.0 * max(saturate(dot(max(tex2D(_MainTex, i.uv).rgb, 0), float3(0.2126, 0.7152, 0.0722))) - 0.4, 0.0);
                t = lerp(0.6, t, exp(-distance(world, _ClipOnEye.xyz) / 900.0));
                return lerp(t, 19.0, saturate(tex2D(_ClipOnBody, i.uv).r));
            }
            ENDCG
        }
        // 1: the sensor: each of its pixels takes in its own patch of the scene, a little spread by the lens, and
        // follows it with a lag
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            sampler2D _ClipOnBefore;
            float4 _ClipOnSensor;   // y: the share kept of the frame before, zw: one sensor pixel
            float4 frag(v2f_img i) : SV_Target
            {
                float sum = 0, weight = 0;
                [unroll] for (int y = -2; y <= 2; y++)
                    [unroll] for (int x = -2; x <= 2; x++)
                    {
                        float2 at = float2(x, y) * 0.55;
                        float w = exp(-dot(at, at) * 0.8);
                        sum += w * tex2Dlod(_MainTex, float4(i.uv + at * _ClipOnSensor.zw, 0, 0)).r;
                        weight += w;
                    }
                return lerp(sum / weight, tex2D(_ClipOnBefore, i.uv).r, _ClipOnSensor.y);
            }
            ENDCG
        }
        // 2: the display, white hot or black hot
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 _ClipOnLevel;    // x: the middle of what is seen, y: 1 / its span (both in degrees), z: time, w: noise in degrees
            float4 _ClipOnField;    // xy: half the sensor's field as a share of the picture, z: 1 black hot, w: the housing's share of the light around
            sampler2D _ClipOnAround;
            float T(float2 uv) { return tex2Dlod(_MainTex, float4(uv, 0, 0)).r; }
            float4 frag(v2f_img i) : SV_Target
            {
                float2 px = _MainTex_TexelSize.xy, cell = floor(i.uv * _MainTex_TexelSize.zw);
                float here = T(i.uv);
                float around = (T(i.uv + px * float2(1.5, 0.5)) + T(i.uv + px * float2(-0.5, 1.5)) + T(i.uv + px * float2(-1.5, -0.5)) + T(i.uv + px * float2(0.5, -1.5))) * 0.25;
                float noise = gauss(cell, floor(_ClipOnLevel.z * 60.0)) + 0.5 * gauss(float2(cell.x, 7.0), 3.0);
                float s = 0.5 + (here + noise * _ClipOnLevel.w - _ClipOnLevel.x) * _ClipOnLevel.y;
                s += clamp((here - around) * _ClipOnLevel.y * 0.4, -0.15, 0.15);
                // the scene takes part of the display; what is hotter than all of it, the people, the rest of the way
                // (by degrees and evenly in their ratios: plates and helmet, 4 degrees over the air, stay apart from
                // clothes at 9 and a face at 19)
                float scene = clamp(s, -0.15, 1.0), hot = saturate(log(1.0 + max(s - 1.0, 0.0) / _ClipOnLevel.y) / log(19.0));
                float v = _ClipOnField.z > 0.5 ? 0.88 - 0.42 * scene - 0.45 * hot : 0.16 + 0.36 * scene + 0.34 * hot;
                // The way to the screen (the day scope's lens, the game's grading) is a film's curve: darks more than
                // halved, middles kept, brights held back (measured on the same walls in both modes, 2026-12-21). Its
                // inverse, so the picture arrives as in the video.
                float3 colour = GammaToLinearSpace(saturate(v) * lerp(float3(0.89, 1.0, 0.98), float3(0.945, 1.0, 0.993), smoothstep(0.7, 0.9, v)));
                colour = colour / (1.0 - 0.55 * colour) + 0.028 * colour / (colour + 0.02);
                float2 off = (_ClipOnField.xy - abs(i.uv - 0.5)) / fwidth(i.uv);
                // The day scope's objective (42 mm) is wider than the clip-on's eyepiece (26 mm): the rest of it looks at the
                // back of the housing, centimetres away and so blurred to nothing but an even haze over the whole view.
                float3 outside = tex2Dlod(_ClipOnAround, float4(0.5, 0.5, 0, 8)).rgb;
                float3 haze = lerp(dot(outside, float3(0.2126, 0.7152, 0.0722)).xxx, outside, 0.5) * _ClipOnField.w;
                return float4(colour * saturate(min(off.x, off.y) + 0.5) + haze, 1);
            }
            ENDCG
        }
        // 3: the light around, for its mean: a lamp or the sun counts as one bright spot
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target { return float4(clamp(tex2D(_MainTex, i.uv).rgb, 0.0, 4.0), 1); }
            ENDCG
        }
        // 4: evidence for the log: the game's heat, and whether its thermal switch is on
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float _ThermalVisionOn;
            float4 frag(v2f_img i) : SV_Target { return float4(dot(max(tex2D(_MainTex, i.uv).rgb, 0), float3(0.2126, 0.7152, 0.0722)), _ThermalVisionOn, 0, 1); }
            ENDCG
        }
    }
}
