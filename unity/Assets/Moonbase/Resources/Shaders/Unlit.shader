// Lamps, screens, labels, stars, dust in flight: a colour that is what it is.
Shader "Moonbase/Unlit"
{
    Properties
    {
        [HDR] _BaseColor ("Colour (linear)", Vector) = (1, 1, 1, 1)
        _BaseMap ("Map", 2D) = "white" {}
        [HideInInspector] _Tone ("Film curve", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _SrcBlend ("Src", Float) = 1
        [HideInInspector] _DstBlend ("Dst", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [HideInInspector] _ZTest ("ZTest", Float) = 4
        [HideInInspector] _OffsetFactor ("Offset factor", Float) = 0
        [HideInInspector] _OffsetUnits ("Offset units", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Forward" Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha ZWrite [_ZWrite] ZTest [_ZTest] Offset [_OffsetFactor], [_OffsetUnits]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "MoonbaseCommon.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _BaseMap_ST; float _Tone, _Cull, _SrcBlend, _DstBlend, _ZWrite, _ZTest, _OffsetFactor, _OffsetUnits;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.uv = i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw; o.c = i.c * _BaseColor; return o; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.c;
                if (_Tone > 0.5) c.rgb = Film(c.rgb);
                return c;
            }
            ENDHLSL
        }
    }
}
