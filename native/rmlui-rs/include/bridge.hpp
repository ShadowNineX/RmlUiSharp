#pragma once

#include "rust/cxx.h"
#include "services.hpp"
#include "data_model.hpp"
#include "data_variable_access.hpp"
#include "data_instancer_core.hpp"
#include "tree.hpp"
#include "form_submission.hpp"
#include "text_lines.hpp"
#include "text_input.hpp"
#include "transform_authoring.hpp"
#include "stylesheets.hpp"
#include "stylesheet_decorators.hpp"
#include "stylesheet_media_queries.hpp"
#include "property_dictionaries.hpp"
#include "element_style_view.hpp"
#include "data_binding_apply.hpp"
#include "render_manager_identity.hpp"
#include <RmlUi/Core/ElementScroll.h>
#include "effects.hpp"
#include "element_instancer.hpp"
#include "dom_import.hpp"
#include "inline_event_instancer.hpp"
#include "event_projection.hpp"
#include "drag_event_core.hpp"
#include "native_object_instancers.hpp"
#include "decorator_instancer.hpp"
#include "filter_instancer.hpp"
#include "font_effect_instancer.hpp"
#include "computed_styles.hpp"
#include <algorithm>
#include <iterator>
#include "variant_parsing.hpp"
#include "attributes.hpp"
#include "boxes.hpp"
#include "mesh_utilities.hpp"
#include "string_utilities.hpp"
#include "resource_url.hpp"
#include "rml_xml_parser.hpp"
#include "document_header.hpp"
#include "document_root_aliases.hpp"
#include "document_scripting.hpp"
#include "xml_node_handler.hpp"
#include <RmlUi/Debugger.h>
#include <RmlUi/Core/Debug.h>
#include <RmlUi/Core/Log.h>
#include <RmlUi/Core/Property.h>
#include <RmlUi/Core/StreamMemory.h>
#include <RmlUi/Core/Elements/ElementFormControl.h>
#include <array>
#include <cstring>
#include <memory>
#include <optional>
#include <stdexcept>
#include <type_traits>
#include <utility>

namespace sharp {

inline std::string str(rust::Str s) { return std::string(s.data(), s.size()); }

class Engine;

class Listener final : public Rml::EventListener {
    const Callbacks& cb;
    uint64_t id;
    Engine& engine;
    std::optional<Rml::ObserverPtr<Rml::Element>> endpoint_root;
    static int ReadParent(const void* state, const Rml::Element* element, EventEndpointView* view,
                          const char** id) noexcept;
public:
    Rml::Element* element;
    // Destroying the context also destroys its root, which detaches this listener.
    Rml::Context* context_owner;
    std::string type;
    bool capture;
    Listener(const Callbacks& cb, uint64_t id, Engine& engine, Rml::Element* element, std::string type,
             bool capture, Rml::Element* endpoint_root_element, Rml::Context* context_owner)
        : cb(cb), id(id), engine(engine), element(element), context_owner(context_owner), type(std::move(type)), capture(capture) {
        if (endpoint_root_element) endpoint_root.emplace(endpoint_root_element->GetObserverPtr());
    }
    void ProcessEvent(Rml::Event& e) override;
    bool has_endpoint_root() const noexcept { return endpoint_root.has_value(); }
    void rebind_endpoint_root(Rml::ObserverPtr<Rml::Element>&& root) noexcept { *endpoint_root = std::move(root); }
    void OnDetach(Rml::Element*) override {
        element = nullptr;
        context_owner = nullptr;
        cb.event(id, nullptr);
    }
};

inline Metrics copy_font_metrics(const Rml::FontMetrics& value) {
    return {value.size, value.ascent, value.descent, value.line_spacing, value.x_height,
            value.underline_position, value.underline_thickness, value.has_ellipsis};
}

class Engine {
    friend class Listener;
    friend class ManagedPlugin;
    Callbacks cb;
    const Rml::XMLNodeHandler* native_head_handler = nullptr;
    bool shutting_down = false;
    // RmlUi keys its render managers by interface address. The adapters must stay
    // stable through shutdown even after the last context using one has gone.
    struct Backend {
        std::unique_ptr<Renderer> managed;
        std::unique_ptr<LegacyRenderer> legacy;
        Rml::RenderInterface* interface_ptr = nullptr;
        Rml::RenderManager* manager = nullptr;
        int capabilities = 0;

        Backend(const Callbacks& cb, int id) {
            if (!cb.create_renderer(id, &interface_ptr, &capabilities))
                throw std::runtime_error("Could not initialize the host renderer.");
            if (capabilities & int(RendererCapability::Legacy)) {
                legacy = std::make_unique<LegacyRenderer>(cb, id, (capabilities & int(RendererCapability::Compile)) != 0);
                interface_ptr = legacy->GetAdaptedInterface();
            } else if (!interface_ptr) {
                managed = std::make_unique<Renderer>(cb, id, capabilities);
                interface_ptr = managed.get();
            }
        }
    };
    std::vector<Backend> renderers;
    Backend& registered_renderer(int id) {
        auto& backend = renderers.at(id);
        if (!backend.interface_ptr) throw std::invalid_argument("The renderer is no longer registered.");
        return backend;
    }
    Rml::RenderInterface* match_renderer(int id) {
        return id == -1 ? nullptr : registered_renderer(id).interface_ptr;
    }
    Fonts fonts;
    Files files{cb};
    System system{cb};
    TextInputs inputs{cb};
    // Keep memory fonts alive until after the font engine has shut down.
    std::vector<std::vector<uint8_t>> font_data;
    std::unordered_map<uint64_t, std::unique_ptr<Listener>> listeners;
    std::unordered_map<int64_t, Rml::ObserverPtr<Rml::Element>> nodes;
    std::unordered_map<Rml::Element*, int64_t> ids;
    ElementTree tree;
    ParsedProperties parsed_properties;
    PropertyDictionaries property_dictionaries;
    Rml::PropertyIdSet registered_global_properties;
    std::unordered_map<Rml::String, std::unique_ptr<Rml::PropertySpecification>> local_specs;
    std::unordered_map<std::string, std::unique_ptr<ManagedRcssParser>> style_parsers;
    std::unordered_map<std::string, std::unique_ptr<ManagedElementInstancer>> element_instancers;
    std::vector<std::unique_ptr<ManagedElementInstancer>> retired_element_instancers;
    std::unique_ptr<ManagedInlineEventInstancer> inline_event_instancer;
    std::unique_ptr<ManagedContextInstancer> context_instancer;
    std::unique_ptr<ManagedEventInstancer> event_instancer;
    std::unordered_map<std::string, std::unique_ptr<ManagedDecoratorInstancer>> decorator_instancers;
    std::unordered_map<std::string, std::unique_ptr<ManagedFilterInstancer>> filter_instancers;
    std::unordered_map<std::string, std::unique_ptr<ManagedFontEffectInstancer>> font_effect_instancers;
    StyleSheets sheets;
    std::unordered_map<int64_t, std::unique_ptr<ManagedPlugin>> managed_plugins;
    Rml::StringList texture_sources;
    RenderManagerIdentity render_manager_identities;
    Rml::StringList pseudo_classes;
    int64_t next_id = 1;
    int64_t next_model_id = 1;
    std::unordered_map<std::string, DataModelRegistry> default_model_registries;
    std::unordered_map<int64_t, DataModelRegistry> shared_model_registries;
    std::unordered_map<int64_t, std::unique_ptr<DataModel>> models;
    DataVariableWriter lua_data_variable_writer = nullptr;
    DataVariableInspector lua_data_variable_inspector = nullptr;
    DataVariablePathWriter lua_data_variable_path_writer = nullptr;
    DataVariablePathMaterializer lua_data_variable_path_materializer = nullptr;

    class DataModelLifetime final : public Rml::Plugin {
        Engine& engine;
    public:
        explicit DataModelLifetime(Engine& owner) : engine(owner) {}
        int GetEventClasses() override { return EVT_DATA_MODEL; }
        void OnDataModelDestroy(Rml::Context* context, const Rml::String& name) override {
            engine.invalidate_data_model(context, name);
        }
    };
    DataModelLifetime data_model_lifetime{*this};
    bool has_retired_models = false;
    std::unique_ptr<DataBindingRegistry, decltype(&destroy_data_binding_registry)> data_binding_registry{
        nullptr, destroy_data_binding_registry};
    int64_t debugger_generation = 0;
    bool debugger_active = false;
    std::string debugger_host;

    void require_debugger(int64_t generation) {
        if (!debugger_active || generation != debugger_generation)
            throw std::runtime_error("The debugger is no longer active.");
    }

    std::unordered_set<int64_t> authored_non_dom;

    int64_t remember(Rml::Element* value) {
        if (!value)
            return 0;
        auto& id = ids[value];
        if (id && nodes.at(id).get() == value)
            return id;
        // An allocator may have reused a removed element's address.
        if (id) {
            authored_non_dom.erase(id);
            nodes.erase(id);
        }
        id = next_id++;
        nodes.emplace(id, value->GetObserverPtr());
        return id;
    }

    int64_t existing_element_handle(Rml::Element* element) const {
        const auto id = ids.find(element);
        if (id == ids.end()) return 0;
        const auto node = nodes.find(id->second);
        return node != nodes.end() && node->second.get() == element ? id->second : 0;
    }

    static constexpr int64_t context_root_handle = -1;

    int64_t remember_context_target(Rml::Context& ctx, Rml::Element* element, bool include_root) {
        if (!element)
            return 0;
        if (!include_root)
            return element->GetOwnerDocument() ? remember(element) : 0;
        if (element == ctx.GetRootElement())
            return context_root_handle;
        return attached_event_document(ctx, *element) ? remember(element) : 0;
    }

    int64_t context_target_impl(rust::Str name, bool focus, bool include_root) {
        auto& ctx = context(name);
        auto* element = focus ? ctx.GetFocusElement() : ctx.GetHoverElement();
        return remember_context_target(ctx, element, include_root);
    }

    int64_t hit_test_impl(rust::Str name, float x, float y, int64_t ignore_id, int64_t root_id, bool include_root) {
        auto& ctx = context(name);
        auto resolve = [&](int64_t id) -> Rml::Element* {
            if (!id) return nullptr;
            auto& element = node(id);
            const bool attached = include_root ? attached_event_document(ctx, element) != nullptr
                                               : element.GetContext() == &ctx && element.GetOwnerDocument();
            if (!attached)
                throw std::runtime_error("The element is not attached to this context.");
            return &element;
        };
        auto* ignore = resolve(ignore_id);
        auto* root = resolve(root_id);
        for (auto* current = root; current; current = current->GetParentNode())
            if (current == ignore) return 0;
        return remember_context_target(ctx, ctx.GetElementAtPoint({x, y}, ignore, root), include_root);
    }

    void invalidate_data_model(Rml::Context* context, const Rml::String& name) {
        for (auto& entry : models) {
            auto& current = *entry.second;
            if (current.native_context != context || current.model_name != name) continue;

            // RmlUi notifies before deleting the model. Keep binding storage until a later call.
            current.native_context = nullptr;
            has_retired_models = true;
            if (cb.plugin_event)
                cb.plugin_event(entry.first, managed_data_model_invalidated_event,
                    current.context_name.c_str(), current.model_name.c_str(), nullptr, 0);
            return;
        }
    }

    void collect_retired_models() {
        if (!has_retired_models) return;
        for (auto it = models.begin(); it != models.end();) {
            if (!it->second->native_context) it = models.erase(it);
            else ++it;
        }
        has_retired_models = false;
    }

    void collect() {
        collect_retired_models();
        tree.collect();
        for (auto it = ids.begin(); it != ids.end();) {
            if (nodes.at(it->second)) {
                ++it;
            } else {
                authored_non_dom.erase(it->second);
                nodes.erase(it->second);
                it = ids.erase(it);
            }
        }
        for (auto it = listeners.begin(); it != listeners.end();) {
            if (it->second->element)
                ++it;
            else
                it = listeners.erase(it);
        }
    }

    Rml::Element& node(int64_t id) {
        const auto it = nodes.find(id);
        if (it == nodes.end() || !it->second)
            throw std::runtime_error("The element was removed from its document.");
        return *it->second.get();
    }

    Rml::ElementDocument& document(int64_t id) {
        auto& el = node(id);
        if (el.GetOwnerDocument() != &el)
            throw std::runtime_error("Expected a document.");
        return *el.GetOwnerDocument();
    }

    int64_t related(Rml::Element& el, Rml::Element* result) {
        // Never expose the context root or a node belonging to another document.
        return result && result->GetOwnerDocument() == el.GetOwnerDocument() ? remember(result) : 0;
    }

    static Rml::Element* checked_offset_parent(Rml::Element& el) {
        // A reparented element can retain an old layout pointer until the next update.
        auto* offset = el.GetOffsetParent();
        if (!offset) return nullptr;
        for (auto* parent = el.GetParentNode(); parent; parent = parent->GetParentNode())
            if (parent == offset) return parent;
        throw std::runtime_error("Update the context before inspecting layout after moving an element.");
    }

    Rml::ElementFormControl& control(int64_t id) {
        auto* result = dynamic_cast<Rml::ElementFormControl*>(&node(id));
        if (!result)
            throw std::runtime_error("This element is not a form control.");
        return *result;
    }

    Rml::Context& context(rust::Str name) {
        auto* result = Rml::GetContext(str(name));
        if (!result)
            throw std::runtime_error("The context no longer exists.");
        return *result;
    }

    DataModel& model(int64_t id) {
        auto it = models.find(id);
        if (it == models.end() || !it->second->native_context) throw std::runtime_error("The data model no longer exists.");
        return *it->second;
    }

public:
    Engine(const Callbacks& callbacks, bool custom_fonts) : cb(callbacks), fonts(cb) {
        register_renderer(0);
        Rml::SetRenderInterface(renderers.front().interface_ptr);
        if (cb.open_file)
            Rml::SetFileInterface(&files);
        Rml::SetSystemInterface(&system);
        if (custom_fonts)
            Rml::SetFontEngineInterface(&fonts);
        inputs.install();
        if (!Rml::Initialise())
            throw std::runtime_error("RmlUi failed to initialize.");
        // Factory installs the built-in head handler during initialization.
        native_head_handler = Rml::XMLParser::GetNodeHandler("head");
        try {
            Rml::RegisterPlugin(&data_model_lifetime);
        } catch (...) {
            Rml::Shutdown();
            throw;
        }
    }

