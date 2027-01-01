#include <RmlUi/Core.h>
#include <RmlUi/Core/Animation.h>
#include <RmlUi/Core/StreamMemory.h>
#include <RmlUi/Core/StringUtilities.h>

#include <cstdio>
#include <cstdlib>

namespace {

void Require(bool condition, const char* message)
{
    if (!condition)
    {
        std::fprintf(stderr, "foundation parity: %s\n", message);
        std::exit(1);
    }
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
    const char input[] = {'a', 'b', '\0', 'x', '\0'};
    Require(stream.Write(input) == 2, "Write(const char*) stops at the first NUL");
    Require(stream.Length() == 2 && stream.Tell() == 2, "Write(const char*) updates length and position");
    Require(stream.Seek(0, SEEK_SET), "seek to the written text");
    char output[3] = {};
    Require(stream.Read(output, sizeof(output)) == 2 && Rml::String(output) == "ab", "Write(const char*) stores only the requested text");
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
    char buffer[] = "bridge";
    char* source = buffer;
    Rml::String destination;
    Require(Rml::TypeConverter<char*, Rml::String>::Convert(source, destination) && destination == "bridge", "mutable C string conversion copies text");
    buffer[0] = 'f';
    Require(destination == "bridge", "the converted string owns its text");
}

void VoidPointerConversion()
{
    int payload = 42;
    void* source = &payload;
    char expected[64] = {};
    std::snprintf(expected, sizeof(expected), "%p", source);
    Rml::String destination;
    Require(Rml::TypeConverter<void*, Rml::String>::Convert(source, destination) && destination == expected,
        "void pointer conversion formats the address");
}

void ScriptPointerConversion()
{
    Rml::Element element("div");
    Rml::ScriptInterface* source = &element;
    char expected[64] = {};
    std::snprintf(expected, sizeof(expected), "%p", static_cast<void*>(source));
    Rml::String destination;
    Require(Rml::TypeConverter<Rml::ScriptInterface*, Rml::String>::Convert(source, destination) && destination == expected,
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
    Require(Rml::Initialise(), "RmlUi initialization");
    StreamClose();
    StreamWriteCString();
    StreamTruncate();
    StringReplace();
    Utf8ByteCount();
    StringViewEmpty();
    TweenReverse();
    VariantClear();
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
