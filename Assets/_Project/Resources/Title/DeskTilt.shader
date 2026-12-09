// 책상 사진 한 장으로 "카메라가 고개를 숙여 책상을 수직으로 내려다보는" 시점 이동을 만든다.
// 사진 속 책상 윗면은 바닥(Z=0), 뒤쪽 벽은 Y=Yw 의 세로 평면으로 보고, 화면의 각 점에서 지금 카메라의 광선을 쏴
// 책상이나 벽에 닿는 점을 찾은 뒤, 그 점이 원래 사진 카메라에서 어디에 찍혔는지로 사진을 읽는다.
// 계산은 Scripts/Story/DeskTilt.cs 와 같은 좌표계 (X 오른쪽, Y 앞쪽, Z 위쪽).
Shader "Dacapo/DeskTilt"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _Cam, _Fw, _Rt, _Up;      // 지금 카메라: 위치, 앞, 오른쪽, 위
            float4 _Cam0, _Fw0, _Rt0, _Up0;  // 사진을 찍은 카메라
            float4 _Params;                  // x 지금 tan(fov/2), y 사진 tan(fov/2), z 벽 위치 Yw, w 가로세로 비율

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 col : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.col = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float tf = _Params.x, tf0 = _Params.y, yw = _Params.z, asp = _Params.w;
                float x = (i.uv.x - 0.5) * 2.0 * tf * asp;
                float y = (i.uv.y - 0.5) * 2.0 * tf;
                float3 d = _Fw.xyz + x * _Rt.xyz + y * _Up.xyz;
                float3 c = _Cam.xyz;

                float td = d.z < -1e-5 ? -c.z / d.z : 1e9;
                float3 pd = c + td * d;
                bool desk = td < 1e8 && pd.y <= yw;
                float tw = d.y > 1e-5 ? (yw - c.y) / d.y : 1e9;
                float t = desk ? td : tw;
                if (t >= 1e8 || t <= 0.0) return fixed4(0, 0, 0, 0);
                float3 p = c + t * d;
                if (!desk && p.z < 0.0) return fixed4(0, 0, 0, 0);

                float3 w = p - _Cam0.xyz;
                float a = dot(w, _Fw0.xyz);
                if (a <= 0.0) return fixed4(0, 0, 0, 0);
                float u = 0.5 + dot(w, _Rt0.xyz) / a / (2.0 * tf0 * asp);
                float v = 0.5 + dot(w, _Up0.xyz) / a / (2.0 * tf0);
                float edge = min(min(u, 1.0 - u), min(v, 1.0 - v));
                if (edge <= 0.0) return fixed4(0, 0, 0, 0);

                fixed4 col = tex2D(_MainTex, float2(u, v)) * i.col;
                col.a *= smoothstep(0.0, 0.05, edge);   // 사진 가장자리는 부드럽게 어둠 속으로
                return col;
            }
            ENDCG
        }
    }
}
