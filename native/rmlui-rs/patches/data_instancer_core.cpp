#include "data_instancer_core.hpp"
#include "inner_markup_core.hpp"
#include "DataController.h"
#include "DataExpression.h"
#include "DataModel.h"
#include "DataView.h"
#include <RmlUi/Core/EventListener.h>
#include <RmlUi/Core/Factory.h>
#include <algorithm>
#include <array>
#include <charconv>
#include <stdexcept>
#include <string_view>

namespace sharp {
namespace {

// Both the guarded native views and the bridge share this Core-owned scope.
struct InnerMarkupAttempt {
    static thread_local InnerMarkupAttempt* active;

    const Rml::Element* const write_target;
    InnerMarkupAttempt* const previous = active;
    bool failed = false;

    explicit InnerMarkupAttempt(const Rml::Element* write_target) : write_target(write_target) { active = this; }
    ~InnerMarkupAttempt() { active = previous; }
};

thread_local InnerMarkupAttempt* InnerMarkupAttempt::active = nullptr;

struct BindingLifetime {
    const DataBindingCallbacks callbacks;
    uint64_t token = 0;

    explicit BindingLifetime(DataBindingCallbacks callbacks) : callbacks(callbacks) {}
    ~BindingLifetime() {
        if (token) callbacks.release(token);
    }

    bool create(Rml::Element& element, const Rml::String& expression, const Rml::String& modifier) {
        token = callbacks.create(callbacks.registration, expression.c_str(), modifier.c_str(),
            element.GetTagName().c_str(), element.GetId().c_str());
        return token != 0;
    }
};

struct ViewMutation {
    enum Kind { None, SetAttribute, RemoveAttribute, ToggleClass };
    Kind kind = None;
    Rml::String name, text;
    bool enabled = false;

    static int write(void* state, int kind, const char* name, const char* text, int enabled) noexcept {
        if (!state || kind < SetAttribute || kind > ToggleClass || !name || !*name) return 0;
        try {
            const auto operation = static_cast<Kind>(kind);
            const std::string_view target = name;
            if (operation != ToggleClass && (target.rfind("on", 0) == 0 || target.rfind("data-", 0) == 0))
                return 0;
            *static_cast<ViewMutation*>(state) = {operation, name, text ? text : "", enabled != 0};
            return 1;
        } catch (...) { return 0; }
    }

    bool apply(Rml::Element& element) const {
        switch (kind) {
        case None: return false;
        case SetAttribute: {
            const auto* old = element.GetAttribute(name);
            if (old && old->GetType() == Rml::Variant::STRING && old->GetReference<Rml::String>() == text)
                return false;
            element.SetAttribute(name, text);
            return true;
        }
        case RemoveAttribute:
            if (!element.HasAttribute(name)) return false;
            element.RemoveAttribute(name);
            return true;
        case ToggleClass:
            if (element.IsClassSet(name) == enabled) return false;
            element.SetClass(name, enabled);
            return true;
        }
        return false;
    }
};

class ManagedView final : public Rml::DataView {
    BindingLifetime binding;
    Rml::UniquePtr<Rml::DataExpression> expression;

public:
    ManagedView(Rml::Element* element, DataBindingCallbacks callbacks) : DataView(element, 0), binding(callbacks) {}
    void Release() override { delete this; }

    bool Initialize(Rml::DataModel& model, Rml::Element* element,
        const Rml::String& source, const Rml::String& modifier) override {
        expression = Rml::MakeUnique<Rml::DataExpression>(source);
        if (!expression->Parse(Rml::DataExpressionInterface(&model, element), false)) return false;
        return binding.create(*element, source, modifier);
    }

    Rml::StringList GetVariableNameList() const override {
        return expression->GetVariableNameList();
    }

    bool Update(Rml::DataModel& model) override {
        auto* element = GetElement();
        if (!element || element->GetDataModel() != &model) return false;
        Rml::Variant result;
        if (!expression->Run(Rml::DataExpressionInterface(&model, element), result)) return false;
        const auto snapshot = VariantData::from(result, nullptr);
        ViewMutation mutation;
        return binding.callbacks.view(binding.token, &snapshot, &mutation, ViewMutation::write) &&
            mutation.apply(*element);
    }
};

class ManagedStructuralView final : public Rml::DataView {
    const StructuralDataViewCallbacks callbacks;
    Rml::UniquePtr<Rml::DataExpression> expression;
    Rml::String source, last_rml;
    uint64_t token = 0;
    bool factory_called = false, rendered = false;

    static int write_rml(void* destination, const char* text, size_t size) noexcept {
        try {
            if (size != 0) static_cast<Rml::String*>(destination)->assign(text, size);
            return 1;
        } catch (...) { return 0; }
    }

