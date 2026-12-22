// Everything solid: painted metal, rock, cloth, foil. One pass, no textures beyond a colour and a normal map.
Shader "Moonbase/Surface"
{
    Properties
    {
        [HDR] _BaseColor ("Colour (linear)", Vector) = (1, 1, 1, 1)
        _BaseMap ("Map", 2D) = "white" {}
        [NoScaleOffset] _NormalMap ("Normals", 2D) = "bump" {}
        _Emission ("Emission (linear)", Vector) = (0, 0, 0, 0)
        _Metallic ("Metallic", Float) = 0
        _Roughness ("Roughness", Float) = 0.8
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _OffsetFactor ("Offset factor", Float) = 0
        [HideInInspector] _OffsetUnits ("Offset units", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "MoonbaseCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _BaseMap_ST, _Emission; float _Metallic, _Roughness, _Cull, _SrcBlend, _DstBlend, _ZWrite, _OffsetFactor, _OffsetUnits;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha ZWrite [_ZWrite] Offset [_OffsetFactor], [_OffsetUnits]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; half3 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n);
                o.t = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw; o.c = i.c.rgb; return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor; base.rgb *= i.c;
                float3 n = normalize(i.n);
            #if defined(_NORMALMAP)
                float3 m = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).xyz * 2 - 1;
                n = normalize(i.t.xyz * m.x + cross(i.n, i.t.xyz) * i.t.w * m.y + i.n * max(m.z, 0.01));
            #endif
                if (!front) n = -n;
                float3 c = Lit(base.rgb, _Metallic, _Roughness, i.w, n, normalize(GetCameraPositionWS() - i.w)) + _Emission.rgb;
                return half4(Film(c), base.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float3 _LightDirection;
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.p.xyz), TransformObjectToWorldNormal(i.n), _LightDirection));
            #if UNITY_REVERSED_Z
                p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
            #else
                p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return p;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
