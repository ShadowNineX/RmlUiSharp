#pragma once

#include "event.hpp"
#include <RmlUi/Core/DataVariable.h>
#include <RmlUi/Core/Traits.h>
#include <charconv>
#include <cmath>
#include <limits>
#include <stdexcept>

namespace sharp {

struct RegisteredScalarSlot {
    int64_t token;
    bool writable;
};

class RegisteredScalarDefinition final : public Rml::VariableDefinition, private Rml::FamilyBase {
public:
    using Read = int (*)(int64_t, void*, int (*)(void*, const VariantData*) noexcept);
    using Write = int (*)(int64_t, const VariantData*);

    RegisteredScalarDefinition(int kind, Read read, Write write)
        : VariableDefinition(Rml::DataVariableType::Scalar), kind(kind), read(read), write(write) {
        if ((kind != Rml::Variant::INT && kind != Rml::Variant::BOOL && kind != Rml::Variant::STRING) || !read || !write)
            throw std::invalid_argument("Invalid registered scalar representation or callbacks.");
    }

    static Rml::FamilyId allocate_family() { return static_cast<Rml::FamilyId>(GetNewId()); }

    bool Get(void* ptr, Rml::Variant& result) override {
        return read(static_cast<const RegisteredScalarSlot*>(ptr)->token, &result, VariantData::assign) && int(result.GetType()) == kind;
    }

    bool Set(void* ptr, const Rml::Variant& input) override {
        const auto& slot = *static_cast<const RegisteredScalarSlot*>(ptr);
        if (!slot.writable) return false;
        Rml::Variant normalized;
        switch (kind) {
        case Rml::Variant::INT: {
            int value = 0;
            if (!convert_int(input, value)) return false;
            normalized = value;
            break;
        }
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
        default: return false;
        }
        const auto transfer = VariantData::from(normalized, nullptr);
        return write(slot.token, &transfer) != 0;
    }

private:
    static bool convert_int(const Rml::Variant& input, int& value) {
        using V = Rml::Variant;
        if (input.GetType() == V::STRING) {
            // RmlUi's String -> int conversion uses scanf, which does not check overflow.
            const auto& text = input.GetReference<Rml::String>();
            const auto end = text.data() + text.size();
            auto result = std::from_chars(text.data(), end, value);
            return result.ec == std::errc{} && result.ptr == end;
        }
        switch (input.GetType()) {
        case V::BOOL: case V::BYTE: case V::CHAR: case V::INT: case V::INT64:
        case V::UINT: case V::UINT64: case V::FLOAT: case V::DOUBLE: {
            double number = 0;
            if (!input.GetInto(number) || !std::isfinite(number) || std::trunc(number) != number ||
                number < (std::numeric_limits<int>::min)() || number > (std::numeric_limits<int>::max)()) return false;
            return input.GetInto(value);
        }
        default: return false;
        }
    }

    int kind;
    Read read;
    Write write;
};

} // namespace sharp