    static bool within_depth_limit(Rml::Element* element) {
        // A renderer can generate another element using the same view. Bound nesting
        // across update passes as well as within a single native update.
        constexpr int max_structural_depth = 64;
        int remaining = max_structural_depth;
        const auto& names = Rml::Factory::GetStructuralDataViewAttributeNames();
        for (auto* parent = element->GetParentNode(); parent; parent = parent->GetParentNode()) {
            const bool structural = std::any_of(names.begin(), names.end(),
                [parent](const auto& name) { return parent->HasAttribute(name); });
            if (structural && --remaining == 0) return false;
        }
        return true;
    }

public:
    ManagedStructuralView(Rml::Element* element, StructuralDataViewCallbacks callbacks)
        : DataView(element, -1), callbacks(callbacks) {}
    ~ManagedStructuralView() override {
        if (token) callbacks.release(token);
    }
    void Release() override { delete this; }

    bool Initialize(Rml::DataModel& model, Rml::Element* element,
        const Rml::String& value, const Rml::String& modifier) override {
        if (!modifier.empty() || !within_depth_limit(element)) return false;
        source = value;
        expression = Rml::MakeUnique<Rml::DataExpression>(source);
        return expression->Parse(Rml::DataExpressionInterface(&model, element), false);
    }

    Rml::StringList GetVariableNameList() const override {
        return expression->GetVariableNameList();
    }

    bool Update(Rml::DataModel& model) override {
        auto* element = GetElement();
        if (!element || element->GetDataModel() != &model) return false;
        if (!factory_called) {
            // XML captures this attribute after attachment has initialized the view.
            constexpr auto template_attribute = "rmlui-inner-rml";
            Rml::String original;
            if (const auto* captured = element->GetAttribute(template_attribute))
                original = captured->Get<Rml::String>();
            else {
                if (!try_read_inner_markup(*element, original)) return false;
                element->SetAttribute(template_attribute, original);
            }
            factory_called = true;
            token = callbacks.create(callbacks.registration, source.c_str(), element->GetTagName().c_str(),
                element->GetId().c_str(), original.c_str());
        }
        if (!token) return false;

        Rml::Variant result;
        if (!expression->Run(Rml::DataExpressionInterface(&model, element), result)) return false;
        const auto snapshot = VariantData::from(result, nullptr);
        Rml::String rml;
        if (!callbacks.view(token, &snapshot, &rml, write_rml) || (rendered && rml == last_rml))
            return false;

        if (!try_set_inner_markup(*element, rml)) return false;
        last_rml = std::move(rml);
        rendered = true;
        return true;
    }
};

// ResolveAddress accepts integer prefixes and skips text after closing brackets.
// Validate the full destination before resolving aliases or creating a writer.
bool valid_destination(std::string_view source) {
    while (!source.empty()) {
        const auto dot = source.find('.');
        auto part = source.substr(0, dot);
        const auto first = part.find_first_not_of(" \t\r\n");
        if (first == std::string_view::npos) return false;
        part = part.substr(first, part.find_last_not_of(" \t\r\n") - first + 1);
        const auto bracket = part.find_first_of("[]");
        if (bracket == 0) return false;
        if (bracket != std::string_view::npos) part.remove_prefix(bracket);
        else part = {};
        while (!part.empty()) {
            if (part.front() != '[') return false;
            const auto close = part.find(']');
            if (close == std::string_view::npos) return false;
            int index = 0;
            const auto end = part.data() + close;
            const auto parsed = std::from_chars(part.data() + 1, end, index);
            if (parsed.ec != std::errc{} || parsed.ptr != end || index < 0) return false;
            part.remove_prefix(close + 1);
        }
        if (dot == std::string_view::npos) return true;
        source.remove_prefix(dot + 1);
    }
    return false;
}

class ManagedController final : public Rml::DataController, private Rml::EventListener {
    BindingLifetime binding;
    Rml::DataAddress address;
    Rml::String event_type;

public:
    ManagedController(Rml::Element* element, DataBindingCallbacks callbacks)
        : DataController(element), binding(callbacks) {}

    ~ManagedController() override {
        if (auto* element = GetElement(); element && !event_type.empty())
            element->RemoveEventListener(event_type, this);
    }

    void Release() override { delete this; }

    bool Initialize(Rml::DataModel& model, Rml::Element* element,
        const Rml::String& source, const Rml::String& modifier) override {
        if (modifier.empty() || !valid_destination(source)) return false;
        address = model.ResolveAddress(source, element);
        if (address.empty() || !binding.create(*element, source, modifier)) return false;
        event_type = modifier;
        element->AddEventListener(event_type, this);
        return true;
    }

