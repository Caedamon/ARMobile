// File: Assets/Shaders/KaijuHallGlow.shader
// The soft golden glow round the selected pedestal in the Hall of Legends: a flat quad lying on the floor under the pedestal, drawn additively.
// _Edge.xy is the pedestal's own half size inside the quad (0..1, as a share of the quad's half size). Outside it the light fades away;
// inside it there is only a faint fill (the pedestal stands on top of that part anyway). Unlit: it never darkens anything.
Shader "Kaiju/HallGlow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.78, 0.30, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1
        _Edge ("Pedestal half size in the quad (xy)", Vector) = (0.7, 0.7, 0, 0)
        _Fill ("Fill under the pedestal", Range(0, 1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float4 _Edge;
                float _Fill;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 d = abs(i.uv - 0.5) * 2.0;                       // 0 in the middle, 1 at the quad's edge
                float2 edge = clamp(_Edge.xy, 0.01, 0.99);
                float2 outside = saturate((d - edge) / (1.0 - edge));   // 0 at the pedestal's edge, 1 at the quad's edge
                float o = saturate(length(outside));
                bool inside = d.x <= edge.x && d.y <= edge.y;
                float glow = inside ? _Fill : (1.0 - o) * (1.0 - o);
                return half4(_Color.rgb * (glow * _Intensity), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