    Rml::Element& element_for_controls(int64_t id) { return node(id); }
    int64_t remember_control(Rml::Element* el) { return remember(el); }
    Rml::ElementPtr take_control_child(int64_t id, Rml::Element& parent) {
        return tree.take(id, node(id), parent);
    }
    void shutdown() {
        shutting_down = true;
        set_document_script_loader(nullptr);
        clear_document_root_tags();
        sheets.compiled.clear();
        sheets.media_blocks.clear();
        sheets.containers.clear();
        property_dictionaries.clear();
        local_specs.clear();
        parsed_properties.clear();
        tree.clear();
        render_manager_identities.clear();
        Rml::Shutdown(); // Detaches listeners and releases renderer resources.
        // Lifecycle notifications reuse the handles assigned earlier in the session.
        nodes.clear();
        ids.clear();
        Rml::SharpDataBindingApplication::Clear();
        data_binding_registry.reset();
        inline_event_instancer.reset();
        context_instancer.reset();
        event_instancer.reset();
        managed_plugins.clear();
        style_parsers.clear(); // Native specification retains non-owning parser pointers until shutdown.
        element_instancers.clear(); // Native elements release through their instancer, including during shutdown.
        retired_element_instancers.clear();
        decorator_instancers.clear();
        filter_instancers.clear();
        font_effect_instancers.clear();
        models.clear();
        default_model_registries.clear();
        shared_model_registries.clear();
    }
    void register_inline_event_instancer(size_t create, size_t notify, size_t process) {
        if (inline_event_instancer) throw std::invalid_argument("An inline event listener instancer is already registered.");
        if (!create || !notify || !process) throw std::invalid_argument("Inline event listener callbacks are required.");
        InlineEventCallbacks callbacks{
            reinterpret_cast<decltype(InlineEventCallbacks::create)>(create),
            reinterpret_cast<decltype(InlineEventCallbacks::notify)>(notify),
            reinterpret_cast<decltype(InlineEventCallbacks::process)>(process)};
        inline_event_instancer = std::make_unique<ManagedInlineEventInstancer>(callbacks);
        Rml::Factory::RegisterEventListenerInstancer(inline_event_instancer.get());
    }
    void register_context_instancer(size_t create, size_t release) {
        if (context_instancer) throw std::invalid_argument("A context instancer is already registered.");
        if (!create || !release) throw std::invalid_argument("Context instancer callbacks are required.");
        context_instancer = std::make_unique<ManagedContextInstancer>(
            reinterpret_cast<ManagedContextInstancer::CreateCallback>(create), reinterpret_cast<ReleaseManagedInstance>(release));
        Rml::Factory::RegisterContextInstancer(context_instancer.get());
    }
    void register_event_instancer(size_t create, size_t release) {
        if (event_instancer) throw std::invalid_argument("An event instancer is already registered.");
        if (!create || !release) throw std::invalid_argument("Event instancer callbacks are required.");
        event_instancer = std::make_unique<ManagedEventInstancer>(
            reinterpret_cast<ManagedEventInstancer::CreateCallback>(create), reinterpret_cast<ReleaseManagedInstance>(release));
        Rml::Factory::RegisterEventInstancer(event_instancer.get());
    }
    bool has_element_instancer(rust::Str tag) { return sharp::has_element_instancer(str(tag)); }
    void register_element_instancer(rust::Str tag, int64_t token, size_t create, size_t release,
                                    size_t notify, size_t intrinsic, size_t default_action, size_t render) {
        register_element_instancer_impl(tag, token, create, 0, release, notify, intrinsic, default_action, render);
    }
    void register_element_instancer_with_script(rust::Str tag, int64_t token, size_t create, size_t release,
                                                size_t notify, size_t intrinsic, size_t default_action, size_t render) {
        register_element_instancer_impl(tag, token, 0, create, release, notify, intrinsic, default_action, render);
    }
    void register_element_instancer_with_baseline(rust::Str tag, int64_t token, size_t create, size_t release,
        size_t notify, size_t intrinsic, size_t default_action, size_t render, size_t baseline) {
        register_element_instancer_impl(tag, token, 0, create, release, notify, intrinsic, default_action, render, baseline);
    }
    void register_element_instancer_with_hit_test(rust::Str tag, int64_t token, size_t create, size_t release,
        size_t notify, size_t intrinsic, size_t default_action, size_t render, size_t baseline, size_t hit_test) {
        register_element_instancer_impl(tag, token, 0, create, release, notify, intrinsic, default_action, render, baseline, hit_test);
    }
    void replace_element_instancer(rust::Str tag, int64_t token, size_t create, size_t release,
        size_t notify, size_t intrinsic, size_t default_action, size_t render, size_t baseline, size_t hit_test) {
        register_element_instancer_impl(tag, token, 0, create, release, notify, intrinsic, default_action, render, baseline, hit_test, true);
    }
    int64_t element_script_object(int64_t id) {
        const auto* managed = dynamic_cast<const ManagedElement*>(&node(id));
        return managed ? managed->script_object_token() : 0;
    }
    void invalidate_custom_layout(int64_t id) {
        auto* managed = dynamic_cast<ManagedElement*>(&node(id));
        if (!managed) throw std::invalid_argument("Expected a managed custom element.");
        managed->invalidate_layout();
    }
    void register_element_instancer_impl(rust::Str tag, int64_t token, size_t create, size_t create_with_script,
        size_t release, size_t notify, size_t intrinsic, size_t default_action, size_t render, size_t baseline = 0, size_t hit_test = 0,
        bool replace = false) {
        const auto name = str(tag);
        const auto existing = element_instancers.find(name);
        if (replace) {
            if (existing == element_instancers.end() || Rml::Factory::GetElementInstancer(name) != existing->second.get())
                throw std::invalid_argument("Replacement requires an active managed element instancer.");
        } else if (name.empty() || sharp::has_element_instancer(name)) {
            throw std::invalid_argument("Element instancer name is already registered or invalid.");
        }
        ElementCallbacks callbacks{
            reinterpret_cast<decltype(ElementCallbacks::create)>(create),
            reinterpret_cast<decltype(ElementCallbacks::create_with_script)>(create_with_script),
            reinterpret_cast<decltype(ElementCallbacks::release)>(release),
            reinterpret_cast<decltype(ElementCallbacks::notify)>(notify),
            reinterpret_cast<decltype(ElementCallbacks::intrinsic)>(intrinsic),
            reinterpret_cast<decltype(ElementCallbacks::default_action)>(default_action),
            reinterpret_cast<decltype(ElementCallbacks::render)>(render),
            baseline ? reinterpret_cast<decltype(ElementCallbacks::baseline)>(baseline) : nullptr,
            hit_test ? reinterpret_cast<decltype(ElementCallbacks::hit_test)>(hit_test) : nullptr,
            [this](Rml::RenderManager& manager) {
                // Only managed callbacks can report a rejected rollback through CallbackFailureVersion.
                for (const auto& backend : renderers) {
                    if (backend.manager != &manager || (!backend.managed && !backend.legacy)) continue;
                    auto& renderer = *backend.interface_ptr;
                    const auto& state = manager.GetState();
                    if (state.clip_mask_list.empty()) renderer.EnableClipMask(false);
                    // The modern adapter already cached the region before dispatch. The
                    // compatibility adapter shares its scissor rectangle with the clip mask.
                    if (backend.legacy && state.scissor_region.Valid()) renderer.SetScissorRegion(state.scissor_region);
                    renderer.EnableScissorRegion(state.scissor_region.Valid());
                    renderer.SetTransform(&state.transform);
                    return true;
                }
                return false;
            }};
        auto instancer = std::make_unique<ManagedElementInstancer>(name, token, callbacks, render_manager_identities);
        if (replace) {
            // Leave room for the previous owner before publishing. Existing elements still use it to clone and release.
            auto& retired = retired_element_instancers.emplace_back();
            try { Rml::Factory::RegisterElementInstancer(name, instancer.get()); }
            catch (...) { retired_element_instancers.pop_back(); throw; }
            retired = std::exchange(existing->second, std::move(instancer));
            return;
        }
        auto entry = element_instancers.emplace(name, std::move(instancer));
        if (!entry.second) throw std::invalid_argument("Element instancer already registered.");
        try { Rml::Factory::RegisterElementInstancer(name, entry.first->second.get()); }
        catch (...) { element_instancers.erase(entry.first); throw; }
    }
    void register_decorator_instancer(rust::Str name, int64_t token, size_t props, size_t count, int32_t shorthand,
        size_t create, size_t release, size_t generate, size_t render) {
        DecoratorCallbacks callbacks{reinterpret_cast<decltype(DecoratorCallbacks::create)>(create),
            reinterpret_cast<decltype(DecoratorCallbacks::release)>(release),
            reinterpret_cast<decltype(DecoratorCallbacks::generate)>(generate)};
        callbacks.render = reinterpret_cast<decltype(DecoratorCallbacks::render)>(render);
        register_decorator_instancer_common(name, token, props, count, shorthand, callbacks);
    }
    void register_decorator_instancer_with_resources(rust::Str name, int64_t token, size_t props, size_t count,
        int32_t shorthand, size_t create, size_t release, size_t generate, size_t render) {
        DecoratorCallbacks callbacks{};
        callbacks.release = reinterpret_cast<decltype(DecoratorCallbacks::release)>(release);
        callbacks.create_with_resources = reinterpret_cast<decltype(DecoratorCallbacks::create_with_resources)>(create);
        callbacks.generate_with_resources = reinterpret_cast<decltype(DecoratorCallbacks::generate_with_resources)>(generate);
        callbacks.render = reinterpret_cast<decltype(DecoratorCallbacks::render)>(render);
        register_decorator_instancer_common(name, token, props, count, shorthand, callbacks);
    }
private:
    void register_decorator_instancer_common(rust::Str name, int64_t token, size_t props, size_t count,
        int32_t shorthand, DecoratorCallbacks callbacks) {
        const auto key = str(name);
        if (key.empty() || Rml::Factory::GetDecoratorInstancer(key))
            throw std::invalid_argument("Decorator instancer name is already registered or invalid.");
        auto entry = decorator_instancers.emplace(key, std::make_unique<ManagedDecoratorInstancer>(token, callbacks,
            reinterpret_cast<const EffectPropertyDescriptor*>(props), count, shorthand, system, render_manager_identities));
        if (!entry.second) throw std::invalid_argument("Decorator already registered.");
        try { Rml::Factory::RegisterDecoratorInstancer(key, entry.first->second.get()); }
        catch (...) { decorator_instancers.erase(entry.first); throw; }
    }
public:
    void register_filter_instancer(rust::Str name, int64_t token, size_t props, size_t count, int32_t shorthand,
        size_t create, size_t release, size_t compile, size_t overflow) {
        const auto key = str(name);
        if (key.empty() || Rml::Factory::GetFilterInstancer(key))
            throw std::invalid_argument("Filter instancer name is already registered or invalid.");
        CustomFilterCallbacks callbacks{reinterpret_cast<decltype(CustomFilterCallbacks::create)>(create),
            reinterpret_cast<decltype(CustomFilterCallbacks::release)>(release),
            reinterpret_cast<decltype(CustomFilterCallbacks::compile)>(compile),
            reinterpret_cast<decltype(CustomFilterCallbacks::overflow)>(overflow)};
        auto entry = filter_instancers.emplace(key, std::make_unique<ManagedFilterInstancer>(token, callbacks,
            reinterpret_cast<const EffectPropertyDescriptor*>(props), count, shorthand));
        if (!entry.second) throw std::invalid_argument("Filter already registered.");
        try { Rml::Factory::RegisterFilterInstancer(key, entry.first->second.get()); }
        catch (...) { filter_instancers.erase(entry.first); throw; }
    }
    void register_font_effect_instancer(rust::Str name, int64_t token, size_t props, size_t count, int32_t shorthand,
        size_t create, size_t release, size_t metrics, size_t generate) {
        const auto key = str(name);
        if (key.empty() || Rml::Factory::GetFontEffectInstancer(key))
            throw std::invalid_argument("Font effect instancer name is already registered or invalid.");
        CustomFontEffectCallbacks callbacks{reinterpret_cast<decltype(CustomFontEffectCallbacks::create)>(create),
            reinterpret_cast<decltype(CustomFontEffectCallbacks::release)>(release),
            reinterpret_cast<decltype(CustomFontEffectCallbacks::metrics)>(metrics),
            reinterpret_cast<decltype(CustomFontEffectCallbacks::generate)>(generate)};
        auto entry = font_effect_instancers.emplace(key, std::make_unique<ManagedFontEffectInstancer>(token, callbacks,
            reinterpret_cast<const EffectPropertyDescriptor*>(props), count, shorthand));
        if (!entry.second) throw std::invalid_argument("Font effect already registered.");
        try { Rml::Factory::RegisterFontEffectInstancer(key, entry.first->second.get()); }
        catch (...) { font_effect_instancers.erase(entry.first); throw; }
    }
    void register_plugin(int64_t token, int events, bool track_element_identity) {
        if (token <= 0 || !cb.plugin_event || (events & ~Rml::Plugin::EVT_ALL) != 0)
            throw std::invalid_argument("Invalid plugin registration.");
        auto entry = managed_plugins.emplace(token,
            std::make_unique<ManagedPlugin>(*this, token, events, track_element_identity, cb.plugin_event));
        if (!entry.second) throw std::invalid_argument("Plugin already registered.");
        try {
            Rml::RegisterPlugin(entry.first->second.get());
        }
        catch (...) {
            Rml::UnregisterPlugin(entry.first->second.get());
            managed_plugins.erase(entry.first);
            throw;
        }
    }
    void unregister_plugin(int64_t token) {
        const auto it = managed_plugins.find(token);
        if (it == managed_plugins.end()) return;
        Rml::UnregisterPlugin(it->second.get());
        managed_plugins.erase(it);
    }
    rust::String version() { return Rml::GetVersion(); }
    int64_t context_count() { return Rml::GetNumContexts(); }
    rust::String context_at(int index) {
        auto* ctx = Rml::GetContext(index);
        if (!ctx) throw std::runtime_error("Invalid context index.");
        return ctx->GetName();
    }
    bool context_exists(rust::Str name) { return Rml::GetContext(str(name)) != nullptr; }
    int64_t context_root_element(rust::Str name) {
        return remember(context(name).GetRootElement());
    }
    int64_t context_element(rust::Str name, bool focus) {
        return context_target_impl(name, focus, false);
    }
    int64_t element_at_point(rust::Str name, float x, float y, int64_t ignore_id, int64_t root_id) {
        return hit_test_impl(name, x, y, ignore_id, root_id, false);
    }
    void context_target(rust::Str name, bool focus, int64_t& handle) {
        handle = context_target_impl(name, focus, true);
    }
    void context_hit_test(rust::Str name, float x, float y, int64_t ignore_id, int64_t root_id, int64_t& handle) {
        handle = hit_test_impl(name, x, y, ignore_id, root_id, true);
    }
    int64_t event_element_document(rust::Str name, int64_t id) {
        auto& ctx = context(name);
        const auto it = nodes.find(id);
        if (it == nodes.end() || !it->second) return 0;
        return remember(attached_event_document(ctx, *it->second.get()));
    }
    int64_t event_element_attachment(int64_t id, rust::String& owner) {
        const auto it = nodes.find(id);
        if (it == nodes.end() || !it->second) return 0;
        // A nested document can own a node without having its own context.
        // Walk to the first enclosing document that is still mounted.
        for (auto* element = it->second.get(); element; element = element->GetParentNode()) {
            if (auto* doc = element->GetOwnerDocument()) {
                if (auto* ctx = doc->GetContext(); ctx && doc->GetParentNode() == ctx->GetRootElement()) {
                    owner = rust::String(ctx->GetName());
                    return remember(doc);
                }
            }
        }
        return 0;
    }
    int64_t element_document(rust::Str name, int64_t id) {
        auto& ctx = context(name);
        auto& element = node(id);
        if (auto* doc = element.GetOwnerDocument(); doc && element.GetContext() == &ctx)
            return remember(doc);
        // A nested document element owns itself but has no context. Resolve it through the attached outer document.
        if (auto* doc = attached_event_document(ctx, element)) return remember(doc);
        throw std::runtime_error("The element is not attached to this context.");
    }
    void register_renderer(int id) {
        if (id < 0 || size_t(id) != renderers.size())
            throw std::runtime_error("Invalid renderer index.");
        renderers.emplace_back(cb, id);
    }
    void release_textures(int id) { Rml::ReleaseTextures(match_renderer(id)); }
    bool release_texture(rust::Str source, int id) { return Rml::ReleaseTexture(str(source), match_renderer(id)); }
    void release_compiled_geometry(int id) { Rml::ReleaseCompiledGeometry(match_renderer(id)); }
    bool retire_renderer(int id) {
        if (id <= 0) throw std::invalid_argument("The default renderer cannot be retired.");
        auto& backend = registered_renderer(id);
        const auto* renderer = backend.interface_ptr;
        if (std::any_of(renderers.begin(), renderers.end(), [&](const Backend& other) {
                return &other != &backend && other.interface_ptr == renderer;
            })) return false;
        const auto visit = [](void* owner, Rml::RenderManager& manager, bool release) -> size_t {
            auto& engine = *static_cast<Engine*>(owner);
            const auto atlases = engine.fonts.visit_renderer_atlases(manager, release);
            if (release) engine.render_manager_identities.forget(manager);
            return atlases;
        };
        if (!retire_render_manager(backend.interface_ptr, this, visit)) return false;
        backend.manager = nullptr;
        backend.interface_ptr = nullptr;
        backend.managed.reset();
        backend.legacy.reset();
        return true;
    }
    void release_render_managers() {
        // A detached element can outlive the context and render manager it last drew to.
        for (const auto& instancer : element_instancers) instancer.second->release_orphaned_geometry();
        for (const auto& instancer : retired_element_instancers) instancer->release_orphaned_geometry();
        fonts.forget_unused_renderers();
        render_manager_identities.forget_unused();
        for (auto& backend : renderers) {
            if (!backend.manager) continue;
            bool used = false;
            for (int i = 0; i < Rml::GetNumContexts(); ++i) {
                if (&Rml::GetContext(i)->GetRenderManager() == backend.manager) {
                    used = true;
                    break;
                }
            }
            if (!used) backend.manager = nullptr;
        }
        tree.clear_detached_font_faces();
        Rml::ReleaseRenderManagers();
    }
    int64_t render_manager_identity(rust::Str name, int64_t node_id) {
        auto& ctx = context(name);
        if (!node_id) return render_manager_identities.remember(ctx.GetRenderManager());
        auto& element = node(node_id);
        if (element.GetContext() != &ctx) return 0;
        auto* manager = element.GetRenderManager();
        return manager ? render_manager_identities.remember(*manager) : 0;
    }
    void manager_viewport(rust::Str name, int64_t id, int32_t& width, int32_t& height) {
        const auto size = render_manager_identities.viewport(context(name).GetRenderManager(), id);
        width = size.x;
        height = size.y;
    }
    void manager_texture(rust::Str name, int64_t id, rust::Str source, rust::Str definition_source,
                         bool read_dimensions, int32_t& width, int32_t& height) {
        const auto texture = render_manager_identities.texture(system, context(name).GetRenderManager(), id,
            str(source), str(definition_source));
        const auto size = read_dimensions ? texture.GetDimensions() : Rml::Vector2i(0, 0);
        width = size.x;
        height = size.y;
    }
    bool manager_textures_equal(rust::Str name, int64_t id, rust::Str source, rust::Str definition_source,
                                rust::Str other_source, rust::Str other_definition_source) {
        auto& manager = context(name).GetRenderManager();
        const auto texture = render_manager_identities.texture(system, manager, id, str(source), str(definition_source));
        const auto other = render_manager_identities.texture(system, manager, id, str(other_source), str(other_definition_source));
        return texture == other;
    }
    int64_t make_pixel_callback_texture(rust::Str name, int64_t id, rust::Slice<const uint8_t> pixels,
                                        int32_t width, int32_t height) {
        return render_manager_identities.make_pixel_texture(context(name).GetRenderManager(), id,
            pixels.data(), pixels.size(), width, height);
    }
    Rml::RenderInterface& callback_factory_backend(Rml::RenderManager& manager, int32_t renderer_id) {
        auto* backend = match_renderer(renderer_id);
        const auto known = std::find_if(renderers.begin(), renderers.end(), [&manager](const Backend& entry) {
            return entry.manager == &manager;
        });
        // Lua creates contexts through Core without an explicit renderer.
        const auto* actual = known == renderers.end() ? Rml::GetRenderInterface() : known->interface_ptr;
        if (!backend || backend != actual)
            throw std::invalid_argument("The callback factory renderer must belong to this context.");
        return *backend;
    }
    int64_t make_factory_callback_texture(rust::Str name, int64_t id, int32_t renderer_id, size_t state,
                                          size_t generate, size_t drop, int32_t& accepted) {
        auto& manager = context(name).GetRenderManager();
        return render_manager_identities.make_factory_texture(manager, callback_factory_backend(manager, renderer_id), id,
            reinterpret_cast<void*>(state), reinterpret_cast<RenderManagerIdentity::Generate>(generate),
            reinterpret_cast<RenderManagerIdentity::Drop>(drop), accepted);
    }
    int64_t make_context_callback_texture(rust::Str name, int64_t id, int32_t renderer_id, size_t state,
                                          size_t generate, size_t drop, int32_t& accepted) {
        auto& manager = context(name).GetRenderManager();
        return render_manager_identities.make_factory_texture(manager, callback_factory_backend(manager, renderer_id), id,
            reinterpret_cast<void*>(state), reinterpret_cast<RenderManagerIdentity::GenerateWithContext>(generate),
            reinterpret_cast<RenderManagerIdentity::Drop>(drop), accepted);
    }
    void callback_texture_dimensions(rust::Str name, int64_t id, int64_t texture, int32_t& width, int32_t& height) {
        const auto size = render_manager_identities.callback_texture_dimensions(context(name).GetRenderManager(), id, texture);
        width = size.x;
        height = size.y;
    }
    void release_callback_texture(int64_t id, int64_t texture) {
        render_manager_identities.release_callback_texture(id, texture);
    }
    int64_t compile_manager_filter(rust::Str context_name, int64_t id, rust::Str name, size_t source) {
        Rml::Dictionary parameters;
        if (source && !cb.read_dictionary(source, &parameters, VariantData::insert))
            throw std::runtime_error("Could not read parameters for the compiled filter.");
        return render_manager_identities.compile_filter(context(context_name).GetRenderManager(), id, str(name), parameters);
    }
    void release_manager_filter(int64_t id, int64_t filter) {
        render_manager_identities.release_compiled_filter(id, filter);
    }
    int64_t compile_manager_shader(rust::Str context_name, int64_t id, rust::Str name, size_t source) {
        Rml::Dictionary parameters;
        if (source && !cb.read_dictionary(source, &parameters, VariantData::insert))
            throw std::runtime_error("Could not read parameters for the compiled shader.");
        return render_manager_identities.compile_shader(context(context_name).GetRenderManager(), id, str(name), parameters);
    }
    void release_manager_shader(int64_t id, int64_t shader) {
        render_manager_identities.release_compiled_shader(id, shader);
    }
    int64_t snapshot_textures() {
        texture_sources = Rml::GetTextureSourceList();
        return int64_t(texture_sources.size());
    }
    static Rml::Mesh copy_manager_mesh(rust::Slice<const uint8_t> vertex_bytes, rust::Slice<const int32_t> indices) {
        // The managed layout is already shared with the synchronous renderer callbacks.
        static_assert(std::is_trivially_copyable_v<Rml::Vertex>);
        const size_t count = vertex_bytes.size() / sizeof(Rml::Vertex);
        if (!count || vertex_bytes.size() % sizeof(Rml::Vertex) || !indices.size() || indices.size() % 3)
            throw std::invalid_argument("Invalid native mesh buffers.");
        for (const int32_t index : indices)
            if (index < 0 || size_t(index) >= count) throw std::invalid_argument("Invalid native mesh index.");
        Rml::Mesh mesh;
        mesh.vertices.resize(count);
        std::memcpy(mesh.vertices.data(), vertex_bytes.data(), vertex_bytes.size());
        mesh.indices.assign(indices.begin(), indices.end());
        return mesh;
    }
    int64_t make_manager_geometry(rust::Str name, int64_t id, rust::Slice<const uint8_t> vertex_bytes,
                                  rust::Slice<const int32_t> indices) {
        auto mesh = copy_manager_mesh(vertex_bytes, indices);
        return render_manager_identities.make_geometry(context(name).GetRenderManager(), id, std::move(mesh));
    }
    void replace_manager_geometry(int64_t id, int64_t geometry, rust::Slice<const uint8_t> vertex_bytes,
                                  rust::Slice<const int32_t> indices) {
        render_manager_identities.replace_geometry(id, geometry, copy_manager_mesh(vertex_bytes, indices));
    }
    void release_manager_geometry(int64_t id, int64_t geometry) {
        render_manager_identities.release_geometry(id, geometry);
    }
    rust::String texture_source(int index) { return texture_sources.at(size_t(index)); }
    int64_t register_event_type(rust::Str name, bool interruptible, bool bubbles, int phase) {
        return int64_t(Rml::RegisterEventType(str(name), interruptible, bubbles, Rml::DefaultActionPhase(phase)));
    }
    rust::String registered_event_name(int32_t id) { return registered_event_type(id); }
    bool dispatch_event(int64_t id, rust::Str type, rust::Str value, bool present) {
        Rml::Dictionary parameters;
        if (present)
            parameters["value"] = str(value);
        return node(id).DispatchEvent(str(type), parameters);
    }
    void release_fonts() {
        tree.clear_detached_font_faces();
        Rml::ReleaseFontResources();
    }

    bool measure_text(rust::Str text, rust::Str family, int size, int style, int weight, rust::Str language,
                      int direction, int kerning, float spacing, uint32_t previous, Metrics* metrics, int* advance) {
        *metrics = {};
        *advance = 0;
        auto* engine = Rml::GetFontEngineInterface();
        if (size > 4096 && engine != &fonts) throw std::out_of_range("The bundled font engine supports measurement up to 4096 pixels.");
        const auto face = engine->GetFontFaceHandle(Rml::StringUtilities::ToLower(str(family)),
            Rml::Style::FontStyle(style), Rml::Style::FontWeight(weight), size);
        if (!face) return false;

        // TextShapingContext borrows its language. Copy the engine-owned metrics before the next callback.
        const auto tag = str(language);
        const Rml::TextShapingContext shaping{tag, Rml::Style::Direction(direction), Rml::Style::FontKerning(kerning), spacing};
        *metrics = copy_font_metrics(engine->GetFontMetrics(face));
        *advance = engine->GetStringWidth(face, Rml::StringView(text.data(), text.data() + text.size()), shaping,
                                          Rml::Character(previous));
        return true;
    }

