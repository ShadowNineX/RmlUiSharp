#pragma once
#include "effect_instancer.hpp"
#include <RmlUi/Core/CompiledFilterShader.h>
#include <RmlUi/Core/RenderManager.h>
#include <optional>

namespace sharp {
struct FilterInsets { float left, top, right, bottom; };
struct FilterRequest {
    using ReadDictionary = int (*)(uintptr_t, void*, decltype(&VariantData::insert));
    Rml::String name;
    FilterParameters params{};
    std::optional<Rml::Dictionary> named;
    static int set(FilterRequest* request, const uint8_t* name, size_t length, const FilterParameters* params,
                   uintptr_t source, ReadDictionary read) noexcept {
        try {
            if (!request || !name || !length) return 0;
            request->name.assign(reinterpret_cast<const char*>(name), length);
            if (params) {
                if ((request->name == "blur" || request->name == "drop-shadow") && !valid_filter_sigma(params->sigma)) return -1;
                request->params = *params;
                return 1;
            }
            if (!source || !read) return 0;
            auto& values = request->named.emplace();
            if (!read(source, &values, VariantData::insert)) return 0;
            return valid_named_builtin_filter(request->name, values) ? 1 : -1;
        } catch (...) { return 0; }
    }
};
inline float resolve_filter_numeric_value(Rml::Element* element, float number, int32_t unit, float base_value) noexcept {
    return element->ResolveNumericValue(Rml::NumericValue(number, Rml::Unit(unit)), base_value);
}
struct CustomFilterCallbacks {
    int64_t (*create)(int64_t, const EffectPropertyView*, decltype(&EffectPropertyView::read));
    void (*release)(int64_t);
    int (*compile)(int64_t, float, float, Rml::Element*, decltype(&resolve_filter_numeric_value), FilterRequest*, decltype(&FilterRequest::set));
    int (*overflow)(int64_t, float, float, Rml::Element*, decltype(&resolve_filter_numeric_value), FilterInsets*);
};
class ManagedFilter final : public Rml::Filter {
    const CustomFilterCallbacks cb;
    const int64_t token;
public:
    ManagedFilter(CustomFilterCallbacks cb, int64_t token) : cb(cb), token(token) {}
    ~ManagedFilter() override { cb.release(token); }
    Rml::CompiledFilter CompileFilter(Rml::Element* element) const override {
        auto* manager = element->GetRenderManager();
        if (!manager) return {};
        const auto size = element->GetBox().GetSize(Rml::BoxArea::Border);
        FilterRequest request;
        if (!cb.compile(token, size.x, size.y, element, resolve_filter_numeric_value, &request, FilterRequest::set) || request.name.empty()) return {};
        if (request.named) return manager->CompileFilter(request.name, *request.named);
        const auto& p = request.params;
        return manager->CompileFilter(request.name, Rml::Dictionary{{"value", Rml::Variant(p.value)},
            {"sigma", Rml::Variant(p.sigma)}, {"color", Rml::Variant(p.color)}, {"offset", Rml::Variant(p.offset)}});
    }
    void ExtendInkOverflow(Rml::Element* element, Rml::Rectanglef& overflow) const override {
        const auto size = element->GetBox().GetSize(Rml::BoxArea::Border);
        FilterInsets insets{};
        if (cb.overflow(token, size.x, size.y, element, resolve_filter_numeric_value, &insets))
            overflow = overflow.Extend({insets.left, insets.top}, {insets.right, insets.bottom});
    }
};
class ManagedFilterInstancer final : public ManagedEffectInstancer<Rml::FilterInstancer> {
    const int64_t token;
    const CustomFilterCallbacks cb;
public:
    ManagedFilterInstancer(int64_t token, CustomFilterCallbacks cb, const EffectPropertyDescriptor* props, size_t count, int shorthand)
        : ManagedEffectInstancer("filter", props, count, shorthand), token(token), cb(cb) {
        if (token <= 0 || !cb.create || !cb.release || !cb.compile || !cb.overflow)
            throw std::invalid_argument("Invalid managed filter callbacks.");
    }
    Rml::SharedPtr<Rml::Filter> InstanceFilter(const Rml::String&, const Rml::PropertyDictionary& properties) override {
        EffectPropertyView view{properties, names};
        const auto instance = cb.create(token, &view, EffectPropertyView::read);
        if (instance <= 0) return nullptr;
        try { return Rml::MakeShared<ManagedFilter>(cb, instance); }
        catch (...) { cb.release(instance); throw; }
    }
};
} // namespace sharp
