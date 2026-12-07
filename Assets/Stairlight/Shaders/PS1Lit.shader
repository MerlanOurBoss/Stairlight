// PS1-style surface for URP (Forward+): diffuse lighting with point-light shadows and fog, plus
//  - vertex snapping to a coarse screen grid (global _PS1Snap = half the grid height; 0 = off),
//  - affine (screen-linear) texture mapping on mesh UVs, the PS1 "swimming" textures,
//  - planar world mapping for boxes (_Tiling > 0): constant texel density on any box size,
//  - optional unlit (emissive) mode, alpha cutout, a depth bias for decals and no fog (the yard outside).
Shader "Stairlight/PS1 Lit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Tiling ("World mapping, repeats per metre (0 = mesh UV)", Float) = 0
        _Affine ("Affine warp of mesh UV", Range(0, 1)) = 1
        _Unlit ("Unlit", Float) = 0
        _Cutoff ("Alpha cutoff (0 = opaque)", Range(0, 1)) = 0
        _ZBias ("Depth bias, negative = toward the camera (overlays, decals)", Float) = 0
        _Fog ("Fog (0 = off, for the view outside the windows)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Tiling;
            float _Affine;
            float _Unlit;
            float _Cutoff;
            float _Fog;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        float _PS1Snap; // global, set by the game

        // Vertices land on a coarse screen grid, so edges jitter as the camera moves.
        float4 SnapVertex(float4 positionCS)
        {
            if (_PS1Snap > 0 && positionCS.w > 0.05)
            {
                float2 grid = float2(_PS1Snap * _ScreenParams.x / _ScreenParams.y, _PS1Snap);
                positionCS.xy = round(positionCS.xy / positionCS.w * grid) / grid * positionCS.w;
            }
            return positionCS;
        }

        // Planar mapping by the dominant axis of the face normal.
        float2 WorldUV(float3 positionWS, float3 normalWS)
        {
            float3 n = abs(normalWS);
            float2 uv = (n.x > n.y && n.x > n.z) ? positionWS.zy : ((n.y > n.z) ? positionWS.xz : positionWS.xy);
            return uv * _Tiling;
        }

        void ClipCutout(float2 uv)
        {
            if (_Cutoff > 0)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Offset [_ZBias], [_ZBias] // snapped vertices would make overlays z-fight their walls

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 affineUV : TEXCOORD2; // xy: uv * w, z: w; dividing per pixel undoes perspective correction
                float2 uv : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = SnapVertex(p.positionCS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.affineUV = float3(o.uv * o.positionCS.w, o.positionCS.w);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = _Tiling > 0
                    ? WorldUV(input.positionWS, input.normalWS)
                    : lerp(input.uv, input.affineUV.xy / input.affineUV.z, _Affine);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                if (_Cutoff > 0) clip(albedo.a - _Cutoff);

                half3 color = albedo.rgb;
                if (_Unlit < 0.5)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                    inputData.fogCoord = input.fogFactor;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    inputData.bakedGI = SampleSH(inputData.normalWS);
                    inputData.shadowMask = half4(1, 1, 1, 1);

                    SurfaceData surface = (SurfaceData)0;
                    surface.albedo = albedo.rgb;
                    surface.alpha = 1;
                    surface.occlusion = 1;
                    surface.normalTS = half3(0, 0, 1);
                    color = UniversalFragmentBlinnPhong(inputData, surface).rgb;
                }
                return half4(_Fog > 0.5 ? MixFog(color, input.fogFactor) : color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                ClipCutout(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            Offset [_ZBias], [_ZBias]
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                o.positionCS = SnapVertex(TransformObjectToHClip(input.positionOS.xyz)); // must match the forward pass
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                ClipCutout(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
