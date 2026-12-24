Shader "Game/ScreenOverlay"
{
    Properties
    {
        _HurtColor ("Hurt Color", Color) = (0.8, 0.02, 0.02, 1)
        _Hurt ("Hurt", Range(0, 1)) = 0
        _Fade ("Fade", Range(0, 1)) = 0
        _FadeColor ("Fade Color", Color) = (0, 0, 0, 1)
        _Inner ("Clear Radius", Range(0, 1)) = 0.2
        _Outer ("Full Radius", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HurtColor, _FadeColor;
                half _Hurt, _Fade, _Inner, _Outer;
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
                half edge = smoothstep(_Inner, _Outer, length(i.uv)) * _Hurt * _HurtColor.a;
                half alpha = 1 - (1 - edge) * (1 - _Fade);
                return half4((_HurtColor.rgb * edge * (1 - _Fade) + _FadeColor.rgb * _Fade) / max(alpha, 0.001), alpha);
            }
            ENDHLSL
        }
    }
}
