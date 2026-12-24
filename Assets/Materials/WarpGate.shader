Shader "Game/WarpGate"
{
    Properties
    {
        _Deep ("Deep Color", Color) = (0.01, 0.06, 0.28, 1)
        _Bright ("Bright Color", Color) = (0.35, 0.8, 1.6, 1)
        _Speed ("Swirl Speed", Range(0, 1)) = 0.18
        _Open ("Open", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Bright;
                float _Speed, _Open;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv * 2 - 1;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                float t = _Time.y * _Speed;
                // Turned more towards the middle: a slow whirl. No noise texture, a few sines are enough.
                float turn = 3.2 * (1 - r) - t * 2;
                float s = sin(turn), c = cos(turn);
                float2 p = float2(c * i.uv.x - s * i.uv.y, s * i.uv.x + c * i.uv.y) * 3;
                p += 0.7 * sin(p.yx * 1.7 + float2(t * 3, -t * 2.3));
                p += 0.4 * sin(p.yx * 2.9 + float2(-t * 4, t * 3.1));
                float cloud = 0.5 + 0.25 * (sin(p.x * 1.5) + sin(p.y * 1.9 + p.x));
                float size = max(_Open, 0.001);
                float rim = smoothstep(size * 0.72, size * 0.97, r);
                half3 color = lerp(_Deep.rgb, _Bright.rgb, saturate(cloud * cloud * 0.75 + rim * 0.55));
                half alpha = (0.86 + 0.1 * cloud) * (1 - smoothstep(size * 0.93, size, r)) * saturate(_Open * 4);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
