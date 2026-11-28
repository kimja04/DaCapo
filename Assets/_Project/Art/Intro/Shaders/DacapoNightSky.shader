// 그림 같은 밤하늘 스카이박스: 천정의 깊은 남색 → 보라 → 지평선의 따뜻한 빛, 달무리, 은하수처럼 흐르는 옅은 띠.
// _Exposure로 처음 검은 화면에서 하늘이 서서히 드러난다.
Shader "Dacapo/NightSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.015,0.02,0.07,1)
        _Mid ("Mid", Color) = (0.10,0.07,0.22,1)
        _Horizon ("Horizon", Color) = (0.42,0.24,0.30,1)
        _MoonDir ("Moon Direction", Vector) = (-0.45,0.42,0.78,0)
        _MoonGlow ("Moon Glow", Color) = (0.55,0.5,0.75,1)
        _BandColor ("Milky Band", Color) = (0.42,0.32,0.62,1)
        _Exposure ("Exposure", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Zenith, _Mid, _Horizon, _MoonGlow, _BandColor;
            float4 _MoonDir;
            half _Exposure;
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.dir = i.positionOS.xyz; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 col = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(-0.02, 0.22, y));
                col = lerp(col, _Zenith.rgb, smoothstep(0.18, 0.75, y));
                col = lerp(col, _Horizon.rgb * 0.35, smoothstep(0.0, -0.25, y));
                float m = saturate(dot(d, normalize(_MoonDir.xyz)));
                col += _MoonGlow.rgb * (pow(m, 40) * 0.6 + pow(m, 6) * 0.12);
                // 비스듬히 흐르는 은하수 띠 (얼룩진 구름처럼)
                float b = dot(d, normalize(float3(0.35, 0.55, -0.75)));
                float2 uv = float2(atan2(d.x, d.z) * 2.2, y * 5.0);
                float n = noise(uv * 3.0) * 0.6 + noise(uv * 7.0) * 0.4;
                col += _BandColor.rgb * exp(-b * b / 0.045) * (0.25 + 0.75 * n) * 0.22 * saturate(y * 4);
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
