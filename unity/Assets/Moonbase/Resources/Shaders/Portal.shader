// A window onto the other place, and the visor's scope: a picture drawn by a second camera (Portal.cs).
Shader "Moonbase/Portal"
{
    Properties { [NoScaleOffset] _View ("View", 2D) = "black" {} _Round ("Scope", Float) = 0 [HideInInspector] _ZTest ("ZTest", Float) = 4 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest [_ZTest]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "MoonbaseCommon.hlsl"
            TEXTURE2D(_View); SAMPLER(sampler_View);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _ViewProj; float _Round, _ZTest;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_Round > 0.5)
                {
                    float r = length(i.uv - 0.5) * 2; clip(1 - r);
                    return half4(lerp(SAMPLE_TEXTURE2D(_View, sampler_View, i.uv).rgb, float3(0.275, 0.434, 0.102), smoothstep(0.95, 0.96, r)), 1); // a rim in lamp green
                }
                float4 c = mul(_ViewProj, float4(i.w, 1)); // where this point of the glass is in the second camera's picture
                return half4(SAMPLE_TEXTURE2D(_View, sampler_View, c.xy / c.w * 0.5 + 0.5).rgb, 1);
            }
            ENDHLSL
        }
    }
}
