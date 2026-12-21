// The Trijicon UTC XII's picture, made from the game's own heat (what its thermal switch writes into the scope camera)
// with the people's body heat: a 640 x 480 sensor over 6 x 4.5 degrees, then its display, spread by the gain control.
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
                        float2 at = float2(x, y) * 0.36;
                        float w = exp(-dot(at, at) * 1.7);
                        sum += w * tex2Dlod(_MainTex, float4(i.uv + at * _ClipOnSensor.zw, 0, 0)).r;
                        weight += w;
                    }
                return lerp(sum / weight, tex2D(_ClipOnBefore, i.uv).r, _ClipOnSensor.y);
            }
            ENDCG
        }
        // 2: the display, white hot
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 _ClipOnLevel;    // x: the cool end of what is seen, y: 1 / its span (both in degrees), z: time, w: noise in degrees
            float4 _ClipOnField;    // xy: half the sensor's field as a share of the picture (0: the whole picture)
            float T(float2 uv) { return tex2Dlod(_MainTex, float4(uv, 0, 0)).r; }
            float4 frag(v2f_img i) : SV_Target
            {
                float2 px = _MainTex_TexelSize.xy, cell = floor(i.uv * _MainTex_TexelSize.zw);
                float here = T(i.uv);
                float around = (T(i.uv + px * float2(1.5, 0.5)) + T(i.uv + px * float2(-0.5, 1.5)) + T(i.uv + px * float2(-1.5, -0.5)) + T(i.uv + px * float2(0.5, -1.5))) * 0.25;
                float noise = gauss(cell, floor(_ClipOnLevel.z * 60.0)) + 0.5 * gauss(float2(cell.x, 7.0), 3.0);
                float s = (here + noise * _ClipOnLevel.w - _ClipOnLevel.x) * _ClipOnLevel.y;
                // the scene takes the lower two thirds of the display; what is hotter than all of it, the people, the rest
                float v = s < 1.0 ? 0.10 + 0.55 * s : 0.65 + 0.33 * (1.0 - exp(-(s - 1.0) * 0.6));
                v += clamp((here - around) * _ClipOnLevel.y * 0.45, -0.10, 0.10);
                float3 colour = GammaToLinearSpace(saturate(max(v, 0.03)) * float3(0.94, 0.97, 1.0));
                if (_ClipOnField.x > 0)
                {
                    float2 off = (_ClipOnField.xy - abs(i.uv - 0.5)) / fwidth(i.uv);
                    colour *= saturate(min(off.x, off.y) + 0.5);
                }
                return float4(colour, 1);
            }
            ENDCG
        }
    }
}
