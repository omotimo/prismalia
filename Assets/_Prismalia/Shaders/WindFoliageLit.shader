Shader "Prismalia/WindFoliageLit"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Foliage Color", Color) = (0.247, 0.722, 0.608, 1)
        _TipColor ("Blade Tip Color", Color) = (0.580, 0.895, 0.625, 1)
        _ShadowColor ("Colored Shadow (Twilight Indigo)", Color) = (0.239, 0.275, 0.459, 1)
        _SubsurfaceColor ("Subsurface Tint", Color) = (0.984, 0.945, 0.760, 1)
        _SubsurfaceStrength ("Subsurface Strength", Range(0.0, 2.0)) = 0.68
        _WindSpeed ("Wind Speed", Range(0.1, 6.0)) = 1.9
        _WindStrength ("Wind Sway Strength", Range(0.0, 0.6)) = 0.16
        _AerialFogColor ("Aerial Mist Tint", Color) = (0.737, 0.906, 0.961, 1)
        _AerialFogDensity ("Aerial Perspective Density", Range(0.0, 0.01)) = 0.0020
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TipColor;
            half4 _ShadowColor;
            half4 _SubsurfaceColor;
            half _SubsurfaceStrength;
            half _WindSpeed;
            half _WindStrength;
            half4 _AerialFogColor;
            half _AerialFogDensity;
        CBUFFER_END

        float3 ApplyWindOffset(float3 positionOS, float3 pivotWS)
        {
            float heightFactor = saturate(positionOS.y);
            float phase = _Time.y * _WindSpeed + pivotWS.x * 0.35 + pivotWS.z * 0.25;
            float gust = sin(phase) * 0.70 + sin(phase * 2.13 + pivotWS.z * 0.18) * 0.30;
            positionOS.x += gust * _WindStrength * heightFactor * heightFactor;
            positionOS.z += cos(phase * 0.85) * (_WindStrength * 0.45) * heightFactor * heightFactor;
            return positionOS;
        }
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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 displacedOS = ApplyWindOffset(input.positionOS.xyz, pivotWS);

                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normalize(lerp(normInputs.normalWS, float3(0.0, 1.0, 0.0), 0.55));
                output.uv = input.uv;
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

                half grad = saturate(input.uv.y);
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, grad);

                half ndotl = dot(normalWS, mainLight.direction) * 0.5h + 0.5h;
                half shadowAtten = lerp(0.45h, 1.0h, mainLight.shadowAttenuation);
                half ramp = smoothstep(0.28h, 0.72h, ndotl * shadowAtten);

                half3 shadowed = albedo * _ShadowColor.rgb * 1.40h;
                half3 lit = albedo * mainLight.color;
                half3 surface = lerp(shadowed, lit, ramp);

                // Sky bounce + backlit SSS translucency through thin blades
                surface += SampleSH(normalWS) * albedo * 0.36h;
                half transDot = saturate(dot(viewDirWS, -mainLight.direction));
                half sss = pow(transDot, 3.0h) * _SubsurfaceStrength * grad;
                surface += sss * _SubsurfaceColor.rgb * mainLight.color;

                // Celadon aerial perspective
                float camDist = length(_WorldSpaceCameraPos - input.positionWS);
                half aerialT = saturate(1.0h - exp(-camDist * _AerialFogDensity));
                surface = lerp(surface, _AerialFogColor.rgb, aerialT * 0.62h);

                surface = MixFog(surface, input.fogFactor);
                return half4(surface, 1.0h);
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

                float3 pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 displacedOS = ApplyWindOffset(input.positionOS.xyz, pivotWS);
                float3 positionWS = TransformObjectToWorld(displacedOS);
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
                float3 pivotWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 displacedOS = ApplyWindOffset(input.positionOS.xyz, pivotWS);
                output.positionCS = TransformObjectToHClip(displacedOS);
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
