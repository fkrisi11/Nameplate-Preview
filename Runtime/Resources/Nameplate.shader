Shader "Nameplate Preview/Nameplate"
{
    Properties
    {
        [NoScaleOffset] _FontTex ("Font Texture", 2D) = "white" {}
        [NoScaleOffset] _IconTex ("Profile Picture", 2D) = "white" {}
        [NoScaleOffset] _BannerTex ("Group Banner", 2D) = "white" {}
        _SizeSetting ("Size Setting (Tiny 0.5, Small 0.75, Normal 1, Medium 1.25, Large 1.5)", Range(0.5, 1.5)) = 1
        _FixedDistance ("Size As Seen From (m, 0 = actual distance)", Float) = 0
        [ToggleUI] _HideInCameras ("Hide In VRChat Cameras", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _FontTex, _IconTex, _BannerTex;
            float4 _FontTex_TexelSize;
            float _SizeSetting, _FixedDistance, _HideInCameras;

            float _VRChatMirrorMode, _VRChatCameraMode;
            float3 _VRChatMirrorCameraPos;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 shape : TEXCOORD1;
                float4 style : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 shape : TEXCOORD1;
                nointerpolation float3 style : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float DistanceFactor(float d)
            {
                if (d > 30) return d / 15;
                return d <= 3 ? lerp(0.25, 0.6, saturate((d - 1.5) / 1.5)) : lerp(0.6, 2, (d - 3) / 27);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                bool mirror = _VRChatMirrorMode != 0;
                float3 anchor = unity_ObjectToWorld._m03_m13_m23;
                float3 toViewer = (mirror ? _VRChatMirrorCameraPos : _WorldSpaceCameraPos) - anchor;
                float size = 0.45 * 0.004 * _SizeSetting * DistanceFactor(_FixedDistance > 0 ? _FixedDistance : length(toViewer));

                float3 facing = normalize(toViewer) * (mirror ? -1 : 1);
                float3 right = normalize(float3(-facing.z, 0, facing.x) + float3(1e-6, 0, 0));
                float3 up = normalize(cross(right, facing));
                float3 world = anchor + (right * v.vertex.x + up * v.vertex.y) * size;

                o.pos = UnityWorldToClipPos(world);
                if (_HideInCameras && (_VRChatCameraMode == 1 || _VRChatCameraMode == 2)) o.pos = 0;
                o.color = v.color;
                o.uv = v.uv;
                o.shape = v.shape;
                o.style = v.style.xyz;
                return o;
            }

            float4 Sample4(sampler2D tex, float2 uv, float4 area)
            {
                float2 dx = ddx(uv), dy = ddy(uv), gx = dx / 2, gy = dy / 2;
                float2 a = dx * 0.125 + dy * 0.375, b = dx * 0.375 - dy * 0.125;
                #define TAP(offset) tex2Dgrad(tex, clamp(uv + (offset), area.xy, area.zw), gx, gy)
                return (TAP(a) + TAP(-a) + TAP(b) + TAP(-b)) / 4;
            }

            float Glow(float r)
            {
                float d = r - 0.664;
                return 0.647 * exp(d < 0 ? -d * d / 0.00164 : -27.4 * d * d / (d + 0.0117));
            }

            float Ripple(float r, float aa)
            {
                float2 d = float2(0.795, 0.678) - r;
                float2 inside = max(d, 0);
                return dot(saturate(0.5 + d / aa) * (float2(0.9, 0.46) * exp(-inside / 0.0143) + 0.08 * saturate(1 - inside / 0.094)), 1);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float4 color = i.color;
                if (i.style.z > 0.5 && i.style.z < 1.5)
                {
                    color.a *= Sample4(_FontTex, i.uv, i.shape + float4(0.5, 0.5, -0.5, -0.5) * _FontTex_TexelSize.xyxy).a;
                }
                else
                {
                    float2 q = abs(i.shape.xy) - i.shape.zw + i.style.x;
                    float edge = length(max(q, 0)) + min(max(q.x, q.y), 0) - i.style.x;
                    if (i.style.z > 3.5)
                    {
                        float r = 1 + edge / i.style.x;
                        color.a *= i.style.z > 4.5 ? Ripple(r, max(fwidth(r), 1e-5)) : Glow(r) * step(edge, 0);
                        clip(color.a - 0.001);
                        return color;
                    }
                    if (i.style.y > 0) edge = abs(edge + i.style.y / 2) - i.style.y / 2;
                    color.a *= saturate(0.5 - edge / max(fwidth(edge), 1e-5));
                    if (i.style.z > 2.5) color *= Sample4(_BannerTex, i.uv, float4(0, 0, 1, 1));
                    else if (i.style.z > 1.5) color *= Sample4(_IconTex, i.uv, float4(0, 0, 1, 1));
                }
                clip(color.a - 0.001);
                return color;
            }
            ENDCG
        }
    }
}
