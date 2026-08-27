Shader "Custom/TMP_GoldShine_Ultimate"
{
    Properties
    {
        [HideInInspector] _MainTex ("Font Atlas", 2D) = "white" {}
        _GoldTint ("Base Gold Tint", Color) = (1, 1, 1, 1)
        _FaceOpacity ("Face (Inside) Opacity", Range(0, 1)) = 1.0

        // Shine Properties
        _ShineColor ("Shine Color", Color) = (1, 1, 0.9, 1)
        _ShineIntensity ("Shine Intensity", Range(0, 6)) = 2.2
        _ShineWidth ("Shine Width", Range(0.01, 1)) = 0.15
        _ShineDuration ("Pass Duration (sec)", Range(0.05, 5)) = 1.0
        _ShinePause ("Pause At Each End", Range(0, 5)) = 0.15
        _ShineAngle ("Shine Angle", Range(-1, 1)) = 0.3

        // Outline Properties
        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.3)) = 0.1
        _OutlineOpacity ("Outline Opacity", Range(0, 1)) = 1.0

        // Shadow Properties
        _ShadowColor ("Shadow Color", Color) = (0, 0, 0, 0.6)
        _ShadowOffset ("Shadow Offset (X,Y)", Vector) = (0.03, -0.03, 0, 0)
        _ShadowSoftness ("Shadow Softness", Range(0, 0.3)) = 0.05

        _Softness ("Edge Softness", Range(0, 2)) = 1.0

        _CullMode ("Cull Mode", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _ClipRect ("Clip Rect", Vector) = (-32767, -32767, 32767, 32767)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull [_CullMode] Lighting Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile __ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 vColor:COLOR; float4 screenPos:TEXCOORD1; float4 worldPos:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex;
            fixed4 _GoldTint, _ShineColor, _OutlineColor, _ShadowColor;
            float _ShineIntensity, _ShineWidth, _ShineDuration, _ShinePause, _ShineAngle;
            float _FaceOpacity, _OutlineWidth, _OutlineOpacity, _ShadowSoftness, _Softness;
            float4 _ShadowOffset, _ClipRect;

            float ShineWave(float t, float dur, float pause)
            {
                float cycle = 2.0 * (dur + pause);
                float tm = fmod(t, cycle);
                if (tm < dur) return tm / dur;
                else if (tm < dur + pause) return 1.0;
                else if (tm < 2.0 * dur + pause) return 1.0 - (tm - dur - pause) / dur;
                return 0.0;
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPos = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                o.uv = v.uv;
                o.vColor = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                half d = tex2D(_MainTex, i.uv).a;
                half w = fwidth(d) * _Softness + 1e-5;
                half shadowD = tex2D(_MainTex, i.uv - _ShadowOffset.xy).a;
                half shadowW = fwidth(shadowD) * _Softness + 1e-5;

                half textAlpha = smoothstep(0.5 - w, 0.5 + w, d) * _FaceOpacity;
                half outlineAlpha = smoothstep(0.5 - _OutlineWidth - w, 0.5 - _OutlineWidth + w, d) * _OutlineOpacity;
                half shadowAlpha = smoothstep(0.5 - _ShadowSoftness - shadowW, 0.5 - _ShadowSoftness + shadowW, shadowD) * _ShadowColor.a;

                float2 screenUV = i.screenPos.xy / (i.screenPos.w + 1e-5);
                float sweepAxis = screenUV.x + screenUV.y * _ShineAngle;
                float wave = ShineWave(_Time.y, _ShineDuration, _ShinePause);
                float shineCenter = lerp(-0.5, 1.5, wave);
                float dist = abs(sweepAxis - shineCenter);
                float band = 1.0 - smoothstep(0.0, _ShineWidth, dist);

                fixed4 baseColor = i.vColor * _GoldTint;
                baseColor.rgb += _ShineColor.rgb * band * _ShineIntensity;

                fixed4 col = fixed4(_ShadowColor.rgb, shadowAlpha);
                col.rgb = lerp(col.rgb, _OutlineColor.rgb, outlineAlpha);
                col.a = max(col.a, outlineAlpha);
                col.rgb = lerp(col.rgb, baseColor.rgb, textAlpha);
                col.a = max(col.a, textAlpha);

                col.a *= i.vColor.a;
                clip(col.a - 0.001);

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPos.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}