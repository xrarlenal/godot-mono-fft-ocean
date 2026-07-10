// Ocean Shader Common Functions
// Shared constants and utility functions for ocean vertex and fragment shaders.

// Physical constants
const float GRAVITY = 9.81;
const float PI = 3.14159265359;

// Water IOR (Index of Refraction)
const float WATER_IOR = 1.333;

// Foam threshold - Jacobian values below this trigger foam
const float FOAM_JACOBIAN_THRESHOLD = 0.3;

// Deep water absorption coefficients (RGB)
const vec3 WATER_ABSORPTION = vec3(0.05, 0.15, 0.35);

// Schlick's approximation for Fresnel reflectance
// cosTheta: abs(dot(normal, viewDir))
// F0: reflectance at normal incidence
float fresnelSchlick(float cosTheta, float F0) {
    return F0 + (1.0 - F0) * pow(1.0 - cosTheta, 5.0);
}

// Fresnel for air-water interface
// F0 for water ≈ 0.02
float fresnelWater(float cosTheta) {
    return fresnelSchlick(cosTheta, 0.02);
}

// Compute normal from displacement map using central differences
vec3 computeWaveNormal(sampler2D displacementMap, vec2 uv, vec2 texelSize, float displacementScale) {
    // Sample displacement at neighboring texels
    vec4 dC = texture(displacementMap, uv);
    vec4 dR = texture(displacementMap, uv + vec2(texelSize.x, 0.0));
    vec4 dL = texture(displacementMap, uv - vec2(texelSize.x, 0.0));
    vec4 dU = texture(displacementMap, uv + vec2(0.0, texelSize.y));
    vec4 dD = texture(displacementMap, uv - vec2(0.0, texelSize.y));

    // Reconstruct displaced positions at neighbors
    float hC = dC.r;
    float hR = dR.r + dR.g; // height + displacementX
    float hL = dL.r + dL.g;
    float hU = dU.r + dU.b; // height + displacementZ
    float hD = dD.r + dD.b;

    // World-space derivatives
    vec3 dx = vec3(2.0 * texelSize.x, hR - hL, dR.g - dL.g) * displacementScale;
    vec3 dz = vec3(dU.b - dD.b, hU - hD, 2.0 * texelSize.y) * displacementScale;

    // Normal = cross(dx, dz)
    vec3 normal = normalize(cross(dx, dz));
    return normal;
}

// Fast subsurface scattering approximation for shallow water
// Based on Burley (2015) normalized diffusion profile
vec3 fastSSS(vec3 color, float depth, vec3 lightDir, vec3 normal, vec3 viewDir) {
    float NdotL = max(dot(normal, lightDir), 0.0);
    float NdotV = max(dot(normal, viewDir), 0.0);

    // Empirical SSS factor based on depth and angle
    float sss = exp(-depth * 0.5) * (1.0 - NdotV) * 0.3;

    // Scatter more light when backlit
    float backlit = smoothstep(-0.2, 0.5, NdotL) * 0.5;

    return color * (1.0 + sss * backlit);
}

// Deep/shallow water color interpolation
vec3 waterColor(vec3 shallowColor, vec3 deepColor, float depth, float maxDepth) {
    float t = clamp(depth / maxDepth, 0.0, 1.0);
    return mix(shallowColor, deepColor, t);
}

// Calculate foam from Jacobian determinant
// Jacobian < 0 means the wave surface folds over itself (breaking)
float calculateFoam(float jacobian, float foamIntensity) {
    float foam = clamp(1.0 - jacobian / FOAM_JACOBIAN_THRESHOLD, 0.0, 1.0);
    return foam * foam * foam * foamIntensity; // Power curve for nicer falloff
}

// Edge foam detection using depth buffer difference
float calculateEdgeFoam(float pixelDepth, float oceanDepth, float foamDistance) {
    float depthDiff = abs(pixelDepth - oceanDepth);
    return 1.0 - clamp(depthDiff / foamDistance, 0.0, 1.0);
}
