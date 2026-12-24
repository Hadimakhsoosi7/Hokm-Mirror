Shader "Hidden/Palace/UpgradeGlowBake"
{
    Properties
    {
        _MainTex ("Isolated Mask", 2D) = "black" {}
        _SourceTex ("Source Sprite", 2D) = "white" {}
        _AlphaTex ("External Alpha", 2D) = "white" {}
        _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _SourceMask ("Original Mask", 2D) = "black" {}
        _Spread ("Bake Radius", Vector) = (0.04,0.04,0,0)
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One Zero
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _SourceTex, _AlphaTex, _SourceMask;
        half _EnableExternalAlpha;
        float2 _Spread;
        float2 _PalaceGlowJumpStep;
        struct CaptureOutput
        {
            float4 vertex : SV_POSITION;
            float2 uv : TEXCOORD0;
        };
        CaptureOutput CaptureVertex(appdata_img input)
        {
            CaptureOutput output;
            output.vertex = float4(input.vertex.xy, 0, 1);
            #if UNITY_UV_STARTS_AT_TOP
            output.vertex.y = -output.vertex.y;
            #endif
            output.uv = input.texcoord;
            return output;
        }
        half4 CaptureFragment(CaptureOutput input) : SV_Target
        {
            half alpha = tex2D(_SourceTex, input.uv).a;
            alpha = lerp(alpha, tex2D(_AlphaTex, input.uv).r, _EnableExternalAlpha);
            return half4(0,0,0,alpha);
        }
        float4 SeedFragment(v2f_img input) : SV_Target
        {
            float valid = step(0.5, tex2D(_MainTex, input.uv).a);
            return float4(input.uv * valid, valid, 0);
        }
        float4 FloodFragment(v2f_img input) : SV_Target
        {
            float4 closest = float4(0,0,0,0);
            float bestDistance = 1e10;
            [unroll]
            for (int y = -1; y <= 1; y++)
            {
                [unroll]
                for (int x = -1; x <= 1; x++)
                {
                    float2 uv = input.uv + float2(x,y) * _PalaceGlowJumpStep;
                    float4 seed = tex2Dlod(_MainTex, float4(saturate(uv),0,0));
                    float inside = step(0,uv.x) * step(0,uv.y) * step(uv.x,1) * step(uv.y,1);
                    float2 delta = (input.uv - seed.xy) / _Spread;
                    float distance = dot(delta,delta);
                    if (seed.z * inside > 0.5 && distance < bestDistance)
                    {
                        bestDistance = distance;
                        closest = seed;
                    }
                }
            }
            return closest;
        }
        half4 ResolveFragment(v2f_img input) : SV_Target
        {
            float4 nearest = tex2D(_MainTex, input.uv);
            float2 delta = (input.uv - nearest.xy) / _Spread;
            float proximity = nearest.z > 0.5 ? saturate(1 - length(delta)) : 0;
            // R stores smooth distance proximity; GB keep the nearest surface coordinate for flowing light.
            return half4(proximity, nearest.xy, tex2D(_SourceMask,input.uv).a);
        }
        ENDCG
        Pass
        {
            Name "Capture"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex CaptureVertex
            #pragma fragment CaptureFragment
            ENDCG
        }
        Pass
        {
            Name "Seeds"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment SeedFragment
            ENDCG
        }
        Pass
        {
            Name "Flood"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment FloodFragment
            ENDCG
        }
        Pass
        {
            Name "Resolve"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment ResolveFragment
            ENDCG
        }
    }
    Fallback Off
}
