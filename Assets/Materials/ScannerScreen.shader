Shader "Game/ScannerScreen"
{
    Properties
    {
        [HDR] _Line ("Line Color", Color) = (0.1, 0.9, 0.35, 1)
        _Back ("Back Color", Color) = (0.005, 0.035, 0.02, 1)
        [HDR] _Alien ("Alien Color", Color) = (1.6, 0.12, 0.05, 1)
        [HDR] _Boss ("Boss Color", Color) = (1.7, 0.75, 0.05, 1)
        _DotSize ("Dot Size", Range(0.02, 0.2)) = 0.085
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Line, _Back, _Alien, _Boss;
                half _DotSize;
            CBUFFER_END
            // x right, y ahead (1 = edge of the radar), z = 1 for the boss
            float4 _Dots[24];
            float _DotCount;
            // x = health and y = normal full health, as parts of the overheal cap; z = health as a number
            float4 _Health;

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv;
                return o;
            }

            // Width of one pixel in the units of the shape being drawn.
            static float pixel;

            half Stroke(float d, float width)
            {

                return 1 - smoothstep(width, width + pixel, abs(d));
            }

            half Fill(float d) { return 1 - smoothstep(0, pixel, d); }

            // Seven-segment digit. q goes from 0 to 1 over the digit's box.
            half Digit(int n, float2 q)
            {
                const int segments[10] = { 119, 36, 93, 109, 46, 107, 123, 37, 127, 111 };
                int on = segments[n];
                float2 c = (q - 0.5) * float2(0.55, 1);
                const float w = 0.2, h = 0.42, t = 0.055;
                half s = 0;
                if (on & 1) s = max(s, Fill(max(abs(c.x) - w, abs(c.y - h) - t)));
                if (on & 2) s = max(s, Fill(max(abs(c.x + w) - t, abs(c.y - h * 0.5) - h * 0.5)));
                if (on & 4) s = max(s, Fill(max(abs(c.x - w) - t, abs(c.y - h * 0.5) - h * 0.5)));
                if (on & 8) s = max(s, Fill(max(abs(c.x) - w, abs(c.y) - t)));
                if (on & 16) s = max(s, Fill(max(abs(c.x + w) - t, abs(c.y + h * 0.5) - h * 0.5)));
                if (on & 32) s = max(s, Fill(max(abs(c.x - w) - t, abs(c.y + h * 0.5) - h * 0.5)));
                if (on & 64) s = max(s, Fill(max(abs(c.x) - w, abs(c.y + h) - t)));
                return s;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 color = _Back.rgb;
                float2 p = (i.uv - float2(0.5, 0.61)) / 0.36;
                float r = length(p);
                float uvPixel = max(fwidth(i.uv.y), 0.0005);
                pixel = uvPixel / 0.36;
                half inside = Fill(r - 1);
                color += _Line.rgb * 0.06 * inside;
                half lines = Stroke(r - 0.5, 0.006) * 0.4;
                lines = max(lines, max(Stroke(p.x, 0.005), Stroke(p.y, 0.005)) * 0.25 * inside);
                lines = max(lines, Stroke(r - 1, 0.015));
                // The part in front of the player is lighter, and the player is an arrow pointing up.
                color += _Line.rgb * 0.1 * inside * Fill(abs(p.x) - p.y * 0.9);
                half arrow = Fill(max(abs(p.x) * 2 + p.y - 0.1, -p.y - 0.08));
                color = lerp(color, _Line.rgb, max(lines, arrow));

                for (int n = 0; n < (int)_DotCount; n++)
                {
                    float size = _DotSize * (1 + 0.8 * _Dots[n].z);
                    float d = length(p - _Dots[n].xy) - size;
                    color = lerp(color, half3(0, 0, 0), Fill(d - 0.03));
                    color = lerp(color, _Dots[n].z > 0.5 ? _Boss.rgb : _Alien.rgb, Fill(d));
                }

                // Health number, centred, without leading zeros.
                half3 state = _Line.rgb;
                half full = _Health.x / max(_Health.y, 0.01);
                if (full < 0.6) state = half3(1.3, 0.8, 0.05);
                if (full < 0.3) state = half3(1.5, 0.08, 0.04);
                int number = (int)(_Health.z + 0.5);
                int digits = number > 99 ? 3 : number > 9 ? 2 : 1;
                const float height = 0.12, pitch = 0.085;
                float2 t = i.uv - float2(0.5 - digits * pitch * 0.5, 0.105);
                int place = (int)floor(t.x / pitch);
                if (place >= 0 && place < digits && t.y > 0 && t.y < height)
                {
                    pixel = uvPixel / height;
                    int left = digits - 1 - place;
                    int digit = (left == 2 ? number / 100 : left == 1 ? number / 10 : number) % 10;
                    color = lerp(color, state, Digit(digit, float2((t.x - (place + 0.5) * pitch) / (height * 0.55) + 0.5, t.y / height)));
                }

                // Health bar: blue above the normal full health.
                float2 b = (i.uv - float2(0.08, 0.035)) / float2(0.84, 0.05);
                float2 e = abs(b - 0.5) - 0.5;
                if (max(e.x, e.y) < 0)
                {
                    half3 bar = state;
                    if (b.x > _Health.y) bar = half3(0.15, 0.6, 1.6);
                    color = b.x < _Health.x ? bar : _Line.rgb * 0.12;
                    if (abs(b.x - _Health.y) < 0.006) color = 1;
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
