// The layer of dust on a solar panel. Its mask is what the brush has left (DustMask.cs).
Shader "Moonbase/Dust"
{
    Properties { [HDR] _BaseColor ("Colour (linear)", Vector) = (0.46, 0.43, 0.38, 1) [NoScaleOffset] _Mask ("Mask", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Offset -1, -1 Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #include "MoonbaseCommon.hlsl"
            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _Mask_TexelSize;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float3 r : TEXCOORD3; float3 u : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv;
                o.r = TransformObjectToWorldDir(float3(-1, 0, 0)); o.u = TransformObjectToWorldDir(float3(0, 1, 0)); return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 e = _Mask_TexelSize.xy; float a = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv).r;
                float dx = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv + float2(e.x, 0)).r - a, dy = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, i.uv + float2(0, e.y)).r - a;
                float grain = frac(sin(dot(floor(i.uv * float2(720, 420)), float2(12.9898, 78.233))) * 43758.5453);
                float3 n = normalize(i.n - (i.r * dx + i.u * dy) * 1.5);
                float3 c = Lit(_BaseColor.rgb * (0.86 + 0.28 * grain), 0, 1, i.w, n, normalize(GetCameraPositionWS() - i.w));
                return half4(Film(c), saturate(a * 1.25 - grain * 0.12) * 0.97);
            }
            ENDHLSL
        }
    }
}
