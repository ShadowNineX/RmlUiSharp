#include <RmlUi/Core.h>
#include <RmlUi/Core/Animation.h>
#include <RmlUi/Core/Factory.h>
#include <RmlUi/Core/FileInterface.h>
#include <RmlUi/Core/StreamMemory.h>
#include <RmlUi/Core/StringUtilities.h>
#include <RmlUi/Core/StyleSheet.h>
#include <RmlUi/Core/StyleSheetContainer.h>

#include <array>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <limits>
#include <string_view>

namespace {

[[noreturn]] void Fail(const char* message)
{
    std::fprintf(stderr, "foundation parity: %s\n", message);
    std::exit(1);
}

void Require(bool condition, const char* message)
{
    if (!condition) Fail(message);
}

constexpr std::string_view StylePath = "virtual/foundation.rcss";
constexpr std::string_view StyleContents = "@keyframes pulse { from { opacity: 0.25; } to { opacity: 0.75; } }";

class FixtureFileInterface final : public Rml::FileInterface {
public:
    Rml::FileHandle Open(const Rml::String& path) override
    {
        Require(path == StylePath && !is_open, "Factory opens the expected stylesheet once");
        Require(stream.Seek(0, SEEK_SET), "rewind stylesheet data upon Open");
        is_open = true;
        ++open_count;
        return handle;
    }

    void Close(Rml::FileHandle file) override
    {
        CheckHandle(file);
        is_open = false;
        ++close_count;
    }

    // Rml::FileInterface supplies an untyped buffer paired with its length.
    size_t Read(void* buffer, size_t size, Rml::FileHandle file) override // sonda-ignore: cpp/void-pointer
    {
        CheckHandle(file);
        const size_t count = stream.Read(buffer, size);
        bytes_read += count;
        return count;
    }

    bool Seek(Rml::FileHandle file, long offset, int origin) override
    {
        CheckHandle(file);
        return stream.Seek(offset, origin);
    }

    size_t Tell(Rml::FileHandle file) override
    {
        CheckHandle(file);
        return stream.Tell();
    }

    unsigned open_count = 0;
    unsigned close_count = 0;
    size_t bytes_read = 0;

private:
    void CheckHandle(Rml::FileHandle file) const
    {
        Require(file == handle && is_open, "file callbacks receive the active stylesheet handle");
    }

    static constexpr Rml::FileHandle handle = 1;
    Rml::StreamMemory stream{reinterpret_cast<const Rml::byte*>(StyleContents.data()), StyleContents.size()};
    bool is_open = false;
};

FixtureFileInterface& StyleFile()
{
    static FixtureFileInterface file;
    return file;
}

class FixtureRenderInterface final : public Rml::RenderInterface {
public:
    Rml::CompiledGeometryHandle CompileGeometry(Rml::Span<const Rml::Vertex>, Rml::Span<const int>) override
    {
        Fail("stylesheet compilation unexpectedly compiled geometry");
    }

    void RenderGeometry(Rml::CompiledGeometryHandle, Rml::Vector2f, Rml::TextureHandle) override
    {
        Fail("stylesheet compilation unexpectedly rendered geometry");
    }

