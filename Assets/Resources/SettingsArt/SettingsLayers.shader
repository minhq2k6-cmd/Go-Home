Shader "UI/SettingsLayers"
{
    Properties
    {
        [PerRendererData] _MainTex ("Settings artwork", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Layer ("Background, action, close, audio symbol", Float) = 0
        _ButtonRect ("Source UV bounds", Vector) = (0.197,0.197,0.797,0.305)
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
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct v2f { float4 vertex:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float4 localPosition:TEXCOORD1; };
            sampler2D _MainTex;
            fixed4 _Color;
            float _Layer;
            float4 _ButtonRect, _ClipRect;
            float Inside(float2 p, float4 r) { return step(r.x,p.x)*step(r.y,p.y)*step(p.x,r.z)*step(p.y,r.w); }
            v2f vert(appdata v) { v2f o; o.localPosition=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color*_Color; o.uv=v.uv; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 art=tex2D(_MainTex,i.uv);
                if (_Layer>3.5)
                {
                    art=tex2D(_MainTex,lerp(_ButtonRect.xy,_ButtonRect.zw,i.uv));
                    float2 q=abs(i.uv-.5)-float2(.46,0);
                    float2 d=float2(max(q.x,0.0)/.04,q.y/.5);
                    art.a*=1.0-smoothstep(.97,1.0,length(d));
                }
                else if (_Layer<0.5)
                {
                    float bottom=Inside(i.uv,float4(.175,.06,.82,.319));
                    fixed4 left=tex2D(_MainTex,float2(.15,i.uv.y));
                    fixed4 right=tex2D(_MainTex,float2(.85,i.uv.y));
                    art=lerp(art,lerp(left,right,saturate((i.uv.x-.15)/.70)),bottom);
                    float close=Inside(i.uv,float4(.835,.795,.985,.902));
                    art=lerp(art,tex2D(_MainTex,float2(1.0-i.uv.x,i.uv.y)),close);
                    float symbols=Inside(i.uv,float4(.201,.367,.251,.424))
                        +Inside(i.uv,float4(.742,.367,.792,.424))
                        +Inside(i.uv,float4(.201,.573,.251,.630))
                        +Inside(i.uv,float4(.742,.573,.792,.630))
                        +Inside(i.uv,float4(.263,.575,.739,.614))
                        +Inside(i.uv,float4(.263,.368,.739,.406));
                    art=lerp(art,tex2D(_MainTex,float2(.255,i.uv.y)),saturate(symbols));
                }
                else if (_Layer<1.5)
                {
                    float2 size=_ButtonRect.zw-_ButtonRect.xy;
                    float2 q=abs((i.uv-(_ButtonRect.xy+_ButtonRect.zw)*.5)/size)-float2(.40,.15);
                    float2 d=max(q/float2(.10,.35),0);
                    art.a*=1.0-smoothstep(.98,1.0,length(d));
                }
                else if (_Layer<2.5)
                {
                    float2 p=(i.uv-_ButtonRect.xy)/(_ButtonRect.zw-_ButtonRect.xy)*2-1;
                    art.a*=1.0-smoothstep(.96,1.0,length(p));
                }
                else art.a*=step(.15,art.r-art.g)*step(art.g,.55);
                fixed4 color=art*i.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a*=UnityGet2DClipping(i.localPosition.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a-.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
