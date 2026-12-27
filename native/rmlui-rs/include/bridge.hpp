#pragma once

#include "rust/cxx.h"
#include "services.hpp"
#include "data_model.hpp"
#include "tree.hpp"
#include "text_input.hpp"
#include <RmlUi/Debugger.h>
#include <RmlUi/Core/StreamMemory.h>
#include <RmlUi/Core/Elements/ElementFormControl.h>
#include <array>
#include <memory>
#include <stdexcept>

namespace sharp {

inline std::string str(rust::Str s) { return std::string(s.data(), s.size()); }

class Listener final : public Rml::EventListener {
    const Callbacks& cb;
    uint64_t id;
public:
    Rml::Element* element;
    std::string type;
    bool capture;
    Listener(const Callbacks& cb, uint64_t id, Rml::Element* element, std::string type, bool capture)
        : cb(cb), id(id), element(element), type(std::move(type)), capture(capture) {}
    void ProcessEvent(Rml::Event& e) override {
        const int action = visit_event(e, [this](const EventData* data) { return cb.event(id, data); });
        if (action == 1) e.StopPropagation();
        if (action == 2) e.StopImmediatePropagation();
    }
    void OnDetach(Rml::Element*) override {
        element = nullptr;
        cb.event(id, nullptr);
    }
};

class Engine {
    Callbacks cb;
    // RmlUi keys its render managers by interface address. The adapters must stay
    // stable through shutdown even after the last context using one has gone.
    struct Backend {
        std::unique_ptr<Renderer> managed;
        Rml::RenderInterface* interface_ptr = nullptr;

