#include <RmlUi/Core/Types.h>
#include <RmlUi/Core/Matrix4.h>
#include <RmlUi/Core/Span.h>
#include <RmlUi/Core/StableVector.h>
#include <RmlUi/Core/Traits.h>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <iostream>

namespace {

void Require(bool condition, const char* message) {
    if (!condition) {
        std::cerr << message << '\n';
        std::exit(EXIT_FAILURE);
    }
}

void MatrixProxiesAndTranspose() {
    auto matrix = Rml::RowMajorMatrix4f::FromRows({1, 2, 3, 4}, {5, 6, 7, 8}, {9, 10, 11, 12}, {13, 14, 15, 16});

    auto packed_row = matrix.GetRow(1);
    auto strided_column = matrix.GetColumn(2);
    Require(packed_row[2] == 7 && strided_column[1] == 7, "The mutable row and column should access the same entry.");
    packed_row[3] = 18;
    strided_column[0] = 23;
    *matrix.data() = 31;

    const auto& view = matrix;
    Require(view.GetRow(1)[3] == 18 && view.GetColumn(3)[1] == 18, "The packed row write should be visible in both views.");
    Require(view.GetRow(0)[2] == 23 && view.GetColumn(2)[0] == 23, "The strided column write should be visible in both views.");
    Require(view.GetRow(0)[0] == 31, "Writing through data() should change the first matrix component.");

    const auto& transposed = view.Transpose();
    for (int row = 0; row < 4; ++row) {
        for (int column = 0; column < 4; ++column) {
            Require(transposed.GetRow(row)[column] == view.GetColumn(row)[column], "Transposing should exchange row and column indices.");
        }
    }
}

void StableVectorSlotAndReserveBehavior() {
    Rml::StableVector<int> values;
    Require(values.empty() && values.size() == 0, "A new StableVector should be empty.");

    values.reserve(4);
    const auto first = values.insert(10);
    const auto first_address = reinterpret_cast<std::uintptr_t>(&values[first]);
    const auto second = values.insert(20);
    Require(!values.empty() && values.size() == 2, "StableVector should count live entries.");
    Require(reinterpret_cast<std::uintptr_t>(&values[first]) == first_address && values[first] == 10,
        "Insertions within reserved capacity should preserve live entries and their addresses.");

    Require(values.erase(first) == 10 && values.size() == 1, "Erasing an entry should reduce the live count.");
    Require(values.insert(30) == first && values.size() == 2, "Inserting into a freed slot should restore the live count.");
    Require(values.erase(second) == 20, "The second entry should keep its index through slot reuse.");
    Require(values.erase(first) == 30 && values.empty() && values.size() == 0,
        "A vector containing only freed slots should report no live entries.");
    values.insert(35);
    values.clear();
    Require(values.empty() && values.size() == 0, "Clearing should remove live entries and freed slots.");
    Require(values.insert(40) == Rml::StableVectorIndex{0}, "Insertion after clearing should restart from the first slot.");
}

void EmptySpanDistinguishesZeroLengthStorage() {
    const int value = 42;
    const Rml::Span<const int> default_view;
    const Rml::Span<const int> empty_view(&value, 0);
    const Rml::Span<const int> populated_view(&value, 1);
    Require(default_view.empty(), "A default span should be empty.");
    Require(empty_view.data() == &value && empty_view.empty(), "A zero-length span should be empty even with non-null storage.");
    Require(!populated_view.empty() && populated_view[0] == 42, "A span with one item should be nonempty.");
}

struct NamedBase {
    virtual ~NamedBase() = default;
};

struct NamedDerived final : NamedBase {};

void NativeTypeIdentityAndNames() {
    const auto base_id = Rml::Family<NamedBase>::Id();
    const auto derived_id = Rml::Family<NamedDerived>::Id();
    Require(base_id != derived_id, "Different types should have distinct family IDs in the same binary.");
    Require(base_id == Rml::Family<NamedBase>::Id() && derived_id == Rml::Family<NamedDerived>::Id(),
        "Repeated family ID queries for the same type should return the same value.");

    const NamedDerived derived;
    const NamedBase& base_view = derived;
#ifdef RMLUI_HAS_RTTI
    Require(std::strcmp(rmlui_type_name<NamedBase>(), typeid(NamedBase).name()) == 0,
        "The template form should return the name of the specified type.");
    Require(std::strcmp(rmlui_type_name(base_view), typeid(NamedDerived).name()) == 0,
        "The instance form should return the dynamic type name for a polymorphic reference.");
#else
    Require(std::strcmp(rmlui_type_name<NamedBase>(), "(type name unavailable)") == 0,
        "The template form should report unavailable type names when RTTI is disabled.");
    Require(std::strcmp(rmlui_type_name(base_view), "(type name unavailable)") == 0,
        "The instance form should report unavailable type names when RTTI is disabled.");
#endif
}

} // namespace

int main() {
    MatrixProxiesAndTranspose();
    StableVectorSlotAndReserveBehavior();
    EmptySpanDistinguishesZeroLengthStorage();
    NativeTypeIdentityAndNames();
    return EXIT_SUCCESS;
}
