Shader "UI/GoHomeBoosterShopLayers"
{
    Properties
    {
        [PerRendererData] _MainTex ("Shop artwork", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Layer ("Backdrop or complete blank card", Float) = 0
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
            fixed4 _Color;
            float _Layer;
            float4 _ClipRect;
            v2f vert(appdata v) { v2f o; o.localPosition=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color*_Color; o.uv=v.uv; return o; }
            float Inside(float2 p,float4 r) { return step(r.x,p.x)*step(r.y,p.y)*step(p.x,r.z)*step(p.y,r.w); }
            float Rounded(float2 p,float2 halfSize,float radius)
            {
                float2 q=abs(p)-halfSize+radius;
                return 1.0-smoothstep(-.7,.7,length(max(q,0.0))+min(max(q.x,q.y),0.0)-radius);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 art;
                if (_Layer < .5)
                {
                    float2 p=float2(i.uv.x*841.0,(1.0-i.uv.y)*1870.0);
                    art=tex2D(_MainTex,i.uv);
                    // Restore the entire product area as opaque wood. There are
                    // no baked cards, numbers, buttons or letter shadows here.
                    fixed4 wood=tex2D(_MainTex,float2(i.uv.x,1.0-(364.0+2.0*sin(p.y*.02))/1870.0));
                    art=lerp(art,wood,Inside(p,float4(14,363,827,1220)));
                    fixed4 balance=tex2D(_MainTex,float2(716.0/841.0,1.0-94.0/1870.0));
                    art=lerp(art,balance,Inside(p,float4(677,98,759,146)));
                    fixed4 behindPlus=tex2D(_MainTex,float2(756.0/841.0,i.uv.y));
                    art=lerp(art,behindPlus,Inside(p,float4(764,86,825,156)));
                    fixed4 footer=tex2D(_MainTex,float2(i.uv.x,1.0-1618.0/1870.0));
                    art=lerp(art,footer,step(1625.0,p.y));
                    fixed4 signWood=tex2D(_MainTex,float2(i.uv.x,1.0-(331.0+(p.y-250.0)*.02)/1870.0));
                    art=lerp(art,signWood,Inside(p,float4(224,250,624,328)));
                }
                else
                {
                    // A complete opaque cream card and gold rim, painted from
                    // its own UVs. Moving any child button exposes intact cream.
                    float2 p=(i.uv-.5)*float2(357,410);
                    float outer=Rounded(p,float2(176,202),43);
                    float bevel=Rounded(p-float2(0,1),float2(172,198),40);
                    float inner=Rounded(p-float2(0,2),float2(162,187),32);
                    fixed3 rim=lerp(fixed3(.91,.39,.015),fixed3(1,.91,.28),saturate(i.uv.y));
                    fixed3 highlight=lerp(fixed3(1,.66,.03),fixed3(1,1,.64),i.uv.y);
                    fixed3 cream=lerp(fixed3(1,.85,.48),fixed3(1,.97,.79),saturate(i.uv.y*.9+.2));
                    float ray=.5+.5*sin(atan2(p.y-35,p.x)*18);
                    cream=lerp(cream,fixed3(1,.99,.87),ray*.12);
                    art=fixed4(lerp(lerp(rim,highlight,bevel),cream,inner),outer);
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
