#pragma once

#include "event.hpp"
#include "rust/cxx.h"
#include <RmlUi/Core/DataVariable.h>
#include <RmlUi/Core/Traits.h>
#include <charconv>
#include <cmath>
#include <limits>
#include <locale>
#include <sstream>
#include <stdexcept>
#include <string>
#include <type_traits>

namespace sharp {

struct RegisteredScalarSlot {
    int64_t token;
    bool writable;
    Rml::UniquePtr<Rml::VariableDefinition> owned_definition;
};

class RegisteredScalarDefinition final : public Rml::VariableDefinition, private Rml::FamilyBase {
public:
    using Read = int (*)(int64_t, void*, int (*)(void*, const VariantData*) noexcept);
    using Write = int (*)(int64_t, const VariantData*);

    enum class Binding { Registered, Function };
    // Only model-local functions may return a different variant type on every read.
    static constexpr int any_variant = -1;

    RegisteredScalarDefinition(int kind, Read read, Write write, Binding binding = Binding::Registered)
        : VariableDefinition(Rml::DataVariableType::Scalar), kind(kind), read(read), write(write) {
        if ((!is_supported(kind) && !(binding == Binding::Function && is_variant_function())) || !read || !write)
            throw std::invalid_argument("Invalid registered scalar representation or callbacks.");
    }

    bool is_variant_function() const { return kind == any_variant; }

    static Rml::FamilyId allocate_family() { return static_cast<Rml::FamilyId>(GetNewId()); }

    bool Get(void* ptr, Rml::Variant& result) override {
        const auto token = static_cast<const RegisteredScalarSlot*>(ptr)->token;
        return read_value(result, [&](Rml::Variant& value) {
            return read(token, &value, VariantData::assign) != 0;
        });
    }

    bool Set(void* ptr, const Rml::Variant& input) override {
        const auto& slot = *static_cast<const RegisteredScalarSlot*>(ptr);
        return slot.writable && write_value(input, [&](const VariantData* value) {
            return write(slot.token, value) != 0;
        });
    }

    template <class ReadValue>
    static bool read_variant(Rml::Variant& result, ReadValue&& read_from) {
        Rml::Variant value;
        if (!read_from(value) || !is_finite(value) || !can_transfer(value)) return false;
        result = std::move(value);
        return true;
    }

    template <class WriteValue>
    static bool write_variant(const Rml::Variant& input, WriteValue&& write_to) {
        if (!is_finite(input) || !can_transfer(input)) return false;
        const auto transfer = VariantData::from(input, nullptr);
        return write_to(&transfer);
    }

    template <class ReadValue>
    bool read_value(Rml::Variant& result, ReadValue&& read_from) const {
        if (is_variant_function()) return read_variant(result, read_from);
        Rml::Variant value;
        if (!read_from(value) || !is_finite(value) || int(value.GetType()) != kind) return false;
        result = std::move(value);
        return true;
    }

    template <class WriteValue>
    bool write_value(const Rml::Variant& input, WriteValue&& write_to) const {
        if (is_variant_function()) return write_variant(input, write_to);
        Rml::Variant normalized;
        if (!normalize_value(input, kind, normalized)) return false;
        const auto transfer = VariantData::from(normalized, nullptr);
        return write_to(&transfer);
    }

    static bool normalize_value(const Rml::Variant& input, int kind, Rml::Variant& normalized) {
        if (!is_finite(input)) return false;
        using V = Rml::Variant;
        switch (kind) {
        case V::INT: if (!convert_number<int>(input, normalized)) return false; break;
        case V::UINT: if (!convert_number<unsigned>(input, normalized)) return false; break;
        case V::INT64: if (!convert_number<int64_t>(input, normalized)) return false; break;
        case V::UINT64: if (!convert_number<uint64_t>(input, normalized)) return false; break;
        case V::FLOAT: if (!convert_number<float>(input, normalized)) return false; break;
        case V::DOUBLE: if (!convert_number<double>(input, normalized)) return false; break;
        case Rml::Variant::BOOL: {
            bool value = false;
            if (!input.GetInto(value)) return false;
            normalized = value;
            break;
        }
        case Rml::Variant::STRING: {
            Rml::String value;
            if (!input.GetInto(value)) return false;
            normalized = std::move(value);
            break;
        }
        default:
            if (int(input.GetType()) != kind) return false;
            normalized = input;
            break;
        }
        return true;
    }

private:
    // The managed reader maps opaque objects to null. Only NONE may reach a setter as null.
    static bool can_transfer(const Rml::Variant& value) {
        using V = Rml::Variant;
        switch (value.GetType()) {
        case V::NONE: case V::BYTE: case V::CHAR:
            return true;
        case V::STRING: {
            const auto& text = value.GetReference<Rml::String>();
            if (text.find('\0') != Rml::String::npos) return false;
            try { (void)rust::Str(text.data(), text.size()); }
            catch (const std::invalid_argument&) { return false; }
            return true;
        }
        case V::COLORSTOPLIST:
            for (const auto& stop : value.GetReference<Rml::ColorStopList>())
                if (!std::isfinite(stop.position.number)) return false;
            return true;
        case V::BOXSHADOWLIST:
            for (const auto& shadow : value.GetReference<Rml::BoxShadowList>())
                if (!std::isfinite(shadow.offset_x.number) || !std::isfinite(shadow.offset_y.number) ||
                    !std::isfinite(shadow.blur_radius.number) || !std::isfinite(shadow.spread_distance.number)) return false;
            return true;
        default: return is_supported(int(value.GetType()));
        }
    }