        Backend(const Callbacks& cb, int id) {
            if (!cb.create_renderer(id, &interface_ptr))
                throw std::runtime_error("Could not initialize the host renderer.");
            if (!interface_ptr) {
                managed = std::make_unique<Renderer>(cb, id);
                interface_ptr = managed.get();
            }
        }
    };
    std::vector<Backend> renderers;
    Rml::RenderInterface* match_renderer(int id) {
        return id == -1 ? nullptr : renderers.at(id).interface_ptr;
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
    Rml::StringList texture_sources;
    int64_t next_id = 1;
    int64_t next_model_id = 1;
    std::unordered_map<int64_t, std::unique_ptr<DataModel>> models;
    int64_t debugger_generation = 0;
    bool debugger_active = false;
    std::string debugger_host;

    void require_debugger(int64_t generation) {
        if (!debugger_active || generation != debugger_generation)
            throw std::runtime_error("The debugger is no longer active.");
    }

    int64_t remember(Rml::Element* value) {
        if (!value)
            return 0;
        auto& id = ids[value];
        if (id && nodes.at(id).get() == value)
            return id;
        // An allocator may have reused a removed element's address.
        if (id)
            nodes.erase(id);
        id = next_id++;
        nodes.emplace(id, value->GetObserverPtr());
        return id;
    }

    void collect() {
        tree.collect();
        for (auto it = ids.begin(); it != ids.end();) {
            if (nodes.at(it->second)) {
                ++it;
            } else {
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
        if (it == models.end()) throw std::runtime_error("The data model no longer exists.");
        return *it->second;
    }

public:
    Engine(const Callbacks& callbacks, bool custom_fonts) : cb(callbacks), fonts(cb) {
        register_renderer(0);
        Rml::SetRenderInterface(renderers.front().interface_ptr);
        if (cb.open_file)
            Rml::SetFileInterface(&files);
        if (cb.elapsed_time)
            Rml::SetSystemInterface(&system);
        if (custom_fonts)
            Rml::SetFontEngineInterface(&fonts);
        inputs.install();
        if (!Rml::Initialise())
            throw std::runtime_error("RmlUi failed to initialize.");
    }

    Rml::Element& element_for_controls(int64_t id) { return node(id); }
    int64_t remember_control(Rml::Element* el) { return remember(el); }
    Rml::ElementPtr take_control_child(int64_t id, Rml::Element& parent) {
        return tree.take(id, node(id), parent);
    }
    void shutdown() {
        tree.clear();
        nodes.clear();
        ids.clear();
        Rml::Shutdown(); // Detaches listeners and releases renderer resources.
        models.clear();
    }
    rust::String version() { return Rml::GetVersion(); }
    int64_t context_count() { return Rml::GetNumContexts(); }
    rust::String context_at(int index) {
        auto* ctx = Rml::GetContext(index);
        if (!ctx) throw std::runtime_error("Invalid context index.");
        return ctx->GetName();
    }
    bool context_exists(rust::Str name) { return Rml::GetContext(str(name)) != nullptr; }
    int64_t context_element(rust::Str name, bool focus) {
        auto& ctx = context(name);
        auto* element = focus ? ctx.GetFocusElement() : ctx.GetHoverElement();
        return element && element->GetOwnerDocument() ? remember(element) : 0;
    }
    int64_t element_at_point(rust::Str name, float x, float y, int64_t ignore_id, int64_t root_id) {
        auto& ctx = context(name);
        auto resolve = [&](int64_t id) -> Rml::Element* {
            if (!id) return nullptr;
            auto& element = node(id);
            if (element.GetContext() != &ctx || !element.GetOwnerDocument())
                throw std::runtime_error("The element is not attached to this context.");
            return &element;
        };
        auto* ignore = resolve(ignore_id);
        auto* root = resolve(root_id);
        for (auto* current = root; current; current = current->GetParentNode())
            if (current == ignore) return 0;
        auto* result = ctx.GetElementAtPoint({x, y}, ignore, root);
        return result && result->GetOwnerDocument() ? remember(result) : 0;
    }
    int64_t element_document(rust::Str name, int64_t id) {
        auto& ctx = context(name);
        auto& element = node(id);
        auto* doc = element.GetOwnerDocument();
        if (!doc || element.GetContext() != &ctx) throw std::runtime_error("The element is not attached to this context.");
        return remember(doc);
    }
    void register_renderer(int id) {
        if (id < 0 || size_t(id) != renderers.size())
            throw std::runtime_error("Invalid renderer index.");
        renderers.emplace_back(cb, id);
    }
    void release_textures(int id) { Rml::ReleaseTextures(match_renderer(id)); }
    bool release_texture(rust::Str source, int id) { return Rml::ReleaseTexture(str(source), match_renderer(id)); }
    void release_compiled_geometry(int id) { Rml::ReleaseCompiledGeometry(match_renderer(id)); }
    void release_render_managers() { Rml::ReleaseRenderManagers(); }
    int64_t snapshot_textures() {
        texture_sources = Rml::GetTextureSourceList();
        return int64_t(texture_sources.size());
    }
    rust::String texture_source(int index) { return texture_sources.at(size_t(index)); }
    int64_t register_event_type(rust::Str name, bool interruptible, bool bubbles, int phase) {
        return int64_t(Rml::RegisterEventType(str(name), interruptible, bubbles, Rml::DefaultActionPhase(phase)));
    }
    bool dispatch_event(int64_t id, rust::Str type, rust::Str value, bool present) {
        Rml::Dictionary parameters;
        if (present)
            parameters["value"] = str(value);
        return node(id).DispatchEvent(str(type), parameters);
    }
    void release_fonts() { Rml::ReleaseFontResources(); }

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
        inputs.create(str(name), {width, height}, renderers.at(renderer_id).interface_ptr, custom_input);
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
        collect();
        inputs.remove(str(name));
    }
    int64_t model_create(rust::Str context_name, rust::Str name) {
        auto& ctx = context(context_name);
        auto created = ctx.CreateDataModel(str(name));
        if (!created) throw std::runtime_error("Could not create data model: " + str(name));
        try {
            auto item = std::make_unique<DataModel>(str(context_name), str(name), created);
            auto id = next_model_id++;
            models.emplace(id, std::move(item));
            return id;
        } catch (...) {
            ctx.RemoveDataModel(str(name));
            throw;
        }
    }
    void model_remove(int64_t id) {
        auto& item = model(id);
        auto* ctx = Rml::GetContext(item.context_name);
        if (!ctx || !ctx->RemoveDataModel(item.model_name)) throw std::runtime_error("Could not remove data model.");
        models.erase(id);
    }
    void model_bind(int64_t id, rust::Str name, int32_t kind, rust::Str text, double number, bool boolean) {
        model(id).bind(str(name), kind, str(text), number, boolean);
    }
    void model_bind_property(int64_t id, rust::Str name, int32_t kind, int64_t token, bool writable) {
        model(id).bind(str(name), kind, "", 0, false, &cb, token, writable);
    }
    void model_bind_array(int64_t id, rust::Str name, int32_t kind, int64_t token) {
        model(id).bind_array(str(name), cb, token, Rml::MakeUnique<IndexedValue>(cb, token, kind, true));
    }
    void model_row_begin(int64_t id, int64_t token) { model(id).row_begin(token); }
    void model_row_member(int64_t id, int64_t token, rust::Str name, int32_t kind, int64_t member, bool writable) {
        model(id).row_member(cb, token, str(name), kind, member, writable);
    }
    void model_row_bind(int64_t id, int64_t token, rust::Str name) { model(id).row_bind(cb, token, str(name)); }
    void model_row_cancel(int64_t id, int64_t token) { model(id).pending_rows.erase(token); }
    void model_bind_event(int64_t id, rust::Str name, int64_t token) {
        bool bound = model(id).constructor.BindEventCallback(str(name),
            [this, token](Rml::DataModelHandle, Rml::Event& event, const Rml::VariantList& arguments) {
                auto args = data_arguments(arguments);
                visit_event(event, [&](const EventData* data) { return cb.data_event(token, data, args.data(), args.size()); });
            });
        if (!bound) throw std::runtime_error("Could not bind data event callback: " + str(name));
    }
    void model_register_transform(int64_t id, rust::Str name, int64_t token) {
        model(id).constructor.RegisterTransformFunc(str(name), [this, token](const Rml::VariantList& arguments) {
            auto args = data_arguments(arguments);
            Rml::Variant result;
            cb.data_transform(token, args.data(), args.size(), &result, EventParameter::assign);
            return result;
        });
    }
    void model_dirty_variable(int64_t id, rust::Str name) {
        auto& m = model(id);
        const auto key = str(name);
        if (!m.contains(key)) throw std::runtime_error("Unknown data variable: " + key);
        if (auto it = m.arrays.find(key); it != m.arrays.end()) it->second->refresh();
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
        auto& m = model(id);
        for (auto& pair : m.arrays) pair.second->refresh();
        m.handle.DirtyAllVariables();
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
    bool is_replaced(int64_t id) { return node(id).IsReplaced(); }
    bool point_within(int64_t id, float x, float y) { return node(id).IsPointWithinElement({x, y}); }
    rust::String local_property(int64_t id, rust::Str name) {
        const auto* prop = node(id).GetLocalProperty(str(name));
        return prop ? prop->ToString() : Rml::String();
    }
    rust::String dispatcher_summary(int64_t id) { return node(id).GetEventDispatcherSummary(); }
    void set_element_id(int64_t id, rust::Str value) { node(id).SetId(str(value)); }
    int64_t first_child(int64_t id) { return remember(node(id).GetFirstChild()); }
    int64_t last_child(int64_t id) { return remember(node(id).GetLastChild()); }
    bool has_child_nodes(int64_t id) { return node(id).HasChildNodes(); }
    bool element_has_context(int64_t id) { return node(id).GetContext() != nullptr; }
    bool element_has_document(int64_t id) { return node(id).GetOwnerDocument() != nullptr; }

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
    void resize(rust::Str name, int width, int height) { context(name).SetDimensions({width, height}); }
    void scale(rust::Str name, float ratio) { context(name).SetDensityIndependentPixelRatio(ratio); }
    void update(rust::Str name) {
        if (!context(name).Update())
            throw std::runtime_error("Context update failed.");
        collect();
    }
    void render(rust::Str name) {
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
        auto* doc = file ? ctx.LoadDocument(str(path)) : ctx.LoadDocumentFromMemory(str(source), str(path));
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
    int64_t load_stream(rust::Str name, rust::Slice<const uint8_t> data, rust::Str source) {
        Rml::StreamMemory stream(data.data(), data.size());
        stream.SetSourceURL(str(source));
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
    rust::String source_url(int64_t id) { return document(id).GetSourceURL(); }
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
    void load_inline_script(int64_t id, rust::Str content, rust::Str path, int line) {
        document(id).LoadInlineScript(str(content), str(path), line);
    }
    void load_external_script(int64_t id, rust::Str path) { document(id).LoadExternalScript(str(path)); }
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
        return remember(by_id ? el.GetElementById(str(query)) : el.QuerySelector(str(query)));
    }
    rust::Vec<int64_t> query_all(int64_t id, rust::Str selector) {
        Rml::ElementList matches;
        node(id).QuerySelectorAll(matches, str(selector));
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
    int64_t create_element(int64_t doc_id, rust::Str tag) {
        auto& doc = document(doc_id);
        auto element = doc.CreateElement(str(tag));
        if (!element) throw std::runtime_error("Cannot create element: " + str(tag));
        auto id = remember(element.get());
        tree.hold(id, std::move(element), doc);
        return id;
    }
    int64_t create_text_node(int64_t doc_id, rust::Str text) {
        auto& doc = document(doc_id);
        auto element = doc.CreateTextNode(str(text));
        if (!element) throw std::runtime_error("Cannot create text node.");
        auto id = remember(element.get());
        tree.hold(id, std::move(element), doc);
        return id;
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
    int64_t append_child(int64_t parent_id, int64_t child_id, bool dom) {
        auto& parent = node(parent_id);
        auto& child = node(child_id);
        auto owned = tree.take(child_id, child, parent);
        return remember(parent.AppendChild(std::move(owned), dom));
    }
    int64_t insert_before(int64_t parent_id, int64_t child_id, int64_t adjacent_id) {
        auto& parent = node(parent_id);
        auto& child = node(child_id);
        auto* adjacent = adjacent_id ? &node(adjacent_id) : nullptr;
        if (adjacent && adjacent->GetParentNode() != &parent)
            throw std::runtime_error("The adjacent element is not a child of this parent.");
        auto owned = tree.take(child_id, child, parent);
        return remember(parent.InsertBefore(std::move(owned), adjacent));
    }
    int64_t replace_child(int64_t parent_id, int64_t inserted_id, int64_t replaced_id) {
        auto& parent = node(parent_id);
        auto& inserted = node(inserted_id);
        auto& replaced = node(replaced_id);
        if (replaced.GetParentNode() != &parent)
            throw std::runtime_error("The replaced element is not a child of this parent.");
        auto& doc = tree.owner(parent);
        auto owned = tree.take(inserted_id, inserted, parent);
        auto removed = parent.ReplaceChild(std::move(owned), &replaced);
        if (!removed) throw std::runtime_error("Could not replace the child.");
        auto id = remember(removed.get());
        tree.hold(id, std::move(removed), doc);
        return id;
    }
    int64_t remove_child(int64_t parent_id, int64_t child_id) {
        auto& parent = node(parent_id);
        auto& child = node(child_id);
        if (child.GetParentNode() != &parent)
            throw std::runtime_error("The element is not a child of this parent.");
        auto& doc = tree.owner(parent);
        auto removed = parent.RemoveChild(&child);
        if (!removed) throw std::runtime_error("Could not remove the child.");
        auto id = remember(removed.get());
        tree.hold(id, std::move(removed), doc);
        return id;
    }
    bool is_detached(int64_t id) { return tree.detached(node(id)); }
    void release_detached(int64_t id) { tree.release(id, node(id)); collect(); }
    rust::String get_text(int64_t id) {
        Rml::String text;
        append_text(node(id), text);
        return text;
    }
    rust::String tag(int64_t id) { return node(id).GetTagName(); }
    rust::String element_id(int64_t id) { return node(id).GetId(); }
    rust::String markup(int64_t id) { return node(id).GetInnerRML(); }
    void set_markup(int64_t id, rust::Str value) { node(id).SetInnerRML(str(value)); }
    void set_text(int64_t id, rust::Str text) {
        auto& el = node(id);
        if (auto* text_node = dynamic_cast<Rml::ElementText*>(&el)) {
            text_node->SetText(str(text));
            return;
        }
        auto& doc = tree.owner(el);
        el.SetInnerRML("");
        if (!text.empty())
            el.AppendChild(doc.CreateTextNode(str(text)));
    }
    rust::String value(int64_t id) { return control(id).GetValue(); }
    void set_value(int64_t id, rust::Str value) { control(id).SetValue(str(value)); }
    bool has_class(int64_t id, rust::Str name) { return node(id).IsClassSet(str(name)); }
    void set_class(int64_t id, rust::Str name, bool enabled) { node(id).SetClass(str(name), enabled); }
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
        x = el.GetAbsoluteLeft();
        y = el.GetAbsoluteTop();
        width = el.GetOffsetWidth();
        height = el.GetOffsetHeight();
    }
    void blur(int64_t id) { node(id).Blur(); }
    void click(int64_t id) { node(id).Click(); }
    bool dispatch_parameters(int64_t id, rust::Str type, size_t source) {
        Rml::Dictionary parameters;
        if (!cb.event_parameters(source, &parameters, EventParameter::insert))
            throw std::runtime_error("Could not read event parameters.");
        return node(id).DispatchEvent(str(type), parameters);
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
    void listen(int64_t id, rust::Str owner, rust::Str type, uint64_t token, bool capture) {
        auto& el = id ? node(id) : *context(owner).GetRootElement();
        auto& listener = listeners[token];
        listener = std::make_unique<Listener>(cb, token, &el, str(type), capture);
        el.AddEventListener(listener->type, listener.get(), capture);
    }
    void unlisten(uint64_t token) {
        auto it = listeners.find(token);
        if (it == listeners.end())
            return;
        auto& listener = *it->second;
        if (listener.element)
            listener.element->RemoveEventListener(listener.type, &listener, listener.capture);
        listeners.erase(it);
    }
};

inline std::unique_ptr<Engine> start(const Callbacks* cb, size_t size, bool custom_fonts) {
    if (!cb || size != sizeof(Callbacks) || cb->abi_version != 2)
        throw std::runtime_error("Incompatible RmlUiSharp callback ABI.");
    return std::make_unique<Engine>(*cb, custom_fonts);
}

} // namespace sharp

#include "controls.hpp"
