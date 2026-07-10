shader_type spatial;
render_mode cull_disabled, vertex_lighting;

// Ocean Vertex Shader
// Displaces a flat XZ grid mesh using the FFT displacement texture.
// Designed for clipmap LOD rings - each ring samples from the same
// displacement texture but at different world-space scales.

// --- Uniforms (set from C# OceanMaterial) ---

// Displacement texture from FFT compute pipeline
// R = height, G = displacement X, B = displacement Z, A = jacobian
uniform sampler2D displacement_map : source_color, filter_linear_mipmap, repeat_enable;

// LOD morphing parameters
uniform float lod_morph_alpha = 0.0;      // Blend factor for LOD transition (0=inner, 1=outer ring blend)
uniform float lod_world_size = 100.0;     // World size of this clipmap ring
uniform float lod_uv_scale = 1.0;         // UV scale for this ring

// Camera position (for LOD snapping)
uniform vec3 camera_position = vec3(0.0);

// Displacement settings
uniform float displacement_scale = 1.0;
uniform float choppiness = 1.5;

// Patch world size (of the FFT simulation)
uniform float patch_size = 1000.0;

// --- Varyings to fragment shader ---
varying vec3 world_position;
varying vec3 world_normal_flat;
varying float foam_value;
varying float lod_fade;
varying vec2 world_xz;

void vertex() {
    // Calculate world-space position from model-space vertex
    // Model matrix transforms the flat grid to world space
    vec3 worldPos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    world_xz = worldPos.xz;

    // Compute UV in the displacement texture
    // The displacement texture wraps/repeats over the ocean patch
    vec2 uv = worldPos.xz / patch_size;
    uv = fract(uv); // Wrap for repeating ocean tiles

    // Sample displacement texture
    vec4 displacement = texture(displacement_map, uv);

    float height = displacement.r;
    float dispX = displacement.g;
    float dispZ = displacement.b;
    float jacobian = displacement.a;

    // Apply vertical and horizontal displacement
    worldPos.y += height * displacement_scale;
    worldPos.x += dispX * choppiness * displacement_scale;
    worldPos.z += dispZ * choppiness * displacement_scale;

    // LOD morphing: blend to lower-resolution LOD at ring edges
    // The lod_fade is calculated based on distance from ring center
    vec2 localUV = worldPos.xz / lod_world_size;
    vec2 absUV = abs(localUV) * 2.0; // Map to [0, 2]
    float edgeDistance = max(absUV.x, absUV.y); // Max of X and Z distance
    lod_fade = smoothstep(0.7, 1.0, edgeDistance); // Fade when near edge

    // Pass to fragment shader
    world_position = worldPos;
    world_normal_flat = vec3(0.0, 1.0, 0.0); // Placeholder, recomputed in fragment
    foam_value = jacobian;

    // Transform final world position back to clip space
    VERTEX = (inverse(MODEL_MATRIX) * vec4(worldPos, 1.0)).xyz;

    // Standard vertex transforms
    // Note: TANGENT, BINORMAL, NORMAL are set in fragment shader
}
