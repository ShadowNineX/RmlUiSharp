#pragma once

#include "event.hpp"
#include <RmlUi/Core/Header.h>

namespace sharp {

struct DataBindingCallbacks {
    using Create = uint64_t (*)(uint64_t, const char*, const char*, const char*, const char*);
    using Release = void (*)(uint64_t);
    using WriteView = int (*)(void*, int, const char*, const char*, int);
    using View = int (*)(uint64_t, const VariantData*, void*, WriteView);
    using Controller = int (*)(uint64_t, const EventData*, const VariantData*, void*, decltype(&VariantData::assign));

    uint64_t registration;
    Create create;
    Release release;
    View view;
    Controller controller;
};

struct StructuralDataViewCallbacks {
    using Create = uint64_t (*)(uint64_t, const char*, const char*, const char*, const char*);
    using Release = DataBindingCallbacks::Release;
    using WriteRml = int (*)(void*, const char*, size_t);
    using View = int (*)(uint64_t, const VariantData*, void*, WriteRml);

    uint64_t registration;
    Create create;
    Release release;
    View view;
};

struct DataBindingRegistry;
RMLUICORE_API DataBindingRegistry* create_data_binding_registry();
RMLUICORE_API void destroy_data_binding_registry(DataBindingRegistry*) noexcept;
RMLUICORE_API void register_data_binding(DataBindingRegistry&, const Rml::String&, DataBindingCallbacks);
RMLUICORE_API void register_structural_data_view(DataBindingRegistry&, const Rml::String&, StructuralDataViewCallbacks);

} // namespace sharp
