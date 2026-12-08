Shader "UI/GoHomeShopBackdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Shop reference", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Layer ("Background or plus", Float) = 0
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
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 localPosition : TEXCOORD1; };
            sampler2D _MainTex;
            float4 _ClipRect;
            fixed4 _Color;
            float _Layer;
            float Inside(float2 p, float4 r)
            {
                return step(r.x,p.x)*step(r.y,p.y)*step(p.x,r.z)*step(p.y,r.w);
            }
            v2f vert(appdata v)
            {
                v2f o; o.localPosition=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex);
                o.color=v.color*_Color; o.uv=v.uv; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p=float2(i.uv.x*841.0,(1.0-i.uv.y)*1870.0);
                fixed4 art=tex2D(_MainTex,i.uv);
                if (_Layer>.5)
                {
                    float2 q=abs(p-float2(794.5,120.5))-float2(12.5,14.5);
                    float d=length(max(q,0.0))+min(max(q.x,q.y),0.0)-16.0;
                    art.a*=1.0-smoothstep(-.5,.5,d);
                }
                else
                {
                    // Replace only the baked controls. The pack illustrations,
                    // dog, ribbon and all other source pixels are preserved.
                    float price=Inside(p,float4(24,682,275,779))+Inside(p,float4(298,682,548,779))
                        +Inside(p,float4(568,682,820,779))+Inside(p,float4(24,1114,275,1212))
                        +Inside(p,float4(298,1114,548,1212))+Inside(p,float4(568,1114,820,1212));
                    // Clear the complete baked control, including warm text
                    // outlines and shadows which a blue-only key leaves behind.
                    fixed4 gold=tex2D(_MainTex,float2(i.uv.x,1.0-(p.y<900.0?681.0:1113.0)/1870.0));
                    art=lerp(art,gold,saturate(price));
                    fixed4 wood=tex2D(_MainTex,float2(i.uv.x,1.0-1618.0/1870.0));
                    art=lerp(art,wood,step(1625.0,p.y));
                    fixed4 balance=tex2D(_MainTex,float2(716.0/841.0,1.0-94.0/1870.0));
                    art=lerp(art,balance,Inside(p,float4(677,98,759,146)));
                    fixed4 behindPlus=tex2D(_MainTex,float2(756.0/841.0,i.uv.y));
                    art=lerp(art,behindPlus,Inside(p,float4(764,86,825,156)));
                    // The category title is editable text above intact wood.
                    fixed4 signWood=tex2D(_MainTex,float2(i.uv.x,1.0-(331.0+(p.y-250.0)*.02)/1870.0));
                    art=lerp(art,signWood,Inside(p,float4(224,250,624,328)));
                }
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
