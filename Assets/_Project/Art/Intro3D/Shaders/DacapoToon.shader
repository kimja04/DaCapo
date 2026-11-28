// 인트로 3D용 툰 셰이더: 그림자를 2~3단으로 끊고, 그늘은 보랏빛으로 물들이고, 가장자리에 옅은 테두리 빛과 검은 외곽선을 넣는다.
// _BaseMap/_BaseColor/_EmissionMap/_EmissionColor 이름은 URP Lit과 같아서 기존 재질 값을 그대로 옮겨 쓸 수 있다.
Shader "Dacapo/Toon"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _EmissionMap ("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _ShadeColor ("Shade Tint", Color) = (0.42,0.36,0.72,1)
        _ShadeSteps ("Shade Steps", Range(1,5)) = 3
        _RimColor ("Rim Color (a = strength)", Color) = (0.75,0.68,1,0.35)
        _OutlineColor ("Outline Color", Color) = (0.04,0.03,0.08,1)
        _OutlineWidth ("Outline Width (px)", Range(0,4)) = 1.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _ShadeColor;
            half _ShadeSteps;
            half4 _RimColor;
            half4 _OutlineColor;
            half _OutlineWidth;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // 0~1 밝기를 몇 단계 계단으로 (계단 사이는 아주 짧게 부드럽게)
            half Ramp(half x)
            {
                x = saturate(x) * _ShadeSteps;
                half f = floor(x);
                return (f + smoothstep(0.42, 0.58, x - f)) / _ShadeSteps;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                Light ml = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 light = ml.color * Ramp(saturate(dot(n, ml.direction)) * ml.shadowAttenuation);

            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half k = saturate(dot(n, l.direction) * 0.8 + 0.2) * l.distanceAttenuation * l.shadowAttenuation;
                    light += l.color * Ramp(k * 1.6);
                LIGHT_LOOP_END
            #endif

                // 그늘은 검게 죽지 않고 보랏빛 밤 색으로
                half3 ambient = SampleSH(n) * _ShadeColor.rgb * 1.6;
                half3 col = albedo.rgb * (ambient + light);
                half rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _RimColor.a;
                col += _RimColor.rgb * rim * (0.35 + 0.65 * saturate(dot(light, half3(0.33, 0.33, 0.33))));
                col += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // 외곽선: 뒷면을 화면에서 일정한 두께(px)만큼 밀어내 그린다
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float fog : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float4 cs = TransformObjectToHClip(i.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                float2 nCS = mul((float3x3)GetWorldToHClipMatrix(), nWS).xy;
                nCS = nCS / max(length(nCS), 1e-4);
                cs.xy += nCS * _OutlineWidth * cs.w * 2.0 / _ScreenParams.xy;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(MixFog(_OutlineColor.rgb, i.fog), 1); }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack "Universal Render Pipeline/Lit"
}