    void load_font_stream(size_t handle, rust::Str family, int style, int weight, bool fallback, int index) {
        const auto size = files.Length(handle);
        if (!size)
            throw std::runtime_error("The font stream is empty.");
        auto& bytes = font_data.emplace_back(size);
        if (files.Read(bytes.data(), size, handle) != size) {
            font_data.pop_back();
            throw std::runtime_error("Could not read the entire font stream.");
        }
        if (!Rml::LoadFontFace({bytes.data(), bytes.size()}, str(family), Rml::Style::FontStyle(style),
                               Rml::Style::FontWeight(weight), fallback, index))
            throw std::runtime_error("Could not load a font face from the stream.");
    }

    void load_font(rust::Str path, rust::Slice<const uint8_t> data, rust::Str family,
                   int style, int weight, bool fallback, int index) {
        const auto s = Rml::Style::FontStyle(style);
        const auto w = Rml::Style::FontWeight(weight);
        bool loaded;
        if (!data.empty()) {
            auto& bytes = font_data.emplace_back(data.begin(), data.end());
            loaded = Rml::LoadFontFace({bytes.data(), bytes.size()}, str(family), s, w, fallback, index);
            // A partially loaded collection may already reference these bytes even on failure.
        } else if (family.empty()) {
            loaded = Rml::LoadFontFace(str(path), fallback, w, index);
        } else {
            loaded = Rml::LoadFontFace(str(path), str(family), s, w, fallback, index);
        }
        if (!loaded)
            throw std::runtime_error("Could not load font face: " + (family.empty() && path.empty() ? std::string("memory") : str(family.empty() ? path : family)));
    }

    void create(rust::Str name, int width, int height, int renderer_id, bool custom_input) {
        auto& backend = registered_renderer(renderer_id);
        auto* render_interface = backend.interface_ptr;
        const bool custom_fonts = Rml::GetFontEngineInterface() == &fonts;
        if (custom_fonts) fonts.prepare_renderer(renderer_id);
        const auto context_name = str(name);
        inputs.create(context_name, {width, height}, render_interface, custom_input);
        auto& manager = Rml::GetContext(context_name)->GetRenderManager();
        backend.manager = &manager;
        declare_layer_compositing(manager, (backend.capabilities & int(RendererCapability::Layers)) != 0);
        if (custom_fonts) fonts.associate_renderer(renderer_id, manager, render_interface);
    }
    void set_text_input_handler(int32_t binding) { inputs.set_default(binding); }
    int64_t context_text_input_binding(rust::Str name) {
        return TextInputs::get_default_binding(context(name).GetTextInputHandler());
    }
    bool input_bounds(int64_t id, float& x, float& y, float& width, float& height) {
        Rml::Rectanglef box;
        if (!inputs.get(id).GetBoundingBox(box)) return false;
        x = box.Left();
        y = box.Top();
        width = box.Width();
        height = box.Height();
        return true;
    }
    void input_selection(int64_t id, int& start, int& end) {
        inputs.get(id).GetSelectionRange(start, end);
    }
    void input_set_selection(int64_t id, int start, int end) {
        inputs.get(id).SetSelectionRange(start, end);
    }
    void input_set_cursor(int64_t id, int position) {
        inputs.get(id).SetCursorPosition(position);
    }
    void input_set_text(int64_t id, rust::Str text, int start, int end) {
        inputs.get(id).SetText(str(text), start, end);
    }
    void input_set_composition(int64_t id, int start, int end) {
        inputs.get(id).SetCompositionRange(start, end);
    }
    void input_commit_composition(int64_t id, rust::Str text) {
        inputs.get(id).CommitComposition(str(text));
    }
    void remove(rust::Str name) {
        if (debugger_active && debugger_host == str(name)) {
            Rml::Debugger::Shutdown();
            debugger_active = false;
        }
        Rml::RemoveContext(str(name));
        for (auto it = models.begin(); it != models.end();) {
            if (it->second->context_name == str(name)) it = models.erase(it);
            else ++it;
        }
        default_model_registries.erase(str(name));
        collect();
        inputs.remove(str(name));
    }
    void register_data_binding(rust::Str type, uint64_t registration, size_t create, size_t release, size_t view, size_t controller) {
        if (!data_binding_registry) data_binding_registry.reset(create_data_binding_registry());
        sharp::register_data_binding(*data_binding_registry, str(type), {registration,
            reinterpret_cast<DataBindingCallbacks::Create>(create),
            reinterpret_cast<DataBindingCallbacks::Release>(release),
            reinterpret_cast<DataBindingCallbacks::View>(view),
            reinterpret_cast<DataBindingCallbacks::Controller>(controller)});
    }

    void register_structural_data_view(rust::Str type, uint64_t registration, size_t create, size_t release, size_t view) {
        if (!data_binding_registry) data_binding_registry.reset(create_data_binding_registry());
        sharp::register_structural_data_view(*data_binding_registry, str(type), {registration,
            reinterpret_cast<StructuralDataViewCallbacks::Create>(create),
            reinterpret_cast<StructuralDataViewCallbacks::Release>(release),
            reinterpret_cast<StructuralDataViewCallbacks::View>(view)});
    }

    int64_t model_create(rust::Str context_name, rust::Str name) {
        return create_data_model(context_name, name, false);
    }
    int64_t model_create_allow_missing(rust::Str context_name, rust::Str name) {
        return create_data_model(context_name, name, true);
    }
    void register_data_model_registry(int64_t id) {
        if (id <= 0 || shared_model_registries.count(id))
            throw std::invalid_argument("Invalid or duplicate data model registry.");
        DataModelRegistry registry;
        registry.native = Rml::MakeUnique<Rml::DataTypeRegister>();
        shared_model_registries.emplace(id, std::move(registry));
    }
    int64_t model_create_with_registry(rust::Str context_name, rust::Str name, int64_t registry_id, bool allow_missing_variables) {
        return create_data_model(context_name, name, allow_missing_variables, &shared_model_registries.at(registry_id));
    }
    int64_t create_data_model(rust::Str context_name, rust::Str name, bool allow_missing_variables, DataModelRegistry* shared = nullptr) {
        collect_retired_models();
        auto& ctx = context(context_name);
        auto& registry = shared ? *shared : default_model_registries[str(context_name)];
        auto created = ctx.CreateDataModel(str(name), registry.native.get(), allow_missing_variables);
        if (!created) throw std::runtime_error("Could not create data model: " + str(name));
        try {
            auto item = std::make_unique<DataModel>(ctx, str(context_name), str(name), created, registry);
            auto id = next_model_id++;
            models.emplace(id, std::move(item));
            return id;
        } catch (...) {
            ctx.RemoveDataModel(str(name));
            throw;
        }
    }
    void snapshot_data_model_names(rust::Str context_name, size_t destination, size_t visitor) {
        using Visit = int (*)(size_t, const char*, size_t);
        const auto visit = reinterpret_cast<Visit>(visitor);
        const auto data_models = context(context_name).GetDataModels();
        for (const auto& entry : data_models) {
            const auto& name = entry.first;
            if (!visit(destination, name.data(), name.size()))
                throw std::runtime_error("Could not return data model names.");
        }
    }
    void model_remove(int64_t id) {
        auto& item = model(id);
        if (!item.native_context->RemoveDataModel(item.model_name))
            throw std::runtime_error("Could not remove data model.");
        models.erase(id);
    }
    bool remove_named_data_model(rust::Str context_name, rust::Str name) {
        const bool removed = context(context_name).RemoveDataModel(str(name));
        if (removed) collect_retired_models();
        return removed;
    }
    void model_bind(int64_t id, rust::Str name, int32_t kind, rust::Str text, double number, bool boolean) {
        model(id).bind(str(name), kind, str(text), number, boolean);
    }
    void model_bind_int_constant(int64_t id, rust::Str name, int32_t value) {
        model(id).bind_int_constant(str(name), value);
    }
    DataMapDefinition::Members read_data_map(size_t source) const {
        DataMapDefinition::Members members;
        if (!source || !cb.read_dictionary(source, &members, DataMapDefinition::insert))
            throw std::runtime_error("Could not read the scalar data map.");
        return members;
    }
    void model_bind_map(int64_t id, rust::Str name, size_t source, bool writable) {
        model(id).bind_map(str(name), read_data_map(source), writable);
    }
    void model_replace_map(int64_t id, rust::Str name, size_t source) {
        model(id).replace_map(str(name), read_data_map(source));
    }
    static DataMapRowsDefinition::PendingRows read_data_map_rows(size_t source, size_t read) {
        using BeginRow = int (*)(void*) noexcept;
        using Insert = int (*)(void*, const VariantData*) noexcept;
        using Read = int (*)(size_t, void*, BeginRow, Insert);
        DataMapRowsDefinition::PendingRows rows;
        if (!source || !read ||
            !reinterpret_cast<Read>(read)(source, &rows, DataMapRowsDefinition::begin_row, DataMapRowsDefinition::insert))
            throw std::runtime_error("Could not read the scalar data map rows.");
        return rows;
    }
    void model_bind_map_rows(int64_t id, rust::Str name, size_t source, size_t read, bool writable) {
        model(id).bind_map_rows(str(name), read_data_map_rows(source, read), writable);
    }
    void model_replace_map_rows(int64_t id, rust::Str name, size_t source, size_t read) {
        model(id).replace_map_rows(str(name), read_data_map_rows(source, read));
    }
    void model_publish_data_tree(int64_t id, rust::Str name, size_t source, size_t read, bool replace) {
        model(id).publish_data_tree(str(name), source, read, replace);
    }

    void model_bind_writable_data_tree(int64_t id, rust::Str name, size_t source, size_t read) {
        model(id).publish_data_tree(str(name), source, read, false, true);
    }

    void model_publish_live_data_tree(int64_t id, rust::Str name, size_t source, size_t read,
                                      size_t read_scalar, size_t write_scalar, bool replace) {
        if (!read_scalar || !write_scalar) throw std::invalid_argument("Missing live data tree scalar callbacks.");
        model(id).publish_data_tree(str(name), source, read, replace, false, read_scalar, write_scalar);
    }
    void model_bind_dynamic_data_tree(int64_t id, rust::Str name, int32_t kind, int64_t token, size_t access) {
        using Kind = Rml::DataVariableType;
        if (token <= 0 || !access || (kind != int32_t(Kind::Array) && kind != int32_t(Kind::Struct)))
            throw std::invalid_argument("Invalid dynamic data tree binding.");
        model(id).bind_dynamic_data_tree(str(name), static_cast<Kind>(kind), token,
            reinterpret_cast<DynamicDataTreeNode::Access>(access));
    }

