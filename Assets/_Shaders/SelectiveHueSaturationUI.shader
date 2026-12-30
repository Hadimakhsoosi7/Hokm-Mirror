Shader "Hokm/UI/Selective Hue Saturation"
{
    Properties
    {
        [PerRendererData] [NoScaleOffset] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _HueShift ("Hue Shift (Degrees)", Range(-180, 180)) = 0
        _SaturationShift ("Saturation Shift (%)", Range(-100, 100)) = 0
        _LightnessShift ("Lightness (%)", Range(-100, 100)) = 0
        [Enum(Hokm.Shaders.HueRangeFeather)] _HueFeather ("Feather Mode", Float) = 0
        [HideInInspector] _HueRange ("Hue Range", Vector) = (-45, -15, 15, 45)

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [HideInInspector] [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True" "PreviewType" = "Plane"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma multi_compile_local_fragment _ HOKM_UI_ETC1_ALPHA

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #include "SelectiveHueSaturation.hlsl"

            sampler2D _MainTex;
            sampler2D _AlphaTex;
            half4 _Color;
            half4 _TextureSampleAdd;
            float4 _HueRange;
            float _HueShift;
            float _SaturationShift;
            float _LightnessShift;
            float _HueFeather;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;
            int _UIVertexColorAlwaysGammaSpace;

            struct Attributes
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                #if defined(UNITY_UI_CLIP_RECT)
                float4 mask : TEXCOORD1;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                if (_UIVertexColorAlwaysGammaSpace)
                    input.color.rgb = UIGammaToLinear(input.color.rgb);
                #endif
                output.color = input.color * _Color;

                #if defined(UNITY_UI_CLIP_RECT)
                float2 projectionScale = abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float2 pixelSize = abs(output.position.w) / max(projectionScale, 0.000001);
                float4 rect = clamp(_ClipRect, -2e10, 2e10);
                float2 softness = float2(_UIMaskSoftnessX, _UIMaskSoftnessY);
                output.mask = float4(2.0 * input.position.xy - rect.xy - rect.zw,
                    rcp(max(softness + 4.0 * pixelSize, 0.000001)));
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 color = tex2D(_MainTex, input.uv) + _TextureSampleAdd;
                #if defined(HOKM_UI_ETC1_ALPHA)
                color.a = tex2D(_AlphaTex, input.uv).r + _TextureSampleAdd.a;
                #endif
                color.rgb = SelectiveHueSaturation(color.rgb, _HueRange, _HueShift, _SaturationShift, _LightnessShift,
                    1.0 - _HueFeather);
                color *= input.color;

                #if defined(UNITY_UI_CLIP_RECT)
                float2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                color.a *= mask.x * mask.y;
                #endif
                #if defined(UNITY_UI_ALPHACLIP)
                clip(color.a - 0.001);
                #endif

                return half4(color.rgb * color.a, color.a);
            }
            ENDHLSL
        }
    }

    CustomEditor "Hokm.Shaders.EditorTools.SelectiveHueSaturationGUI"
}
