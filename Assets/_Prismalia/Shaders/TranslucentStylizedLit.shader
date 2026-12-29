Shader "Prismalia/TranslucentStylizedLit"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.965, 0.945, 0.906, 1)
        _ShadowColor ("Colored Shadow (Twilight Indigo)", Color) = (0.239, 0.275, 0.459, 1)
        _RampThreshold ("Ramp Threshold", Range(0.1, 0.9)) = 0.46
        _RampSmoothness ("Ramp Smoothness", Range(0.01, 0.5)) = 0.18

        [Header(Backlit Subsurface Translucency)]
        _SubsurfaceColor ("Subsurface Tint", Color) = (0.361, 0.882, 0.902, 1)
        _SubsurfaceStrength ("Subsurface Strength", Range(0.0, 2.0)) = 0.45
        _SubsurfaceDistortion ("Normal Distortion", Range(0.0, 1.0)) = 0.35
        _SubsurfacePower ("Translucency Focus", Range(1.0, 12.0)) = 3.5

        [Header(Fresnel Rim and Aerial Perspective)]
        _RimColor ("Rim Tint", Color) = (0.737, 0.906, 0.961, 1)
        _RimPower ("Rim Power", Range(1.0, 8.0)) = 3.8
        _RimStrength ("Rim Strength", Range(0.0, 1.5)) = 0.35
        _AerialFogColor ("Aerial Mist Tint", Color) = (0.737, 0.906, 0.961, 1)
        _AerialFogDensity ("Aerial Perspective Density", Range(0.0, 0.01)) = 0.0022

        [HDR] _EmissionColor ("HDR Emission", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadowColor;
            half _RampThreshold;
            half _RampSmoothness;
            half4 _SubsurfaceColor;
            half _SubsurfaceStrength;
            half _SubsurfaceDistortion;
            half _SubsurfacePower;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half4 _AerialFogColor;
            half _AerialFogDensity;
            half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // 1. Half-Lambert Chromatic Ramp (Twilight Indigo shadow -> Warm sunlit albedo)
                half ndotl = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
                half shadowAtten = lerp(0.35h, 1.0h, mainLight.shadowAttenuation);
                half ramp = smoothstep(_RampThreshold - _RampSmoothness, _RampThreshold + _RampSmoothness, ndotl * shadowAtten);

                half3 shadowedTint = _BaseColor.rgb * _ShadowColor.rgb * 1.45h;
                half3 litTint = _BaseColor.rgb * mainLight.color;
                half3 surfaceColor = lerp(shadowedTint, litTint, ramp);

                // 2. Ambient SH bounce so upward & shadowed planes breathe with sky color
                half3 ambientSH = SampleSH(normalWS) * _BaseColor.rgb * 0.42h;
                surfaceColor += ambientSH;

                // 3. Backlit Subsurface Scattering (SSS) translucency
                float3 transLightDir = normalize(mainLight.direction + normalWS * _SubsurfaceDistortion);
                half transDot = saturate(dot(viewDirWS, -transLightDir));
                half sss = pow(transDot, _SubsurfacePower) * _SubsurfaceStrength;
                surfaceColor += sss * _SubsurfaceColor.rgb * mainLight.color;

                // 4. Delicate sky-weighted Fresnel Rim
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half skyMask = saturate(normalWS.y * 0.5h + 0.65h);
                surfaceColor += fresnel * skyMask * _RimStrength * _RimColor.rgb;

                // 5. HDR Emission + Celadon Aerial Perspective
                surfaceColor += _EmissionColor.rgb;
                float camDist = length(_WorldSpaceCameraPos - input.positionWS);
                half aerialT = saturate(1.0h - exp(-camDist * _AerialFogDensity));
                surfaceColor = lerp(surfaceColor, _AerialFogColor.rgb, aerialT * 0.65h);

                surfaceColor = MixFog(surfaceColor, input.fogFactor);
                return half4(surfaceColor, 1.0h);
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

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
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

            HLSLPROGRAM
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Simple Lit"
}
