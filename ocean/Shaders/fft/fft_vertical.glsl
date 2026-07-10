#version 450
#extension GL_EXT_samplerless_texture_functions : require

// Vertical 1D IFFT pass for ocean FFT.
// Same as horizontal but processing columns instead of rows.

#include "butterfly.glsl"

layout(set = 0, binding = 3, rgba32f) uniform readonly image2D inputSpectrum;
layout(set = 0, binding = 4, rgba32f) uniform writeonly image2D outputSpectrum;

layout(local_size_x = 8, local_size_y = 1, local_size_z = 1) in;

void main() {
    uint N = fftParams.N;
    uint stages = fftParams.stages;
    uint col = gl_GlobalInvocationID.y; // Which column we're processing

    uint threadRow = gl_GlobalInvocationID.x;
    if (threadRow >= N) return;

    // Read from input at (col, threadRow)
    vec2 value = imageLoad(inputSpectrum, ivec2(col, threadRow)).rg;

    uint revRow = bitReverse(threadRow, stages);

    // Write bit-reversed
    imageStore(outputSpectrum, ivec2(col, revRow), vec4(value, 0.0, 0.0));
}
