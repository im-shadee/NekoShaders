#pragma once

void ComputeGradientT_half(
    half3 position_os,
    half3 bounds_min_os,
    half3 bounds_max_os,
    half3 direction,
    half scale,
    half offset,
    int wrap_mode,
    out half out_t)
{
    half3 center_os = (bounds_min_os + bounds_max_os) * 0.5h;
    half3 extents_os = max(abs(bounds_max_os - bounds_min_os) * 0.5h, 0.0001h);

    half3 dir_normalized = length(direction) > 0.001h
        ? normalize(direction)
        : half3(0.0h, 1.0h, 0.0h);

    half3 centered_pos = position_os - center_os;
    half max_extent = dot(extents_os, abs(dir_normalized));
    half t = dot(centered_pos, dir_normalized) / max(max_extent, 0.0001h);

    half rawT = ((t + 1.0h) * 0.5h) * scale + offset;

    switch (wrap_mode)
    {
        // Clamp (offset does not change the way the gradient applies).
        case 0:
        default: out_t = saturate(rawT); break;
        
        // Mirror (repeats infinitely on both ends).
        case 1: out_t = abs(frac((rawT - 1.0h) * 0.5h) * 2.0h - 1.0h); break;
        
        // Mirror once (allows shifting from (0,1) to (-1,0). Clamps beyond.
        case 2: out_t = saturate(abs(rawT)); break;
        
        // Standard repeat; the top of the gradient is followed by the bottom of it.
        // Ensure the gradient doesn't wrap back up when evaluating frac(1).
        case 3: out_t = frac(rawT * 0.9998h + 0.0001h); break;
    }
}

void ComputeGradientT_float(
    float3 position_os,
    float3 bounds_min_os,
    float3 bounds_max_os,
    float3 direction,
    float scale,
    float offset,
    int wrap_mode,
    out float out_t)
{
    half t;
    ComputeGradientT_half(
        (half3)position_os, (half3)bounds_min_os, (half3)bounds_max_os,
        (half3)direction, (half)scale, (half)offset, wrap_mode,
        t
    );
    out_t = t;
}

void SampleGradient_half(
    half t,
    half4 c0, half4 c1, half4 c2, half4 c3,
    half4 c4, half4 c5, half4 c6, half4 c7,
    out half3 out_rgb, out half out_alpha)
{
    half4 colors[8] = { c0, c1, c2, c3, c4, c5, c6, c7 };

    half scaled = saturate(t) * 7.0h;
    int index = (int)floor(scaled);
    int next_index = min(index + 1, 7);
    half frac_part = frac(scaled);

    half4 col = lerp(colors[index], colors[next_index], frac_part);
    out_rgb = col.rgb;
    out_alpha = col.a;
}

void SampleGradient_float(
    float t,
    float4 c0, float4 c1, float4 c2, float4 c3,
    float4 c4, float4 c5, float4 c6, float4 c7,
    out float3 out_rgb, out float out_alpha)
{
    half3 rgb;
    half alpha;
    SampleGradient_half(
        (half)t,
        (half4)c0, (half4)c1, (half4)c2, (half4)c3,
        (half4)c4, (half4)c5, (half4)c6, (half4)c7,
        rgb, alpha);
    out_rgb = rgb;
    out_alpha = alpha;
}
