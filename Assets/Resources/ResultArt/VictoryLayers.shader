Shader "UI/VictoryLayers"
{
    Properties
    {
        [PerRendererData] _MainTex ("Original victory artwork", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(Artwork,0,NextLevelButton,1)] _Layer ("Visible layer", Float) = 0
        _ButtonRect ("Next button UV bounds", Vector) = (0.305,0.047,0.696,0.183)
        _CloseRect ("Removed close button UV bounds", Vector) = (0.82,0.765,0.945,0.88)
        _MirrorAxis ("Wood panel symmetry axis", Float) = 0.5
        _HideCoinBalance ("Separate live coin counter", Float) = 0
        _ExperienceFraction ("Live experience fraction", Range(0,1)) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            fixed4 _Color;
            float _Layer, _MirrorAxis, _HideCoinBalance, _ExperienceFraction;
            float4 _ButtonRect, _CloseRect, _ClipRect;

            float Inside(float2 uv, float4 bounds)
            {
                return step(bounds.x, uv.x) * step(bounds.y, uv.y)
                    * step(uv.x, bounds.z) * step(uv.y, bounds.w);
            }
            float ButtonShape(float2 uv)
            {
                // Geometric bounds include the white letters and their shadows,
                // regardless of their colour. The artwork is 1208 x 1302.
                float2 center = float2(0.505, 0.115);
                float2 halfSize = float2(0.196, 0.068);
                float2 radius = float2(0.060, 0.055);
                float2 q = (abs(uv - center) - (halfSize - radius)) / radius;
                float distance = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - 1.0;
                return (1.0 - smoothstep(-0.012, 0.012, distance))
                    * step(0.0, _ButtonRect.x);
            }
            fixed4 RestoreWood(float2 uv)
            {
                // Both strips are outside the button and its cast shadow.
                // Their original alpha also restores the bottom board edge.
                fixed4 left = tex2D(_MainTex, float2(0.255, uv.y));
                fixed4 right = tex2D(_MainTex, float2(0.755, uv.y));
                return lerp(left, right, saturate((uv.x - 0.255) / 0.5));
            }
            fixed4 ClearCoinDigits(float2 uv, fixed4 art)
            {
                float digits = Inside(uv, float4(.385,.395,.630,.454));
                return lerp(art, tex2D(_MainTex, float2(.648,uv.y)), digits);
            }
            float CoinBarShape(float2 uv)
            {
                float circle = 1.0-smoothstep(.98,1.0,length((uv-float2(.302,.427))/float2(.060,.055)));
                float2 q = abs(uv-float2(.505,.4235))-float2(.148,.0005);
                float pill = 1.0-smoothstep(.98,1.0,length(max(q,0.0)/float2(.035,.034)));
                return max(circle,pill);
            }
            fixed4 LiveExperienceBar(float2 uv)
            {
                // Reuse clean columns on either side of the baked 2000/3000 text.
                fixed4 empty = tex2D(_MainTex, float2(.680, uv.y));
                fixed4 green = tex2D(_MainTex, float2(.405, uv.y));
                float boundary = lerp(.345, .746, saturate(_ExperienceFraction));
                fixed4 bar = lerp(empty, green, 1.0 - step(boundary, uv.x));
                // The XP badge stays in the original artwork; this layer covers
                // only the complete visible track and its old digits.
                float2 edge = float2(max(uv.x - .714, 0.0) / .032,
                                     (uv.y - .3195) / .031);
                bar.a = (1.0 - smoothstep(.985, 1.015, length(edge))) * step(.343, uv.x);
                return bar;
            }
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.localPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 artwork = tex2D(_MainTex, i.uv);
                float button = ButtonShape(i.uv);
                if (_Layer > 2.5) artwork = LiveExperienceBar(i.uv);
                else if (_Layer > 1.5)
                {
                    artwork = ClearCoinDigits(i.uv,artwork);
                    artwork.a *= CoinBarShape(i.uv);
                }
                else if (_Layer < 0.5)
                {
                    // Reuse the matching left corner behind the removed X.
                    // All artwork outside this small area keeps its original UV.
                    fixed4 corner = tex2D(_MainTex, float2(2.0 * _MirrorAxis - i.uv.x, i.uv.y));
                    artwork = lerp(artwork, corner, Inside(i.uv, _CloseRect));
                    // Replace the whole old button footprint, including its
                    // shadow. Merely clearing blue pixels leaves ghost text
                    // and a hole when the separate button is moved.
                    float patch = smoothstep(0.280, 0.305, i.uv.x)
                        * (1.0 - smoothstep(0.705, 0.730, i.uv.x))
                        * (1.0 - smoothstep(0.195, 0.215, i.uv.y))
                        * step(0.0, _ButtonRect.x);
                    artwork = lerp(artwork, RestoreWood(i.uv), patch);
                    float wallet = Inside(i.uv,float4(.240,.372,.715,.492))*step(.5,_HideCoinBalance);
                    artwork = lerp(artwork,tex2D(_MainTex,float2(.745,i.uv.y)),wallet);
                }
                else artwork.a *= button;
                fixed4 color = artwork * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.localPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
