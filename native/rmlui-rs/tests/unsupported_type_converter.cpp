#include <RmlUi/Core/TypeConverter.h>

namespace {

struct UnsupportedType {};

bool RejectsUnsupportedTypeToString() {
    Rml::String value;
    return Rml::TypeConverter<UnsupportedType, Rml::String>::Convert(UnsupportedType{}, value);
}

} // namespace

int main() {
    return RejectsUnsupportedTypeToString();
}
