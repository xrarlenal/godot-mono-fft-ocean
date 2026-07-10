shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;

//
// Ocean Surface Shader
// Combined vertex + fragment shader for the FFT ocean.
// Works with clipmap LOD rings.
//
// Vertex shader: samples displacement texture to deform the flat mesh.
// Fragment shader: computes PBR lighting, foam, reflection, refraction, SSS.
//

// ===== Displacement Textures =====
uniform sampler2D displacement_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D foam_texture : source_color, filter_linear_mipmap, repeat_enable;

// ===== LOD Parameters =====
uniform float lod_morph_alpha : hint_range(0.0, 1.0) = 0.0;
uniform float lod_world_size = 100.0;
uniform float lod_uv_scale = 1.0;

// ===== Displacement Settings =====
uniform float displacement_scale = 1.0;
uniform float choppiness = 1.5;
uniform float patch_size = 1000.0;
uniform vec3 camera_position = vec3(0.0);

// ===== Water Appearance =====
uniform vec4 shallow_color : source_color = vec4(0.0, 0.45, 0.35, 1.0);
uniform vec4 deep_color : source_color = vec4(0.0, 0.05, 0.15, 1.0);
uniform float max_depth : hint_range(0.0, 200.0) = 50.0;
uniform float foam_intensity : hint_range(0.0, 2.0) = 1.0;
uniform float foam_coverage : hint_range(0.0, 1.0) = 0.3;
uniform float edge_foam_distance : hint_range(0.01, 10.0) = 2.0;

// ===== Lighting =====
uniform float specular_intensity : hint_range(0.0, 1.0) = 0.5;
uniform float roughness_min : hint_range(0.0, 1.0) = 0.05;
uniform float roughness_max : hint_range(0.0, 1.0) = 0.4;

// ===== Physical Constants =====
const float GRAVITY = 9.81;
const float PI = 3.14159265359;
const float WATER_IOR = 1.333;
const float FOAM_JACOBIAN_THRESHOLD = 0.3;
const vec3 WATER_ABSORPTION = vec3(0.05, 0.15, 0.35);

// ===== Varyings =====
varying vec3 world_position;
varying vec2 world_xz;
varying float jacobian_value;
varying float lod_fade;

// ===== Helper Functions =====

// Fresnel reflectance (Schlick approximation)
float fresnel_schlick(float cos_theta, float f0) {
    return f0 + (1.0 - f0) * pow(1.0 - abs(cos_theta), 5.0);
}

// Compute normal from displacement gradient
vec3 compute_normal(sampler2D disp_map, vec2 uv, vec2 texel_size, float scale) {
    vec4 dC = texture(disp_map, uv);
    vec4 dR = texture(disp_map, uv + vec2(texel_size.x, 0.0));
    vec4 dL = texture(disp_map, uv - vec2(texel_size.x, 0.0));
    vec4 dU = texture(disp_map, uv + vec2(0.0, texel_size.y));
    vec4 dD = texture(disp_map, uv - vec2(0.0, texel_size.y));

    float hR = dR.r + dR.g;
    float hL = dL.r + dL.g;
    float hU = dU.r + dU.b;
    float hD = dD.r + dD.b;

    vec3 dx = vec3(2.0 * texel_size.x, hR - hL, dR.g - dL.g) * scale;
    vec3 dz = vec3(dU.b - dD.b, hU - hD, 2.0 * texel_size.y) * scale;

    return normalize(cross(dx, dz));
}

// Fast SSS approximation
vec3 fast_sss(vec3 water_color, float depth, vec3 light_dir, vec3 normal, vec3 view_dir) {
    float NdotL = max(dot(normal, light_dir), 0.0);
    float NdotV = max(dot(normal, view_dir), 0.0);
    float sss = exp(-depth * 0.5) * (1.0 - NdotV) * 0.3;
    float backlit = smoothstep(-0.2, 0.5, NdotL) * 0.5;
    return water_color * (1.0 + sss * backlit);
}

