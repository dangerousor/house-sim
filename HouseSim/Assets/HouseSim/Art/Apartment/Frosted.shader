Shader "HouseSim/Frosted Daylight"
{
    Properties
    {
        _Grain("Etching", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Glazing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            struct WindowData
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            WindowData Vertex(float3 position : POSITION)
            {
                WindowData output;
                output.position = TransformObjectToHClip(position);
                output.uv = position.xy + .5;
                return output;
            }
            half4 Glazing(WindowData input) : SV_Target
            {
                float2 uv = input.uv;
                half grain = SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv * float2(.65,1)).r;
                float2 border = min(uv, 1 - uv);
                half rim = smoothstep(0, .064, min(border.x,border.y));
                half sky = smoothstep(.04,.95,uv.y + (grain-.3)*.27);
                half shadow = .25 * smoothstep(.44,.92,uv.x) * (1 - smoothstep(.16,.72,uv.y));
                half3 light = lerp(half3(.43,.58,.66),half3(1.7,1.96,2.15),sky);
                return half4(light * (.7 + .24*rim + .26*grain - shadow),1);
            }
            ENDHLSL
        }
    }
}
