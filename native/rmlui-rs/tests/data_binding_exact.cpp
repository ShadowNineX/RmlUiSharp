#include <RmlUi/Core.h>
#include <RmlUi/Core/DataModelHandle.h>
#include <RmlUi/Core/DataTypeRegister.h>
#include <RmlUi/Core/DataVariable.h>
#include <algorithm>
#include <cstdlib>
#include <iostream>
#include <limits>

namespace {

// The fixture updates the DOM without rendering. A render call would invalidate that assumption.
[[noreturn]] void reject_render_call(const char* operation) {
    std::cerr << "The data binding fixture unexpectedly requested " << operation << ".\n";
    std::exit(EXIT_FAILURE);
}

class FixtureRenderer final : public Rml::RenderInterface {
public:
    Rml::CompiledGeometryHandle CompileGeometry(Rml::Span<const Rml::Vertex>, Rml::Span<const int>) override {
        reject_render_call("geometry compilation");
    }

    void RenderGeometry(Rml::CompiledGeometryHandle, Rml::Vector2f, Rml::TextureHandle) override {
        reject_render_call("a geometry draw");
    }

    void ReleaseGeometry(Rml::CompiledGeometryHandle) override { reject_render_call("geometry release"); }
    Rml::TextureHandle LoadTexture(Rml::Vector2i&, const Rml::String&) override { reject_render_call("texture loading"); }
    Rml::TextureHandle GenerateTexture(Rml::Span<const Rml::byte>, Rml::Vector2i) override { reject_render_call("texture generation"); }
    void ReleaseTexture(Rml::TextureHandle) override { reject_render_call("texture release"); }
    void EnableScissorRegion(bool) override { reject_render_call("a scissor state change"); }
    void SetScissorRegion(Rml::Rectanglei) override { reject_render_call("a scissor rectangle change"); }
};

void require(bool condition, const char* message) {
    if (!condition) {
        std::cerr << message << '\n';
        std::exit(EXIT_FAILURE);
    }
}

bool reads_int(const Rml::DataVariable& variable, int expected) {
    Rml::Variant result;
    return variable && variable.Get(result) && result.GetType() == Rml::Variant::INT && result.Get<int>() == expected;
}

struct EncodedScalar {
    int value = 0;
};

struct CustomScalar {
    int value = 0;
};

class CustomScalarDefinition final : public Rml::VariableDefinition {
public:
    CustomScalarDefinition() : VariableDefinition(Rml::DataVariableType::Scalar) {}

    // Rml::VariableDefinition passes the backing value through an untyped pointer.
    bool Get(void* ptr, Rml::Variant& result) override { // sonda-ignore: cpp/void-pointer
        const auto* value = static_cast<const CustomScalar*>(ptr);
        if (!value || value->value > (std::numeric_limits<int>::max)() - 10) return false;
        result = value->value + 10;
        return true;
    }

    bool Set(void* ptr, const Rml::Variant& input) override { // sonda-ignore: cpp/void-pointer
        if (!ptr || input.GetType() != Rml::Variant::INT) return false;
        const auto value = input.Get<int>();
        if (value < (std::numeric_limits<int>::min)() + 10) return false;
        static_cast<CustomScalar*>(ptr)->value = value - 10;
        return true;
    }
};

struct Row {
    int field = 1;
    int computed = 2;
    int by_pointer = 3;
    Rml::Vector<int> values{4, 5};