// ===== Vertex Shader =====
void vertex() {
    vec3 worldPos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_xz = worldPos.xz;

    vec2 uv = worldPos.xz / patch_size;
    uv = fract(uv);

    // Sample displacement
    vec4 disp = texture(displacement_map, uv);
    float h = disp.r;
    float dx = disp.g;
    float dz = disp.b;
    jacobian_value = disp.a;

    // Apply displacement
    worldPos.y += h * displacement_scale;
    worldPos.x += dx * choppiness * displacement_scale;
    worldPos.z += dz * choppiness * displacement_scale;

    // LOD edge detection for morphing
    vec2 local_uv = worldPos.xz / lod_world_size;
    vec2 abs_uv = abs(local_uv) * 2.0;
    float edge_dist = max(abs_uv.x, abs_uv.y);
    lod_fade = smoothstep(0.7, 1.0, edge_dist);

    world_position = worldPos;

    // Convert back to local space for Godot
    VERTEX = (inverse(MODEL_MATRIX) * vec4(worldPos, 1.0)).xyz;
}

// ===== Fragment Shader =====
void fragment() {
    vec2 uv = world_xz / patch_size;
    uv = fract(uv);
    vec2 texel_size = 1.0 / vec2(textureSize(displacement_map, 0));

    // Reconstruct normal from displacement gradient
    vec3 wave_normal = compute_normal(displacement_map, uv, texel_size, displacement_scale);
    NORMAL = normalize(mix(wave_normal, vec3(0.0, 1.0, 0.0), lod_fade));

    // View and light directions
    vec3 view_dir = normalize(EYE_OFFSET);
    vec3 light_dir = normalize(vec3(0.5, 0.8, 0.3)); // Sun direction
    float NdotV = abs(dot(NORMAL, view_dir));
    float NdotL = max(dot(NORMAL, light_dir), 0.0);

    // Fresnel
    float fresnel = fresnel_schlick(NdotV, 0.02);

    // Roughness varies with fresnel (rougher at glancing angles)
    float roughness = mix(roughness_min, roughness_max, fresnel);

    // Specular (sun glint)
    vec3 half_vec = normalize(light_dir + view_dir);
    float NdotH = max(dot(NORMAL, half_vec), 0.0);
    float spec = pow(NdotH, (1.0 - roughness) * 256.0) * specular_intensity;

    // Water color (depth-based)
    float depth = 10.0; // Placeholder - use depth buffer in real implementation
    vec3 water_base = mix(shallow_color.rgb, deep_color.rgb, clamp(depth / max_depth, 0.0, 1.0));

    // SSS
    water_base = fast_sss(water_base, depth, light_dir, NORMAL, view_dir);

    // Reflection (simplified - use environment/sky)
    vec3 reflect_dir = reflect(-view_dir, NORMAL);
    vec3 reflection = vec3(0.3, 0.5, 0.7); // Sky placeholder

    // Combine reflection and refraction
    vec3 water_color = mix(water_base, reflection, fresnel);

    // Foam
    float foam = 0.0;
    if (jacobian_value < FOAM_JACOBIAN_THRESHOLD) {
        foam = clamp(1.0 - jacobian_value / FOAM_JACOBIAN_THRESHOLD, 0.0, 1.0);
        foam = foam * foam * foam * foam_intensity;

        // Add foam texture detail
        vec2 foam_uv = world_xz * 0.05;
        float foam_detail = texture(foam_texture, foam_uv).r;
        foam *= foam_detail * foam_coverage;
    }
    foam *= (1.0 - lod_fade);

    // Final composition
    vec3 foam_color = vec3(0.95);

    ALBEDO = mix(water_color, foam_color, clamp(foam, 0.0, 1.0));
    METALLIC = 0.0;
    SPECULAR = spec * (1.0 - foam);
    ROUGHNESS = roughness;
    ALPHA = 1.0;
    EMISSION = spec * vec3(1.0, 0.95, 0.8) * 0.1;
}