    static DataListMapDefinition::Members read_data_list_map(size_t source, size_t read) {
        using Insert = int (*)(void*, const char*, const double*, size_t) noexcept;
        using Read = int (*)(size_t, void*, Insert);
        DataListMapDefinition::Members members;
        if (!source || !read ||
            !reinterpret_cast<Read>(read)(source, &members, DataListMapDefinition::insert))
            throw std::invalid_argument("Could not read the data list map.");
        return members;
    }
    void model_register_list_map_definition(int64_t id, rust::Str name, size_t source, size_t read) {
        auto& current = model(id);
        auto definition = Rml::MakeUnique<DataListMapDefinition>(read_data_list_map(source, read));
        auto& definitions = current.registry.list_maps;
        auto inserted = definitions.emplace(str(name), definition.get());
        if (!inserted.second) throw std::invalid_argument("The data list map definition already exists.");
        try {
            if (!current.constructor.GetDataTypeRegister()->RegisterDefinition(DataListMapDefinition::allocate_family(), std::move(definition)))
                throw std::runtime_error("Could not register the data list map definition.");
        } catch (...) {
            definitions.erase(inserted.first);
            throw;
        }
    }
    void model_bind_list_map(int64_t id, rust::Str name, rust::Str definition, size_t source, size_t read) {
        auto& current = model(id);
        const auto& definitions = current.registry.list_maps;
        const auto registered = definitions.find(str(definition));
        if (registered == definitions.end()) throw std::invalid_argument("Unknown data list map definition.");
        current.bind_list_map(str(name), *registered->second, read_data_list_map(source, read));
    }
    void model_replace_list_map(int64_t id, rust::Str name, size_t source, size_t read) {
        model(id).replace_list_map(str(name), read_data_list_map(source, read));
    }
    void model_bind_property(int64_t id, rust::Str name, int32_t kind, int64_t token, bool writable) {
        model(id).bind(str(name), kind, "", 0, false, &cb, token, writable);
    }
    void model_register_scalar(int64_t id, int64_t token, int32_t kind, size_t read, size_t write) {
        auto& current = model(id);
        auto definition = Rml::MakeUnique<RegisteredScalarDefinition>(kind,
            reinterpret_cast<RegisteredScalarDefinition::Read>(read), reinterpret_cast<RegisteredScalarDefinition::Write>(write));
        auto& definitions = current.registry.scalars;
        auto inserted = definitions.emplace(token, definition.get());
        if (!inserted.second) throw std::runtime_error("Scalar registration token is already bound.");
        try {
            if (!current.constructor.GetDataTypeRegister()->RegisterDefinition(RegisteredScalarDefinition::allocate_family(), std::move(definition)))
                throw std::runtime_error("Could not register scalar definition.");
        } catch (...) {
            definitions.erase(inserted.first);
            throw;
        }
    }
    void model_bind_scalar(int64_t id, rust::Str name, int64_t definition, int64_t token, bool writable) {
        auto& current = model(id);
        current.bind_scalar(str(name), *current.registry.scalars.at(definition), token, writable);
    }
    void model_bind_typed_func(int64_t id, rust::Str name, int64_t token, int32_t kind, size_t read, size_t write, bool writable) {
        auto& current = model(id);
        auto definition = Rml::MakeUnique<RegisteredScalarDefinition>(kind,
            reinterpret_cast<RegisteredScalarDefinition::Read>(read), reinterpret_cast<RegisteredScalarDefinition::Write>(write),
            RegisteredScalarDefinition::Binding::Function);
        auto& binding_definition = *definition;
        current.bind_scalar(str(name), binding_definition, token, writable, std::move(definition));
    }
    void snapshot_data_variable_kinds(int64_t id, size_t destination, size_t visitor) {
        write_data_variable_kinds(model(id).constructor, destination, visitor);
    }
    bool snapshot_named_data_variable_kinds(rust::Str context_name, rust::Str model_name, size_t destination, size_t visitor) {
        const auto data_models = context(context_name).GetDataModels();
        const auto found = data_models.find(str(model_name));
        if (found == data_models.end()) return false;
        write_data_variable_kinds(found->second, destination, visitor);
        return true;
    }
    bool named_data_variable_dirty(rust::Str context_name, rust::Str model_name, rust::Str root, bool mark) {
        auto& current = context(context_name);
        const auto key = str(model_name);
        const auto data_models = current.GetDataModels();
        const auto found = data_models.find(key);
        if (found == data_models.end()) return false;

        const auto name = str(root);
        const auto& variables = Rml::Detail::DataModelConstructorAccessor::GetAllVariables(found->second);
        if (variables.find(name) == variables.end()) return false;

        auto handle = found->second.GetModelHandle();
        if (!mark) return handle.IsVariableDirty(name);

        for (const auto& entry : models) {
            const auto& owned = *entry.second;
            if (owned.native_context == &current && owned.model_name == key && owned.contains(name)) {
                model_dirty_variable(entry.first, root);
                return true;
            }
        }
        handle.DirtyVariable(name);
        return true;
    }
    int64_t model_access_variable(int64_t id, rust::Str root, int32_t operation,
                                  size_t transfer, size_t read, size_t write) {
        auto& current = model(id);
        const auto name = str(root);
        constexpr int32_t set = 3;
        const bool managed_root = operation == set && current.contains(name);
        return access_data_variable(current.constructor, &current.handle, name, operation, transfer, read, write,
            lua_data_variable_writer, current.native_context, managed_root, lua_data_variable_inspector, lua_data_variable_path_writer);
    }
    void register_lua_data_variable_writer(size_t writer) {
        if (!writer || lua_data_variable_writer)
            throw std::invalid_argument("Invalid Lua data variable writer registration.");
        lua_data_variable_writer = reinterpret_cast<DataVariableWriter>(writer);
    }
    void register_lua_data_variable_inspector(size_t inspector) {
        if (!inspector || lua_data_variable_inspector)
            throw std::invalid_argument("Invalid Lua data variable inspector registration.");
        lua_data_variable_inspector = reinterpret_cast<DataVariableInspector>(inspector);
    }
    void register_lua_data_variable_path_writer(size_t writer) {
        if (!writer || lua_data_variable_path_writer)
            throw std::invalid_argument("Invalid Lua data variable path writer registration.");
        lua_data_variable_path_writer = reinterpret_cast<DataVariablePathWriter>(writer);
    }
    void register_lua_data_variable_path_materializer(size_t materializer) {
        if (!materializer || lua_data_variable_path_materializer)
            throw std::invalid_argument("Invalid Lua data variable path materializer registration.");
        lua_data_variable_path_materializer = reinterpret_cast<DataVariablePathMaterializer>(materializer);
    }
    int64_t materialize_named_lua_data_variable(rust::Str context_name, rust::Str model_name, rust::Str root,
                                               size_t transfer, size_t read) {
        if (!lua_data_variable_path_materializer) return 0;
        auto& current = context(context_name);
        const auto data_models = current.GetDataModels();
        const auto found = data_models.find(str(model_name));
        if (found == data_models.end()) return 0;
        constexpr int32_t materialize = 5;
        return access_data_variable(found->second, nullptr, str(root), materialize, transfer, read, 0,
            nullptr, &current, false, nullptr, nullptr, lua_data_variable_path_materializer);
    }
    bool read_named_data_variable(rust::Str context_name, rust::Str model_name, rust::Str root,
                                  size_t transfer, size_t read, size_t write) {
        constexpr int32_t get = 2;
        return inspect_named_data_variable(context_name, model_name, root, get, transfer, read, write) != 0;
    }
    int64_t inspect_named_data_variable(rust::Str context_name, rust::Str model_name, rust::Str root,
                                       int32_t operation, size_t transfer, size_t read, size_t write) {
        auto& current = context(context_name);
        const auto data_models = current.GetDataModels();
        const auto found = data_models.find(str(model_name));
        if (found == data_models.end()) return 0;
        return access_data_variable(found->second, nullptr, str(root), operation, transfer, read, write,
            nullptr, &current, false, lua_data_variable_inspector);
    }
    int64_t write_named_data_variable(rust::Str context_name, rust::Str model_name, rust::Str root,
                                      size_t transfer, size_t read) {
        if (!lua_data_variable_writer) return 0;
        auto& current = context(context_name);
        const auto data_models = current.GetDataModels();
        const auto found = data_models.find(str(model_name));
        if (found == data_models.end()) return 0;
        auto handle = found->second.GetModelHandle();
        constexpr int32_t set = 3;
        return access_data_variable(found->second, &handle, str(root), set, transfer, read, 0,
            lua_data_variable_writer, &current, false, nullptr, lua_data_variable_path_writer);
    }
    void model_bind_array(int64_t id, rust::Str name, int32_t kind, int64_t token) {
        model(id).bind_array(str(name), cb, token, Rml::MakeUnique<IndexedValue>(cb, token, kind, true));
    }
    void model_tree_node(int64_t id, int64_t token, int32_t type, int64_t secondary, int32_t kind, bool writable) {
        model(id).tree_node(cb, token, type, secondary, kind, writable);
    }
    void model_tree_registered_scalar(int64_t id, int64_t token, int64_t definition, size_t read, size_t write) {
        auto& current = model(id);
        const auto* registered = current.registry.scalars.at(definition);
        current.store_tree_node(token, Rml::MakeUnique<TreeRegisteredScalar>(*registered, token,
            reinterpret_cast<TreeRegisteredScalar::Read>(read), reinterpret_cast<TreeRegisteredScalar::Write>(write)));
    }
    void model_tree_variant_scalar(int64_t id, int64_t token, size_t read, size_t write) {
        model(id).store_tree_node(token, Rml::MakeUnique<TreeVariantScalar>(token,
            reinterpret_cast<TreeRegisteredScalar::Read>(read), reinterpret_cast<TreeRegisteredScalar::Write>(write)));
    }
    void model_tree_add(int64_t id, int64_t parent, int64_t child, rust::Str name) {
        model(id).tree_add(parent, child, str(name));
    }
    void model_tree_bind(int64_t id, int64_t token, int64_t definition, rust::Str name) {
        model(id).tree_bind(cb, token, definition, str(name));
    }
    void model_tree_cancel(int64_t id) { model(id).pending_tree.clear(); }
    void model_row_begin(int64_t id, int64_t token) { model(id).row_begin(token); }
    void model_row_member(int64_t id, int64_t token, rust::Str name, int32_t kind, int64_t member, bool writable) {
        model(id).row_member(cb, token, str(name), kind, member, writable);
    }
    void model_row_bind(int64_t id, int64_t token, rust::Str name) { model(id).row_bind(cb, token, str(name)); }
    void model_row_cancel(int64_t id, int64_t token) { model(id).pending_rows.erase(token); }
    void model_bind_event(int64_t id, rust::Str name, int64_t token) {
        bool bound = model(id).constructor.BindEventCallback(str(name),
            [this, id, token](Rml::DataModelHandle, Rml::Event& event, const Rml::VariantList& arguments) {
                auto args = data_arguments(arguments);
                const int result = visit_event(event, [&](const EventData* data) {
                    return cb.data_event(token, data, args.data(), args.size());
                });
                // DataEventResult: 0 is failure, 1 is completion, 2 requests invalidation. Stop flags are additive.
                constexpr int dirty_all_variables = 2;
                constexpr int stop = 4;
                constexpr int stop_immediate = 8;
                if (result & stop_immediate) event.StopImmediatePropagation();
                else if (result & stop) event.StopPropagation();
                // Managed refresh failures are already captured for the caller. Finish native dispatch normally.
                if (result & dirty_all_variables) model(id).try_dirty_all();
            });
        if (!bound) throw std::runtime_error("Could not bind data event callback: " + str(name));
    }
    void model_register_transform(int64_t id, rust::Str name, int64_t token) {
        register_transform(*model(id).constructor.GetDataTypeRegister()->GetTransformFuncRegister(), name, token);
    }
    void registry_register_transform(int64_t id, rust::Str name, int64_t token) {
        register_transform(*shared_model_registries.at(id).native->GetTransformFuncRegister(), name, token);
    }
    void register_transform(Rml::TransformFuncRegister& registry, rust::Str name, int64_t token) {
        registry.Register(str(name), [this, token](const Rml::VariantList& arguments) {
            auto args = data_arguments(arguments);
            Rml::Variant result;
            cb.data_transform(token, args.data(), args.size(), &result, VariantData::assign);
            return result;
        });
    }
    bool model_invoke_transform(int64_t id, rust::Str name, size_t transfer, size_t read, size_t write) {
        return invoke_transform(*model(id).constructor.GetDataTypeRegister()->GetTransformFuncRegister(), name, transfer, read, write);
    }
    bool registry_invoke_transform(int64_t id, rust::Str name, size_t transfer, size_t read, size_t write) {
        return invoke_transform(*shared_model_registries.at(id).native->GetTransformFuncRegister(), name, transfer, read, write);
    }
    static bool invoke_transform(Rml::TransformFuncRegister& registry, rust::Str name, size_t transfer, size_t read, size_t write) {
        using Append = int (*)(void*, const VariantData*) noexcept;
        using Read = int (*)(size_t, void*, Append);
        using Write = int (*)(size_t, const VariantData*);
        if (!read || !write) throw std::invalid_argument("Missing transform invocation callbacks.");
        Rml::VariantList arguments;
        if (!reinterpret_cast<Read>(read)(transfer, &arguments, [](void* destination, const VariantData* wire) noexcept {
            try {
                Rml::Variant value;
                if (!VariantData::assign(&value, wire)) return 0;
                static_cast<Rml::VariantList*>(destination)->push_back(std::move(value));
                return 1;
            } catch (...) { return 0; }
        })) throw std::runtime_error("Could not read transform arguments.");

        Rml::Variant result;
        if (!registry.Call(str(name), arguments, result)) return false;
        const auto snapshot = VariantData::from(result, nullptr);
        if (!reinterpret_cast<Write>(write)(transfer, &snapshot)) throw std::runtime_error("Could not return the transform result.");
        return true;
    }
    void model_dirty_variable(int64_t id, rust::Str name) {
        auto& m = model(id);
        const auto key = str(name);
        if (!m.contains(key)) throw std::runtime_error("Unknown data variable: " + key);
        if (auto it = m.arrays.find(key); it != m.arrays.end()) it->second->refresh();
        if (auto it = m.trees.find(key); it != m.trees.end()) it->second->refresh();
        m.handle.DirtyVariable(key);
    }
    void model_set(int64_t id, rust::Str name, int32_t kind, rust::Str text, double number, bool boolean) {
        model(id).set(str(name), kind, str(text), number, boolean);
    }
    rust::String model_text(int64_t id, rust::Str name) { return model(id).get(str(name), 0).text; }
    void model_number(int64_t id, rust::Str name, double& value) { value = model(id).get(str(name), 1).number; }
    bool model_bool(int64_t id, rust::Str name) { return model(id).get(str(name), 2).boolean; }
    bool model_dirty(int64_t id, rust::Str name) {
        auto& m = model(id);
        if (!m.contains(str(name))) throw std::runtime_error("Unknown data variable: " + str(name));
        return m.handle.IsVariableDirty(str(name));
    }
    void model_dirty_all(int64_t id) {
        if (!model(id).try_dirty_all()) throw std::runtime_error("Could not refresh the bound data model.");
    }
    int64_t debugger_init(rust::Str name) {
        if (debugger_active)
            throw std::runtime_error("The debugger is already active.");
        if (!Rml::Debugger::Initialise(&context(name)))
            throw std::runtime_error("Could not initialize the debugger.");
        debugger_host = str(name);
        debugger_active = true;
        return ++debugger_generation;
    }
    void debugger_shutdown(int64_t generation) {
        require_debugger(generation);
        Rml::Debugger::Shutdown();
        debugger_active = false;
    }
    void debugger_context(int64_t generation, rust::Str name) {
        require_debugger(generation);
        if (!Rml::Debugger::SetContext(&context(name)))
            throw std::runtime_error("Could not switch debugger context.");
    }
    void debugger_clear_context(int64_t generation) {
        require_debugger(generation);
        if (!Rml::Debugger::SetContext(nullptr))
            throw std::runtime_error("Could not clear the debugger context.");
    }
    bool debugger_visible(int64_t generation) { require_debugger(generation); return Rml::Debugger::IsVisible(); }
    void debugger_set_visible(int64_t generation, bool visible) { require_debugger(generation); Rml::Debugger::SetVisible(visible); }
    int64_t create_document(rust::Str name, rust::Str tag) {
        auto* doc = context(name).CreateDocument(str(tag));
        if (!doc) throw std::runtime_error("Could not create document.");
        return remember(doc);
    }
    void theme(rust::Str name, rust::Str theme, bool active) { context(name).ActivateTheme(str(theme), active); }
    bool theme_active(rust::Str name, rust::Str theme) { return context(name).IsThemeActive(str(theme)); }
    void cursor(rust::Str name, bool enabled) { context(name).EnableMouseCursor(enabled); }
    bool mouse_interacting(rust::Str name) { return context(name).IsMouseInteracting(); }
    void request_update(rust::Str name, double delay) { context(name).RequestNextUpdate(delay); }
    bool touch(rust::Str name, int32_t phase, rust::Slice<const size_t> ids, rust::Slice<const float> xs,
               rust::Slice<const float> ys, int32_t modifiers) {
        if (ids.size() != xs.size() || ids.size() != ys.size()) throw std::runtime_error("Mismatched touch arrays.");
        Rml::TouchList touches;
        touches.reserve(ids.size());
        for (size_t i = 0; i < ids.size(); ++i) touches.push_back({ids[i], {xs[i], ys[i]}});
        auto& ctx = context(name);
        switch (phase) {
        case 0: return ctx.ProcessTouchStart(touches, modifiers);
        case 1: return ctx.ProcessTouchMove(touches, modifiers);
        case 2: return ctx.ProcessTouchEnd(touches, modifiers);
        case 3: return ctx.ProcessTouchCancel(touches);
        default: throw std::runtime_error("Invalid touch phase.");
        }
    }
    void context_info(rust::Str name, int32_t& width, int32_t& height, float& scale, double& delay) {
        auto& ctx = context(name); auto size = ctx.GetDimensions();
        width = size.x; height = size.y; scale = ctx.GetDensityIndependentPixelRatio(); delay = ctx.GetNextUpdateDelay();
    }
    int64_t relative(int64_t id, int32_t relation, int32_t index) {
        auto& el = node(id); Rml::Element* result = nullptr;
        switch (relation) {
        case 0: result = el.GetParentNode(); break;
        case 1: result = el.GetPreviousSibling(); break;
        case 2: result = el.GetNextSibling(); break;
        case 3: result = index >= 0 && index < el.GetNumChildren() ? el.GetChild(index) : nullptr; break;
        case 4: result = index >= 0 && index < el.GetNumChildren(true) ? el.GetChild(index) : nullptr; break;
        default: throw std::runtime_error("Invalid element relation.");
        }
        return related(el, result);
    }
    int64_t closest(int64_t id, rust::Str selector) {
        auto& el = node(id); auto* result = el.Closest(str(selector));
        return related(el, result);
    }
    rust::String class_names(int64_t id) { return node(id).GetClassNames(); }
    void set_class_names(int64_t id, rust::Str names) { node(id).SetClassNames(str(names)); }
    rust::String element_address(int64_t id, bool pseudo_classes, bool parents) {
        return node(id).GetAddress(pseudo_classes, parents);
    }
    bool element_contains(int64_t id, int64_t other) { return node(id).Contains(&node(other)); }
    bool element_matches_native_class(int64_t id, int64_t exemplar, bool include_derived) {
        const auto& element = node(id);
        const auto exemplar_class = node(exemplar).GetClassIdentifier();
        return include_derived ? element.IsClass(exemplar_class) : element.GetClassIdentifier() == exemplar_class;
    }
    int64_t focus_leaf(int64_t id) {
        auto& el = node(id);
        return related(el, el.GetFocusLeafNode());
    }
    int64_t offset_parent(int64_t id) {
        auto& el = node(id);
        return related(el, checked_offset_parent(el));
    }
    int64_t closest_scrollable_container(int64_t id) {
        auto& el = node(id);
        return related(el, el.GetClosestScrollableContainer());
    }
    bool element_visible(int64_t id, bool include_ancestors) { return node(id).IsVisible(include_ancestors); }
    bool focus_visible(int64_t id, bool visible) { return node(id).Focus(visible); }
    int64_t attribute_count(int64_t id) { return node(id).GetNumAttributes(); }
    int64_t all_child_count(int64_t id, bool include_non_dom) { return node(id).GetNumChildren(include_non_dom); }
    bool element_child_snapshot(int64_t id, int32_t index, bool include_non_dom, size_t destination, size_t visitor) {
        auto& parent = node(id);
        if (index < 0 || index >= parent.GetNumChildren(include_non_dom)) return false;
        const auto* child = parent.GetChild(index);
        const auto write = reinterpret_cast<int (*)(uintptr_t, const char*, const char*, int)>(visitor);
        if (!write || !write(destination, child->GetTagName().c_str(), child->GetId().c_str(), index < parent.GetNumChildren()))
            throw std::runtime_error("Could not return the child snapshot.");
        return true;
    }
    bool is_replaced(int64_t id) { return node(id).IsReplaced(); }
    bool point_within(int64_t id, float x, float y) { return node(id).IsPointWithinElement({x, y}); }
    rust::String local_property(int64_t id, rust::Str name) {
        const auto* prop = node(id).GetLocalProperty(str(name));
        return prop ? prop->ToString() : Rml::String();
    }
    int64_t element_position(int64_t id) { return int64_t(node(id).GetPosition()); }
    int64_t element_display(int64_t id) { return int64_t(node(id).GetDisplay()); }
    int64_t element_float(int64_t id) { return int64_t(node(id).GetFloat()); }
    void resolve_style_value(int64_t id, float number, int unit, float base, bool length, float& result) {
        result = resolve_numeric(node(id), number, unit, base, length);
    }
    int64_t property_id(rust::Str name) { return int64_t(Specification::GetPropertyId(str(name))); }
    int64_t shorthand_id(rust::Str name) { return int64_t(Specification::GetShorthandId(str(name))); }
    rust::String property_name(int id) {
        if (!property_definition(id)) return {};
        return Specification::GetPropertyName(Rml::PropertyId(id));
    }
    rust::String shorthand_name(int id) {
        if (!has_shorthand(id)) return {};
        return Specification::GetShorthandName(Rml::ShorthandId(id));
    }
    const Rml::PropertySpecification* effect_specification(int kind, const Rml::String& name) const {
        if (kind != 3) return sharp::effect_specification(kind, name);
        return local_specs.at(name).get();
    }
    void create_local_specification(rust::Str name) {
        if (!local_specs.emplace(str(name), std::make_unique<Rml::PropertySpecification>(0, 0)).second)
            throw std::invalid_argument("Local specification already exists.");
    }
    Rml::PropertySpecification& local_for_registration(rust::Str spec, const Rml::String& key) {
        auto& local = *local_specs.at(str(spec));
        if (key == "invalid" || local.GetProperty(key) || local.GetShorthand(key))
            throw std::invalid_argument("Local property or shorthand is already registered: " + key);
        return local;
    }
    template <typename Id, typename Lookup>
    static Id local_registration_id(int32_t requested, Lookup lookup) {
        const int32_t limit = int32_t(Id::MaxNumIds);
        if (requested < 0 || requested >= limit)
            throw std::invalid_argument("Local declaration ID is outside its supported range.");
        if (requested) {
            if (lookup(Id(requested))) throw std::invalid_argument("Local declaration ID is already registered.");
            return Id(requested);
        }
        // Even automatic registrations pass an explicit ID. IdNameMap's automatic
        // allocation assumes the map is dense, which sparse explicit IDs break.
        for (int32_t candidate = 1; candidate < limit; ++candidate)
            if (!lookup(Id(candidate))) return Id(candidate);
        throw std::runtime_error("No local declaration identifiers remain.");
    }
    int64_t register_local_property(rust::Str spec, rust::Str name, rust::Str value, size_t parsers, size_t count,
                                    bool inherited, bool layout, int32_t relative) {
        return register_local_property_impl(spec, name, value, parsers, count, inherited, layout, relative, 0);
    }
    int64_t register_local_property_with_id(rust::Str spec, rust::Str name, rust::Str value, size_t parsers, size_t count,
                                           bool inherited, bool layout, int32_t relative, int32_t id) {
        if (id <= 0) throw std::invalid_argument("Local property ID must be positive.");
        return register_local_property_impl(spec, name, value, parsers, count, inherited, layout, relative, id);
    }
    int64_t register_local_property_impl(rust::Str spec, rust::Str name, rust::Str value, size_t parsers, size_t count,
                                         bool inherited, bool layout, int32_t relative, int32_t requested_id) {
        const auto key = str(name);
        auto& local = local_for_registration(spec, key);
        if (relative < 0 || relative > int(Rml::RelativeTarget::LineHeight))
            throw std::invalid_argument("Invalid relative target.");
        const auto id = local_registration_id<Rml::PropertyId>(requested_id,
            [&local](Rml::PropertyId candidate) { return local.GetProperty(candidate); });
        return register_property_parser_chain(key, str(value), reinterpret_cast<const StyleParserDescriptor*>(parsers), count,
            inherited, layout, Rml::RelativeTarget(relative), &local, id);
    }
    int64_t register_local_shorthand(rust::Str spec, rust::Str name, rust::Str properties, int32_t type) {
        return register_local_shorthand_impl(spec, name, properties, type, 0);
    }
    int64_t register_local_shorthand_with_id(rust::Str spec, rust::Str name, rust::Str properties, int32_t type, int32_t id) {
        if (id <= 0) throw std::invalid_argument("Local shorthand ID must be positive.");
        return register_local_shorthand_impl(spec, name, properties, type, id);
    }
    int64_t register_local_shorthand_impl(rust::Str spec, rust::Str name, rust::Str properties, int32_t type, int32_t requested_id) {
        const auto key = str(name);
        auto& local = local_for_registration(spec, key);
        const auto requested = local_registration_id<Rml::ShorthandId>(requested_id,
            [&local](Rml::ShorthandId candidate) { return local.GetShorthand(candidate); });
        validate_shorthand(local, properties, type);
        const auto id = local.RegisterShorthand(key, str(properties), Rml::ShorthandType(type), requested);
        if (id == Rml::ShorthandId::Invalid) throw std::runtime_error("RmlUi rejected the local shorthand.");
        return int64_t(id);
    }
    Rml::PropertyDefinition& local_property_for_edit(rust::Str spec, int32_t id) {
        if (id <= 0 || id >= int(Rml::PropertyId::MaxNumIds))
            throw std::invalid_argument("Local property ID is outside its supported range.");
        const auto* definition = local_specs.at(str(spec))->GetProperty(Rml::PropertyId(id));
        if (!definition) throw std::invalid_argument("Unknown local property ID.");
        // The session owns this independent specification and its mutable definition.
        return *const_cast<Rml::PropertyDefinition*>(definition);
    }
    void set_local_property_relative_target(rust::Str spec, int32_t id, int32_t relative) {
        if (relative < 0 || relative > int(Rml::RelativeTarget::LineHeight))
            throw std::invalid_argument("Invalid relative target.");
        local_property_for_edit(spec, id).SetRelativeTarget(Rml::RelativeTarget(relative));
    }
    void add_local_property_parser(rust::Str spec, int32_t id, rust::Str parser, rust::Str parameters) {
        append_style_parser(local_property_for_edit(spec, id), str(parser), str(parameters));
    }
    bool has_effect_specification(int kind, rust::Str effect) {
        return effect_specification(kind, str(effect)) != nullptr;
    }
    int64_t effect_property_id(int kind, rust::Str effect, rust::Str name) {
        const auto* specification = effect_specification(kind, str(effect));
        const auto* property = specification ? specification->GetProperty(str(name)) : nullptr;
        return property ? int64_t(property->GetId()) : 0;
    }
    int64_t describe_effect_property(int kind, rust::Str effect, int id, rust::Str name,
                                     size_t destination, std::array<int32_t, 3>& metadata) {
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification || id >= int(Rml::PropertyId::MaxNumIds)) return 0;
        const auto* definition = id < 0 ? specification->GetProperty(str(name)) : specification->GetProperty(Rml::PropertyId(id));
        if (!definition) return 0;
        metadata = {int(definition->IsInherited()), int(definition->IsLayoutForced()), int(definition->GetRelativeTarget())};
        send_property(cb.write_style_property, destination, "", *definition->GetDefaultValue());
        return int64_t(definition->GetId());
    }
    int64_t describe_effect_shorthand(int kind, rust::Str effect, int id, rust::Str name,
                                      std::array<int32_t, 2>& metadata, int& count) {
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification || id >= int(Rml::ShorthandId::MaxNumIds)) return 0;
        const auto* definition = id < 0 ? specification->GetShorthand(str(name)) : specification->GetShorthand(Rml::ShorthandId(id));
        if (!definition) return 0;
        metadata = {int(definition->type), int(definition->inherited)};
        count = int(definition->items.size());
        return int64_t(definition->id);
    }
    void effect_shorthand_item(int kind, rust::Str effect, uint8_t id, int index, std::array<uint8_t, 4>& result) {
        const auto* specification = effect_specification(kind, str(effect));
        const auto* definition = specification ? specification->GetShorthand(Rml::ShorthandId(id)) : nullptr;
        if (!definition) throw std::invalid_argument("Unknown effect shorthand.");
        write_shorthand_item(definition->items.at(size_t(index)), result);
    }
    int64_t effect_registered_properties(int kind, rust::Str effect, int group, PropertyIds& result) {
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification) return 0;
        switch (group) {
        case 0: return copy_ids(specification->GetRegisteredProperties(), result);
        case 1: return copy_ids(specification->GetRegisteredInheritedProperties(), result);
        case 2: return copy_ids(specification->GetRegisteredPropertiesForcingLayout(), result);
        default: throw std::invalid_argument("Unknown effect property set.");
        }
    }
    bool parse_effect_declaration(int kind, rust::Str effect, uint8_t id, bool shorthand, rust::Str value,
                                  size_t destination, PropertyIds& ids) {
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification) return false;
        Rml::PropertyDictionary properties;
        bool success = shorthand ? specification->ParseShorthandDeclaration(properties, Rml::ShorthandId(id), str(value))
                                 : specification->ParsePropertyDeclaration(properties, Rml::PropertyId(id), str(value));
        if (success) send_effect_properties(cb.write_style_property, destination, properties, ids);
        return success;
    }
    bool parse_effect_property_value(int kind, rust::Str effect, uint8_t id, rust::Str value,
                                     size_t destination, int32_t& converted) {
        converted = 0;
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification || id == 0 || id >= int(Rml::PropertyId::MaxNumIds)) return false;
        const auto* definition = specification->GetProperty(Rml::PropertyId(id));
        Rml::Property property;
        if (!definition || !definition->ParseValue(property, str(value))) return false;

        Rml::String text;
        converted = definition->GetValue(text, property);
        send_property(cb.write_style_property, destination, "", property, text);
        return true;
    }
    bool effect_declaration_snapshot(int kind, rust::Str effect, int id, bool shorthand, rust::Str name, rust::Str value,
                                     size_t destination, PropertyIds& ids, int& property_count, int& variable_shorthand) {
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification) return false;
        Rml::PropertyDictionary properties;
        const auto text = str(value);
        bool success;
        if (id < 0) success = specification->ParsePropertyDeclaration(properties, str(name), text);
        else if (shorthand && id < int(Rml::ShorthandId::MaxNumIds))
            success = specification->ParseShorthandDeclaration(properties, Rml::ShorthandId(id), text);
        else if (!shorthand && id < int(Rml::PropertyId::MaxNumIds))
            success = specification->ParsePropertyDeclaration(properties, Rml::PropertyId(id), text);
        else return false;
        if (success) send_effect_declaration(cb.write_style_property, destination, properties, ids, property_count, variable_shorthand);
        return success;
    }
    bool effect_properties(int kind, rust::Str effect, rust::Str name, rust::Str value, bool defaults, size_t destination, PropertyIds& ids) {
        const auto* specification = effect_specification(kind, str(effect));
        if (!specification) return false;
        Rml::PropertyDictionary properties;
        if (defaults) specification->SetPropertyDefaults(properties);
        else if (!specification->ParsePropertyDeclaration(properties, str(name), str(value))) return false;
        send_effect_properties(cb.write_style_property, destination, properties, ids);
        return true;
    }
    bool apply_data_views_controllers(int64_t id) {
        return Rml::SharpDataBindingApplication::ApplyNew(&node(id));
    }
    bool is_structural_data_view(rust::Str name) { return Rml::Factory::IsStructuralDataView(str(name)); }
    int64_t structural_attribute_count() { return int64_t(Rml::Factory::GetStructuralDataViewAttributeNames().size()); }
    rust::String structural_attribute_at(int index) {
        const auto& names = Rml::Factory::GetStructuralDataViewAttributeNames();
        if (size_t(index) >= names.size()) throw std::out_of_range("Unknown structural data view.");
        return *std::next(names.begin(), index);
    }
    Rml::ElementAttributes read_attributes(size_t source) {
        Rml::ElementAttributes attributes;
        if (source && !cb.read_dictionary(source, &attributes, VariantData::insert))
            throw std::runtime_error("Could not read the managed attributes.");
        return attributes;
    }
    int64_t instance_element(int64_t parent, rust::Str instancer, rust::Str tag, size_t source) {
        auto& element = node(parent);
        auto& doc = tree.owner(element);
        auto child = Rml::Factory::InstanceElement(&element, str(instancer), str(tag), read_attributes(source));
        if (!child) throw std::runtime_error("Could not instance the element.");
        auto id = remember(child.get());
        tree.hold(id, std::move(child), doc);
        return id;
    }
    bool instance_element_text(int64_t parent, rust::Str text) {
        return Rml::Factory::InstanceElementText(&node(parent), str(text));
    }
    bool instance_element_stream(int64_t parent, size_t handle, rust::Str source) {
        InputStream stream(files, handle, str(source));
        return Rml::Factory::InstanceElementStream(&node(parent), &stream);
    }
    bool instance_element_stream_with_cdata(int64_t parent, size_t handle, rust::Str source, rust::Str tags) {
        InputStream stream(files, handle, str(source));
        Rml::XMLParser parser(&node(parent));
        register_xml_names(tags, [&parser](const Rml::String& tag) { parser.RegisterCDATATag(tag); });
        parser.Parse(&stream);
        return true;
    }
    int64_t load_style_sheet(rust::Str path) {
        auto file = str(path);
        require_resource_file_path(file);
        return sheets.store(open_sheet(file));
    }
    int64_t load_style_sheet_stream(size_t handle, rust::Str source, int line) {
        InputStream stream(files, handle, str(source));
        return sheets.store(parse_sheet(stream, line));
    }
    int64_t load_style_sheet_memory(rust::Slice<const uint8_t> data, rust::Str source, int line) {
        return sheets.load(data.data(), data.size(), str(source), line);
    }
    int64_t load_style_sheet_text(rust::Str text, rust::Str source, int line) {
        if (source.empty() && line == 1)
            return sheets.store(Rml::Factory::InstanceStyleSheetString(str(text)));
        return sheets.load(reinterpret_cast<const uint8_t*>(text.data()), text.size(), str(source), line);
    }
    void clear_style_sheet_cache() { Rml::Factory::ClearStyleSheetCache(); }
    void clear_template_cache() { Rml::Factory::ClearTemplateCache(); }
    void release_style_sheet_container(int64_t id) { sheets.containers.erase(id); }
    int64_t combine_sheet_containers(int64_t first, int64_t second) {
        return sheets.store(combine_sheets(*sheets.containers.at(first), *sheets.containers.at(second)));
    }
    void merge_sheet_container(int64_t first, int64_t second) {
        auto& target = *sheets.containers.at(first);
        if (compiled_sheet(target)) throw std::invalid_argument("Cannot merge into a compiled stylesheet container.");
        merge_sheets(target, *sheets.containers.at(second));
    }
    bool update_compiled_style_sheet(int64_t id, rust::Str name) {
        return update_sheet(*sheets.containers.at(id), context(name));
    }
    int64_t document_style_sheet_container(int64_t id) {
        const auto* container = document(id).GetStyleSheetContainer();
        return container ? sheets.store(copy_sheet(*container)) : 0;
    }
    void set_document_style_sheet_container(int64_t id, int64_t handle) {
        document(id).SetStyleSheetContainer(handle == 0 ? SheetContainer{} : copy_sheet(*sheets.containers.at(handle)));
    }
    const Rml::StyleSheetContainer* media_query_container(int64_t id, bool document_owned) {
        return document_owned ? document(id).GetStyleSheetContainer() : sheets.containers.at(id).get();
    }
    int64_t media_query_block_count(int64_t id, bool document_owned, int32_t& compiled) {
        const auto* container = media_query_container(id, document_owned);
        using Inspector = Rml::SharpMediaQueryInspector;
        compiled = container && Inspector::compiled(*container);
        return container ? int64_t(Inspector::count(*container)) : 0;
    }
    bool capture_media_block(int64_t id, bool document_owned, int32_t index, size_t destination, int32_t& active,
                             int32_t& negated, bool require_features) {
        const auto* container = media_query_container(id, document_owned);
        if (!container || index < 0) throw std::invalid_argument("Invalid media query block.");
        using Inspector = Rml::SharpMediaQueryInspector;
        const auto& block = Inspector::block(*container, size_t(index));
        const auto& features = block.properties.GetProperties();
        if (require_features && features.empty()) return false;
        active = Inspector::active(*container, index);
        negated = block.modifier == Rml::MediaQueryModifier::Not;
        for (const auto& [key, property] : features)
            send_property(cb.write_style_property, destination, media_feature_name(Rml::MediaQueryId(key)), property);
        return true;
    }
    bool media_query_block(int64_t id, bool document_owned, int32_t index, size_t destination, int32_t& active, int32_t& negated) {
        return capture_media_block(id, document_owned, index, destination, active, negated, true);
    }
    void media_style_sheet_block(int64_t id, bool document_owned, int32_t index, size_t destination, int32_t& active, int32_t& negated) {
        capture_media_block(id, document_owned, index, destination, active, negated, false);
    }
    int64_t open_media_block_style_sheet(int64_t id, bool document_owned, int32_t index) {
        const auto* container = media_query_container(id, document_owned);
        using Inspector = Rml::SharpMediaQueryInspector;
        if (!container || index < 0 || size_t(index) >= Inspector::count(*container)) return 0;
        return sheets.store_media_block(Inspector::copy_style_sheet(Inspector::block(*container, size_t(index))));
    }
    // A media change can replace the compiled sheet. Resolve borrowed views on every call.
    const Rml::StyleSheet* find_sheet(int kind, int64_t id) {
        switch (kind) {
            case 0: return node(id).GetStyleSheet();
            case 1: return compiled_sheet(*sheets.containers.at(id));
            case 2: return sheets.compiled.at(id).get();
            case 3: return sheets.media_blocks.at(id).get();
            default: throw std::invalid_argument("Unknown stylesheet owner.");
        }
    }
    bool has_style_sheet(int kind, int64_t id) { return find_sheet(kind, id) != nullptr; }
    const Rml::StyleSheet& require_sheet(int kind, int64_t id) {
        if (auto* sheet = find_sheet(kind, id)) return *sheet;
        throw std::runtime_error("No compiled stylesheet is available.");
    }
    void sheet_properties(int kind, int64_t id, int64_t element, size_t destination) {
        send_dictionary(cb.write_style_property, destination, matching_properties(require_sheet(kind, id), node(element)));
    }
    void copy_sheet_element_declarations(int kind, int64_t id, int64_t element, int64_t dictionary) {
        property_dictionaries.global_at(dictionary) = matching_properties(require_sheet(kind, id), node(element));
    }
    int64_t keyframes(int kind, int64_t id, rust::Str name, PropertyIds& ids, int& count) {
        const auto* frames = require_sheet(kind, id).GetKeyframes(str(name));
        count = frames ? int(frames->blocks.size()) : -1;
        if (!frames) return 0;
        size_t index = 0;
        for (auto property : frames->property_ids) ids.at(index++) = uint8_t(property);
        return int64_t(index);
    }
    void keyframe_at(int kind, int64_t id, rust::Str name, int index, size_t destination, float& time) {
        const auto* frames = require_sheet(kind, id).GetKeyframes(str(name));
        if (!frames) throw std::invalid_argument("Unknown keyframes.");
        const auto& block = frames->blocks.at(size_t(index));
        time = block.normalized_time;
        send_dictionary(cb.write_style_property, destination, block.properties);
    }
    rust::String named_decorator(int kind, int64_t id, rust::Str name, size_t destination, PropertyIds& ids) {
        const auto* decorator = require_sheet(kind, id).GetNamedDecorator(str(name));
        if (!decorator) return {};
        send_effect_properties(cb.write_style_property, destination, decorator->properties, ids);
        return decorator->type;
    }
    rust::String sheet_sprite(int kind, int64_t id, rust::Str name, std::array<float, 5>& info, int& line) {
        const auto* sprite = require_sheet(kind, id).GetSprite(str(name));
        if (!sprite) return {};
        const auto& rect = sprite->rectangle;
        info = {rect.Left(), rect.Top(), rect.Width(), rect.Height(), sprite->sprite_sheet->display_scale};
        line = sprite->sprite_sheet->definition_line_number;
        return sprite->sprite_sheet->name;
    }
    rust::String sprite_source(int kind, int64_t id, rust::Str name, bool definition) {
        const auto* sprite = require_sheet(kind, id).GetSprite(str(name));
        if (!sprite) throw std::invalid_argument("Unknown sprite.");
        const auto& texture = sprite->sprite_sheet->texture_source;
        return definition ? texture.GetDefinitionSource() : texture.GetSource();
    }
    int64_t combine_style_sheets(int kind, int64_t id, int other_kind, int64_t other_id) {
        return sheets.store(StyleSheets::combine(require_sheet(kind, id), require_sheet(other_kind, other_id)));
    }
    void merge_style_sheet(int64_t owned, int other_kind, int64_t other_id) {
        auto& target = sheets.compiled.at(owned);
        // Build a fresh sheet because BuildNodeIndex alone leaves cached element definitions in place.
        target = StyleSheets::combine(*target, require_sheet(other_kind, other_id));
    }
    void build_node_index(int64_t owned) { sheets.compiled.at(owned)->BuildNodeIndex(); }
    void release_style_sheet(int64_t owned) {
        if (!sheets.compiled.erase(owned)) sheets.media_blocks.erase(owned);
    }
    void register_style_parser(rust::Str name, int64_t token, size_t callback) {
        const auto key = str(name);
        if (Specification::GetParser(key)) throw std::invalid_argument("Property parser already registered: " + key);
        auto entry = style_parsers.emplace(key, std::make_unique<ManagedRcssParser>(token, reinterpret_cast<ParseRcss>(callback)));
        if (!entry.second) throw std::invalid_argument("Property parser already registered: " + key);
        try {
            if (!Specification::RegisterParser(key, entry.first->second.get()))
                throw std::runtime_error("RmlUi rejected the property parser.");
        } catch (...) {
            style_parsers.erase(entry.first);
            throw;
        }
    }
    bool has_property_parser(rust::Str name) { return Specification::GetParser(str(name)) != nullptr; }
    bool parse_style_value(rust::Str name, rust::Str value, size_t arguments, size_t count, size_t destination) {
        const auto* parser = Specification::GetParser(str(name));
        if (!parser) return false;

        const auto* entries = reinterpret_cast<const RcssParameter*>(arguments);
        if (count && !entries) throw std::invalid_argument("Missing RCSS parser parameters.");
        Rml::ParameterMap parameters;
        parameters.reserve(count);
        for (size_t i = 0; i < count; ++i) {
            const auto& entry = entries[i];
            if (!entry.name || !*entry.name || !parameters.emplace(entry.name, entry.value).second)
                throw std::invalid_argument("Invalid or duplicate RCSS parser parameter.");
        }

        Rml::Property property;
        if (!parser->ParseValue(property, str(value), parameters)) return false;
        send_property(cb.write_style_property, destination, "", property);
        return true;
    }
    int64_t register_style_property(rust::Str name, rust::Str value, rust::Str parser, rust::Str parameters,
                                    bool inherited, bool layout, int32_t relative) {
        const auto parser_name = str(parser), parser_parameters = str(parameters);
        const StyleParserDescriptor binding{parser_name.c_str(), parser_parameters.c_str()};
        return register_style_property_with_parsers(name, value, reinterpret_cast<size_t>(&binding), 1, inherited, layout, relative);
    }
    int64_t register_style_property_with_parsers(rust::Str name, rust::Str value, size_t parsers, size_t count,
                                                 bool inherited, bool layout, int32_t relative) {
        const auto key = str(name);
        if (key == "invalid" || Specification::GetPropertyId(key) != Rml::PropertyId::Invalid ||
            Specification::GetShorthandId(key) != Rml::ShorthandId::Invalid)
            throw std::invalid_argument("Style property name is already registered: " + key);
        if (relative < 0 || relative > int(Rml::RelativeTarget::LineHeight))
            throw std::invalid_argument("Invalid relative target.");
        if (Specification::GetPropertyName(Rml::PropertyId(int(Rml::PropertyId::MaxNumIds) - 1)) != "invalid")
            throw std::runtime_error("No custom property identifiers remain.");
        const auto id = register_property_parser_chain(key, str(value), reinterpret_cast<const StyleParserDescriptor*>(parsers),
            count, inherited, layout, Rml::RelativeTarget(relative));
        registered_global_properties.Insert(Rml::PropertyId(id));
        return id;
    }
    Rml::PropertyDefinition& global_property_for_edit(int32_t id) {
        const auto* definition = property_definition(id);
        if (!definition || id < int(Rml::PropertyId::FirstCustomId) ||
            !registered_global_properties.Contains(Rml::PropertyId(id)))
            throw std::invalid_argument("Expected a custom style property registered through this session.");

        // Registration returns a mutable definition owned by this session's native registry.
        return *const_cast<Rml::PropertyDefinition*>(definition);
    }
    void add_style_property_parser(int32_t id, rust::Str parser, rust::Str parameters) {
        append_style_parser(global_property_for_edit(id), str(parser), str(parameters));
    }
    void set_style_property_relative_target(int32_t id, int32_t relative) {
        if (relative < 0 || relative > int(Rml::RelativeTarget::LineHeight))
            throw std::invalid_argument("Invalid relative target.");
        global_property_for_edit(id).SetRelativeTarget(Rml::RelativeTarget(relative));
    }
    int64_t register_style_shorthand(rust::Str name, rust::Str properties, int32_t type) {
        const auto key = str(name);
        if (key == "invalid" || Specification::GetPropertyId(key) != Rml::PropertyId::Invalid ||
            Specification::GetShorthandId(key) != Rml::ShorthandId::Invalid)
            throw std::invalid_argument("Style shorthand name is already registered: " + key);
        if (Specification::GetShorthandName(Rml::ShorthandId(int(Rml::ShorthandId::MaxNumIds) - 1)) != "invalid")
            throw std::runtime_error("No custom shorthand identifiers remain.");
        validate_shorthand(Specification::GetPropertySpecification(), properties, type);
        const auto id = Specification::RegisterShorthand(key, str(properties), Rml::ShorthandType(type));
        if (id == Rml::ShorthandId::Invalid) throw std::runtime_error("RmlUi rejected the custom shorthand.");
        return int64_t(id);
    }
    static void validate_shorthand(const Rml::PropertySpecification& spec, rust::Str properties, int32_t type) {
        if (type < 0 || type > int(Rml::ShorthandType::Flex))
            throw std::invalid_argument("Invalid custom shorthand type.");
        Rml::StringList items;
        Rml::StringUtilities::ExpandString(items, str(properties));
        if (type == int(Rml::ShorthandType::Flex)) {
            validate_flex_shorthand(spec, items);
            return;
        }
        if (items.empty() || (type == int(Rml::ShorthandType::Box) && items.size() != 4))
            throw std::invalid_argument("Invalid custom shorthand member count.");
        const bool recursive = type == int(Rml::ShorthandType::RecursiveRepeat) ||
                               type == int(Rml::ShorthandType::RecursiveCommaSeparated);
        for (auto item : items) {
            if (!item.empty() && (item.back() == '?' || item.back() == '#')) item.pop_back();
            if (!spec.GetProperty(item) && !(recursive && spec.GetShorthand(item)))
                throw std::invalid_argument("Unknown or incompatible shorthand member: " + item);
        }
    }
    int64_t registered_properties(int group, int shorthand, PropertyIds& result) {
        switch (group) {
        case 0: return copy_ids(Specification::GetRegisteredProperties(), result);
        case 1: return copy_ids(Specification::GetRegisteredInheritedProperties(), result);
        case 2: return copy_ids(Specification::GetRegisteredPropertiesForcingLayout(), result);
        case 3: return has_shorthand(shorthand)
            ? copy_ids(Specification::GetShorthandUnderlyingProperties(Rml::ShorthandId(shorthand)), result) : 0;
        default: throw std::invalid_argument("Unknown property set.");
        }
    }
    int64_t describe_shorthand(int id, std::array<int32_t, 2>& metadata) {
        const auto* definition = shorthand_definition(id);
        if (!definition) return 0;
        metadata = {int(definition->type), int(definition->inherited)};
        return int64_t(definition->items.size());
    }
    void shorthand_item(int id, int index, std::array<uint8_t, 4>& result) {
        const auto* definition = shorthand_definition(id);
        if (!definition) throw std::invalid_argument("Unknown shorthand.");
        write_shorthand_item(definition->items.at(size_t(index)), result);
    }
    bool describe_property(int id, size_t destination, std::array<int32_t, 3>& metadata) {
        const auto* definition = property_definition(id);
        if (!definition) return false;
        metadata = {int(definition->IsInherited()), int(definition->IsLayoutForced()), int(definition->GetRelativeTarget())};
        send_property(cb.write_style_property, destination, Specification::GetPropertyName(definition->GetId()), *definition->GetDefaultValue());
        return true;
    }
    int64_t create_transform_property(size_t input, size_t count, size_t destination) {
        auto primitives = make_transform_primitives(reinterpret_cast<const TransformPrimitiveData*>(input), count);
        return parsed_properties.retain(Rml::Transform::MakeProperty(std::move(primitives)), cb.write_style_property, destination);
    }
    int64_t create_transition_property(int32_t mode, size_t input, size_t count, size_t destination) {
        return create_transition_property_impl(mode, input, count, destination, nullptr);
    }
    int64_t create_transition_property_with_tweens(int32_t mode, size_t input, size_t count, size_t callbacks,
        size_t callback_count, size_t destination) {
        return create_transition_property_impl(mode, input, count, destination, tween_addresses(callbacks, callback_count, count));
    }
    int64_t create_transition_property_impl(int32_t mode, size_t input, size_t count, size_t destination, const size_t* callbacks) {
        auto property = make_transition_property(static_cast<TransitionAuthoringMode>(mode),
            reinterpret_cast<const TransitionAuthoringEntry*>(input), count, callbacks);
        return parsed_properties.retain(std::move(property), cb.write_style_property, destination);
    }
    int64_t create_animation_property(size_t input, size_t count, size_t names, size_t names_size, size_t destination) {
        return create_animation_property_impl(input, count, names, names_size, destination, nullptr);
    }
    int64_t create_animation_property_with_tweens(size_t input, size_t count, size_t names, size_t names_size,
        size_t callbacks, size_t callback_count, size_t destination) {
        return create_animation_property_impl(input, count, names, names_size, destination, tween_addresses(callbacks, callback_count, count));
    }
    int64_t create_animation_property_impl(size_t input, size_t count, size_t names, size_t names_size, size_t destination,
        const size_t* callbacks) {
        auto property = make_animation_property(reinterpret_cast<const AnimationAuthoringEntry*>(input), count,
            reinterpret_cast<const char*>(names), names_size, callbacks);
        return parsed_properties.retain(std::move(property), cb.write_style_property, destination);
    }
    int64_t parse_property(int id, rust::Str text, size_t destination) {
        return parsed_properties.parse(id, text, cb.write_style_property, destination);
    }
    rust::String property_definition_value(int64_t handle, int32_t& converted) {
        const auto& property = parsed_properties.value(handle);
        Rml::String text;
        // RmlUi 6.3 writes keyword text even when GetValue reports false.
        converted = property.definition->GetValue(text, property);
        return text;
    }
    bool parsed_property_transform(int64_t handle, size_t destination, size_t writer) {
        const auto& property = parsed_properties.value(handle);
        if (property.unit != Rml::Unit::TRANSFORM) return false;
        const auto transform = property.Get<Rml::TransformPtr>();
        if (!transform) return false;
        send_transform(*transform, destination, writer);
        return true;
    }
    bool parsed_property_font_effects(int64_t handle, size_t destination, size_t writer) {
        const auto& property = parsed_properties.value(handle);
        if (property.unit != Rml::Unit::FONTEFFECT) return false;
        const auto effects = property.Get<Rml::FontEffectsPtr>();
        if (!effects) return false;
        if (!destination || !writer) throw std::invalid_argument("Font effect inspection requires a destination and writer.");
        using Write = int (*)(uintptr_t, const Effect*, size_t);
        const auto snapshot = describe_font_effects(effects->list);
        if (!reinterpret_cast<Write>(writer)(destination, snapshot.data(), snapshot.size()))
            throw std::runtime_error("Could not return font effect summaries.");
        return true;
    }
    void release_property(int64_t handle) { parsed_properties.release(handle); }
    void set_parsed_property(int64_t id, int64_t handle) { parsed_properties.apply(node(id), handle); }
    int64_t instance_element_decorators(int64_t id, int64_t declaration) {
        return sharp::instance_element_decorators(node(id), parsed_properties.value(declaration));
    }
    void remove_property_by_id(int64_t id, int property) {
        auto& el = node(id);
        if (property_definition(property)) el.RemoveProperty(Rml::PropertyId(property));
    }
    void style_property_by_id(int64_t id, int property, bool local, size_t destination) {
        auto& el = node(id);
        if (!property_definition(property)) return;
        const auto key = Rml::PropertyId(property);
        const auto* value = local ? el.GetLocalProperty(key) : el.GetProperty(key);
        if (value) send_property(cb.write_style_property, destination, Specification::GetPropertyName(key), *value);
    }
    int64_t retain_element_style_property(int64_t id, int property, bool local, size_t destination) {
        auto& element = node(id);
        const auto* definition = property_definition(property);
        if (!definition) return 0;
        const auto key = definition->GetId();
        const auto* value = local ? element.GetLocalProperty(key) : element.GetProperty(key);
        return parsed_properties.retain_concrete(value, *definition, cb.write_style_property, destination);
    }
    bool animate_parsed_property(int64_t id, int64_t target, int64_t start, float seconds, int incoming, int outgoing,
                                 size_t callback, int iterations, bool alternate, float delay, bool key) {
        return parsed_properties.animate(node(id), target, start, seconds, incoming, outgoing, callback, iterations, alternate, delay, key);
    }
    void inspect_element_style(int64_t id, int kind, int key, rust::Str name, size_t destination) {
        auto& element = node(id);
        const Rml::Property* property;
        Rml::String canonical_name;
        switch (kind) {
        case 0:
        case 1:
            if (!property_definition(key)) return;
            canonical_name = Specification::GetPropertyName(Rml::PropertyId(key));
            property = kind == 0 ? specified_property(element, Rml::PropertyId(key))
                                 : resolved_local_property(element, Rml::PropertyId(key));
            break;
        case 2:
            canonical_name = str(name);
            property = specified_custom_property(element, canonical_name);
            break;
        case 3:
            if (!has_shorthand(key)) return;
            canonical_name = Specification::GetShorthandName(Rml::ShorthandId(key));
            property = specified_shorthand(element, Rml::ShorthandId(key));
            break;
        default: throw std::invalid_argument("Invalid element style lookup.");
        }
        if (property) send_property(cb.write_style_property, destination, canonical_name, *property);
    }
    void inspect_resolved_keyframe_property(int64_t id, rust::Str name, int32_t index, int32_t key, size_t destination) {
        auto& element = node(id);
        if (index < 0 || !property_definition(key)) return;
        const auto property_id = Rml::PropertyId(key);
        Rml::Property property;
        if (resolve_keyframe_property(element, str(name), size_t(index), property_id, property))
            send_property(cb.write_style_property, destination, Specification::GetPropertyName(property_id), property);
    }
    void copy_element_inline_styles(int64_t id, int64_t dictionary) {
        property_dictionaries.global_at(dictionary) = inline_style_dictionary(node(id));
    }
    bool element_style_is_dirty(int64_t id) { return any_style_properties_dirty(node(id)); }
    void resolve_element_relative_length(int64_t id, float number, int unit, int target, float& result) {
        if (!std::isfinite(number) || unit <= 0 || (unit & ~int(Rml::Unit::NUMBER_LENGTH_PERCENT)) != 0 ||
            (unit & (unit - 1)) != 0 || target < 0 || target > int(Rml::RelativeTarget::LineHeight))
            throw std::invalid_argument("Invalid relative style value or target.");
        auto& element = node(id);
        if (target == int(Rml::RelativeTarget::ContainingBlockWidth) ||
            target == int(Rml::RelativeTarget::ContainingBlockHeight))
            check_offset_chain(element);
        result = resolve_relative_length(element, Rml::NumericValue(number, Rml::Unit(unit)),
            Rml::RelativeTarget(target));
    }
    void resolve_property_relative_length(int64_t id, int property, float number, int unit, float& result) {
        const auto* definition = property_definition(property);
        if (!definition) throw std::invalid_argument("Unknown style property ID.");
        resolve_element_relative_length(id, number, unit, int(definition->GetRelativeTarget()), result);
    }
    void style_property(int64_t id, rust::Str name, bool local, size_t destination) {
        auto& el = node(id);
        const auto key = str(name);
        const auto* property = local ? el.GetLocalProperty(key) : el.GetProperty(key);
        if (property) send_property(cb.write_style_property, destination, key, *property);
    }
    void computed_style_properties(int64_t id, size_t destination) {
        send_computed_style(node(id), cb.write_style_property, destination);
    }
    int64_t computed_style_motion(int64_t id, size_t destination, size_t animation, size_t transition, size_t transform) {
        return send_computed_motion(node(id), destination, animation, transition, transform);
    }
    void local_style_properties(int64_t id, size_t destination) {
        send_properties(cb.write_style_property, destination, node(id).GetLocalStyleProperties());
    }
    void iterate_local_properties(int64_t id, int64_t filter, size_t destination) {
        auto& el = node(id);
        for (auto it = el.IterateLocalProperties(filter ? &node(filter) : nullptr); !it.AtEnd(); ++it) {
            const auto& [name, property] = *it;
            send_property(cb.write_style_property, destination, name, property);
        }
    }
    bool parse_property_declaration(rust::Str name, rust::Str value, size_t destination) {
        Rml::PropertyDictionary properties;
        if (!Rml::StyleSheetSpecification::ParsePropertyDeclaration(properties, str(name), str(value))) return false;
        send_dictionary(cb.write_style_property, destination, properties);
        return true;
    }
    bool parse_property_declaration_id(int id, bool shorthand, rust::Str value, size_t destination) {
        Rml::PropertyDictionary properties;
        if (!parse_declaration_by_id(Specification::GetPropertySpecification(), properties, id, shorthand, str(value))) return false;
        send_dictionary(cb.write_style_property, destination, properties);
        return true;
    }
    int64_t property_dictionary_create() { return property_dictionaries.create(); }
    int64_t local_property_dictionary_create(int32_t kind, rust::Str name) {
        const auto* specification = effect_specification(kind, str(name));
        if (!specification) throw std::invalid_argument("Unknown local property specification.");
        return property_dictionaries.create(specification);
    }
    void property_dictionary_release(int64_t id) { property_dictionaries.release(id); }
    int64_t property_dictionary_count(int64_t id) { return property_dictionaries.count(id); }
    bool property_dictionary_empty(int64_t id) { return property_dictionaries.empty(id); }
    int64_t property_dictionary_prepare_parse(int64_t id, rust::Str name, rust::Str value) {
        return property_dictionaries.prepare_parse(id, str(name), str(value));
    }
    int64_t property_dictionary_prepare_parse_id(int64_t id, int32_t key, bool shorthand, rust::Str value) {
        return property_dictionaries.prepare_parse_id(id, key, shorthand, str(value));
    }
    void property_dictionary_set_defaults(int64_t id) { property_dictionaries.set_defaults(id); }
    void property_dictionary_replace(int64_t target, int64_t source) { property_dictionaries.replace(target, source); }
    void property_dictionary_set(int64_t id, int64_t property) { property_dictionaries.set(id, parsed_properties.value(property)); }
    int64_t property_dictionary_retain_property(int64_t id, int property, size_t destination) {
        const auto* definition = property_definition(property);
        if (!definition) return 0;
        const auto* value = property_dictionaries.global_at(id).GetProperty(Rml::PropertyId(property));
        return parsed_properties.retain_concrete(value, *definition, cb.write_style_property, destination);
    }
    void element_apply_property_dictionary(int64_t id, int64_t dictionary) {
        apply_inline_style_dictionary(node(id), property_dictionaries.global_at(dictionary));
    }
    void element_replace_inline_style_dictionary(int64_t id, int64_t dictionary) {
        replace_inline_style_dictionary(node(id), property_dictionaries.global_at(dictionary));
    }

    void property_dictionary_read(int64_t id, rust::Str name, size_t destination) {
        property_dictionaries.read(id, str(name), cb.write_style_property, destination);
    }
    bool property_dictionary_remove(int64_t id, rust::Str name) { return property_dictionaries.remove(id, str(name)); }
    bool property_dictionary_copy(int64_t target, int64_t source, rust::Str name) {
        return property_dictionaries.copy(target, source, str(name));
    }
    void local_property_dictionary_read_id(int64_t dictionary, int id, bool shorthand, size_t destination) {
        property_dictionaries.read_local_id(dictionary, id, shorthand, cb.write_style_property, destination);
    }
    bool local_property_dictionary_remove_id(int64_t dictionary, int id, bool shorthand) {
        return property_dictionaries.remove_local_id(dictionary, id, shorthand);
    }
    bool local_property_dictionary_copy_id(int64_t target, int64_t source, int id, bool shorthand) {
        return property_dictionaries.copy_local_id(target, source, id, shorthand);
    }
    void property_dictionary_snapshot(int64_t id, size_t destination) {
        send_dictionary(cb.write_style_property, destination, property_dictionaries.global_at(id));
    }
    void local_property_dictionary_snapshot(int64_t id, size_t properties, size_t custom, size_t shorthands,
                                            PropertyIds& ids, std::array<uint8_t, 255>& shorthand_ids) {
        const auto& dictionary = property_dictionaries.local_at(id);
        send_effect_properties(cb.write_style_property, properties, dictionary, ids);
        for (const auto& [name, property] : dictionary.GetCustomProperties())
            send_property(cb.write_style_property, custom, name, property);
        size_t index = 0;
        for (const auto& [key, property] : dictionary.GetVarShorthands()) {
            shorthand_ids.at(index++) = uint8_t(key);
            send_property(cb.write_style_property, shorthands, "", property);
        }
    }
    rust::String property_dictionary_format(int64_t id, bool include_names, uint8_t delimiter) {
        if (delimiter == 0 || delimiter > 127) throw std::invalid_argument("Expected a non-NUL ASCII property delimiter.");
        return property_dictionaries.format(id, include_names, char(delimiter));
    }
    void property_dictionary_import(int64_t target, int64_t source, int32_t specificity) {
        property_dictionaries.import(target, source, specificity);
    }
    void property_dictionary_merge(int64_t target, int64_t source, int32_t offset) {
        property_dictionaries.merge(target, source, offset);
    }
    void property_dictionary_clear(int64_t id) { property_dictionaries.clear_entries(id); }
    void property_dictionary_source(int64_t id, rust::Str path, int32_t line, rust::Str rule) {
        property_dictionaries.set_source(id, Rml::MakeShared<Rml::PropertySource>(str(path), line, str(rule)));
    }
    rust::String dispatcher_summary(int64_t id) { return node(id).GetEventDispatcherSummary(); }
    void set_element_id(int64_t id, rust::Str value) { node(id).SetId(str(value)); }
    int64_t first_child(int64_t id) { return remember(node(id).GetFirstChild()); }
    int64_t last_child(int64_t id) { return remember(node(id).GetLastChild()); }
    bool has_child_nodes(int64_t id) { return node(id).HasChildNodes(); }
    bool element_has_context(int64_t id) { return node(id).GetContext() != nullptr; }
    bool element_has_document(int64_t id) { return node(id).GetOwnerDocument() != nullptr; }

    static void check_offset_chain(Rml::Element& el) {
        for (auto* current = &el; current; current = checked_offset_parent(*current)) {}
    }

    int64_t box_count(int64_t id) { return node(id).GetNumBoxes(); }
    void element_box(int64_t id, int index, BoxData& output, std::array<float, 2>& offset) {
        Rml::Vector2f position;
        // Native code subtracts one from the index. Normalize before INT_MIN can underflow.
        output = box_data(node(id).GetBox(std::max(0, index), position));
        offset = {position.x, position.y};
    }
    void element_render_box(int64_t id, int area, int index, std::array<float, 12>& output) {
        auto& el = node(id);
        check_offset_chain(el);
        const auto fill = box_area(area);
        if (fill == Rml::BoxArea::Margin)
            throw std::invalid_argument("A render box cannot use the margin as its fill area.");
        output = render_box_data(el.GetRenderBox(fill, std::max(0, index)));
    }
    void set_element_box(int64_t id, const BoxData& data, bool append, float x, float y) {
        auto& el = node(id);
        const auto box = make_box(data);
        if (append) el.AddBox(box, {x, y});
        else el.SetBox(box);
    }
    int64_t clip_area(int64_t id) { return int64_t(node(id).GetClipArea()); }
    void set_clip_area(int64_t id, int area) { node(id).SetClipArea(box_area(area)); }
    void set_overflow_rectangle(int64_t id, float width, float height, bool clamp) {
        node(id).SetScrollableOverflowRectangle({width, height}, clamp);
    }
    void set_element_offset(int64_t id, float x, float y, int64_t parent, bool fixed_position) {
        auto& el = node(id);
        auto* relative = parent ? &node(parent) : nullptr;
        if (relative && (relative == &el || !relative->Contains(&el)))
            throw std::invalid_argument("The offset parent must be an ancestor.");
        el.SetOffset({x, y}, relative, fixed_position);
    }
    void element_offset(int64_t id, int area, bool absolute, std::array<float, 2>& output) {
        auto& el = node(id);
        if (absolute) check_offset_chain(el);
        const auto point = absolute ? el.GetAbsoluteOffset(box_area(area)) : el.GetRelativeOffset(box_area(area));
        output = {point.x, point.y};
    }
    void font_face_handle(int64_t id, size_t& output) { output = node(id).GetFontFaceHandle(); }
    bool element_font_metrics(int64_t id, Metrics* output) {
        *output = {};
        const auto face = node(id).GetFontFaceHandle();
        if (!face) return false;
        *output = copy_font_metrics(Rml::GetFontEngineInterface()->GetFontMetrics(face));
        return true;
    }
    void element_measure_text(int64_t id, rust::Str text, uint32_t previous, int32_t& width) {
        width = Rml::ElementUtilities::GetStringWidth(&node(id), Rml::StringView(text.data(), text.data() + text.size()), Rml::Character(previous));
    }
    bool element_window_bounds(int64_t id, int area, std::array<float, 4>& output) {
        auto& el = node(id);
        check_offset_chain(el);
        Rml::Rectanglef rect;
        const auto bounds_area = area == -1 ? Rml::BoxArea::Auto : box_area(area);
        output = {};
        if (!Rml::ElementUtilities::GetBoundingBox(rect, &el, bounds_area)) return false;
        const std::array<float, 4> bounds{rect.Left(), rect.Top(), rect.Width(), rect.Height()};
        if (!std::all_of(bounds.begin(), bounds.end(), [](float value) { return std::isfinite(value); })) return false;
        output = bounds;
        return true;
    }
    bool element_scissor_region(int64_t id, bool force_clip_self, std::array<int32_t, 4>& output) {
        auto& el = node(id);
        check_offset_chain(el);
        Rml::Rectanglei rect;
        output = {};
        if (!Rml::ElementUtilities::GetClippingRegion(&el, rect, nullptr, force_clip_self)) return false;
        output = {rect.Left(), rect.Top(), rect.Width(), rect.Height()};
        return true;
    }
    void format_element_layout(int64_t id, float width, float height) {
        auto& el = node(id);
        check_offset_chain(el);
        Rml::ElementUtilities::FormatElement(&el, layout_dimensions(width, height));
    }
    void build_element_box(int64_t id, float width, float height, bool inline_element, BoxData& output) {
        Rml::Box box;
        Rml::ElementUtilities::BuildBox(box, layout_dimensions(width, height), &node(id), inline_element);
        output = box_data(box);
    }
    bool position_element_in_parent(int64_t id, float x, float y, int32_t anchor) {
        auto& el = node(id);
        check_offset_chain(el);
        if (!std::isfinite(x) || !std::isfinite(y) || anchor < 0 || anchor > 15)
            throw std::invalid_argument("Invalid layout offset or anchor.");
        return Rml::ElementUtilities::PositionElement(&el, {x, y}, Rml::ElementUtilities::PositionAnchor(anchor));
    }
    void element_layout(int64_t id, std::array<float, 15>& output) {
        auto& el = node(id);
        checked_offset_parent(el);
        const auto block = el.GetContainingBlock();
        output = {el.GetClientLeft(), el.GetClientTop(), el.GetClientWidth(), el.GetClientHeight(),
                  el.GetOffsetLeft(), el.GetOffsetTop(), el.GetOffsetWidth(), el.GetOffsetHeight(),
                  el.GetScrollWidth(), el.GetScrollHeight(), block.x, block.y, el.GetBaseline(), el.GetZIndex(), el.GetLineHeight()};
    }
    bool intrinsic_dimensions(int64_t id, std::array<float, 2>& out, float& ratio) {
        Rml::Vector2f dimensions(0.f);
        ratio = 0;
        const bool available = node(id).GetIntrinsicDimensions(dimensions, ratio);
        out = {dimensions.x, dimensions.y};
        return available;
    }
    int64_t run_extension_element_operation(int64_t id, size_t operation) {
        using Operation = int (*)(Rml::Element*) noexcept;
        if (!operation) throw std::invalid_argument("The extension element operation is unavailable.");
        const int result = reinterpret_cast<Operation>(operation)(&node(id));
        if (result < 0) throw std::runtime_error("The native extension element operation failed.");
        return result;
    }
    bool project_point(int64_t id, std::array<float, 2>& point) {
        Rml::Vector2f pos(point[0], point[1]);
        if (!node(id).Project(pos)) return false;
        point = {pos.x, pos.y};
        return true;
    }
    bool matches(int64_t id, rust::Str selector) { return node(id).Matches(str(selector)); }
    bool pseudo(int64_t id, rust::Str name) { return node(id).IsPseudoClassSet(str(name)); }
    void set_pseudo(int64_t id, rust::Str name, bool value) { node(id).SetPseudoClass(str(name), value); }
    void scroll(int64_t id, float& left, float& top) { auto& el = node(id); left = el.GetScrollLeft(); top = el.GetScrollTop(); }
    void set_scroll(int64_t id, float left, float top) { auto& el = node(id); el.SetScrollLeft(left); el.SetScrollTop(top); }
    static Rml::ElementScroll::Orientation scroll_axis(int axis) {
        if (axis != 0 && axis != 1) throw std::invalid_argument("Invalid scrollbar orientation.");
        return Rml::ElementScroll::Orientation(axis);
    }
    bool scrollbar_snapshot(int64_t id, int axis, bool include_bounds, std::array<float, 4>& bounds, float& size) {
        const auto orientation = scroll_axis(axis);
        auto& scroll = *node(id).GetElementScroll();
        size = scroll.GetScrollbarSize(orientation);
        bounds = {};
        auto* bar = scroll.GetScrollbar(orientation);
        if (!bar || !include_bounds) return bar != nullptr;
        // WidgetScroll retains this non-DOM child. Never give it a detachable element handle.
        check_offset_chain(*bar);
        bounds = {bar->GetAbsoluteLeft(), bar->GetAbsoluteTop(), bar->GetOffsetWidth(), bar->GetOffsetHeight()};
        return true;
    }
    void scrollbar_action(int64_t id, int action, int axis, float width) {
        const auto orientation = scroll_axis(axis);
        auto& el = node(id);
        auto& scroll = *el.GetElementScroll();
        switch (action) {
        case 0:
            if (!std::isfinite(width) || width < 0) throw std::invalid_argument("Invalid scrollbar reference width.");
            scroll.EnableScrollbar(orientation, width);
            break;
        case 1: scroll.DisableScrollbar(orientation); break;
        case 2: scroll.UpdateScrollbar(orientation); break;
        case 3: scroll.FormatScrollbars(); break;
        case 4: scroll.UpdateProperties(); break;
        case 5: scroll.Update(); break;
        default: throw std::invalid_argument("Invalid scrollbar action.");
        }
    }
    void set_scroll_left(int64_t id, float value) {
        if (!std::isfinite(value)) throw std::invalid_argument("Scroll offset must be finite.");
        node(id).SetScrollLeft(value);
    }
    void set_scroll_top(int64_t id, float value) {
        if (!std::isfinite(value)) throw std::invalid_argument("Scroll offset must be finite.");
        node(id).SetScrollTop(value);
    }
    void resize(rust::Str name, int width, int height) { context(name).SetDimensions({width, height}); }
    void scale(rust::Str name, float ratio) { context(name).SetDensityIndependentPixelRatio(ratio); }
    void update(rust::Str name) {
        if (!context(name).Update())
            throw std::runtime_error("Context update failed.");
        collect();
    }
    void render(rust::Str name) {
        struct FrameTargets {
            const Engine& owner;
            std::unordered_set<int64_t> rendered;
            const RenderElementTargets hooks{this,
                [](void* state, Rml::Element* element) noexcept {
                    auto& frame = *static_cast<FrameTargets*>(state);
                    if (const auto id = frame.owner.existing_element_handle(element)) {
                        try { frame.rendered.insert(id); }
                        catch (...) {} // An unrecorded element is ineligible for custom drawing.
                    }
                },
                [](void* state, int64_t id) noexcept -> Rml::Element* {
                    const auto& frame = *static_cast<FrameTargets*>(state);
                    if (!frame.rendered.count(id)) return nullptr;
                    const auto found = frame.owner.nodes.find(id);
                    return found == frame.owner.nodes.end() ? nullptr : found->second.get();
                }};
            const RenderElementTargets* previous = set_render_element_targets(&hooks);

            ~FrameTargets() { set_render_element_targets(previous); }
        } targets{*this, {}};
        if (!context(name).Render())
            throw std::runtime_error("Context render failed.");
    }
    bool mouse_move(rust::Str name, int x, int y, int modifiers) {
        return context(name).ProcessMouseMove(x, y, modifiers);
    }
    bool mouse_button(rust::Str name, int button, bool down, int modifiers) {
        auto& ctx = context(name);
        return down ? ctx.ProcessMouseButtonDown(button, modifiers) : ctx.ProcessMouseButtonUp(button, modifiers);
    }
    bool wheel(rust::Str name, float x, float y, int modifiers) {
        return context(name).ProcessMouseWheel({x, y}, modifiers);
    }
    bool mouse_leave(rust::Str name) { return context(name).ProcessMouseLeave(); }
    bool key(rust::Str name, int key, bool down, int modifiers) {
        auto& ctx = context(name);
        auto code = Rml::Input::KeyIdentifier(key);
        return down ? ctx.ProcessKeyDown(code, modifiers) : ctx.ProcessKeyUp(code, modifiers);
    }
    bool text_input(rust::Str name, rust::Str text) { return context(name).ProcessTextInput(str(text)); }
    bool text_input_character(rust::Str name, int32_t scalar) {
        return context(name).ProcessTextInput(static_cast<Rml::Character>(scalar));
    }
    bool text_input_ascii(rust::Str name, uint8_t ascii) {
        return context(name).ProcessTextInput(static_cast<char>(ascii));
    }

    int64_t load(rust::Str name, rust::Str source, rust::Str path, bool file) {
        auto& ctx = context(name);
        const auto location = str(path);
        if (file) require_resource_file_path(location);
        else require_resource_source_url(location);
        auto* doc = file ? ctx.LoadDocument(location) : ctx.LoadDocumentFromMemory(str(source), location);
        if (!doc)
            throw std::runtime_error("Could not load RML document: " + str(path));
        return remember(doc);
    }
    int64_t load_document_stream(rust::Str name, size_t handle, rust::Str source) {
        InputStream stream(files, handle, str(source));
        auto* doc = context(name).LoadDocument(&stream);
        if (!doc)
            throw std::runtime_error("Could not load RML document: " + str(source));
        return remember(doc);
    }
    bool parse_rml_xml(size_t handle, rust::Str source, rust::Str cdata_tags, rust::Str inner_xml_attributes,
                       size_t destination, size_t visitor) {
        return visit_rml_xml(files, handle, source, cdata_tags, inner_xml_attributes, destination, visitor);
    }
    bool parse_rml_document_header(size_t handle, rust::Str source, size_t destination, size_t visitor) {
        return visit_rml_document_header(files, handle, source, destination, visitor, native_head_handler);
    }
    void register_xml_cdata_tag(rust::Str tag) { register_persistent_xml_cdata_tag(tag); }
    bool get_xml_node_handler(rust::Str tag, size_t& managed_token) {
        return get_registered_xml_node_handler(tag, managed_token);
    }
    bool unregister_xml_node_handler(rust::Str tag, size_t token) {
        return unregister_managed_xml_node_handler(tag, token);
    }
    void replace_xml_node_handler(rust::Str tag, size_t expected_token, size_t token, size_t visitor,
        size_t start_visitor, size_t element_start_visitor, bool include_context, rust::Str child_handler) {
        if (!expected_token) throw std::invalid_argument("An existing managed XML node handler token is required.");
        register_managed_xml_node_handler(tag, token, visitor, include_context, str(child_handler),
            start_visitor, element_start_visitor, expected_token);
    }
    void register_xml_node_handler(rust::Str tag, size_t token, size_t visitor) {
        register_managed_xml_node_handler(tag, token, visitor);
    }
    void register_xml_node_handler_with_context(rust::Str tag, size_t token, size_t visitor) {
        register_managed_xml_node_handler(tag, token, visitor, true);
    }
    void register_xml_node_handler_with_children(rust::Str tag, size_t token, size_t visitor,
                                                 bool include_context, rust::Str child_handler) {
        register_managed_xml_node_handler(tag, token, visitor, include_context, str(child_handler));
    }
    void register_xml_node_handler_with_child_selector(rust::Str tag, size_t token, size_t visitor,
        size_t start_visitor, bool include_context, rust::Str child_handler) {
        if (!start_visitor) throw std::invalid_argument("An XML start callback is required.");
        register_managed_xml_node_handler(tag, token, visitor, include_context, str(child_handler), start_visitor);
    }
    void register_xml_node_handler_with_element_selector(rust::Str tag, size_t token, size_t visitor,
        size_t start_visitor, bool include_context, rust::Str child_handler) {
        if (!start_visitor) throw std::invalid_argument("An XML start callback is required.");
        register_managed_xml_node_handler(tag, token, visitor, include_context, str(child_handler), 0, start_visitor);
    }
    int64_t load_stream(rust::Str name, rust::Slice<const uint8_t> data, rust::Str source) {
        const auto location = str(source);
        require_resource_source_url(location);
        Rml::StreamMemory stream(data.data(), data.size());
        stream.SetSourceURL(location);
        auto* doc = context(name).LoadDocument(&stream);
        if (!doc)
            throw std::runtime_error("Could not load RML stream: " + str(source));
        return remember(doc);
    }
    int64_t document_count(rust::Str name) { return context(name).GetNumDocuments(); }
    int64_t document_by_id(rust::Str name, rust::Str id) { return remember(context(name).GetDocument(str(id))); }
    int64_t document_at(rust::Str name, int index) { return remember(context(name).GetDocument(index)); }
    void unload_all(rust::Str name) { context(name).UnloadAllDocuments(); }
    rust::String documents_base_tag(rust::Str name) { return context(name).GetDocumentsBaseTag(); }
    void set_documents_base_tag(rust::Str name, rust::Str tag) { context(name).SetDocumentsBaseTag(str(tag)); }
    void register_document_root_tag(rust::Str tag) {
        if (shutting_down) throw std::runtime_error("The UI is shutting down.");
        sharp::register_document_root_tag(str(tag));
    }
    rust::String source_url(int64_t id) { return document(id).GetSourceURL(); }
    bool parse_resource_url(rust::Str source, size_t destination, size_t parts, size_t parameter) {
        return transfer_resource_url(source, destination, parts, parameter);
    }
    bool report_assertion(rust::Str message, rust::Str file_name, int32_t line_number) {
        // The assertion macros act on this response. Only report the failure here.
        return Rml::Assert(str(message).c_str(), str(file_name).c_str(), line_number);
    }
    void log_message(int32_t type, rust::Str message) {
        if (type < 0 || type >= Rml::Log::LT_MAX)
            throw std::invalid_argument("Invalid RmlUi log severity.");
        Rml::Log::Message(static_cast<Rml::Log::Type>(type), "%s", str(message).c_str());
    }
    void log_parse_error(rust::Str file_name, int32_t line_number, rust::Str message) {
        Rml::Log::ParseError(str(file_name), line_number, "%s", str(message).c_str());
    }
    bool is_modal(int64_t id) { return document(id).IsModal(); }
    void pull_to_front(int64_t id) { document(id).PullToFront(); }
    void push_to_back(int64_t id) { document(id).PushToBack(); }
    void update_document(int64_t id) { document(id).UpdateDocument(); }
    int64_t find_next_tab_element(int64_t id, int64_t current, bool forward, bool wrap) {
        auto& doc = document(id);
        auto& start = node(current);
        if (start.GetOwnerDocument() != &doc)
            throw std::runtime_error("The element belongs to another document.");
        return remember(doc.FindNextTabElement(&start, forward, wrap));
    }
    void register_document_script_loader(size_t loader) {
        set_document_script_loader(reinterpret_cast<DocumentScriptLoader>(loader));
    }
    void load_inline_script(int64_t id, rust::Str content, rust::Str path, int line) {
        const auto text = str(content);
        load_document_script(document(id), &text, str(path), line);
    }
    void load_external_script(int64_t id, rust::Str path) {
        load_document_script(document(id), nullptr, str(path), 0);
    }
    void process_document_header(int64_t id, rust::Str source, rust::Str title, size_t resources, size_t read) {
        sharp::process_document_header(document(id), str(source), str(title), resources, read);
    }
    void process_parsed_document_header(int64_t id, rust::Str source, rust::Str title, size_t resources, size_t read) {
        sharp::process_document_header(document(id), str(source), str(title), resources, read, false);
    }
    void show(int64_t id, int modal, int focus, int scroll) {
        document(id).Show(Rml::ModalFlag(modal), Rml::FocusFlag(focus), Rml::ScrollFlag(scroll));
    }
    void hide(int64_t id) { document(id).Hide(); }
    void close(int64_t id) {
        auto& doc = document(id);
        tree.release_document(doc);
        doc.Close();
    }
    rust::String title(int64_t id) { return document(id).GetTitle(); }
    void set_title(int64_t id, rust::Str title) { document(id).SetTitle(str(title)); }
    void reload_styles(int64_t id) { document(id).ReloadStyleSheet(); }

    int64_t query(int64_t id, rust::Str query, bool by_id) {
        auto& el = node(id);
        const auto selector = str(query);
        if (!by_id) return remember(el.QuerySelector(selector));
        auto* result = el.GetElementById(selector);
        // The synthetic root has no document owner and must use its context facade.
        if (selector == "#parent") {
            if (auto* ctx = el.GetContext(); ctx && result == ctx->GetRootElement()) return 0;
        }
        return remember(result);
    }
    int64_t exact_element_id(int64_t id, rust::Str value) {
        return remember(Rml::ElementUtilities::GetElementById(&node(id), str(value)));
    }
    void element_scale(int64_t id, float& scale) {
        scale = Rml::ElementUtilities::GetDensityIndependentPixelRatio(&node(id));
    }
    rust::Vec<int64_t> query_all(int64_t id, rust::Str selector, int mode, rust::Str stop_tag) {
        Rml::ElementList matches;
        switch (mode) {
        case 0: node(id).QuerySelectorAll(matches, str(selector)); break;
        case 1: Rml::ElementUtilities::GetElementsByTagName(matches, &node(id), str(selector), str(stop_tag)); break;
        case 2: node(id).GetElementsByClassName(matches, str(selector)); break;
        default: throw std::runtime_error("Invalid query mode.");
        }
        rust::Vec<int64_t> result;
        for (auto* item : matches)
            result.push_back(remember(item));
        return result;
    }
    int64_t append(int64_t id, rust::Str tag) {
        auto& parent = node(id);
        auto child = tree.owner(parent).CreateElement(str(tag));
        if (!child)
            throw std::runtime_error("Cannot create element: " + str(tag));
        return remember(parent.AppendChild(std::move(child)));
    }
    static bool is_plain_leaf(const Rml::Element& element) {
        return (typeid(element) == typeid(Rml::Element) || typeid(element) == typeid(Rml::ElementText)) &&
            element.GetNumChildren(true) == 0;
    }
    int64_t hold_new_document_element(Rml::ElementPtr element, Rml::ElementDocument& doc) {
        const bool fresh = is_plain_leaf(*element) && !element->GetOwnerDocument() && !element->GetDataModel();
        auto id = remember(element.get());
        tree.hold(id, std::move(element), doc, fresh);
        return id;
    }
    int64_t create_element(int64_t doc_id, rust::Str tag) {
        auto& doc = document(doc_id);
        auto element = doc.CreateElement(str(tag));
        if (!element) throw std::runtime_error("Cannot create element: " + str(tag));
        return hold_new_document_element(std::move(element), doc);
    }
    int64_t create_text_node(int64_t doc_id, rust::Str text) {
        auto& doc = document(doc_id);
        auto element = doc.CreateTextNode(str(text));
        if (!element) throw std::runtime_error("Cannot create text node.");
        return hold_new_document_element(std::move(element), doc);
    }
    int64_t clone_element(int64_t id) {
        auto& original = node(id);
        auto& doc = tree.owner(original);
        if (&original == &doc) throw std::runtime_error("Cloning a document is not supported.");
        auto* text = dynamic_cast<Rml::ElementText*>(&original);
        auto clone = text ? doc.CreateTextNode(text->GetText()) : original.Clone();
        if (!clone) throw std::runtime_error("Cannot clone element.");
        auto clone_id = remember(clone.get());
        tree.hold(clone_id, std::move(clone), doc);
        return clone_id;
    }
    int64_t import_element(int64_t destination_id, int64_t source_id) {
        auto destination_ref = document(destination_id).GetObserverPtr();
        auto& source = node(source_id);
        tree.owner(source);
        // Keep source elements out of the instancing phase, which can run host callbacks.
        auto nodes = snapshot_dom_import(source);
        auto copy = instance_dom_import(nodes);
        if (!destination_ref) throw std::runtime_error("The destination document no longer exists.");
        auto id = remember(copy.get());
        tree.hold(id, std::move(copy), static_cast<Rml::ElementDocument&>(*destination_ref.get()));
        return id;
    }
    static void validate_adoption_element(Rml::Element& element,
        const Rml::SmallUnorderedSet<Rml::String>& structural_bindings, std::vector<Rml::Element*>* effects) {
        if (typeid(element) != typeid(Rml::Element) && typeid(element) != typeid(Rml::ElementText) &&
            !dynamic_cast<ManagedElement*>(&element))
            throw std::invalid_argument("Adoption supports plain elements, text, and managed custom elements.");
        if (element.GetNumChildren(true) != element.GetNumChildren(false))
            throw std::invalid_argument("Adoption does not support non-DOM children.");
        if (element.GetDataModel())
            throw std::invalid_argument("Adoption requires elements without a data model attachment.");
        if (effects) {
            const auto& computed = element.GetComputedValues();
            if (computed.has_decorator() || computed.has_mask_image() || computed.has_filter() || computed.has_backdrop_filter())
                effects->push_back(&element);
        }
        for (const auto& entry : element.GetAttributes())
            if (entry.first == "data-model" || structural_bindings.count(entry.first))
                throw std::invalid_argument("Adoption does not support model declarations or structural bindings.");
    }

    Rml::ElementDocument& validate_adoption(int64_t destination_id, int64_t source_id, rust::Vec<int64_t>* handles,
        std::unordered_set<Rml::Element*>* moving = nullptr, std::vector<Rml::Element*>* effects = nullptr) {
        auto& destination = document(destination_id);
        auto& source = node(source_id);
        auto& origin = tree.require_detached_root(source_id, source);
        auto* from = origin.GetContext();
        auto* to = destination.GetContext();
        if (!from || !to || origin.GetParentNode() != from->GetRootElement() ||
            destination.GetParentNode() != to->GetRootElement())
            throw std::invalid_argument("Adoption requires live top-level documents.");
        if (&destination == &origin) return destination;
        if (from != to) {
            if (&from->GetRenderManager() != &to->GetRenderManager())
                throw std::invalid_argument("Adoption across contexts requires the same render manager.");
            if (from->GetDimensions() != to->GetDimensions() ||
                from->GetDensityIndependentPixelRatio() != to->GetDensityIndependentPixelRatio())
                throw std::invalid_argument("Adoption across contexts requires equal dimensions and density ratios.");
        }
        // A detached element can still be known to a source model after removal. Only direct leaf
        // creation records freshness, and taking that leaf for insertion consumes the record.
        if (!from->GetDataModels().empty() &&
            !(from != to && tree.is_fresh_plain_leaf(source_id) && is_plain_leaf(source)))
            throw std::invalid_argument("Adoption requires a source context without data models.");

        const auto& structural_bindings = Rml::Factory::GetStructuralDataViewAttributeNames();
        std::vector<Rml::Element*> pending{&source};
        while (!pending.empty()) {
            auto* element = pending.back();
            pending.pop_back();
            validate_adoption_element(*element, structural_bindings, effects);
            if (handles) {
                if (const auto id = existing_element_handle(element); id != 0) handles->push_back(id);
            }
            if (moving && from != to) moving->insert(element);
            for (int i = 0; i < element->GetNumChildren(); ++i)
                pending.push_back(element->GetChild(i));
        }
        return destination;
    }
    rust::Vec<int64_t> adoption_handles(int64_t destination_id, int64_t source_id) {
        rust::Vec<int64_t> handles;
        validate_adoption(destination_id, source_id, &handles);
        return handles;
    }
    void adopt_element(int64_t destination_id, int64_t source_id) {
        std::unordered_set<Rml::Element*> moving;
        std::vector<Rml::Element*> effects;
        auto& destination = validate_adoption(destination_id, source_id, nullptr, &moving, &effects);
        std::vector<std::pair<Listener*, Rml::ObserverPtr<Rml::Element>>> endpoint_listeners;
        if (!moving.empty()) {
            auto* root = destination.GetContext()->GetRootElement();
            for (const auto& entry : listeners) {
                const auto& listener = entry.second;
                if (listener->has_endpoint_root() && moving.count(listener->element))
                    endpoint_listeners.emplace_back(listener.get(), root->GetObserverPtr());
            }
        }
        // The root observers are acquired before transferring the document observer. Publishing
        // them uses the exported move assignment and requires no allocations or callbacks.
        tree.adopt(source_id, destination);
        for (auto& [listener, observer] : endpoint_listeners)
            listener->rebind_endpoint_root(std::move(observer));
        // This only marks property bits. RmlUi releases and instances effects on its next
        // update of the attached subtree, using the destination stylesheet and declaration paths.
        for (auto* element : effects)
            dirty_adopted_effects(*element);
    }
    // Hit testing can reach non-DOM widgets, including a scrollbar's track, arrows and corner.
    // Their owners keep raw pointers even when a widget is temporarily hidden.
    void require_editable_subtree(Rml::Element& element) {
        for (auto* child = &element; child; child = child->GetParentNode()) {
            auto* parent = child->GetParentNode();
            if (!parent) break;
            auto* scroll = parent->GetElementScroll();
            if (child != scroll->GetScrollbar(Rml::ElementScroll::VERTICAL) &&
                child != scroll->GetScrollbar(Rml::ElementScroll::HORIZONTAL) &&
                child->GetTagName() != "scrollbarcorner") continue;
            for (int i = parent->GetNumChildren(); i < parent->GetNumChildren(true); ++i) {
                if (parent->GetChild(i) == child && !authored_non_dom.count(remember(child)))
                    throw std::runtime_error("Cannot edit the structure of a native-owned widget.");
            }
        }
    }
    int64_t append_child(int64_t parent_id, int64_t child_id, bool dom) {
        auto& parent = node(parent_id);
        require_editable_subtree(parent);
        auto& child = node(child_id);
        auto owned = tree.take(child_id, child, parent);
        auto* result = parent.AppendChild(std::move(owned), dom);
        if (result && !dom) authored_non_dom.insert(child_id);
        return remember(result);
    }
    int64_t insert_before(int64_t parent_id, int64_t child_id, int64_t adjacent_id) {
        auto& parent = node(parent_id);
        auto& child = node(child_id);
        auto* adjacent = adjacent_id ? &node(adjacent_id) : nullptr;
        if (adjacent && adjacent->GetParentNode() != &parent)
            throw std::runtime_error("The adjacent element is not a child of this parent.");
        require_editable_subtree(adjacent ? *adjacent : parent);
        auto owned = tree.take(child_id, child, parent);
        return remember(parent.InsertBefore(std::move(owned), adjacent));
    }
    int64_t replace_child(int64_t parent_id, int64_t inserted_id, int64_t replaced_id) {
        auto& parent = node(parent_id);
        auto& inserted = node(inserted_id);
        auto& replaced = node(replaced_id);
        if (replaced.GetParentNode() != &parent)
            throw std::runtime_error("The replaced element is not a child of this parent.");
        require_editable_subtree(replaced);
        auto& doc = tree.owner(parent);
        auto owned = tree.take(inserted_id, inserted, parent);
        auto removed = parent.ReplaceChild(std::move(owned), &replaced);
        if (!removed) throw std::runtime_error("Could not replace the child.");
        authored_non_dom.erase(replaced_id);
        auto id = remember(removed.get());
        tree.hold(id, std::move(removed), doc);
        return id;
    }
    int64_t remove_child(int64_t parent_id, int64_t child_id) {
        auto& parent = node(parent_id);
        auto& child = node(child_id);
        if (child.GetParentNode() != &parent)
            throw std::runtime_error("The element is not a child of this parent.");
        require_editable_subtree(child);
        auto& doc = tree.owner(parent);
        auto removed = parent.RemoveChild(&child);
        if (!removed) throw std::runtime_error("Could not remove the child.");
        authored_non_dom.erase(child_id);
        auto id = remember(removed.get());
        tree.hold(id, std::move(removed), doc);
        return id;
    }
    bool element_is_alive(int64_t id) const {
        const auto observer = nodes.find(id);
        return observer != nodes.end() && observer->second.get() != nullptr;
    }

    bool is_detached(int64_t id) { return tree.detached(node(id)); }
    void release_detached(int64_t id) { tree.release(id, node(id)); collect(); }
    rust::String get_text(int64_t id) {
        Rml::String text;
        append_text(node(id), text);
        return text;
    }
    bool is_text_node(int64_t id) { return dynamic_cast<Rml::ElementText*>(&node(id)) != nullptr; }
    rust::String get_text_node_text(int64_t id) { return require_text_node(node(id)).GetText(); }
    bool generate_text_line(int64_t id, int32_t offset, float maximum_width, float right_spacing,
                            uint8_t flags, size_t destination, size_t visitor) {
        return sharp::generate_text_line(require_text_node(node(id)), offset, maximum_width, right_spacing,
            flags, destination, visitor);
    }
    void clear_text_lines(int64_t id) { require_text_node(node(id)).ClearLines(); }
    void add_text_line(int64_t id, rust::Str text, float x, float y) {
        // RmlUi adds translation to this offset and builds a signed integer clipping rectangle.
        constexpr float maximum_offset = 16'777'216.f;
        if (!(std::abs(x) <= maximum_offset && std::abs(y) <= maximum_offset))
            throw std::invalid_argument("Text line coordinates must be within 16777216 pixels of the origin.");
        require_text_node(node(id)).AddLine({x, y}, str(text));
    }
    void suppress_text_auto_layout(int64_t id) { require_text_node(node(id)).SuppressAutoLayout(); }
    void snapshot_text_lines(int64_t id, size_t destination, size_t visitor) {
        visit_text_lines(require_text_node(node(id)), destination, visitor);
    }
    rust::String tag(int64_t id) { return node(id).GetTagName(); }
    rust::String element_id(int64_t id) { return node(id).GetId(); }
    rust::String markup(int64_t id) { return node(id).GetInnerRML(); }
    void set_markup(int64_t id, rust::Str value) {
        auto& el = node(id);
        require_editable_subtree(el);
        el.SetInnerRML(str(value));
    }
    void set_text(int64_t id, rust::Str text) {
        auto& el = node(id);
        require_editable_subtree(el);
        if (auto* text_node = dynamic_cast<Rml::ElementText*>(&el)) {
            text_node->SetText(str(text));
            return;
        }
        auto& doc = tree.owner(el);
        // Plain text replacement edits the DOM rather than the custom markup store.
        if (dynamic_cast<ManagedElement*>(&el)) el.Rml::Element::SetInnerRML("");
        else el.SetInnerRML("");
        if (!text.empty())
            el.AppendChild(doc.CreateTextNode(str(text)));
    }
    rust::String value(int64_t id) { return control(id).GetValue(); }
    void set_value(int64_t id, rust::Str value) { control(id).SetValue(str(value)); }
    bool has_class(int64_t id, rust::Str name) { return node(id).IsClassSet(str(name)); }
    void set_class(int64_t id, rust::Str name, bool enabled) { node(id).SetClass(str(name), enabled); }
    int64_t snapshot_pseudo_classes(int64_t id) {
        pseudo_classes = node(id).GetActivePseudoClasses();
        return int64_t(pseudo_classes.size());
    }
    rust::String pseudo_class_at(int index) { return pseudo_classes.at(index); }
    bool animate_property(int64_t id, rust::Str property, rust::Str target, float seconds, int incoming, int outgoing, size_t callback,
                          int iterations, bool alternate, float delay, rust::Str start, bool has_start, bool key) {
        return sharp::animate_property(node(id), property, target, seconds, incoming, outgoing, callback, iterations, alternate, delay, start, has_start, key);
    }
    rust::String format_unit(int unit, rust::Str fallback) {
        return Rml::ToString(Rml::Unit(unit), str(fallback));
    }
    rust::String format_numeric_value(float number, int unit) {
        return Rml::Property(number, Rml::Unit(unit)).ToString();
    }
    rust::String format_variant(size_t transfer) {
        Rml::Variant input;
        if (!cb.read_variant(transfer, &input, VariantData::assign))
            throw std::runtime_error("Could not read the managed variant.");
        Rml::String text;
        if (!input.GetInto(text))
            throw std::runtime_error("Could not format the variant as text.");
        return text;
    }
    bool parse_variant(rust::Str text, int kind, size_t transfer) {
        Rml::Variant result;
        if (!parse_variant_text(str(text), kind, result)) return false;
        const auto data = VariantData::from(result, nullptr);
        if (!cb.write_values(transfer, &data, 1))
            throw std::runtime_error("Could not return the parsed variant.");
        return true;
    }
    void typed_attribute(int64_t id, rust::Str name, size_t transfer, bool write) {
        auto& element = node(id);
        Rml::Variant input;
        if (!cb.read_variant(transfer, &input, VariantData::assign))
            throw std::runtime_error("Could not read the managed attribute value.");
        if (write) {
            const auto key = str(name);
            if (inline_event_instancer) detach_before_typed_inline_attribute(element, key, input);
            element.SetAttribute(key, input);
            return;
        }
        const auto result = read_attribute(element, str(name), input);
        const auto data = VariantData::from(result, nullptr);
        if (!cb.write_values(transfer, &data, 1))
            throw std::runtime_error("Could not return the attribute value.");
    }
    void snapshot_form_submission(int64_t id, rust::Str name, rust::Str value, size_t destination) {
        auto* form = dynamic_cast<Rml::ElementForm*>(&node(id));
        if (!form) throw std::runtime_error("This operation is not supported by this element type.");
        const auto submission = Rml::SharpFormSubmission::Collect(*form, str(name), str(value));
        const auto values = named_values(submission);
        if (!cb.write_values(destination, values.data(), values.size()))
            throw std::runtime_error("Could not return the form submission values.");
    }
    void get_attributes(int64_t id, size_t destination) {
        const auto values = named_values(node(id).GetAttributes());
        if (!cb.write_values(destination, values.data(), values.size()))
            throw std::runtime_error("Could not return the element attributes.");
    }
    void set_attributes(int64_t id, size_t source) {
        auto& element = node(id);
        const auto attributes = read_attributes(source);
        if (inline_event_instancer)
            for (const auto& pair : attributes) detach_before_typed_inline_attribute(element, pair.first, pair.second);
        element.SetAttributes(attributes);
    }
    bool has_attribute(int64_t id, rust::Str name) { return node(id).HasAttribute(str(name)); }
    rust::String attribute(int64_t id, rust::Str name) { return node(id).GetAttribute<Rml::String>(str(name), ""); }
    void set_attribute(int64_t id, rust::Str name, rust::Str value) { node(id).SetAttribute(str(name), str(value)); }
    void remove_attribute(int64_t id, rust::Str name) { node(id).RemoveAttribute(str(name)); }
    rust::String property(int64_t id, rust::Str name) {
        const auto* prop = node(id).GetProperty(str(name));
        if (!prop)
            throw std::runtime_error("Unknown property: " + str(name));
        return prop->ToString();
    }
    void set_property(int64_t id, rust::Str name, rust::Str value) {
        if (!node(id).SetProperty(str(name), str(value)))
            throw std::runtime_error("Invalid property or value: " + str(name));
    }
    void remove_property(int64_t id, rust::Str name) { node(id).RemoveProperty(str(name)); }
    void bounds(int64_t id, float& x, float& y, float& width, float& height) {
        auto& el = node(id);
        check_offset_chain(el);
        x = el.GetAbsoluteLeft();
        y = el.GetAbsoluteTop();
        width = el.GetOffsetWidth();
        height = el.GetOffsetHeight();
    }
    void blur(int64_t id) { node(id).Blur(); }
    void click(int64_t id) { node(id).Click(); }
    Rml::Dictionary read_event_parameters(size_t source) {
        Rml::Dictionary parameters;
        if (!cb.read_dictionary(source, &parameters, VariantData::insert))
            throw std::runtime_error("Could not read event parameters.");
        return parameters;
    }
    bool dispatch_parameters(int64_t id, rust::Str type, size_t source) {
        const auto parameters = read_event_parameters(source);
        return node(id).DispatchEvent(str(type), parameters);
    }
    bool dispatch_parameters_with_flags(int64_t id, rust::Str type, size_t source, bool interruptible, bool bubbles) {
        const auto parameters = read_event_parameters(source);
        return node(id).DispatchEvent(str(type), parameters, interruptible, bubbles);
    }
    bool dispatch_parameters_by_id(int64_t id, int32_t event_id, size_t source) {
        const auto type = checked_event_id(event_id);
        const auto parameters = read_event_parameters(source);
        return node(id).DispatchEvent(type, parameters);
    }
    void project_event(int64_t id, int64_t current, rust::Str type, int phase, size_t source, size_t destination, size_t visitor) {
        Rml::Dictionary parameters;
        if (!visitor || !cb.read_dictionary(source, &parameters, VariantData::insert))
            throw std::runtime_error("Could not read parameters for event projection.");
        auto event = instance_projected_event(node(id), current ? &node(current) : nullptr, str(type), parameters, phase);
        const auto write_event = reinterpret_cast<int (*)(uintptr_t, const EventData*)>(visitor);
        if (!visit_event(*event, [&](const EventData* data) { return write_event(destination, data); }))
            throw std::runtime_error("Could not return the projected event snapshot.");
    }
    void default_scroll(rust::Str name, int behavior, float speed) {
        context(name).SetDefaultScrollBehavior(Rml::ScrollBehavior(behavior), speed);
    }
    void scroll_into_view(int64_t id, int vertical, int horizontal, int behavior, int parentage) {
        node(id).ScrollIntoView({Rml::ScrollAlignment(vertical), Rml::ScrollAlignment(horizontal),
                                 Rml::ScrollBehavior(behavior), Rml::ScrollParentage(parentage)});
    }
    void scroll_to(int64_t id, float x, float y, int behavior) {
        node(id).ScrollTo({x, y}, Rml::ScrollBehavior(behavior));
    }
    void unfocus_document(rust::Str name, int64_t id) {
        auto& ctx = context(name);
        auto& doc = document(id);
        if (doc.GetContext() != &ctx) throw std::runtime_error("The document belongs to another context.");
        ctx.UnfocusDocument(&doc);
    }
