Shader "Prismalia/CrystalWaterCaustics"
{
    Properties
    {
        [MainColor] _ShallowColor ("Shallow Aqua Tint", Color) = (0.361, 0.882, 0.902, 0.72)
        _DeepColor ("Deep Jade Indigo", Color) = (0.180, 0.440, 0.620, 0.88)
        [HDR] _CausticColor ("Caustic Veins Color", Color) = (0.95, 1.35, 1.40, 1.0)
        _FoamColor ("Edge Foam Tint", Color) = (0.965, 0.945, 0.906, 1.0)
        _FlowSpeed ("Flow Speed", Range(0.0, 3.0)) = 0.65
        _CausticScale ("Caustic Scale", Range(0.05, 1.5)) = 0.28
        _FresnelPower ("Fresnel Reflection Power", Range(1.0, 8.0)) = 3.2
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
        ZWrite Off
        Cull Back

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _DeepColor;
            half4 _CausticColor;
            half4 _FoamColor;
            half _FlowSpeed;
            half _CausticScale;
            half _FresnelPower;
        CBUFFER_END

        half CausticPattern(float2 p, float t)
        {
            float2 a = p + float2(t * 0.35, t * 0.21);
            float2 b = p * 1.37 - float2(t * 0.27, -t * 0.33);
            half w1 = sin(a.x * 3.1 + cos(a.y * 2.7 + t));
            half w2 = cos(b.y * 3.4 + sin(b.x * 2.9 - t * 1.2));
            half ridge = 1.0h - abs(w1 + w2) * 0.5h;
            return pow(saturate(ridge), 5.0h);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardWater"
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

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light mainLight = GetMainLight();

                float t = _Time.y * _FlowSpeed;
                float2 worldUV = (abs(normalWS.y) > 0.5 ? input.positionWS.xz : input.positionWS.xy) * _CausticScale;

                // Dual-scrolling layered caustic interference
                half c1 = CausticPattern(worldUV, t);
                half c2 = CausticPattern(worldUV * 0.72 + float2(1.7, 3.1), t * 1.18);
                half caustic = saturate(c1 * 0.65h + c2 * 0.55h);

                half ndotv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - ndotv, _FresnelPower);

                half3 baseWater = lerp(_DeepColor.rgb, _ShallowColor.rgb, ndotv * 0.65h + 0.25h);
                baseWater += caustic * _CausticColor.rgb * 0.85h;

                // Subtle edge foam along UV borders
                half edgeDist = min(min(input.uv.x, 1.0 - input.uv.x), min(input.uv.y, 1.0 - input.uv.y));
                half foamWave = smoothstep(0.14h, 0.02h, edgeDist + sin(worldUV.y * 8.0 + t * 2.5) * 0.02h);
                baseWater = lerp(baseWater, _FoamColor.rgb, foamWave * 0.55h);

                // Sky Fresnel sheen & crisp sun sparkle
                baseWater = lerp(baseWater, _FoamColor.rgb * 0.92h, fresnel * 0.35h);
                float3 perturbedN = normalize(normalWS + float3(sin(worldUV.x * 6.0 + t) * 0.08, 0.0, cos(worldUV.y * 6.0 - t) * 0.08));
                float3 halfDir = normalize(mainLight.direction + viewDirWS);
                half spec = pow(saturate(dot(perturbedN, halfDir)), 96.0h) * 2.4h;
                baseWater += spec * mainLight.color;

                baseWater = MixFog(baseWater, input.fogFactor);
                half alpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, fresnel) + foamWave * 0.22h);
                return half4(baseWater, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
