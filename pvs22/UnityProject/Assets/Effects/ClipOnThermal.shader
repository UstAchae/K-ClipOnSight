// The Trijicon UTC XII's picture, made from the game's own heat (what its thermal switch writes into the scope camera)
// with the people's body heat: a 640 x 480 sensor over 6 x 4.5 degrees, then its display, spread by the gain control.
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
        // 0: degrees above the air. The game's heat of a thing is its colour: eight degrees from black to white, as in our
        // fusion goggles; a person's parts by their own warmth, bare skin 19 degrees over the air.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            sampler2D _ClipOnBody;
            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float heat = 8.0 * saturate(dot(max(c, 0), float3(0.2126, 0.7152, 0.0722)));
                return lerp(heat, 19.0, saturate(tex2D(_ClipOnBody, i.uv).r));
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
                float scene = clamp(s, -0.15, 1.0), hot = 1.0 - exp(-max(s - 1.0, 0.0) * 0.8);
                float v = _ClipOnField.z > 0.5 ? 0.88 - 0.42 * scene - 0.45 * hot : 0.16 + 0.36 * scene + 0.34 * hot;
                // The day scope's lens and the game's grading halve the light and deepen the tint (measured on three
                // screenshots, 2026-12-21): both are allowed for, so the picture arrives as in the video.
                float3 colour = 1.9 * GammaToLinearSpace(saturate(v) * lerp(float3(0.91, 1.0, 0.985), float3(0.96, 1.0, 0.995), smoothstep(0.7, 0.9, v)));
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
    }
}
