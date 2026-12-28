# Keep the native attachment path and pinned factories. Explicit calls reuse the
# same loop and consult per-attachment state before instantiating each binding.
function(sharp_guard_rmlui_binding_application source_core output_core)
    sharp_read_pinned_rmlui_source("${source_core}/ElementUtilities.cpp"
        "6ab24c4e02d5c0d3ce4bd2cd935af19d045576619377fbd5602c39458b387929" utilities)
    sharp_read_pinned_rmlui_source("${source_core}/DataModel.cpp"
        "faee512d6bb538d671ad2fd50716b72544b24045f11c9494f88c024c4fc19ec3" model)

    string(REPLACE [=[#include <limits>]=] [=[#include "data_binding_apply.hpp"
#include <limits>
#include <unordered_map>]=] utilities "${utilities}")

    string(REPLACE [=[bool ElementUtilities::ApplyDataViewsControllers(Element* element)]=] [=[namespace {

enum BindingKind : unsigned { AttachedView = 1, AttachedController = 2 };

struct BindingApplications {
	std::unordered_map<String, unsigned> attributes;
	bool structural = false;
};

std::unordered_map<Element*, BindingApplications> binding_applications;

bool ApplyElementBindings(Element* element, bool incremental)]=] utilities "${utilities}")

    string(REPLACE [=[	struct ViewControllerInitializer {
		String type;]=] [=[	const auto prior = binding_applications.find(element);
	if (incremental && prior != binding_applications.end() && prior->second.structural)
		return false;

	struct ViewControllerInitializer {
		String attribute_name;
		bool structural = false;
		String type;]=] utilities "${utilities}")

    string(REPLACE [=[			ViewControllerInitializer initializer;]=] [=[			const bool structural = Factory::IsStructuralDataView(type_name);
			// A late structural view could suppress active bindings or recreate existing children.
			if (incremental && structural)
				continue;

			unsigned attached = 0;
			if (incremental && prior != binding_applications.end())
			{
				const auto found = prior->second.attributes.find(name);
				if (found != prior->second.attributes.end())
					attached = found->second;
			}

			ViewControllerInitializer initializer;
			initializer.attribute_name = name;]=] utilities "${utilities}")

    string(REPLACE [=[			if (DataViewPtr view = Factory::InstanceDataView(type_name, element))
				initializer.view = std::move(view);

			if (DataControllerPtr controller = Factory::InstanceDataController(type_name, element))
				initializer.controller = std::move(controller);]=] [=[			if (!(attached & AttachedView))
				initializer.view = Factory::InstanceDataView(type_name, element);
			if (!(attached & AttachedController))
				initializer.controller = Factory::InstanceDataController(type_name, element);]=] utilities "${utilities}")

    string(REPLACE [=[				if (Factory::IsStructuralDataView(type_name))
				{]=] [=[				if (structural)
				{
					initializer.structural = true;]=] utilities "${utilities}")

    string(REPLACE [=[		DataControllerPtr& controller = initializer.controller;]=] [=[		DataControllerPtr& controller = initializer.controller;
		// Record each side independently. An attribute may define both a view and a controller.
		// Allocate the slot before attaching either side, leaving it available for retry on failure.
		auto& application = binding_applications[element];
		unsigned& attached = application.attributes[initializer.attribute_name];]=]
        utilities "${utilities}")

    string(REPLACE [=[				data_model->AddView(std::move(view));]=] [=[				data_model->AddView(std::move(view));
				attached |= AttachedView;
				application.structural |= initializer.structural;]=] utilities "${utilities}")
    string(REPLACE [=[				data_model->AddController(std::move(controller));]=] [=[				data_model->AddController(std::move(controller));
				attached |= AttachedController;]=] utilities "${utilities}")

    string(REPLACE [=[					element->GetAddress().c_str());
		}
	}

	return result;]=] [=[					element->GetAddress().c_str());
		}

		if (!attached)
		{
			application.attributes.erase(initializer.attribute_name);
			if (application.attributes.empty())
				binding_applications.erase(element);
		}
	}

	return result;]=] utilities "${utilities}")

    string(REPLACE [=[} // namespace Rml]=] [=[} // namespace

bool ElementUtilities::ApplyDataViewsControllers(Element* element)
{
	return ApplyElementBindings(element, false);
}

bool SharpDataBindingApplication::ApplyNew(Element* element)
{
	return ApplyElementBindings(element, true);
}

void SharpDataBindingApplication::Forget(Element* element)
{
	binding_applications.erase(element);
}

void SharpDataBindingApplication::Clear() noexcept
{
	binding_applications.clear();
}

} // namespace Rml]=] utilities "${utilities}")

    string(REPLACE [=[#include "DataView.h"]=] [=[#include "DataView.h"
#include "data_binding_apply.hpp"]=] model "${model}")
    string(REPLACE [=[void DataModel::OnElementRemove(Element* element)
{]=] [=[void DataModel::OnElementRemove(Element* element)
{
	SharpDataBindingApplication::Forget(element);]=] model "${model}")

    sharp_write_guarded_rmlui_source("${output_core}/ElementUtilities.cpp" "${utilities}" "07cf9821cc50667092a9b09310bf8ba12c8d355d0878e770f02b193718824a41")
    sharp_write_guarded_rmlui_source("${output_core}/DataModel.cpp" "${model}" "16f4006c9e8e780ea66af2d7551272d68e1e571268b1aea06cd17d54750c82f9")
endfunction()