private:
    static Rml::ElementDocument* attached_event_document(Rml::Context& ctx, Rml::Element& element) {
        auto* root = ctx.GetRootElement();
        auto* doc = element.GetOwnerDocument();
        // An unloaded document keeps its context pointer until native cleanup.
        if (doc && doc->GetParentNode() == root) return doc;

        auto* child = &element;
        while (auto* parent = child->GetParentNode()) {
            if (parent == root) {
                doc = child->GetOwnerDocument();
                return doc && doc->GetContext() == &ctx ? doc : nullptr;
            }
            child = parent;
        }
        return nullptr;
    }
    int64_t event_element_handle(Rml::Element* root, Rml::Element* element) {
        if (element == root) return context_root_handle;
        return remember(element);
    }
    void add_listener(int64_t id, rust::Str owner, rust::Str type, uint64_t token, bool capture, bool with_elements) {
        auto* ctx = (!id || with_elements) ? &context(owner) : nullptr;
        auto* root = ctx ? ctx->GetRootElement() : nullptr;
        auto& el = id ? node(id) : *root;
        auto* context_owner = id ? nullptr : ctx;
        auto& listener = listeners[token];
        listener = std::make_unique<Listener>(cb, token, *this, &el, str(type), capture,
            with_elements ? root : nullptr, context_owner);
        if (context_owner)
            context_owner->AddEventListener(listener->type, listener.get(), capture);
        else
            el.AddEventListener(listener->type, listener.get(), capture);
    }
