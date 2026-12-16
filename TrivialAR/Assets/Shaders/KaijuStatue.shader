// File: Assets/Shaders/KaijuStatue.shader
// Carved marble for the Hall of Legends statues and their stone pedestals.
// KayKit models map their whole surface onto a tiny colour-palette texture, so their own UVs cannot carry marble veins. This shader ignores the
// model's UVs and projects the WhiteMarble textures from three sides (triplanar) in the hall's own space: the veins run across skin, clothes,
// hair, weapons and props alike, are the same size on every model whatever its import scale, and move with the hall when it is placed.
// The hall sets _KaijuHallWorldToLocal / _KaijuHallSpace (HallOfLegendsStage). Without them the projection uses world space.
// Every object gets its own vein offset from where it stands in the hall, so the floor, each pedestal block and each statue read as separate
// cuts of stone instead of one pattern running through everything.
// Two looks: the default (pedestals, floor) stretches the texture's own veins; "Carved veins" (statues) draws light procedural veins on dark stone.
// No emission: nothing glows on a dormant statue.
Shader "Kaiju/Statue"
{
    Properties
    {
        _BaseColor ("Tint (ivory)", Color) = (0.96, 0.93, 0.86, 1)
        _MarbleMap ("Marble albedo", 2D) = "white" {}
        [Normal] _MarbleNormal ("Marble normal (OpenGL)", 2D) = "bump" {}
        _MarbleMask ("Marble metallic (A = smoothness)", 2D) = "white" {}
        _VeinColor ("Vein colour", Color) = (0.42, 0.42, 0.46, 1)
        _VeinScale ("Vein scale (repeats per hall unit)", Float) = 1.0
        _VeinStrength ("Vein strength", Range(0, 1)) = 0.8
        _VeinContrast ("Vein contrast (the texture is very pale: this pulls the veins out)", Range(1, 20)) = 8
        _CloudScale ("Cloudiness scale (relative to the veins)", Range(0.05, 1)) = 0.25
        _CloudStrength ("Cloudiness strength", Range(0, 1)) = 0.5
        [Toggle(_PLAIN_MARBLE)] _PlainMarble ("Plain marble: the White Marble textures exactly as they are (no vein effects)", Float) = 0
        [Header(Carved veins for statues)]
        [Toggle(_CARVED_VEINS)] _CarvedVeins ("Carved veins: light procedural veins in dark stone", Float) = 0
        _VeinWidth ("Vein width", Range(0.01, 0.3)) = 0.06
        _VeinWander ("Vein wander (how much the veins meander)", Range(0, 10)) = 4.5
        _FineVeins ("Fine veins (amount of thin secondary veins)", Range(0, 1)) = 0.7
        _Grain ("Stone grain from the texture", Range(0, 1)) = 0.5
        _NormalStrength ("Carving depth (normal strength)", Range(0, 2)) = 0.6
        _Smoothness ("Polish (smoothness)", Range(0, 1)) = 0.7
        _GlossVariation ("Polish variation from the texture", Range(0, 1)) = 0.3
        _BlendSharpness ("Side blend sharpness", Range(1, 16)) = 6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _VeinColor;
            float _VeinContrast;
            float _CloudScale;
            float _CloudStrength;
            float _CarvedVeins;
            float _PlainMarble;
            float _VeinWidth;
            float _VeinWander;
            float _FineVeins;
            float _Grain;
            float _GlossVariation;
            float4 _MarbleMap_ST;
            float4 _MarbleNormal_ST;
            float4 _MarbleMask_ST;
            float _VeinScale;
            float _VeinStrength;
            float _NormalStrength;
            float _Smoothness;
            float _BlendSharpness;
        CBUFFER_END

        // set by the hall (globals, so they do not break the SRP batcher)
        float4x4 _KaijuHallWorldToLocal;
        float _KaijuHallSpace;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _CARVED_VEINS
            #pragma shader_feature_local_fragment _PLAIN_MARBLE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MarbleMap);    SAMPLER(sampler_MarbleMap);
            TEXTURE2D(_MarbleNormal); SAMPLER(sampler_MarbleNormal);
            TEXTURE2D(_MarbleMask);   SAMPLER(sampler_MarbleMask);

            // 3D value noise in hall space: continuous across the whole model, so no triplanar seams in the veins
            float KHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float KNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(KHash(i + float3(0, 0, 0)), KHash(i + float3(1, 0, 0)), f.x),
                                 lerp(KHash(i + float3(0, 1, 0)), KHash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(KHash(i + float3(0, 0, 1)), KHash(i + float3(1, 0, 1)), f.x),
                                 lerp(KHash(i + float3(0, 1, 1)), KHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            float KFbm(float3 p, int octaves)
            {
                float s = 0.0, a = 0.5;
                for (int o = 0; o < octaves; o++)
                {
                    s += a * KNoise(p);
                    p = p * 2.03 + float3(1.7, 9.2, 3.1);
                    a *= 0.5;
                }
                return s;
            }

            // one family of veins: thin lines where a turbulent stripe pattern crosses zero, kept a steady width on screen
            float KVein(float phase, float width)
            {
                float s = abs(sin(phase));
                float aa = fwidth(s) * 1.5;
                return 1.0 - smoothstep(0.0, width + aa, s);
            }

            // a different, stable offset for every object, from its position in the hall (to the centimetre)
            float3 KPieceOffset(float3 objectH)
            {
                float3 c = round(objectH * 100.0);
                float3 h = frac(sin(float3(dot(c, float3(12.9898, 78.233, 37.719)),
                                           dot(c, float3(39.346, 11.135, 83.155)),
                                           dot(c, float3(73.156, 52.235, 9.151)))) * 43758.5453);
                return h * 37.0;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 nWS = normalize(i.normalWS);
                bool hall = _KaijuHallSpace > 0.5;
                float3x3 toHall = (float3x3)_KaijuHallWorldToLocal;
                float3 pH = hall ? mul(_KaijuHallWorldToLocal, float4(i.positionWS, 1.0)).xyz : i.positionWS;
                float3 nH = hall ? normalize(mul(toHall, nWS)) : nWS;
                float3 objectWS = GetObjectToWorldMatrix()._m03_m13_m23;
                float3 objectH = hall ? mul(_KaijuHallWorldToLocal, float4(objectWS, 1.0)).xyz : objectWS;
                float3 pieceH = pH + KPieceOffset(objectH);    // vein space of this one piece of stone

                // triplanar weights
                float3 w = pow(abs(nH), _BlendSharpness);
                w /= max(w.x + w.y + w.z, 1e-4);

                float2 uvX = pieceH.zy * _VeinScale;
                float2 uvY = pieceH.xz * _VeinScale + 0.37;    // offsets so the three sides do not line up
                float2 uvZ = pieceH.xy * _VeinScale + 0.71;

                half3 aX = SAMPLE_TEXTURE2D(_MarbleMap, sampler_MarbleMap, uvX).rgb;
                half3 aY = SAMPLE_TEXTURE2D(_MarbleMap, sampler_MarbleMap, uvY).rgb;
                half3 aZ = SAMPLE_TEXTURE2D(_MarbleMap, sampler_MarbleMap, uvZ).rgb;
                half3 marble = aX * w.x + aY * w.y + aZ * w.z;

                // The WhiteMarble albedo is very pale (its veins are only a few percent darker than the stone), so used as a colour it reads as
                // plain grey clay. Take its brightness as a vein mask instead and stretch it, then paint real veins and a soft cloudiness.
                half lum = dot(marble, half3(0.299, 0.587, 0.114));
            #if !defined(_CARVED_VEINS)
                half vein = saturate((0.80 - lum) * _VeinContrast);   // linear: the stone is ~0.85, the veins 0.65-0.75
                vein = vein * vein * (3.0 - 2.0 * vein);
                half cX = SAMPLE_TEXTURE2D(_MarbleMap, sampler_MarbleMap, uvX * _CloudScale + 0.13).g;
                half cY = SAMPLE_TEXTURE2D(_MarbleMap, sampler_MarbleMap, uvY * _CloudScale + 0.51).g;
                half cZ = SAMPLE_TEXTURE2D(_MarbleMap, sampler_MarbleMap, uvZ * _CloudScale + 0.89).g;
                half cloud = saturate((0.86 - (cX * w.x + cY * w.y + cZ * w.z)) * 6.0);
            #else
                // Carved veins: the texture's dark parts are speckles, so here it only adds grain, and the veins are classic turbulent marble,
                // three families of thin lines at different angles and sizes.
                half grain = saturate(lum / 0.85);
                float3 q = pieceH * (3.0 * _VeinScale);
                float t1 = KFbm(q, 4);
                float t2 = KFbm(q * 1.6 + 5.0, 3);
                float v1 = KVein(dot(q, float3(0.8, 0.5, 0.3)) * 1.6 + t1 * _VeinWander, _VeinWidth);
                float v2 = KVein(dot(q, float3(-0.4, 0.9, 0.2)) * 2.7 + t2 * _VeinWander * 1.3, _VeinWidth * 0.7) * 0.7;
                float v3 = KVein(dot(q, float3(0.3, -0.2, 0.9)) * 4.3 + (t1 + t2) * _VeinWander, _VeinWidth * 0.5) * 0.5;
                half vein = saturate((half)max(v1, max(v2, v3) * _FineVeins / 0.7));
                vein = vein * vein * (3.0 - 2.0 * vein);
            #endif

                half4 mX = SAMPLE_TEXTURE2D(_MarbleMask, sampler_MarbleMask, uvX);
                half4 mY = SAMPLE_TEXTURE2D(_MarbleMask, sampler_MarbleMask, uvY);
                half4 mZ = SAMPLE_TEXTURE2D(_MarbleMask, sampler_MarbleMask, uvZ);
                half4 mask = mX * w.x + mY * w.y + mZ * w.z;
            #if defined(_PLAIN_MARBLE)
                half gloss = mask.a;            // as URP Lit with the metallic map: smoothness = map alpha x Smoothness
                half metal = mask.r;
            #else
                half gloss = lerp(1.0, mask.a, _GlossVariation);
                half metal = 0;
            #endif

                // normals: whiteout blend (Ben Golus), in hall space, then back to world space
                half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_MarbleNormal, sampler_MarbleNormal, uvX), _NormalStrength);
                half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_MarbleNormal, sampler_MarbleNormal, uvY), _NormalStrength);
                half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_MarbleNormal, sampler_MarbleNormal, uvZ), _NormalStrength);
                tX = half3(tX.xy + nH.zy, abs(tX.z) * nH.x);
                tY = half3(tY.xy + nH.xz, abs(tY.z) * nH.y);
                tZ = half3(tZ.xy + nH.xy, abs(tZ.z) * nH.z);
                float3 bentH = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);
                float3 bentWS = hall ? normalize(mul(bentH, toHall)) : bentH;    // row-vector multiply = transpose: undoes the hall's rotation

            #if defined(_PLAIN_MARBLE)
                half3 albedo = _BaseColor.rgb * marble;                                           // the texture as it is
            #elif !defined(_CARVED_VEINS)
                half3 albedo = _BaseColor.rgb * (1.0 - cloud * _CloudStrength * 0.12);           // soft warm-grey clouds in the ivory
                albedo = lerp(albedo, _VeinColor.rgb * _BaseColor.rgb, vein * _VeinStrength);
            #else
                half3 albedo = _BaseColor.rgb * lerp(1.0, grain, _Grain);                         // dark stone with a little grain
                albedo = lerp(albedo, _VeinColor.rgb, vein * _VeinStrength);                       // light veins, their own colour
            #endif

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = bentWS;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fogFactor;
                input.bakedGI = SampleSH(bentWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = metal;
                s.specular = half3(0, 0, 0);
                s.smoothness = _Smoothness * gloss;
                s.normalTS = half3(0, 0, 1);
                s.occlusion = 1;
                s.alpha = 1;

                half4 c = UniversalFragmentPBR(input, s);
                c.rgb = MixFog(c.rgb, input.fogCoord);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
