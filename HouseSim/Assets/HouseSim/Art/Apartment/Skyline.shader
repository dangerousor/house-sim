Shader "HouseSim/Skyline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Facade
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vertex(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings output;
                output.world = TransformObjectToWorld(position);
                output.position = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(normal);
                output.fog = ComputeFogFactor(output.position.z);
                return output;
            }

            half4 Facade(Varyings input) : SV_Target
            {
                float2 address = float2(input.world.x + input.world.z, input.world.y + 19) / float2(2.58,3);
                float2 pane = abs(frac(address) - .5);
                half shade = frac(dot(floor(address), float2(.357, .219)));
                half3 color = half3(.64, .64, .6);
                if (pane.y > .445) color *= .7;
                if (pane.x < .31 && pane.y < .275)
                    color = (pane.x < .022 || pane.y > .24) ? .51 : half3(.12,.2,.26) * (.75 + shade);
                if (abs(input.normal.y) > .9) color = input.world.y < -18 ? half3(.14,.22,.16) : .65;
                color *= .88 + .36 * input.normal.z - .22 * input.normal.x;
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
