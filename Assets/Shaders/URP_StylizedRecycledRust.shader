Shader "OceanRacer/URP_StylizedRecycledRust"
{
    Properties
    {
        [Header(Base Surface)]
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (0.38, 0.65, 0.68, 1)
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.12
        _BaseSmoothness ("Base Smoothness", Range(0.0, 1.0)) = 0.28

        [Header(Stylized Rust)]
        _RustColor ("Rust Color", Color) = (0.478, 0.243, 0.141, 1)
        _RustAmount ("Rust Amount", Range(0.0, 1.0)) = 0.32
        _RustScale ("Rust Scale", Range(0.5, 20.0)) = 4.5
        _RustSmoothness ("Rust Smoothness", Range(0.0, 1.0)) = 0.20

        [Header(Weathering and Grime)]
        _WearAmount ("Sun-Faded Paint Wear", Range(0.0, 1.0)) = 0.28
        _EdgeWear ("Edge Wear", Range(0.0, 1.0)) = 0.35
        _GrimeColor ("Lower Grime / Sand Color", Color) = (0.45, 0.39, 0.31, 1)
        _GrimeHeight ("Lower Grime Height (OS Y)", Range(-0.5, 1.5)) = 0.42
        _GrimeStrength ("Lower Grime Strength", Range(0.0, 1.0)) = 0.30
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _Metallic;
                half   _BaseSmoothness;
                half4  _RustColor;
                half   _RustAmount;
                half   _RustScale;
                half   _RustSmoothness;
                half   _WearAmount;
                half   _EdgeWear;
                half4  _GrimeColor;
                half   _GrimeHeight;
                half   _GrimeStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS   : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Fast 3D hash & value noise (Quest 3 mobile-VR friendly, zero extra texture samples)
            half Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return (half)frac((p.x + p.y) * p.z);
            }

            half ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                half n000 = Hash31(i + float3(0, 0, 0));
                half n100 = Hash31(i + float3(1, 0, 0));
                half n010 = Hash31(i + float3(0, 1, 0));
                half n110 = Hash31(i + float3(1, 1, 0));
                half n001 = Hash31(i + float3(0, 0, 1));
                half n101 = Hash31(i + float3(1, 0, 1));
                half n011 = Hash31(i + float3(0, 1, 1));
                half n111 = Hash31(i + float3(1, 1, 1));

                half nx00 = lerp(n000, n100, (half)u.x);
                half nx10 = lerp(n010, n110, (half)u.x);
                half nx01 = lerp(n001, n101, (half)u.x);
                half nx11 = lerp(n011, n111, (half)u.x);

                half nxy0 = lerp(nx00, nx10, (half)u.y);
                half nxy1 = lerp(nx01, nx11, (half)u.y);

                return lerp(nxy0, nxy1, (half)u.z);
            }

            // 2-octave procedural fBm for stylized organic rust patches
            half Fbm3D(float3 p)
            {
                half n = ValueNoise3D(p) * 0.65h;
                n += ValueNoise3D(p * 2.13 + 17.4) * 0.35h;
                return n;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs  = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = normInputs.normalWS;
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalOS   = normalize(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 texSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 baseAlbedo = texSample.rgb * _BaseColor.rgb;

                // Procedural object-space noise & gradients
                float3 noisePos = IN.positionOS * _RustScale;
                half macroNoise = Fbm3D(noisePos);
                half detailNoise = ValueNoise3D(noisePos * 2.75 + 5.1);

                // Vertical lower-chassis grime & splash bias
                half lowerBias = saturate((_GrimeHeight - (half)IN.positionOS.y) * 2.2h);

                // Stylized edge / bevel wear using normal variation + upward sun exposure
                half3 nOS = normalize((half3)IN.normalOS);
                half sunFacing = saturate(nOS.y * 0.5h + 0.5h);
                half bevelFactor = saturate(1.0h - abs(nOS.y));
                half edgeMask = saturate(bevelFactor * detailNoise * 1.45h) * _EdgeWear;

                // Sun-faded paint wear (bleaches & slightly desaturates upward/worn surfaces)
                half fadeMask = saturate(sunFacing * 0.65h + (macroNoise - 0.35h) * 0.7h) * _WearAmount;
                half luma = dot(baseAlbedo, half3(0.299h, 0.587h, 0.114h));
                half3 fadedTint = lerp(baseAlbedo, half3(luma, luma, luma) * 1.12h + half3(0.06h, 0.05h, 0.03h), 0.55h);
                half3 weatheredAlbedo = lerp(baseAlbedo, fadedTint, fadeMask);

                // Subtle chipped edge highlight / primer reveal
                half3 edgeColor = lerp(weatheredAlbedo * 0.82h, _RustColor.rgb * 1.15h, 0.5h);
                weatheredAlbedo = lerp(weatheredAlbedo, edgeColor, edgeMask * 0.45h);

                // Stylized rust patch mask: stronger near lower chassis & edges
                half rustField = macroNoise * 0.72h + detailNoise * 0.28h + lowerBias * 0.32h + edgeMask * 0.25h;
                half rustThreshold = 1.05h - _RustAmount * 0.88h;
                half rustMask = smoothstep(rustThreshold - 0.10h, rustThreshold + 0.08h, rustField) * saturate(_RustAmount * 2.5h);

                // Slight color variation inside rust patches (deep oxide -> warm burnt orange)
                half3 rustTone = lerp(_RustColor.rgb * 0.78h, _RustColor.rgb * 1.18h, detailNoise);
                half3 finalAlbedo = lerp(weatheredAlbedo, rustTone, rustMask);

                // Lower-chassis coastal sand/salt grime
                half grimeMask = saturate(lowerBias * (0.55h + macroNoise * 0.65h)) * _GrimeStrength;
                finalAlbedo = lerp(finalAlbedo, _GrimeColor.rgb, grimeMask);

                // Smoothness & metallic: rust & grime are rough/matte
                half finalSmoothness = lerp(_BaseSmoothness, _RustSmoothness, saturate(rustMask + grimeMask * 0.85h));
                finalSmoothness = saturate(finalSmoothness - fadeMask * 0.08h);
                half finalMetallic = lerp(_Metallic, max(_Metallic * 0.35h, 0.08h), saturate(rustMask + grimeMask));

                // Standard URP PBR lighting
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(IN.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = finalAlbedo;
                surfaceData.metallic = finalMetallic;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = finalSmoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.occlusion = saturate(1.0h - (lowerBias * 0.15h + rustMask * 0.12h));
                surfaceData.emission = half3(0.0h, 0.0h, 0.0h);
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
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
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif

                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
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
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthOnlyFragment(Varyings IN) : SV_Target
            {
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
