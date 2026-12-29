# Validate each native Flex default and commit only a complete declaration.
function(sharp_guard_rmlui_flex_shorthand source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/PropertySpecification.cpp"
        "1f5b9c8eee8d4ee110b541601eeff6e317b245c65ab2b1361aff25fedc06b6c0" specification)

    string(REPLACE [=[#include "PropertyShorthandDefinition.h"
#include <algorithm>]=] [=[#include "PropertyShorthandDefinition.h"
#include "flex_shorthand.hpp"
#include <optional>
#include <algorithm>]=]
        specification "${specification}")
    string(REPLACE [=[namespace Rml {

static void SetShorthandPropertiesToPendingSubstitution]=] [=[namespace Rml {

namespace SharpFlexShorthand {
namespace {
thread_local uint64_t parser_failure_version = 0;
}
uint64_t ParserFailureVersion() noexcept { return parser_failure_version; }
void ReportParserFailure() noexcept { ++parser_failure_version; }
} // namespace SharpFlexShorthand

static void SetShorthandPropertiesToPendingSubstitution]=]
        specification "${specification}")
    string(REPLACE [=[	if (!shorthand_definition)
		return false;

	const SplitOption split_option =]=] [=[	if (!shorthand_definition)
		return false;

	const bool flex = shorthand_definition->type == ShorthandType::Flex;
	if (flex && shorthand_definition->items.size() != 3)
		return false;

	const SplitOption split_option =]=]
        specification "${specification}")
    string(REPLACE [=[	RMLUI_ASSERT(!property_values.empty());

	// Handle the special behavior of the flex shorthand first, otherwise it acts like 'FallThrough'.
	if (shorthand_definition->type == ShorthandType::Flex && !property_values.empty())
	{
		RMLUI_ASSERT(shorthand_definition->items.size() == 3);]=] [=[	if (flex && property_values.empty())
		return false;
	RMLUI_ASSERT(!property_values.empty());

	// Flex defaults and parsed longhands publish together only after a successful parse.
	std::optional<PropertyDictionary> staged;
	auto& parsed = flex ? staged.emplace() : dictionary;
	const uint64_t failure_version = flex ? SharpFlexShorthand::ParserFailureVersion() : 0;
	if (flex)
	{]=]
        specification "${specification}")
    string(REPLACE [=[			Property new_property;
			bool result = true;
			for (int i = 0; i < 3; i++)
			{
				auto& item = shorthand_definition->items[i];
				result &= item.property_definition->ParseValue(new_property, default_omitted_values[i]);
				dictionary.SetProperty(item.property_id, new_property);
			}
			(void)result;
			RMLUI_ASSERT(result);]=] [=[			for (int i = 0; i < 3; i++)
			{
				Property new_property;
				const auto& item = shorthand_definition->items[i];
				if (!item.property_definition->ParseValue(new_property, default_omitted_values[i]))
					return false;
				parsed.SetProperty(item.property_id, new_property);
			}]=]
        specification "${specification}")
    string(REPLACE [=[			dictionary.SetProperty(shorthand_definition->items[property_index].property_id, new_property);]=] [=[			parsed.SetProperty(shorthand_definition->items[property_index].property_id, new_property);]=]
        specification "${specification}")
    string(REPLACE [=[	return true;
}

void PropertySpecification::SetPropertyDefaults]=] [=[	if (flex)
	{
		if (SharpFlexShorthand::ParserFailureVersion() != failure_version)
			return false;
		for (const auto& [id, property] : parsed.GetProperties())
			dictionary.SetProperty(id, property);
	}
	return true;
}

void PropertySpecification::SetPropertyDefaults]=]
        specification "${specification}")

    sharp_write_guarded_rmlui_source("${output_core}/PropertySpecification.cpp" "${specification}"
        "86ec65acf605ab9b276033e704f93cf44cef07d82d205269c0d132eb1711986c")
endfunction()