    void ReleaseGeometry(Rml::CompiledGeometryHandle) override { Fail("unexpected geometry release"); }
    Rml::TextureHandle LoadTexture(Rml::Vector2i&, const Rml::String&) override { Fail("unexpected texture load"); }
    Rml::TextureHandle GenerateTexture(Rml::Span<const Rml::byte>, Rml::Vector2i) override { Fail("unexpected texture generation"); }
    void ReleaseTexture(Rml::TextureHandle) override { Fail("unexpected texture release"); }
    void EnableScissorRegion(bool) override { Fail("unexpected scissor change"); }
    void SetScissorRegion(Rml::Rectanglei) override { Fail("unexpected scissor bounds"); }
};

void FactoryLoadsStyleSheetViaFileInterface()
{
    const auto stylesheet = Rml::Factory::InstanceStyleSheetFile(Rml::String(StylePath));
    Require(stylesheet != nullptr, "Factory loads a stylesheet through the file interface");
    const auto& file = StyleFile();
    Require(file.open_count == 1 && file.close_count == 1, "Factory balances exactly one Open and Close");
    Require(file.bytes_read == StyleContents.size(), "Factory reads the virtual stylesheet bytes");

    auto* context = Rml::CreateContext("foundation-stylesheet", {160, 120});
    Require(context != nullptr, "create a context to compile the loaded stylesheet");
    Require(stylesheet->UpdateCompiledStyleSheet(context), "compile the stylesheet from the virtual file");
    const auto* compiled = stylesheet->GetCompiledStyleSheet();
    Require(compiled != nullptr, "retrieve the compiled stylesheet");
    const auto* keyframes = compiled->GetKeyframes("pulse");
    Require(keyframes && keyframes->blocks.size() == 2, "the named animation has two parsed keyframes");
    const auto* start = keyframes->blocks[0].properties.GetProperty(Rml::PropertyId::Opacity);
    const auto* end = keyframes->blocks[1].properties.GetProperty(Rml::PropertyId::Opacity);
    Require(start && start->unit == Rml::Unit::NUMBER && start->Get<float>() == 0.25f, "the first parsed keyframe has the expected opacity");
    Require(end && end->unit == Rml::Unit::NUMBER && end->Get<float>() == 0.75f, "the last parsed keyframe has the expected opacity");
    Require(Rml::RemoveContext("foundation-stylesheet"), "remove the stylesheet compilation context");
}

void StreamClose()
{
    Rml::StreamMemory memory(16);
    memory.SetSourceURL(Rml::URL("fixtures/foundation"));
    Rml::Stream& stream = memory;
    Require(stream.GetStreamMode() == (Rml::Stream::MODE_READ | Rml::Stream::MODE_WRITE), "stream mode before Close");
    stream.Close();
    Require(stream.GetStreamMode() == 0, "Close clears stream mode");
}

void StreamWriteCString()
{
    Rml::StreamMemory memory(16);
    Rml::Stream& stream = memory;
    const std::array input{'a', 'b', '\0', 'x', '\0'};
    Require(stream.Write(input.data()) == 2, "Write(const char*) stops at the first NUL");
    Require(stream.Length() == 2 && stream.Tell() == 2, "Write(const char*) updates length and position");
    Require(stream.Seek(0, SEEK_SET), "seek to the written text");
    std::array<char, 3> output{};
    Require(stream.Read(output.data(), output.size()) == 2 && Rml::String(output.data()) == "ab", "Write(const char*) stores only the requested text");
}

void StreamTruncate()
{
    Rml::StreamMemory memory(16);
    Rml::Stream& stream = memory;
    Require(stream.Write("abcde") == 5 && stream.Seek(1, SEEK_SET), "prepare data and position for Truncate");
    Require(stream.Truncate(8) == 0 && stream.Length() == 5 && stream.Tell() == 1, "Truncate beyond length leaves the stream unchanged");
    Require(stream.Truncate(3) == 2 && stream.Length() == 3 && stream.Tell() == 3, "Truncate reports bytes removed and moves to the new end");
    Require(stream.Seek(0, SEEK_SET), "seek to the retained bytes");
    Rml::String output;
    Require(stream.Read(output, 5) == 3 && output == "abc", "Truncate keeps the prefix");
}

void StringReplace()
{
    const Rml::String search = "\xc3\xa9";
    const Rml::String subject = search + "-" + search + "-" + search;
    const Rml::String replacement = search + "!";
    const Rml::String expected = replacement + "-" + replacement + "-" + replacement;
    Require(Rml::StringUtilities::Replace(subject, search, replacement) == expected, "Replace processes repeated UTF-8 substrings once");
    Require(Rml::StringUtilities::Replace(subject, Rml::String("missing"), replacement) == subject, "Replace preserves a subject with no match");
    Require(subject == "\xc3\xa9-\xc3\xa9-\xc3\xa9", "Replace preserves the original subject");
}

void Utf8ByteCount()
{
    using Rml::StringUtilities::BytesUTF8;
    Require(BytesUTF8(static_cast<Rml::Character>(0x7f)) == 1, "one-byte UTF-8 boundary");
    Require(BytesUTF8(static_cast<Rml::Character>(0x80)) == 2 && BytesUTF8(static_cast<Rml::Character>(0x7ff)) == 2, "two-byte UTF-8 boundaries");
    Require(BytesUTF8(static_cast<Rml::Character>(0x800)) == 3 && BytesUTF8(static_cast<Rml::Character>(0xffff)) == 3, "three-byte UTF-8 boundaries");
    Require(BytesUTF8(static_cast<Rml::Character>(0x10000)) == 4 && BytesUTF8(static_cast<Rml::Character>(0x10ffff)) == 4, "four-byte UTF-8 boundaries");
}

void StringViewEmpty()
{
    const Rml::String text = "sample";
    const Rml::StringView full(text);
    const Rml::StringView empty_slice(text, 2, 0);
    const Rml::StringView empty_literal("");
    Require(!full.empty() && full.size() == text.size(), "a nonempty StringView reports its size");
    Require(empty_slice.empty() && empty_literal.empty(), "zero-length StringViews report empty");
}

void TweenReverse()
{
    Rml::Tween tween(Rml::Tween::Quadratic, Rml::Tween::In);
    Require(tween(0.25f) == 0.0625f, "quadratic In before reverse");
    tween.reverse();
    Require(tween == Rml::Tween(Rml::Tween::Quadratic, Rml::Tween::Out) && tween(0.25f) == 0.4375f, "reverse changes quadratic In to Out");
    tween.reverse();
    Require(tween == Rml::Tween(Rml::Tween::Quadratic, Rml::Tween::In) && tween(0.25f) == 0.0625f, "reversing twice restores the direction");
}

void VariantClear()
{
    Rml::Variant value(Rml::String(256, 'x'));
    Require(value.GetType() == Rml::Variant::STRING, "Variant starts with an owned string");
    value.Clear();
    Require(value.GetType() == Rml::Variant::NONE, "Clear removes the active type");
    Rml::String output = "untouched";
    Require(!value.GetInto(output) && output == "untouched", "cleared Variant does not overwrite the destination");
    value.Clear();
    value = 42;
    Require(value.Get<int>() == 42, "a cleared Variant can hold a new value");
}

template <typename Source, typename Destination>
void CheckFloatingIntegerBounds()
{
    using Converter = Rml::TypeConverter<Source, Destination>;
    using SourceLimits = std::numeric_limits<Source>;
    using DestinationLimits = std::numeric_limits<Destination>;
    const Source upper = std::ldexp(Source(1), DestinationLimits::digits);
    const Source last_representable = std::nextafter(upper, Source(0));
    Destination value = 17;
    for (Source invalid : {upper, SourceLimits::quiet_NaN(), SourceLimits::infinity(), -SourceLimits::infinity()})
        Require(!Converter::Convert(invalid, value) && value == 17, "undefined conversion does not change the destination");

    Require(Converter::Convert(last_representable, value) && value == static_cast<Destination>(last_representable),
        "the largest source value below the upper bound converts");
    Require(Converter::Convert(Source(7.75), value) && value == 7, "the converter truncates finite fractions");
    if constexpr (DestinationLimits::is_signed)
    {
        Require(!Converter::Convert(Source(-2) * upper, value) && value == 7, "signed conversion rejects an out-of-range negative number");
        Require(Converter::Convert(-upper, value) && value == DestinationLimits::min(), "signed conversion accepts the exact lower bound");
        Require(Converter::Convert(Source(-7.75), value) && value == -7, "signed conversion truncates negative fractions toward zero");
    }
    else
    {
        Require(!Converter::Convert(Source(-1), value) && value == 7, "unsigned conversion rejects negative integral values");
        Require(Converter::Convert(Source(-0.75), value) && value == 0, "unsigned conversion accepts negative fractions that truncate to zero");
    }
}

template <typename Source>
void CheckFloatingIntegerDestinations()
{
    CheckFloatingIntegerBounds<Source, int>();
    CheckFloatingIntegerBounds<Source, unsigned int>();
    CheckFloatingIntegerBounds<Source, long>();
    CheckFloatingIntegerBounds<Source, unsigned long>();
    CheckFloatingIntegerBounds<Source, long long>();
    CheckFloatingIntegerBounds<Source, unsigned long long>();
}

void FloatingIntegerConversions()
{
    CheckFloatingIntegerDestinations<float>();
    CheckFloatingIntegerDestinations<double>();
    const double lower = static_cast<double>(std::numeric_limits<int>::min());
    int value = 0;
    Require(Rml::TypeConverter<double, int>::Convert(lower - 0.75, value) && value == std::numeric_limits<int>::min(),
        "a fraction past the signed minimum can truncate into range");
    bool flag = false;
    Require(Rml::TypeConverter<double, bool>::Convert(std::numeric_limits<double>::quiet_NaN(), flag) && flag,
        "floating boolean conversion keeps its existing nonzero rule");
    const Rml::Variant invalid(std::numeric_limits<double>::quiet_NaN());
    Require(invalid.Get<int>(-1) == -1, "an invalid floating-point variant uses the integer fallback");
}

void TransitionListConversion()
{
    const Rml::Transition transition{Rml::PropertyId::Opacity, Rml::Tween(Rml::Tween::Quadratic, Rml::Tween::In), 1.0f, 0.25f, 0.5f};
    const Rml::TransitionList source(false, false, {transition});
    Rml::TransitionList destination;
    Require(Rml::TypeConverter<Rml::TransitionList, Rml::TransitionList>::Convert(source, destination) && destination == source,
        "TransitionList conversion preserves flags and transition data");
    destination.transitions.front().duration = 2.0f;
    Require(source.transitions.front() == transition, "TransitionList conversion copies its entries");
}

void AnimationListConversion()
{
    const Rml::Animation animation{1.0f, Rml::Tween(Rml::Tween::Quadratic, Rml::Tween::Out), 0.25f, true, true, 3, "pulse"};
    const Rml::AnimationList source{animation};
    Rml::AnimationList destination;
    Require(Rml::TypeConverter<Rml::AnimationList, Rml::AnimationList>::Convert(source, destination) && destination == source,
        "AnimationList conversion preserves animation data");
    destination.front().name = "changed";
    Require(source.front() == animation, "AnimationList conversion copies its entries");
}

void MutableCStringConversion()
{
    std::array buffer{'b', 'r', 'i', 'd', 'g', 'e', '\0'};
    char* source = buffer.data();
    Rml::String destination;
    Require(Rml::TypeConverter<char*, Rml::String>::Convert(source, destination) && destination == "bridge", "mutable C string conversion copies text");
    buffer[0] = 'f';
    Require(destination == "bridge", "the converted string owns its text");
}

void VoidPointerConversion()
{
    int payload = 42;
    void* source = &payload;
    std::array<char, 64> expected{};
    std::snprintf(expected.data(), expected.size(), "%p", source);
    Rml::String destination;
    Require(Rml::TypeConverter<void*, Rml::String>::Convert(source, destination) && destination == expected.data(),
        "void pointer conversion formats the address");
}

void ScriptPointerConversion()
{
    Rml::Element element("div");
    Rml::ScriptInterface* source = &element;
    std::array<char, 64> expected{};
    std::snprintf(expected.data(), expected.size(), "%p", static_cast<void*>(source));
    Rml::String destination;
    Require(Rml::TypeConverter<Rml::ScriptInterface*, Rml::String>::Convert(source, destination) && destination == expected.data(),
        "script pointer conversion formats the script object address");
}

void ObserverReset()
{
    auto element = Rml::MakeUnique<Rml::Element>("div");
    auto first = element->GetObserverPtr();
    auto second = first;
    Require(first.get() == element.get() && second.get() == element.get(), "both observers see the live element");
    first.reset();
    Require(!first && second.get() == element.get(), "reset clears only the selected observer");
    first.reset();
    element.reset();
    Require(!second, "the remaining observer expires when the element is destroyed");
    second.reset();
    Require(second.get() == nullptr, "reset accepts an expired observer");
}

void PropertySetSize()
{
    Rml::PropertyIdSet set;
    Require(set.Size() == 0, "an empty property set has size zero");
    set.Insert(Rml::PropertyId::Width);
    set.Insert(Rml::PropertyId::Width);
    set.Insert(Rml::PropertyId::Height);
    Require(set.Size() == 2, "Size counts distinct property IDs");
    set.Erase(Rml::PropertyId::Width);
    Require(set.Size() == 1 && set.Contains(Rml::PropertyId::Height), "Size reflects erasure");
    set.Clear();
    Require(set.Size() == 0, "Size reflects Clear");
}

void InvalidRenderHandle()
{
    const Rml::Geometry geometry;
    Require(Rml::Geometry::InvalidHandle() == Rml::StableVectorIndex::Invalid, "Geometry exposes the configured invalid handle");
    Require(!geometry, "default Geometry has no resource");
}

} // namespace

int main()
{
    FixtureRenderInterface renderer;
    Rml::SetRenderInterface(&renderer);
    Rml::SetFileInterface(&StyleFile());
    Require(Rml::Initialise(), "RmlUi initialization");
    FactoryLoadsStyleSheetViaFileInterface();
    StreamClose();
    StreamWriteCString();
    StreamTruncate();
    StringReplace();
    Utf8ByteCount();
    StringViewEmpty();
    TweenReverse();
    VariantClear();
    FloatingIntegerConversions();
    TransitionListConversion();
    AnimationListConversion();
    MutableCStringConversion();
    VoidPointerConversion();
    ScriptPointerConversion();
    ObserverReset();
    PropertySetSize();
    InvalidRenderHandle();
    Rml::Shutdown();
    return 0;
}
