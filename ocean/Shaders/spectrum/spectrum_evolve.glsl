#version 450
#extension GL_EXT_samplerless_texture_functions : require

// Ocean Spectrum Time Evolution
// Evolves the wave spectrum in frequency domain:
// H(k, t) = H0(k) * exp(i*ω(k)*t) + conj(H0(-k)) * exp(-i*ω(k)*t)
//
// This is a per-frequency operation - fully parallel.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

// Input: initial spectrum H0 (packed RGBA: RG=conj(H0(-k)), BA=H0(k))
layout(set = 0, binding = 0, rgba32f) uniform readonly image2D spectrumInput;
// Output: time-evolved spectrum H(k,t) as complex (rg32f)
layout(set = 0, binding = 1, rgba32f) uniform writeonly image2D spectrumOutput;

layout(set = 0, binding = 2, std140) uniform TimeParams {
    float time;
    float gravity;
    float patchSize;
    uint N;
} timeParams;

const float PI = 3.14159265359;

void main() {
    uvec2 coord = gl_GlobalInvocationID.xy;
    if (coord.x >= timeParams.N || coord.y >= timeParams.N) return;

    uint N = timeParams.N;
    float halfN = float(N) / 2.0;

    // Compute k vector
    float nx = float(coord.x);
    float nz = float(coord.y);
    if (nx >= halfN) nx -= float(N);
    if (nz >= halfN) nz -= float(N);

    float kx = 2.0 * PI * nx / timeParams.patchSize;
    float kz = 2.0 * PI * nz / timeParams.patchSize;
    float kLen = sqrt(kx * kx + kz * kz);

    // Deep water dispersion: ω = sqrt(g * |k|)
    float omega = sqrt(timeParams.gravity * kLen);

    // cos(ωt), sin(ωt) for Hilbert transform
    float cosOmegaT = cos(omega * timeParams.time);
    float sinOmegaT = sin(omega * timeParams.time);

    // Read packed initial spectrum
    vec4 packed = imageLoad(spectrumInput, ivec2(coord));
    vec2 conjH0NegK = packed.rg; // conj(H0(-k))
    vec2 h0k = packed.ba;         // H0(k)

    // H(k, t) = H0(k) * exp(iωt) + conj(H0(-k)) * exp(-iωt)
    // = H0(k) * (cos(ωt) + i*sin(ωt)) + conj(H0(-k)) * (cos(ωt) - i*sin(ωt))

    // First term: H0(k) * exp(iωt)
    vec2 h0kExp = vec2(
        h0k.x * cosOmegaT - h0k.y * sinOmegaT,
        h0k.x * sinOmegaT + h0k.y * cosOmegaT
    );

    // Second term: conj(H0(-k)) * exp(-iωt)
    vec2 conjH0Exp = vec2(
        conjH0NegK.x * cosOmegaT + conjH0NegK.y * sinOmegaT,
        -conjH0NegK.x * sinOmegaT + conjH0NegK.y * cosOmegaT
    );

    // Sum
    vec2 hkt = h0kExp + conjH0Exp;

    imageStore(spectrumOutput, ivec2(coord), vec4(hkt, 0.0, 0.0));
}