    void ProcessEvent(Rml::Event& event) override {
        auto* element = GetElement();
        if (!element || event.GetTargetElement() != element) return;
        auto* model = element->GetDataModel();
        Rml::Variant value;
        if (!model || !model->GetVariableInto(address, value)) return;
        const auto current = VariantData::from(value, nullptr);
        Rml::Variant replacement;
        const bool changed = visit_event(event, [&](const EventData* snapshot) {
            return binding.callbacks.controller(binding.token, snapshot, &current, &replacement, VariantData::assign);
        }) != 0;
        if (changed && replacement.GetType() != Rml::Variant::NONE)
            Rml::DataExpressionInterface(model, element).SetValue(address, replacement);
    }
};

struct ViewInstancer final : Rml::DataViewInstancer {
    const DataBindingCallbacks callbacks;
    explicit ViewInstancer(DataBindingCallbacks callbacks) : callbacks(callbacks) {}
    Rml::DataViewPtr InstanceView(Rml::Element* element) override {
        return Rml::DataViewPtr(new ManagedView(element, callbacks));
    }
};

struct StructuralViewInstancer final : Rml::DataViewInstancer {
    const StructuralDataViewCallbacks callbacks;
    const Rml::String attribute;
    StructuralViewInstancer(StructuralDataViewCallbacks callbacks, const Rml::String& type)
        : callbacks(callbacks), attribute("data-" + type) {}
    Rml::DataViewPtr InstanceView(Rml::Element* element) override {
        // Core parses a trailing '-' as an empty modifier. Only exact structural
        // attributes participate in template capture and the ancestor depth check.
        if (!element->HasAttribute(attribute) || element->HasAttribute(attribute + "-")) return nullptr;
        return Rml::DataViewPtr(new ManagedStructuralView(element, callbacks));
    }
};

struct ControllerInstancer final : Rml::DataControllerInstancer {
    const DataBindingCallbacks callbacks;
    explicit ControllerInstancer(DataBindingCallbacks callbacks) : callbacks(callbacks) {}
    Rml::DataControllerPtr InstanceController(Rml::Element* element) override {
        return Rml::DataControllerPtr(new ManagedController(element, callbacks));
    }
};

bool valid_type(const Rml::String& type) {
    // The attachment pass also scans data-model when looking for view attributes.
    constexpr std::array<std::string_view, 14> built_in{
        "attr", "attrif", "class", "if", "visible", "rml", "style", "text", "value", "checked", "alias", "for", "event", "model"};
    return !type.empty() && type.front() >= 'a' && type.front() <= 'z' &&
        type.find_first_not_of("abcdefghijklmnopqrstuvwxyz0123456789_") == Rml::String::npos &&
        std::find(built_in.begin(), built_in.end(), type) == built_in.end();
}

} // namespace

bool try_read_inner_markup(const Rml::Element& element, Rml::String& markup) {
    InnerMarkupAttempt attempt(nullptr);
    Rml::String result;
    element.GetInnerRML(result);
    if (attempt.failed) return false;
    markup = std::move(result);
    return true;
}

bool try_set_inner_markup(Rml::Element& element, const Rml::String& markup) {
    InnerMarkupAttempt attempt(&element);
    element.SetInnerRML(markup);
    return !attempt.failed;
}

void report_inner_markup_failure(const Rml::Element* write_target) noexcept {
    for (auto* attempt = InnerMarkupAttempt::active; attempt; attempt = attempt->previous) {
        if (attempt->write_target == write_target) attempt->failed = true;
    }
}

struct DataBindingRegistry {
    Rml::UnorderedMap<Rml::String, std::unique_ptr<Rml::DataViewInstancer>> views;
    Rml::UnorderedMap<Rml::String, std::unique_ptr<ControllerInstancer>> controllers;
};

DataBindingRegistry* create_data_binding_registry() { return new DataBindingRegistry(); }
void destroy_data_binding_registry(DataBindingRegistry* registry) noexcept { delete registry; }

void register_structural_data_view(DataBindingRegistry& registry, const Rml::String& type, StructuralDataViewCallbacks callbacks) {
    if (!valid_type(type) || !callbacks.registration || !callbacks.create || !callbacks.release || !callbacks.view)
        throw std::invalid_argument("Invalid managed structural data view or reserved XML type.");
    if (registry.controllers.find(type) != registry.controllers.end())
        throw std::invalid_argument("The structural data view type is already used by a controller.");
    const auto inserted = registry.views.emplace(type, std::make_unique<StructuralViewInstancer>(callbacks, type));
    if (!inserted.second) throw std::invalid_argument("The data view type is already registered.");
    // Keep ownership even if Core throws after inserting its borrowed instancer.
    Rml::Factory::RegisterDataViewInstancer(inserted.first->second.get(), type, true);
}

void register_data_binding(DataBindingRegistry& registry, const Rml::String& type, DataBindingCallbacks callbacks) {
    if (!valid_type(type) || !callbacks.registration || !callbacks.create || !callbacks.release ||
        bool(callbacks.view) == bool(callbacks.controller))
        throw std::invalid_argument("Invalid data binding registration or reserved XML type.");
    if (callbacks.view) {
        const auto inserted = registry.views.emplace(type, std::make_unique<ViewInstancer>(callbacks));
        if (!inserted.second) throw std::invalid_argument("The data view type is already registered.");
        try { Rml::Factory::RegisterDataViewInstancer(inserted.first->second.get(), type); }
        catch (...) { registry.views.erase(inserted.first); throw; }
    } else {
        if (Rml::Factory::IsStructuralDataView(type))
            throw std::invalid_argument("The controller type is already used by a structural data view.");
        const auto inserted = registry.controllers.emplace(type, std::make_unique<ControllerInstancer>(callbacks));
        if (!inserted.second) throw std::invalid_argument("The data controller type is already registered.");
        try { Rml::Factory::RegisterDataControllerInstancer(inserted.first->second.get(), type); }
        catch (...) { registry.controllers.erase(inserted.first); throw; }
    }
}

} // namespace sharp
