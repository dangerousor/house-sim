Shader "HouseSim/Meter Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Relief", Range(0,2)) = 1
        _MetallicGlossMap("Metallic and smoothness", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0,1)) = 1
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _OcclusionStrength("Occlusion", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "MeterLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MeterVertex
            #pragma fragment MeterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings MeterVertex(Attributes input)
            {
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                VertexNormalInputs basis = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                input.texcoord = float2(dot(position, basis.tangentWS), dot(position, basis.bitangentWS));
                return LitPassVertex(input);
            }

            half4 MeterFragment(Varyings input) : SV_Target
            {
                half4 color;
                LitPassFragment(input, color);
                float3 world = input.positionWS;
                float2 panel = float2(world.x + world.z, world.y);
                float2 joints = abs(frac(panel / float2(1.2, 1.3) + .5) - .5);
                float2 filterWidth = max(fwidth(panel), .0001);
                float2 seam = 1 - smoothstep(.001, .002 + filterWidth, joints);
                float2 anchor = (frac(panel / .65 + float2(.11,0)) - .5) * .65;
                float pit = 1 - smoothstep(.009, .011 + filterWidth.x, length(anchor));
                float edge = 1 - smoothstep(.014, .018 + filterWidth.x, length(anchor));
                float weathering = 1 - smoothstep(0, .24, world.y);
                float detail = .16 * max(seam.x,seam.y) + .38 * pit + .18 * edge;
                float fade = 1 - smoothstep(.012, .03, max(filterWidth.x,filterWidth.y));
                color.rgb *= 1 - (detail * fade + weathering * .26) * (1 - abs(input.normalWS.y));
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/Meta"
    }
}
