// Godot Ocean Plugin - Type Registration
// This is a skeleton for future godot-cpp native extensions.
//
// Potential future uses:
//   - CPU FFT fallback for platforms without compute shader support
//   - High-performance wave sampling for 1000+ physics objects
//   - Custom mesh generation with SIMD optimization
//   - GPU readback ring buffer management
//
// Usage:
//   1. Clone godot-cpp as a sibling directory
//   2. Build: scons platform=windows target=template_release
//   3. Copy resulting .dll/.so to the Godot project's bin/ directory
//   4. Add to .gdextension file

#include <godot_cpp/core/class_db.hpp>
#include <godot_cpp/godot.hpp>

using namespace godot;

// Forward declarations of future classes
// class OceanFFTNative;
// class OceanWaveSamplerNative;

void initialize_ocean_plugin(ModuleInitializationLevel p_level) {
    if (p_level != MODULE_INITIALIZATION_LEVEL_SCENE) {
        return;
    }

    // Register native classes here when implemented:
    // ClassDB::register_class<OceanFFTNative>();
    // ClassDB::register_class<OceanWaveSamplerNative>();
}

void uninitialize_ocean_plugin(ModuleInitializationLevel p_level) {
    if (p_level != MODULE_INITIALIZATION_LEVEL_SCENE) {
        return;
    }
}

extern "C" {
    // Entry point for the GDExtension plugin
    GDExtensionBool GDE_EXPORT ocean_plugin_init(
        GDExtensionInterfaceGetProcAddress p_get_proc_address,
        GDExtensionClassLibraryPtr p_library,
        GDExtensionInitialization *r_initialization
    ) {
        godot::GDExtensionBinding::InitObject init_obj(p_get_proc_address, p_library, r_initialization);

        init_obj.register_initializer(initialize_ocean_plugin);
        init_obj.register_terminator(uninitialize_ocean_plugin);
        init_obj.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);

        return init_obj.init();
    }
}