public:
    void listen(int64_t id, rust::Str owner, rust::Str type, uint64_t token, bool capture) {
        add_listener(id, owner, type, token, capture, false);
    }
    void listen_with_elements(int64_t id, rust::Str owner, rust::Str type, uint64_t token, bool capture) {
        add_listener(id, owner, type, token, capture, true);
    }
    void unlisten(uint64_t token) {
        auto it = listeners.find(token);
        if (it == listeners.end())
            return;
        auto& listener = *it->second;
        if (listener.context_owner)
            listener.context_owner->RemoveEventListener(listener.type, &listener, listener.capture);
        else if (listener.element)
            listener.element->RemoveEventListener(listener.type, &listener, listener.capture);
        listeners.erase(it);
    }
};

inline void ManagedPlugin::document(Event event, Rml::ElementDocument* doc) {
    const auto* context = doc->GetContext();
    const auto handle = engine.remember(doc);
    notify(event, context ? context->GetName().c_str() : "", doc->GetSourceURL().c_str(),
        doc->GetTitle().c_str(), handle);
}

inline void ManagedPlugin::element(Event event, Rml::Element* value) {
    // At destruction the existing observer is still live. Leave unseen elements untracked.
    const auto handle = event == ElementCreate && track_element_identity
        ? engine.remember(value) : engine.existing_element_handle(value);
    notify(event, value->GetTagName().c_str(), value->GetId().c_str(), nullptr, handle);
}