    int ReadComputed() { return computed; }
    void WriteComputed(int value) { computed = value; }
    int* GetPointer() { return &by_pointer; }
    Rml::Vector<int>& GetValues() { return values; }
};

void VerifiesTypedRegistrationsAndMembers(Rml::Context& context) {
    Row row;
    auto constructor = context.CreateDataModel("typed");
    require(bool(constructor), "Could not create typed data model.");
    require(constructor.RegisterArray<Rml::Vector<int>>(), "Could not register the array type.");
    auto members = constructor.RegisterStruct<Row>();
    require(bool(members), "Could not register the struct type.");
    require(members.RegisterMember("field", &Row::field), "Could not register a member field.");
    require(members.RegisterMember("read_only", &Row::ReadComputed), "Could not register a member getter that returns by value.");
    require(members.RegisterMember("computed", &Row::ReadComputed, &Row::WriteComputed), "Could not register a getter/setter pair.");
    require(members.RegisterMember("pointer", &Row::GetPointer), "Could not register a member getter that returns a pointer.");
    require(members.RegisterMember("values", &Row::GetValues), "Could not register an array getter that returns a reference.");
    require(constructor.Bind("row", &row), "Could not bind a registered struct.");

    auto* types = constructor.GetDataTypeRegister();
    auto* row_definition = types->GetDefinition<Row>();
    auto* pointer_definition = types->GetDefinition<Row*>();
    require(row_definition && pointer_definition && row_definition != pointer_definition &&
            pointer_definition == types->GetDefinition<Row*>(), "Typed registry did not retain the pointer wrapper.");
    Row* row_pointer = &row;
    const Rml::DataVariable variable(pointer_definition, &row_pointer);
    require(Rml::Detail::DataVariableAccessor::GetDefinition(variable) == pointer_definition,
        "The variable accessor did not return this variable's definition.");

    auto field = variable.Child(Rml::String("field"));
    require(reads_int(field, 1) && field.Set(Rml::Variant(11)) && row.field == 11,
        "Pointer-to-field definition did not read and write the current object.");
    auto read_only = variable.Child(Rml::String("read_only"));
    require(reads_int(read_only, 2) && !read_only.Set(Rml::Variant(12)) && row.computed == 2,
        "The by-value getter was not read-only.");
    auto computed = variable.Child(Rml::String("computed"));
    require(reads_int(computed, 2) && computed.Set(Rml::Variant(12)) && row.computed == 12 && reads_int(read_only, 12),
        "The member getter/setter pair did not read and write the current object.");
    auto pointer = variable.Child(Rml::String("pointer"));
    require(reads_int(pointer, 3) && pointer.Set(Rml::Variant(13)) && row.by_pointer == 13,
        "The member getter did not expose its pointed-to scalar.");
    auto array = variable.Child(Rml::String("values"));
    require(array && array.Size() == 2 && reads_int(array.Child(1), 5), "The registered array did not expose its length and elements.");

    auto fields = row_definition->ReflectMemberNames();
    auto pointer_fields = pointer_definition->ReflectMemberNames();
    std::sort(fields.begin(), fields.end());
    std::sort(pointer_fields.begin(), pointer_fields.end());
    const Rml::StringList expected_names{"computed", "field", "pointer", "read_only", "values"};
    require(fields == expected_names && pointer_fields == expected_names,
        "Reflection did not return the registered fields through both the struct and pointer definitions.");
    require(context.RemoveDataModel("typed"), "Could not remove typed data model.");
}

void VerifiesCustomAndScalarDefinitions(Rml::Context& context) {
    EncodedScalar encoded{3};
    CustomScalar custom{4};
    auto constructor = context.CreateDataModel("definitions");
    require(bool(constructor), "Could not create definition data model.");
    require(constructor.RegisterScalar<EncodedScalar>(
                [](const EncodedScalar& value, Rml::Variant& result) { result = value.value * 2; },
                [](EncodedScalar& value, const Rml::Variant& input) { value.value = input.Get<int>() / 2; }),
        "Could not register a custom scalar codec.");
    auto definition = Rml::MakeUnique<CustomScalarDefinition>();
    const auto* expected_definition = definition.get();
    require(constructor.RegisterCustomDataVariableDefinition<CustomScalar>(std::move(definition)),
        "Could not register a custom definition.");
    require(!constructor.RegisterCustomDataVariableDefinition<CustomScalar>(Rml::MakeUnique<CustomScalarDefinition>()),
        "The registry accepted a duplicate definition.");
    require(constructor.Bind("encoded", &encoded) && constructor.Bind("custom", &custom),
        "Could not bind the registered scalar types.");

    auto* types = constructor.GetDataTypeRegister();
    auto* custom_definition = types->GetDefinition<CustomScalar>();
    require(custom_definition == expected_definition, "Registered type lookup did not preserve the original definition.");
    Rml::DataVariable custom_variable(custom_definition, &custom);
    require(reads_int(custom_variable, 14) && custom_variable.Set(Rml::Variant(24)) && custom.value == 14 &&
            !custom_variable.Set(Rml::Variant(Rml::String("x"))) &&
            !custom_variable.Set(Rml::Variant((std::numeric_limits<int>::min)())) && custom.value == 14,
        "Custom definition did not map and validate values.");
    custom.value = (std::numeric_limits<int>::max)();
    Rml::Variant overflow;
    require(!custom_variable.Get(overflow), "Custom definition accepted a value whose projection overflows.");

    Rml::DataVariable encoded_variable(types->GetDefinition<EncodedScalar>(), &encoded);
    require(reads_int(encoded_variable, 6) && encoded_variable.Set(Rml::Variant(20)) && encoded.value == 10,
        "The registered scalar codec did not invoke both callbacks.");
    int builtin = 5;
    Rml::DataVariable builtin_variable(types->GetDefinition<int>(), &builtin);
    require(reads_int(builtin_variable, 5) && builtin_variable.Set(Rml::Variant(25)) && builtin == 25,
        "The built-in scalar definition did not read and write the backing value.");
    require(context.RemoveDataModel("definitions"), "Could not remove definition data model.");
}

struct Commands {
    int calls = 0;
    int argument = 0;
    Rml::EventId event_id = Rml::EventId::Invalid;

