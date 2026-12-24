Shader "UI/Palace/UpgradeAvailableGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Baked Silhouette Field", 2D) = "black" {}
        _GlowColor ("Green Aura", Color) = (0.025,1,0.055,0.86)
        _CoreColor ("Hot Green Light", Color) = (0.65,1,0.28,1)
        _CoreIntensity ("Hot Core Intensity", Range(0,5)) = 2.4
        _BloomIntensity ("Inner Bloom Intensity", Range(0,3)) = 0.9
        _EdgeColor ("Soft Contrast", Color) = (0,0.19,0.02,0.28)
        _PulseSpeed ("Pulse Speed", Range(0,5)) = 2.6
        _Opacity ("Aura Opacity", Range(0,1)) = 0.8
        _OuterFade ("Outer Fade Width", Range(0.1,0.8)) = 0.42
        _AuraIntensity ("Aura Intensity", Range(0,3)) = 1.35
        _EnergyIntensity ("Flowing Energy", Range(0,3)) = 1
        _SparkleIntensity ("Sparkles", Range(0,2)) = 0.8
        _FlowSpeed ("Flow Speed", Range(0,3)) = 1.05
        _NoiseScale ("Energy Detail", Range(2,20)) = 8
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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off

        CGINCLUDE
        #include "UnityCG.cginc"
        #include "UnityUI.cginc"
        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        half4 _GlowColor, _CoreColor, _EdgeColor;
        float _PulseSpeed, _PalaceUpgradeGlowTime;
        half _AuraIntensity, _EnergyIntensity, _SparkleIntensity, _CoreIntensity, _BloomIntensity;
        half _Opacity;
        float _FlowSpeed, _NoiseScale, _OuterFade;
        float4 _ClipRect;

        struct Input
        {
            float4 vertex : POSITION;
            half4 color : COLOR;
            float4 uv : TEXCOORD0;
        };
        struct Output
        {
            float4 vertex : SV_POSITION;
            half4 color : COLOR;
            float3 uv : TEXCOORD0;
            float2 localPosition : TEXCOORD1;
        };
        Output GlowVertex(Input input)
        {
            Output output;
            output.vertex = UnityObjectToClipPos(input.vertex);
            output.localPosition = input.vertex.xy;
            output.uv = float3(input.uv.xy, input.uv.w);
            output.color = input.color;
            return output;
        }
        float Hash(float2 position)
        {
            float3 p = frac(float3(position.xyx) * 0.1031);
            p += dot(p,p.yzx + 33.33);
            return frac((p.x+p.y)*p.z);
        }
        float Noise(float2 position)
        {
            float2 cell = floor(position), f = frac(position);
            f = f*f*(3-2*f);
            return lerp(lerp(Hash(cell),Hash(cell+float2(1,0)),f.x),
                lerp(Hash(cell+float2(0,1)),Hash(cell+float2(1,1)),f.x),f.y);
        }
        float Turbulence(float2 position)
        {
            return Noise(position)*0.57 + Noise(position*2.03+17.1)*0.28 + Noise(position*4.11-9.2)*0.15;
        }
        half4 Over(half4 background, half3 tint, half alpha)
        {
            alpha = saturate(alpha);
            return half4(tint*alpha,alpha) + background*(1-alpha);
        }
        half4 GlowFragment(Output input) : SV_Target
        {
            half4 field = tex2D(_MainTex,input.uv.xy);
            // Avoid shading the opaque item interior and empty space outside the aura.
            clip(field.r-0.002);
            clip(0.995-field.a);
            float distance = 1-field.r;
            float phase = input.uv.z*6.283185;
            float time = _PalaceUpgradeGlowTime*_FlowSpeed + phase;
            float aspect = _MainTex_TexelSize.z/_MainTex_TexelSize.w;
            float2 position = input.uv.xy*float2(aspect,1)*_NoiseScale;
            float2 surface = field.gb*float2(aspect,1)*_NoiseScale;
            float mist = Turbulence(position-float2(time*0.09,time*0.55));
            float stream = Noise(surface*2.1+float2(time*0.18,-time*0.32));
            float warpedDistance = distance+(mist-0.5)*0.32*sqrt(distance);
            float envelope = smoothstep(0,_OuterFade,field.r)*(1-field.a);
            float breath = 0.86+0.14*sin(_PalaceUpgradeGlowTime*_PulseSpeed+phase);

            // Broad turbulent light and localized surface streams give the aura depth behind the silhouette.
            float fog = pow(saturate(1-warpedDistance),1.8)*lerp(0.38,1.12,mist);
            float rays = pow(saturate((stream-0.3)*1.5),3)*exp2(-distance*4);
            float ribbonDistance = distance-(0.26+mist*0.32);
            float ribbon = exp2(-ribbonDistance*ribbonDistance*2400)*smoothstep(0.48,0.78,stream);
            float outerDistance = distance-(0.68+mist*0.14);
            ribbon += exp2(-outerDistance*outerDistance*2600)*smoothstep(0.62,0.9,stream)*0.45;
            float hotEdge = exp2(-distance*distance*320)*(0.82+mist*0.4);
            float hotCore = hotEdge*_CoreIntensity*breath;
            float innerBloom = exp2(-distance*distance*32)*_BloomIntensity*breath;
            float energy = (ribbon*0.8+rays*0.32)*_EnergyIntensity;

            // Sparse rising pinpoints, generated in the same shader, need no particle objects or textures.
            float2 sparkPoint = position*3.5-float2(time*0.06,time*0.38);
            float2 cell = floor(sparkPoint);
            float seed = Hash(cell+23.4);
            float2 offset = frac(sparkPoint)-(0.18+0.64*float2(seed,Hash(cell+71.2)));
            float dotLight = exp2(-dot(offset,offset)*600);
            float crossLight = exp2(-abs(offset.x)*180-abs(offset.y)*28)
                + exp2(-abs(offset.x)*28-abs(offset.y)*180);
            float twinkle = 0.6+0.4*sin(time*3+seed*57);
            float sparks = (dotLight+crossLight*0.35)*step(0.84,seed)*twinkle*twinkle
                *smoothstep(0.1,0.35,distance)*_SparkleIntensity;

            half4 result = half4(0,0,0,0);
            result = Over(result,_GlowColor.rgb,fog*_GlowColor.a*_AuraIntensity*breath*envelope);
            result = Over(result,_EdgeColor.rgb,exp2(-distance*9)*_EdgeColor.a*envelope);
            result = Over(result,_GlowColor.rgb,energy*0.7*envelope);
            result = Over(result,_GlowColor.rgb,innerBloom*0.3*envelope);
            result = Over(result,_CoreColor.rgb,(hotCore+energy*0.65+sparks)*_CoreColor.a*envelope);
            // A hot emissive source and a wider light lobe create visible bloom next to the item.
            // The analytic falloff also works on overlay canvases without a post-processing bloom pass.
            result.rgb += (_CoreColor.rgb*hotCore+_GlowColor.rgb*innerBloom)*envelope;
            result.rgb += _CoreColor.rgb*(ribbon*0.2+sparks*0.35)*_EnergyIntensity*envelope;
            result.rgb *= input.color.rgb;
            result *= input.color.a*_Opacity;
            #ifdef UNITY_UI_CLIP_RECT
            result *= UnityGet2DClipping(input.localPosition, _ClipRect);
            #endif
            #ifdef UNITY_UI_ALPHACLIP
            clip(result.a-0.001);
            #endif
            return result;
        }

        ENDCG

        // One cached distance lookup; flowing light and sparks are procedural.
        Pass
        {
            Name "Glow"
            Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
            ZTest [unity_GUIZTestMode]
            Blend One OneMinusSrcAlpha
            ColorMask [_ColorMask]
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex GlowVertex
            #pragma fragment GlowFragment
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            ENDCG
        }
    }
    Fallback Off
}
