#version 450

// Butterfly operation for FFT/IFFT
// Shared functions used by both horizontal and vertical FFT passes.

// Precomputed butterfly texture (twiddle factors).
// Layout: width = N (FFT size), height = log2(N) (stages).
// Format: rg32f (real, imaginary parts of complex twiddle factor).
layout(set = 0, binding = 0) uniform texture2D butterflyTexture;
layout(set = 0, binding = 1) uniform sampler butterflySampler;

// FFT parameters uniform
layout(set = 0, binding = 2, std140) uniform FftParams {
    uint N;          // FFT resolution
    uint stages;     // log2(N)
    float sign;      // 1.0 for IFFT, -1.0 for FFT
    float padding;
} fftParams;

// Load twiddle factor W_N^k for a given stage and index.
// stage: 0 to stages-1
// index: 0 to N/2 - 1
vec2 getTwiddle(uint stage, uint index) {
    // The butterfly texture stores (cos, sin) at (index, stage)
    vec2 uv = vec2(float(index) / float(fftParams.N), float(stage) / float(fftParams.stages));
    return texture(sampler2D(butterflyTexture, butterflySampler), uv).rg;
}

// Complex multiplication: (a + ib) * (c + id) = (ac - bd) + i(ad + bc)
vec2 complexMul(vec2 a, vec2 b) {
    return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x);
}

// Complex addition
vec2 complexAdd(vec2 a, vec2 b) {
    return a + b;
}

// Complex subtraction
vec2 complexSub(vec2 a, vec2 b) {
    return a - b;
}

// Complex exponential: e^(i*theta)
vec2 complexExp(float theta) {
    return vec2(cos(theta), sin(theta));
}

// In-place butterfly operation:
// a' = a + W * b
// b' = a - W * b
void butterfly(inout vec2 a, inout vec2 b, vec2 W) {
    vec2 wb = complexMul(W, b);
    vec2 tempA = complexAdd(a, wb);
    vec2 tempB = complexSub(a, wb);
    a = tempA;
    b = tempB;
}

// Compute index reversal for bit-reversed addressing
uint bitReverse(uint x, uint numBits) {
    uint result = 0u;
    for (uint i = 0u; i < numBits; i++) {
        result = (result << 1u) | (x & 1u);
        x >>= 1u;
    }
    return result;
}
