// Shared by the Moonbase shaders: the light, and the film curve. All light is global: Sky.cs sets it once a frame.
#ifndef MOONBASE_COMMON
#define MOONBASE_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

#define HALL_Y 400.0 // the hall stands 600 m above the Moon (Place.cs): everything up there is lit by the hall's own lamps
float4 _MB_SunDir;      // toward the sun
float4 _MB_SunCol, _MB_MoonSky, _MB_MoonGround, _MB_EnvGround;
float4 _MB_HallDir, _MB_HallDown, _MB_HallSky, _MB_HallGround;
float4 _MB_LampPos[4];  // xyz, range
float4 _MB_LampDir[4];  // xyz, decay
float4 _MB_LampCol[4];  // candela, cos of the outer edge (-2: a bare bulb)
float4 _MB_LampCone[4]; // x: cos of the inner edge

float3 Film(float3 c) // three.js's ACES filmic curve, at the page's exposure of 0.95
{
    c *= 0.95 / 0.6;
    float3 a = float3(dot(c, float3(0.59719, 0.35458, 0.04823)), dot(c, float3(0.07600, 0.90834, 0.01566)), dot(c, float3(0.02840, 0.13383, 0.83777)));
    a = (a * (a + 0.0245786) - 0.000090537) / (a * (0.983729 * a + 0.4329510) + 0.238081);
    return saturate(float3(dot(a, float3(1.60475, -0.53108, -0.07367)), dot(a, float3(-0.10208, 1.10813, -0.00605)), dot(a, float3(-0.00327, -0.07276, 1.07602))));
}

half SunShadow(float3 positionWS, float3 normalWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    float4 at = TransformWorldToShadowCoord(positionWS + normalWS * 0.03);
    return lerp(MainLightRealtimeShadow(at), 1.0h, GetMainLightShadowFade(positionWS));
#else
    return 1.0h;
#endif
}

// A little of the light a lamp gives comes back as a highlight (GGX, cut down for a headset).
float3 Shine(float3 n, float3 v, float3 l, float3 f0, float rough)
{
    float3 h = normalize(l + v); float a = rough * rough, a2 = a * a, nh = saturate(dot(n, h)), lh = saturate(dot(l, h)), d = nh * nh * (a2 - 1) + 1.00001;
    return f0 * (a2 / (d * d * max(0.1, lh * lh) * (rough * 4.0 + 2.0)));
}

// Light on a surface. albedo and the lamps are linear; every lamp's strength is already divided by pi.
float3 Lit(float3 albedo, float metal, float rough, float3 positionWS, float3 n, float3 v)
{
    float3 diffuse = albedo * (1 - metal), f0 = lerp(0.04, albedo, metal), sum;
    float up = n.y * 0.5 + 0.5;
    if (positionWS.y > HALL_Y)
    {
        float3 sky = lerp(_MB_HallGround.rgb, _MB_HallSky.rgb, up), l = _MB_HallDir.xyz;
        float3 r = reflect(-v, n);
        sum = diffuse * sky + f0 * lerp(_MB_HallGround.rgb, _MB_HallSky.rgb, saturate(r.y * 0.5 + 0.5)) * 0.8;
        sum += saturate(dot(n, l)) * _MB_HallDown.rgb * (diffuse + Shine(n, v, l, f0, rough));
    }
    else
    {
        float3 l = _MB_SunDir.xyz, r = reflect(-v, n); float nl = saturate(dot(n, l));
        sum = diffuse * (lerp(_MB_MoonGround.rgb, _MB_MoonSky.rgb, up) + _MB_EnvGround.rgb * (0.5 - 0.5 * n.y)); // the bright ground lights things from below
        sum += (f0 + (1 - rough) * 0.12 * pow(1 - saturate(dot(n, v)), 5)) * _MB_EnvGround.rgb * (1 - smoothstep(-0.35 * rough - 0.04, 0.35 * rough + 0.04, r.y));
        if (nl > 0) sum += nl * SunShadow(positionWS, n) * _MB_SunCol.rgb * (diffuse + Shine(n, v, l, f0, rough));
    }
    for (int i = 0; i < 4; i++)
    {
        float3 to = _MB_LampPos[i].xyz - positionWS; float d2 = dot(to, to), range = _MB_LampPos[i].w;
        if (d2 >= range * range) continue;
        float d = sqrt(d2) + 0.0001; float3 l = to / d; float edge = d / range; edge *= edge; edge = saturate(1 - edge * edge);
        float k = edge * edge / max(pow(d, _MB_LampDir[i].w), 0.01) * saturate(dot(n, l));
        if (_MB_LampCol[i].w > -1.5) k *= smoothstep(_MB_LampCol[i].w, _MB_LampCone[i].x, dot(-l, _MB_LampDir[i].xyz));
        sum += k * _MB_LampCol[i].rgb * (diffuse + Shine(n, v, l, f0, rough));
    }
    return sum;
}
#endif