    static bool is_supported(int type) {
        using V = Rml::Variant;
        switch (type) {
        case V::BOOL: case V::STRING:
        case V::INT: case V::UINT: case V::INT64: case V::UINT64:
        case V::FLOAT: case V::DOUBLE:
        case V::VECTOR2: case V::VECTOR3: case V::VECTOR4: case V::COLOURB: case V::COLOURF:
            return true;
        default: return false;
        }
    }

    static bool is_finite(const Rml::Variant& value) {
        using V = Rml::Variant;
        switch (value.GetType()) {
        case V::FLOAT: return std::isfinite(value.GetReference<float>());
        case V::DOUBLE: return std::isfinite(value.GetReference<double>());
        case V::VECTOR2: {
            const auto& vector = value.GetReference<Rml::Vector2f>();
            return std::isfinite(vector.x) && std::isfinite(vector.y);
        }
        case V::VECTOR3: {
            const auto& vector = value.GetReference<Rml::Vector3f>();
            return std::isfinite(vector.x) && std::isfinite(vector.y) && std::isfinite(vector.z);
        }
        case V::VECTOR4: {
            const auto& vector = value.GetReference<Rml::Vector4f>();
            return std::isfinite(vector.x) && std::isfinite(vector.y) && std::isfinite(vector.z) && std::isfinite(vector.w);
        }
        case V::COLOURF: {
            const auto& color = value.GetReference<Rml::Colourf>();
            return std::isfinite(color.red) && std::isfinite(color.green) &&
                std::isfinite(color.blue) && std::isfinite(color.alpha);
        }
        default: return true;
        }
    }

    template <class T, class Source>
    static bool convert_numeric_value(Source source, T& result) {
        using Limits = std::numeric_limits<T>;
        if constexpr (std::is_floating_point_v<T>) {
            const double number = double(source);
            if (!std::isfinite(number) || std::abs(number) > double((Limits::max)())) return false;
        } else if constexpr (std::is_floating_point_v<Source>) {
            // Powers of two give an exact exclusive upper bound even for 64-bit targets.
            const double number = double(source);
            const double upper = std::ldexp(1.0, Limits::digits);
            const double lower = std::is_signed_v<T> ? -upper : 0;
            if (!std::isfinite(number) || number < lower || number >= upper || std::trunc(number) != number)
                return false;
        } else if constexpr (std::is_signed_v<Source> && std::is_signed_v<T>) {
            if (int64_t(source) < int64_t((Limits::min)()) || int64_t(source) > int64_t((Limits::max)())) return false;
        } else {
            if constexpr (std::is_signed_v<Source>) {
                if (source < 0) return false;
            }
            if (uint64_t(source) > uint64_t((Limits::max)())) return false;
        }
        result = static_cast<T>(source);
        return true;
    }

    template <class T>
    static bool parse_number(const Rml::String& text, T& result) {
        if constexpr (std::is_integral_v<T>) {
            // RmlUi's string-to-integer conversions use scanf, which does not check overflow.
            const auto end = text.data() + text.size();
            const auto parsed = std::from_chars(text.data(), end, result);
            return parsed.ec == std::errc{} && parsed.ptr == end;
        } else {
            // Use a locale on this stream only. Floating from_chars is absent on some supported toolchains.
            std::istringstream stream(std::string(text.data(), text.size()));
            stream.imbue(std::locale::classic());
            stream >> std::noskipws >> result;
            return !stream.fail() && stream.eof() && std::isfinite(result);
        }
    }

    template <class T>
    static bool convert_number(const Rml::Variant& input, Rml::Variant& output) {
        using V = Rml::Variant;
        T result = 0;
        const auto store = [&](auto source) {
            if (!convert_numeric_value(source, result)) return false;
            output = result;
            return true;
        };
        switch (input.GetType()) {
        case V::BOOL: return store(int(input.GetReference<bool>()));
        case V::BYTE: return store(unsigned(input.GetReference<Rml::byte>()));
        case V::CHAR: {
            const auto byte = static_cast<unsigned char>(input.GetReference<char>());
            return store(byte <= 127 ? int(byte) : int(byte) - 256);
        }
        case V::INT: return store(input.GetReference<int>());
        case V::UINT: return store(input.GetReference<unsigned>());
        case V::INT64: return store(input.GetReference<int64_t>());
        case V::UINT64: return store(input.GetReference<uint64_t>());
        case V::FLOAT: return store(input.GetReference<float>());
        case V::DOUBLE: return store(input.GetReference<double>());
        case V::STRING:
            if (!parse_number(input.GetReference<Rml::String>(), result)) return false;
            output = result;
            return true;
        default: return false;
        }
    }

    int kind;
    Read read;
    Write write;
};

} // namespace sharp