inline int Listener::ReadParent(const void* state, const Rml::Element* element, EventEndpointView* view,
                                const char** id) noexcept {
    try {
        auto* parent = element->GetParentNode();
        if (!parent) return 0;
        const auto& listener = *static_cast<const Listener*>(state);
        const auto handle = parent == listener.endpoint_root->get() ? Engine::context_root_handle
            : listener.engine.existing_element_handle(parent);
        // A parent is inspectable even if no managed element reference has been issued for it.
        *view = EventEndpointView::from(parent, handle, state, &ReadParent);
        *id = parent->GetId().c_str();
        return 1;
    } catch (...) { return -1; }
}

inline void Listener::ProcessEvent(Rml::Event& e) {
    EventEndpointView target, current;
    EventData::DragSource drag_source;
    // Context destruction can dispatch unload events while the core context map is being cleared.
    if (auto* root = endpoint_root ? endpoint_root->get() : nullptr; root && !engine.shutting_down) {
        auto* target_element = e.GetTargetElement();
        auto* current_element = e.GetCurrentElement();
        target = EventEndpointView::from(target_element, engine.event_element_handle(root, target_element), this, &ReadParent);
        current = EventEndpointView::from(current_element, engine.event_element_handle(root, current_element), this, &ReadParent);
    }

    if (!engine.shutting_down) {
        if (auto* source = event_drag_source(e)) {
            if (auto* context = e.GetTargetElement()->GetContext(); context && engine.attached_event_document(*context, *source))
                drag_source = {engine.remember(source), source->GetId().c_str(), source->GetTagName().c_str()};
        }
    }
    const int action = visit_event(e, [this](const EventData* data) { return cb.event(id, data); }, target, current, drag_source);
    if (action == 1) e.StopPropagation();
    if (action == 2) e.StopImmediatePropagation();
}

inline std::unique_ptr<Engine> start(const Callbacks* cb, size_t size, bool custom_fonts) {
    if (!cb || size != sizeof(Callbacks) || cb->abi_version != 80)
        throw std::runtime_error("Incompatible RmlUiSharp callback ABI.");
    return std::make_unique<Engine>(*cb, custom_fonts);
}

} // namespace sharp

#include "controls.hpp"
