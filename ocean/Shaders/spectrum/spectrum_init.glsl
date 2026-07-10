#version 450
#extension GL_EXT_samplerless_texture_functions : require

// Ocean Spectrum Initialization
// Generates the initial frequency-domain ocean wave spectrum H0(k)
// using the Phillips spectrum model and Gaussian random numbers.
// Each thread computes one (kx, kz) frequency pair.

layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;

// Output: complex spectrum H0(k) + conj(H0(-k)) packed as RGBA32F
// R,G = conj(H0(-k)), B,A = H0(k)
layout(set = 0, binding = 0, rgba32f) uniform writeonly image2D spectrumOutput;

// Spectrum parameters
layout(set = 0, binding = 1, std140) uniform SpectrumParams {
    uint N;                 // Grid resolution
    float patchSize;        // World size of ocean patch (meters)
    float windSpeed;        // Wind speed (m/s)
    float windDirX;         // Wind direction X component
    float windDirZ;         // Wind direction Z component
    float waveAmplitude;    // Global amplitude scale
    float smallWaveSuppression; // Phillips A parameter
    uint seed;              // Random seed
    float gravity;          // Gravitational acceleration
} params;

// Constants
const float PI = 3.14159265359;

// Simple PCG hash for generating pseudo-random numbers on GPU
// Based on PCG Hash by Mark Jarzynski and Marc Olano
uint pcgHash(uint input) {
    uint state = input * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}

// Generate Gaussian random number using Box-Muller transform
// Input: two uniform random values in [0, 1]
// Returns a pair of independent standard normal variables
vec2 gaussianRandom(inout uint seed) {
    float u1 = float(pcgHash(seed)) / 4294967296.0;
    seed = pcgHash(seed);
    float u2 = float(pcgHash(seed)) / 4294967296.0;
    seed = pcgHash(seed);

    float r = sqrt(-2.0 * log(max(u1, 0.0000001)));
    float theta = 2.0 * PI * u2;
    return vec2(r * cos(theta), r * sin(theta));
}

// Phillips spectrum value for wave vector k
float phillipsSpectrum(vec2 k, vec2 windDir) {
    float kLen = length(k);
    if (kLen < 0.00001) return 0.0;

    float kLen2 = kLen * kLen;
    float kLen4 = kLen2 * kLen2;

    // Largest wave parameter: L = V^2 / g
    float L = params.windSpeed * params.windSpeed / params.gravity;
    float kL = kLen * L;
    if (kL < 0.00001) return 0.0;

    float kL2 = kL * kL;

    // exp(-1 / (kL)^2)
    float expTerm = exp(-1.0 / kL2);

    // |k_hat · w_hat|^2  (directional spreading)
    float kx = k.x / kLen;
    float kz = k.y / kLen;
    float kDotW = kx * windDir.x + kz * windDir.y;
    float directionalTerm = kDotW * kDotW;

    // Small wave suppression
    float smallWave = exp(-kLen2 * params.smallWaveSuppression);

    return params.waveAmplitude * (expTerm / kLen4) * directionalTerm * smallWave;
}

void main() {
    uvec2 coord = gl_GlobalInvocationID.xy;
    if (coord.x >= params.N || coord.y >= params.N) return;

    uint N = params.N;
    float halfN = float(N) / 2.0;

    // Compute wave vector k from grid coordinates
    float nx = float(coord.x);
    float nz = float(coord.y);
    if (nx >= halfN) nx -= float(N);
    if (nz >= halfN) nz -= float(N);

    float kx = 2.0 * PI * nx / params.patchSize;
    float kz = 2.0 * PI * nz / params.patchSize;
    vec2 k = vec2(kx, kz);

    vec2 windDir = vec2(params.windDirX, params.windDirZ);

    // Phillips spectrum value
    float phillips = phillipsSpectrum(k, windDir) * 0.5;

    // Generate random complex numbers for H0(k)
    uint seedBase = params.seed + coord.x * 7919u + coord.y * 6271u;
    vec2 gaussR = gaussianRandom(seedBase);
    vec2 gaussI = gaussianRandom(seedBase);

    float sqrtPhillips = sqrt(phillips);
    // H0(k) = (ξ_r + i*ξ_i) * sqrt(Ph(k) / 2)
    vec2 h0k = vec2(
        (gaussR.x * sqrtPhillips - gaussI.x * sqrtPhillips),
        (gaussR.y * sqrtPhillips + gaussI.y * 0.0) // simplified
    );
    // Actually: H0 = (ε1 + i*ε2) * sqrt(Ph/2)
    // Re: ε1*sqrt(Ph/2), Im: ε2*sqrt(Ph/2)
    h0k = vec2(gaussR.x, gaussR.y) * sqrtPhillips;

    // Compute H0*(-k) from the conjugate position
    uint mirrorX = (N - coord.x) % N;
    uint mirrorY = (N - coord.y) % N;
    vec2 kMirror = -k;

    float phillipsMirror = phillipsSpectrum(kMirror, windDir) * 0.5;
    float sqrtPhillipsMirror = sqrt(phillipsMirror);

    uint seedMirror = params.seed + mirrorX * 7919u + mirrorY * 6271u;
    vec2 gaussRMirror = gaussianRandom(seedMirror + 12345u);
    vec2 h0NegK = vec2(gaussRMirror.x, gaussRMirror.y) * sqrtPhillipsMirror;

    // Conjugate of H0(-k)
    vec2 conjH0NegK = vec2(h0NegK.x, -h0NegK.y);

    // Pack into RGBA: RG = conj(H0(-k)), BA = H0(k)
    imageStore(spectrumOutput, ivec2(coord), vec4(conjH0NegK, h0k));
}
