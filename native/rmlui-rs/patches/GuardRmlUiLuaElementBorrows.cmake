# Compose Lua lifetime hooks with the already guarded Core sources.
function(sharp_guard_rmlui_lua_element source)
    set(binding "${${source}}")
    string(REPLACE [=[#include "ElementStyle.h"]=] [=[#include "ElementStyle.h"
#include "lua_element_borrow_core.hpp"]=] binding "${binding}")
    string(REPLACE [=[	meta = ElementMetaPool::element_meta_pool->pool.AllocateAndConstruct(this);
	data_model = nullptr;
}

Element::~Element()
{]=] [=[	meta = ElementMetaPool::element_meta_pool->pool.AllocateAndConstruct(this);
	data_model = nullptr;
	sharp::begin_lua_element_lifetime(this);
}

Element::~Element()
{
	sharp::retire_lua_element(this);]=] binding "${binding}")
    string(REPLACE [=[void Element::Release()
{
	if (instancer)
		instancer->ReleaseElement(this);
	else]=] [=[void Element::Release()
{
	if (instancer)
	{
		sharp::retire_lua_element(this);
		instancer->ReleaseElement(this);
	}
	else]=] binding "${binding}")
    string(REPLACE [=[	children.clear();
	num_non_dom_children = 0;
}

void Element::Update]=] [=[	children.clear();
	num_non_dom_children = 0;
	sharp::end_lua_element_lifetime();
}

void Element::Update]=] binding "${binding}")
    set(${source} "${binding}" PARENT_SCOPE)
endfunction()

function(sharp_guard_rmlui_lua_element_document source)
    set(binding "${${source}}")
    string(REPLACE [=[#include <limits.h>]=] [=[#include <limits.h>
#include "lua_element_borrow_core.hpp"]=] binding "${binding}")
    string(REPLACE [=[ElementDocument::~ElementDocument()
{]=] [=[ElementDocument::~ElementDocument()
{
	sharp::retire_lua_element(this);]=] binding "${binding}")
    set(${source} "${binding}" PARENT_SCOPE)
endfunction()

function(sharp_guard_rmlui_lua_element_shutdown source output)
    sharp_read_pinned_rmlui_source("${source}/Core.cpp"
        "3b9853e266fa7ed2fe6b510c70cce4d413f1340647f34e996790b99d73309a14" binding)
    string(REPLACE [=[#include "ControlledLifetimeResource.h"]=] [=[#include "ControlledLifetimeResource.h"
#include "lua_element_borrow_core.hpp"]=] binding "${binding}")
    string(REPLACE [=[	ReleaseMemoryPools();
}

String GetVersion()]=] [=[	ReleaseMemoryPools();
	sharp::cancel_lua_element_borrows();
}

String GetVersion()]=] binding "${binding}")
    sharp_write_guarded_rmlui_source("${output}/Core.cpp" "${binding}"
        "d68c7f8aa2c42ed40a0ed0af94ec0463ad8b168173d7fd25262ae31d7ac4a681")
endfunction()