    void Capture(Rml::DataModelHandle model, Rml::Event& event, const Rml::VariantList& arguments) {
        require(bool(model) && arguments.size() == 1, "Member callback received an invalid model or argument list.");
        ++calls;
        argument = arguments[0].Get<int>();
        event_id = event.GetId();
        model.DirtyVariable("computed");
    }
};

void VerifiesFunctionAndMemberCallback(Rml::Context& context) {
    Commands commands;
    int computed = 4;
    auto constructor = context.CreateDataModel("functions");
    require(bool(constructor), "Could not create function data model.");
    require(constructor.BindFunc("computed", [&computed](Rml::Variant& result) { result = computed; },
                [&computed](const Rml::Variant& input) { computed = input.Get<int>(); }), "Could not bind the get/set function pair.");
    require(constructor.BindEventCallback("capture", &Commands::Capture, &commands), "Could not bind the member callback.");

    auto* document = context.LoadDocumentFromMemory(R"rml(<rml><body><div data-model="functions">
        <div id="status" data-attr-title="computed"></div>
        <div id="action" data-event-click="computed = computed + 6; capture(computed)"></div>
        </div></body></rml>)rml");
    require(document != nullptr, "Could not load the function binding document.");
    document->Show();
    context.Update();
    auto* status = document->GetElementById("status");
    auto* action = document->GetElementById("action");
    require(status && action && status->GetAttribute<Rml::String>("title", {}) == "4", "The function getter did not render the initial value.");
    action->DispatchEvent(Rml::EventId::Click, {});
    require(computed == 10 && commands.calls == 1 && commands.argument == 10 && commands.event_id == Rml::EventId::Click,
        "A native assignment and member callback did not receive the current values in order.");
    context.Update();
    require(status->GetAttribute<Rml::String>("title", {}) == "10", "The function getter did not render the assigned value.");
    document->Close();
    context.Update();
    require(context.RemoveDataModel("functions"), "Could not remove function data model.");
}

} // namespace

int main() {
    FixtureRenderer renderer;
    Rml::SetRenderInterface(&renderer);
    require(Rml::Initialise(), "Could not initialise RmlUi.");
    auto* context = Rml::CreateContext("data-binding-exact", {160, 120});
    require(context != nullptr, "Could not create a data binding context.");
    VerifiesTypedRegistrationsAndMembers(*context);
    VerifiesCustomAndScalarDefinitions(*context);
    VerifiesFunctionAndMemberCallback(*context);
    Rml::Shutdown();
    return EXIT_SUCCESS;
}
