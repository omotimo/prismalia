Shader "Prismalia/IridescentCrystal"
{
    Properties
    {
        [MainColor] _BaseColor ("Core Crystal Tint", Color) = (0.361, 0.882, 0.902, 0.88)
        _SecondaryColor ("Prism Rose Shift", Color) = (1.000, 0.612, 0.933, 1.0)
        [HDR] _EmissionColor ("HDR Core Glow", Color) = (0.72, 1.76, 1.80, 1.0)
        _IridescenceShift ("Spectral Phase Shift", Range(0.0, 6.28)) = 1.2
        _FresnelPower ("Facet Rim Sharpness", Range(1.0, 8.0)) = 2.4
        _PulseSpeed ("Aether Pulse Speed", Range(0.0, 8.0)) = 2.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Back

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SecondaryColor;
            half4 _EmissionColor;
            half _IridescenceShift;
            half _FresnelPower;
            half _PulseSpeed;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardIridescent"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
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
                Light mainLight = GetMainLight();

                half ndotv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - ndotv, _FresnelPower);

                // Spectral cosine iridescence across crystal facets
                half phase = (1.0h - ndotv) * 4.5h + _IridescenceShift + sin(_Time.y * _PulseSpeed) * 0.35h;
                half3 spectrum = 0.5h + 0.5h * cos(phase + half3(0.0h, 2.094h, 4.188h));
                half3 prismBlend = lerp(_BaseColor.rgb, _SecondaryColor.rgb, fresnel);
                prismBlend = lerp(prismBlend, spectrum, 0.38h);

                // Specular facet glint
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                half spec = pow(saturate(dot(normalWS, halfDir)), 48.0h) * 2.2h;

                half pulse = 0.88h + 0.12h * sin(_Time.y * _PulseSpeed + input.positionWS.y * 0.6h);
                half3 finalRgb = prismBlend * (0.75h + 0.45h * saturate(dot(normalWS, mainLight.direction)))
                                 + _EmissionColor.rgb * (0.55h + fresnel * 0.95h) * pulse
                                 + spec * mainLight.color;

                finalRgb = MixFog(finalRgb, input.fogFactor);
                half alpha = saturate(_BaseColor.a + fresnel * 0.25h);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
