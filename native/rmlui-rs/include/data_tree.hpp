#pragma once

// Included by data_model.hpp after DataValue. Per-definition indices, not managed pointers,
// cross the callback ABI. Struct members share their parent's index; arrays flatten indices.
class TreeScalar final : public Rml::VariableDefinition {
    DataValue value;
public:
    TreeScalar(const Callbacks& cb, int64_t token, int kind, bool writable)
        : VariableDefinition(Rml::DataVariableType::Scalar), value{kind, {}, 0, false, &cb, token, writable} {
        if (kind < 0 || kind > 2) throw std::invalid_argument("Invalid data tree scalar.");
    }
    static int index(void* ptr) { return int(reinterpret_cast<intptr_t>(ptr) - 1); }
    static void* address(int index) { return reinterpret_cast<void*>(intptr_t(index) + 1); }
    bool Get(void* ptr, Rml::Variant& result) override { return value.get(result, index(ptr)); }
    bool Set(void* ptr, const Rml::Variant& input) override {
        return value.writable && value.set(input, index(ptr));
    }
};

class TreeRegisteredScalar final : public Rml::VariableDefinition {
public:
    using Read = int (*)(int64_t, int, void*, int (*)(void*, const VariantData*) noexcept);
    using Write = int (*)(int64_t, int, const VariantData*);

    TreeRegisteredScalar(const RegisteredScalarDefinition& definition, int64_t token, Read read, Write write)
        : VariableDefinition(Rml::DataVariableType::Scalar), definition(definition), token(token), read(read), write(write) {
        if (!read) throw std::invalid_argument("Missing data tree scalar reader.");
    }

    bool Get(void* ptr, Rml::Variant& result) override {
        return definition.read_value(result, [&](Rml::Variant& value) {
            return read(token, TreeScalar::index(ptr), &value, VariantData::assign) != 0;
        });
    }

    bool Set(void* ptr, const Rml::Variant& input) override {
        return write && definition.write_value(input, [&](const VariantData* value) {
            return write(token, TreeScalar::index(ptr), value) != 0;
        });
    }

private:
    const RegisteredScalarDefinition& definition;
    int64_t token;
    Read read;
    Write write;
};

class TreeVariantScalar final : public Rml::VariableDefinition {
public:
    TreeVariantScalar(int64_t token, TreeRegisteredScalar::Read read, TreeRegisteredScalar::Write write)
        : VariableDefinition(Rml::DataVariableType::Scalar), token(token), read(read), write(write) {
        if (!read) throw std::invalid_argument("Missing data tree scalar reader.");
    }

    bool Get(void* ptr, Rml::Variant& result) override {
        return RegisteredScalarDefinition::read_variant(result, [&](Rml::Variant& value) {
            return read(token, TreeScalar::index(ptr), &value, VariantData::assign) != 0;
        });
    }

    bool Set(void* ptr, const Rml::Variant& input) override {
        return write && RegisteredScalarDefinition::write_variant(input, [&](const VariantData* value) {
            return write(token, TreeScalar::index(ptr), value) != 0;
        });
    }

private:
    int64_t token;
    TreeRegisteredScalar::Read read;
    TreeRegisteredScalar::Write write;
};

class TreeArray final : public Rml::VariableDefinition {
    DataValue count;
    DataValue start;
    Rml::UniquePtr<Rml::VariableDefinition> item;
public:
    TreeArray(const Callbacks& cb, int64_t count_token, int64_t start_token)
        : VariableDefinition(Rml::DataVariableType::Array),
          count{1, {}, 0, false, &cb, count_token, false},
          start{1, {}, 0, false, &cb, start_token, false} {}

    void set_item(Rml::UniquePtr<Rml::VariableDefinition> definition) {
        if (item) throw std::invalid_argument("Data tree array already has an item definition.");
        item = std::move(definition);
    }
    bool has_item() const { return bool(item); }
    int Size(void* ptr) override {
        return count.read(TreeScalar::index(ptr)) ? int(count.number) : 0;
    }
    Rml::DataVariable Child(void* ptr, const Rml::DataAddressEntry& address) override {
        const int size = Size(ptr);
        if (address.name == "size") return Rml::MakeLiteralIntVariable(size);
        if (!item || address.index < 0 || address.index >= size ||
            !start.read(TreeScalar::index(ptr))) return {};
        return {item.get(), TreeScalar::address(int(start.number) + address.index)};
    }
};

class DataTree {
    const Callbacks& callbacks;
    int64_t token;
    Rml::UniquePtr<Rml::VariableDefinition> root;
public:
    DataTree(const Callbacks& cb, int64_t token, Rml::UniquePtr<Rml::VariableDefinition> definition)
        : callbacks(cb), token(token), root(std::move(definition)) { refresh(); }
    Rml::DataVariable variable() { return {root.get(), TreeScalar::address(0)}; }
    void refresh() {
        if (!try_refresh()) throw std::runtime_error("Could not refresh the data tree.");
    }
    bool try_refresh() { return callbacks.list_size(token) >= 0; }
};
