Shader "Palace/UpgradeFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FlashColor ("Flash Color", Color) = (1,0.96,0.8,1)
        _GlowColor ("Glow Color", Color) = (1,0.75,0.25,1)
        _GlowIntensity ("Glow Intensity", Range(0,3)) = 1
        _Flash ("Flash Amount", Range(0,1)) = 0
        [MaterialToggle] PixelSnap ("Pixel Snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnitySprites.cginc"
            #include "UnityUI.cginc"
            fixed4 _FlashColor;
            float _Flash;
            fixed4 _GlowColor;
            float _GlowIntensity;
            struct Input
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float4 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            float4 _ClipRect;
            fixed4 _TextureSampleAdd;
            struct Output
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float3 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
            };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.localPosition = UnityFlipSprite(v.vertex, _Flip);
                o.vertex = UnityObjectToClipPos(o.localPosition);
                o.uv = v.texcoord.xyz;
                o.color = v.color * _Color * _RendererColor;
                #ifdef PIXELSNAP_ON
                o.vertex = UnityPixelSnap(o.vertex);
                #endif
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                fixed4 sampleColor = SampleSpriteTexture(i.uv.xy) + _TextureSampleAdd;
                fixed4 c = sampleColor * i.color;
                // Offset silhouette layers are marked in UV.z and drawn behind the item.
                if (i.uv.z > 0.5)
                {
                    c.rgb = _GlowColor.rgb;
                    c.a *= _GlowColor.a * saturate(_Flash) * _GlowIntensity;
                    c.a = saturate(c.a);
                }
                else
                {
                    c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_Flash));
                }
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.localPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
