//! C ABI for RmlUiSharp. No C++ object address is exposed to managed callers.
use std::{
    cell::RefCell,
    ffi::{CStr, CString, c_char},
    panic::{AssertUnwindSafe, catch_unwind},
    pin::Pin,
    sync::atomic::{AtomicBool, Ordering},
};

#[allow(clippy::too_many_arguments)] // Match RmlUi's font registration overloads.
#[cxx::bridge(namespace = "sharp")]
mod ffi {
    unsafe extern "C++" {
        include!("bridge.hpp");
        include!("math_utilities.hpp");
        include!("convolution_filter.hpp");
        include!("owned_variant_conversion.hpp");
        unsafe fn convert_owned_variant(
            source: usize,
            kind: i32,
            destination: usize,
            visitor: usize,
        ) -> i32;
        unsafe fn draw_decorator_texture_with_shader(
            writer: usize,
            index: i32,
            shader: i64,
            manager: i64,
            texture: i64,
            source: *const u8,
            source_length: usize,
            definition: *const u8,
            definition_length: usize,
            x: f32,
            y: f32,
        ) -> i32;
        fn run_convolution_filter(
            kernel: &[f32],
            radius_x: i32,
            radius_y: i32,
            operation: i32,
            source: &[u8],
            source_width: i32,
            source_height: i32,
            source_format: i32,
            destination: &mut [u8],
            destination_width: i32,
            destination_height: i32,
            destination_stride: i32,
            destination_format: i32,
            offset_x: i32,
            offset_y: i32,
        ) -> Result<()>;
        type Engine;
        type Callbacks;
        type Metrics;
        // The visitor and its destination are borrowed for this call only.
        unsafe fn generate_mesh(
            kind: u8,
            data: &[f32],
            colors: &[u32],
            destination: usize,
            visitor: usize,
        ) -> Result<()>;
        fn rml_transform_entities(utf8: &str, decode: bool) -> Result<String>;
        fn rml_expand_string(
            utf8: &str,
            delimiter: u8,
            quote: u8,
            unquote: u8,
            ignore_repeated_delimiters: bool,
        ) -> Result<Vec<String>>;
        fn rml_convert_utf8_offset(utf8: &str, offset: i32, scalar_to_byte: bool) -> i32;
        fn rml_transform_string(utf8: &str, operation: u8) -> Result<String>;
        fn rml_compare_ascii_ignore_case(left: &str, right: &str) -> bool;
        fn rml_seek_utf8_boundary(text: &str, offset: i32, forward: bool) -> i32;
        fn rml_random_real(maximum: f32) -> f32;
        fn rml_random_integer(maximum: i32) -> i32;
        fn rml_random_bool() -> bool;
        unsafe fn start(
            cb: *const Callbacks,
            size: usize,
            custom_fonts: bool,
        ) -> Result<UniquePtr<Engine>>;
        fn shutdown(self: Pin<&mut Engine>) -> Result<()>;
        unsafe fn measure_text(
            self: Pin<&mut Engine>,
            text: &str,
            family: &str,
            size: i32,
            style: i32,
            weight: i32,
            language: &str,
            direction: i32,
            kerning: i32,
            spacing: f32,
            previous: u32,
            metrics: *mut Metrics,
            advance: *mut i32,
        ) -> Result<bool>;
        fn load_font(
            self: Pin<&mut Engine>,
            path: &str,
            data: &[u8],
            family: &str,
            style: i32,
            weight: i32,
            fallback: bool,
            index: i32,
        ) -> Result<()>;
        fn query_all(
            self: Pin<&mut Engine>,
            id: i64,
            selector: &str,
            mode: i32,
            stop_tag: &str,
        ) -> Result<Vec<i64>>;
        fn exact_element_id(self: Pin<&mut Engine>, id: i64, value: &str) -> Result<i64>;
        fn element_scale(self: Pin<&mut Engine>, id: i64, scale: &mut f32) -> Result<()>;
        fn bounds(
            self: Pin<&mut Engine>,
            id: i64,
            x: &mut f32,
            y: &mut f32,
            width: &mut f32,
            height: &mut f32,
        ) -> Result<()>;
        fn document_count(self: Pin<&mut Engine>, name: &str) -> Result<i64>;
        fn document_by_id(self: Pin<&mut Engine>, name: &str, id: &str) -> Result<i64>;
        fn document_at(self: Pin<&mut Engine>, name: &str, index: i32) -> Result<i64>;
        fn unload_all(self: Pin<&mut Engine>, name: &str) -> Result<()>;
        fn documents_base_tag(self: Pin<&mut Engine>, name: &str) -> Result<String>;
        fn set_documents_base_tag(self: Pin<&mut Engine>, name: &str, tag: &str) -> Result<()>;
        fn register_document_root_tag(self: Pin<&mut Engine>, tag: &str) -> Result<()>;
        fn source_url(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn parse_resource_url(
            self: Pin<&mut Engine>,
            source: &str,
            destination: usize,
            parts: usize,
            parameter: usize,
        ) -> Result<bool>;
        fn report_assertion(
            self: Pin<&mut Engine>,
            message: &str,
            file_name: &str,
            line_number: i32,
        ) -> Result<bool>;
        fn log_message(self: Pin<&mut Engine>, type_: i32, message: &str) -> Result<()>;
        fn log_parse_error(
            self: Pin<&mut Engine>,
            file_name: &str,
            line_number: i32,
            message: &str,
        ) -> Result<()>;
        fn is_modal(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn pull_to_front(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn push_to_back(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn update_document(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn find_next_tab_element(
            self: Pin<&mut Engine>,
            id: i64,
            current: i64,
            forward: bool,
            wrap: bool,
        ) -> Result<i64>;
        fn register_document_script_loader(self: Pin<&mut Engine>, loader: usize) -> Result<()>;
        fn load_inline_script(
            self: Pin<&mut Engine>,
            id: i64,
            content: &str,
            path: &str,
            line: i32,
        ) -> Result<()>;
        fn load_external_script(self: Pin<&mut Engine>, id: i64, path: &str) -> Result<()>;
        fn process_document_header(
            self: Pin<&mut Engine>,
            id: i64,
            source: &str,
            title: &str,
            resources: usize,
            read: usize,
        ) -> Result<()>;
        fn process_parsed_document_header(
            self: Pin<&mut Engine>,
            id: i64,
            source: &str,
            title: &str,
            resources: usize,
            read: usize,
        ) -> Result<()>;
        fn load_document_stream(
            self: Pin<&mut Engine>,
            name: &str,
            handle: usize,
            source: &str,
        ) -> Result<i64>;
        fn parse_rml_xml(
            self: Pin<&mut Engine>,
            handle: usize,
            source: &str,
            cdata_tags: &str,
            inner_xml_attributes: &str,
            destination: usize,
            visitor: usize,
        ) -> Result<bool>;
        fn parse_rml_document_header(
            self: Pin<&mut Engine>,
            handle: usize,
            source: &str,
            destination: usize,
            visitor: usize,
        ) -> Result<bool>;
        fn register_xml_cdata_tag(self: Pin<&mut Engine>, tag: &str) -> Result<()>;
        fn get_xml_node_handler(
            self: Pin<&mut Engine>,
            tag: &str,
            managed_token: &mut usize,
        ) -> Result<bool>;
        fn unregister_xml_node_handler(
            self: Pin<&mut Engine>,
            tag: &str,
            token: usize,
        ) -> Result<bool>;
        fn replace_xml_node_handler(
            self: Pin<&mut Engine>,
            tag: &str,
            expected_token: usize,
            token: usize,
            visitor: usize,
            start_visitor: usize,
            element_start_visitor: usize,
            include_context: bool,
            child_handler: &str,
        ) -> Result<()>;
        fn register_xml_node_handler(
            self: Pin<&mut Engine>,
            tag: &str,
            token: usize,
            visitor: usize,
        ) -> Result<()>;
        fn register_xml_node_handler_with_child_selector(
            self: Pin<&mut Engine>,
            tag: &str,
            token: usize,
            visitor: usize,
            start_visitor: usize,
            include_context: bool,
            child_handler: &str,
        ) -> Result<()>;
        fn register_xml_node_handler_with_element_selector(
            self: Pin<&mut Engine>,
            tag: &str,
            token: usize,
            visitor: usize,
            start_visitor: usize,
            include_context: bool,
            child_handler: &str,
        ) -> Result<()>;
        fn register_xml_node_handler_with_children(
            self: Pin<&mut Engine>,
            tag: &str,
            token: usize,
            visitor: usize,
            include_context: bool,
            child_handler: &str,
        ) -> Result<()>;
        fn register_xml_node_handler_with_context(
            self: Pin<&mut Engine>,
            tag: &str,
            token: usize,
            visitor: usize,
        ) -> Result<()>;
        fn load_font_stream(
            self: Pin<&mut Engine>,
            handle: usize,
            family: &str,
            style: i32,
            weight: i32,
            fallback: bool,
            index: i32,
        ) -> Result<()>;
        fn context_count(self: Pin<&mut Engine>) -> Result<i64>;
        fn context_at(self: Pin<&mut Engine>, index: i32) -> Result<String>;
        fn context_exists(self: Pin<&mut Engine>, name: &str) -> Result<bool>;
        fn register_renderer(self: Pin<&mut Engine>, id: i32) -> Result<()>;
        fn release_textures(self: Pin<&mut Engine>, id: i32) -> Result<()>;
        fn release_texture(self: Pin<&mut Engine>, source: &str, id: i32) -> Result<bool>;
        fn release_compiled_geometry(self: Pin<&mut Engine>, id: i32) -> Result<()>;
        fn release_render_managers(self: Pin<&mut Engine>) -> Result<()>;
        fn retire_renderer(self: Pin<&mut Engine>, id: i32) -> Result<bool>;
        fn render_manager_identity(self: Pin<&mut Engine>, name: &str, node_id: i64)
        -> Result<i64>;
        fn manager_viewport(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            width: &mut i32,
            height: &mut i32,
        ) -> Result<()>;
        fn manager_texture(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            source: &str,
            definition_source: &str,
            read_dimensions: bool,
            width: &mut i32,
            height: &mut i32,
        ) -> Result<()>;
        fn manager_textures_equal(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            source: &str,
            definition_source: &str,
            other_source: &str,
            other_definition_source: &str,
        ) -> Result<bool>;
        fn make_pixel_callback_texture(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            pixels: &[u8],
            width: i32,
            height: i32,
        ) -> Result<i64>;
        fn make_factory_callback_texture(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            renderer_id: i32,
            state: usize,
            generate: usize,
            drop: usize,
            accepted: &mut i32,
        ) -> Result<i64>;
        fn make_context_callback_texture(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            renderer_id: i32,
            state: usize,
            generate: usize,
            drop: usize,
            accepted: &mut i32,
        ) -> Result<i64>;
        fn callback_texture_dimensions(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            texture: i64,
            width: &mut i32,
            height: &mut i32,
        ) -> Result<()>;
        fn release_callback_texture(self: Pin<&mut Engine>, id: i64, texture: i64) -> Result<()>;
        fn compile_manager_filter(
            self: Pin<&mut Engine>,
            context_name: &str,
            id: i64,
            name: &str,
            source: usize,
        ) -> Result<i64>;
        fn release_manager_filter(self: Pin<&mut Engine>, id: i64, filter: i64) -> Result<()>;
        fn compile_manager_shader(
            self: Pin<&mut Engine>,
            context_name: &str,
            id: i64,
            name: &str,
            source: usize,
        ) -> Result<i64>;
        fn release_manager_shader(self: Pin<&mut Engine>, id: i64, shader: i64) -> Result<()>;
        fn make_manager_geometry(
            self: Pin<&mut Engine>,
            name: &str,
            id: i64,
            vertices: &[u8],
            indices: &[i32],
        ) -> Result<i64>;
        fn replace_manager_geometry(
            self: Pin<&mut Engine>,
            id: i64,
            geometry: i64,
            vertices: &[u8],
            indices: &[i32],
        ) -> Result<()>;
        fn release_manager_geometry(self: Pin<&mut Engine>, id: i64, geometry: i64) -> Result<()>;
        fn snapshot_textures(self: Pin<&mut Engine>) -> Result<i64>;
        fn texture_source(self: Pin<&mut Engine>, index: i32) -> Result<String>;
        fn register_event_type(
            self: Pin<&mut Engine>,
            name: &str,
            interruptible: bool,
            bubbles: bool,
            phase: i32,
        ) -> Result<i64>;
        fn registered_event_name(self: Pin<&mut Engine>, id: i32) -> Result<String>;
        fn dispatch_event(
            self: Pin<&mut Engine>,
            id: i64,
            kind: &str,
            value: &str,
            present: bool,
        ) -> Result<bool>;
        fn create_element(self: Pin<&mut Engine>, doc: i64, tag: &str) -> Result<i64>;
        fn create_text_node(self: Pin<&mut Engine>, doc: i64, text: &str) -> Result<i64>;
        fn clone_element(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn import_element(self: Pin<&mut Engine>, destination: i64, source: i64) -> Result<i64>;
        fn adoption_handles(
            self: Pin<&mut Engine>,
            destination: i64,
            source: i64,
        ) -> Result<Vec<i64>>;
        fn adopt_element(self: Pin<&mut Engine>, destination: i64, source: i64) -> Result<()>;
        fn append_child(self: Pin<&mut Engine>, parent: i64, child: i64, dom: bool) -> Result<i64>;
        fn insert_before(
            self: Pin<&mut Engine>,
            parent: i64,
            child: i64,
            adjacent: i64,
        ) -> Result<i64>;
        fn replace_child(
            self: Pin<&mut Engine>,
            parent: i64,
            inserted: i64,
            replaced: i64,
        ) -> Result<i64>;
        fn remove_child(self: Pin<&mut Engine>, parent: i64, child: i64) -> Result<i64>;
        fn element_is_alive(self: &Engine, id: i64) -> Result<bool>;
        fn is_detached(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn release_detached(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn get_text(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn is_text_node(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn get_text_node_text(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn generate_text_line(
            self: Pin<&mut Engine>,
            id: i64,
            offset: i32,
            maximum_width: f32,
            right_spacing: f32,
            flags: u8,
            destination: usize,
            visitor: usize,
        ) -> Result<bool>;
        fn clear_text_lines(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn add_text_line(self: Pin<&mut Engine>, id: i64, text: &str, x: f32, y: f32)
        -> Result<()>;
        fn suppress_text_auto_layout(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn snapshot_text_lines(
            self: Pin<&mut Engine>,
            id: i64,
            destination: usize,
            visitor: usize,
        ) -> Result<()>;
        fn model_register_scalar(
            self: Pin<&mut Engine>,
            id: i64,
            token: i64,
            kind: i32,
            read: usize,
            write: usize,
        ) -> Result<()>;
        fn model_bind_scalar(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            definition: i64,
            token: i64,
            writable: bool,
        ) -> Result<()>;
        fn model_bind_typed_func(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            token: i64,
            kind: i32,
            read: usize,
            write: usize,
            writable: bool,
        ) -> Result<()>;
        fn model_bind_property(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            kind: i32,
            token: i64,
            writable: bool,
        ) -> Result<()>;
        fn model_bind_map(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            writable: bool,
        ) -> Result<()>;
        fn model_replace_map(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
        ) -> Result<()>;
        fn model_bind_map_rows(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
            writable: bool,
        ) -> Result<()>;
        fn model_replace_map_rows(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
        ) -> Result<()>;
        fn model_publish_data_tree(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
            replace: bool,
        ) -> Result<()>;
        fn model_bind_writable_data_tree(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
        ) -> Result<()>;
        fn model_publish_live_data_tree(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
            read_scalar: usize,
            write_scalar: usize,
            replace: bool,
        ) -> Result<()>;
        fn model_bind_dynamic_data_tree(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            kind: i32,
            token: i64,
            access: usize,
        ) -> Result<()>;
        fn model_register_list_map_definition(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
        ) -> Result<()>;
        fn model_bind_list_map(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            definition: &str,
            source: usize,
            read: usize,
        ) -> Result<()>;
        fn model_replace_list_map(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            source: usize,
            read: usize,
        ) -> Result<()>;
        fn model_dirty_variable(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<()>;
        fn snapshot_data_variable_kinds(
            self: Pin<&mut Engine>,
            id: i64,
            destination: usize,
            visitor: usize,
        ) -> Result<()>;
        fn snapshot_named_data_variable_kinds(
            self: Pin<&mut Engine>,
            context_name: &str,
            model_name: &str,
            destination: usize,
            visitor: usize,
        ) -> Result<bool>;
        fn named_data_variable_dirty(
            self: Pin<&mut Engine>,
            context_name: &str,
            model_name: &str,
            root: &str,
            mark: bool,
        ) -> Result<bool>;
        fn read_named_data_variable(
            self: Pin<&mut Engine>,
            context_name: &str,
            model_name: &str,
            root: &str,
            transfer: usize,
            read: usize,
            write: usize,
        ) -> Result<bool>;
        fn inspect_named_data_variable(
            self: Pin<&mut Engine>,
            context_name: &str,
            model_name: &str,
            root: &str,
            operation: i32,
            transfer: usize,
            read: usize,
            write: usize,
        ) -> Result<i64>;
        fn write_named_data_variable(
            self: Pin<&mut Engine>,
            context_name: &str,
            model_name: &str,
            root: &str,
            transfer: usize,
            read: usize,
        ) -> Result<i64>;
        fn materialize_named_lua_data_variable(
            self: Pin<&mut Engine>,
            context_name: &str,
            model_name: &str,
            root: &str,
            transfer: usize,
            read: usize,
        ) -> Result<i64>;
        fn register_lua_data_variable_path_materializer(
            self: Pin<&mut Engine>,
            materializer: usize,
        ) -> Result<()>;
        fn register_lua_data_variable_writer(self: Pin<&mut Engine>, writer: usize) -> Result<()>;
        fn register_lua_data_variable_inspector(
            self: Pin<&mut Engine>,
            inspector: usize,
        ) -> Result<()>;
        fn register_lua_data_variable_path_writer(
            self: Pin<&mut Engine>,
            writer: usize,
        ) -> Result<()>;
        fn model_access_variable(
            self: Pin<&mut Engine>,
            id: i64,
            root: &str,
            operation: i32,
            transfer: usize,
            read: usize,
            write: usize,
        ) -> Result<i64>;
        fn model_bind_array(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            kind: i32,
            token: i64,
        ) -> Result<()>;
        fn default_scroll(
            self: Pin<&mut Engine>,
            name: &str,
            behavior: i32,
            speed: f32,
        ) -> Result<()>;
        fn scroll_into_view(
            self: Pin<&mut Engine>,
            id: i64,
            vertical: i32,
            horizontal: i32,
            behavior: i32,
            parentage: i32,
        ) -> Result<()>;
        fn scroll_to(self: Pin<&mut Engine>, id: i64, x: f32, y: f32, behavior: i32) -> Result<()>;
        fn unfocus_document(self: Pin<&mut Engine>, name: &str, id: i64) -> Result<()>;
        fn dispatch_parameters(
            self: Pin<&mut Engine>,
            id: i64,
            kind: &str,
            source: usize,
        ) -> Result<bool>;
        fn dispatch_parameters_with_flags(
            self: Pin<&mut Engine>,
            id: i64,
            kind: &str,
            source: usize,
            interruptible: bool,
            bubbles: bool,
        ) -> Result<bool>;
        fn dispatch_parameters_by_id(
            self: Pin<&mut Engine>,
            id: i64,
            event_id: i32,
            source: usize,
        ) -> Result<bool>;
        fn project_event(
            self: Pin<&mut Engine>,
            id: i64,
            current: i64,
            kind: &str,
            phase: i32,
            source: usize,
            destination: usize,
            visitor: usize,
        ) -> Result<()>;
        fn model_bind_event(self: Pin<&mut Engine>, id: i64, name: &str, token: i64) -> Result<()>;
        fn model_invoke_transform(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            transfer: usize,
            read: usize,
            write: usize,
        ) -> Result<bool>;
        fn registry_invoke_transform(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            transfer: usize,
            read: usize,
            write: usize,
        ) -> Result<bool>;
        fn model_register_transform(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            token: i64,
        ) -> Result<()>;
        fn registry_register_transform(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            token: i64,
        ) -> Result<()>;
        fn input_set_selection(self: Pin<&mut Engine>, id: i64, start: i32, end: i32)
        -> Result<()>;
        fn input_set_cursor(self: Pin<&mut Engine>, id: i64, position: i32) -> Result<()>;
        fn input_set_text(
            self: Pin<&mut Engine>,
            id: i64,
            text: &str,
            start: i32,
            end: i32,
        ) -> Result<()>;
        fn input_set_composition(
            self: Pin<&mut Engine>,
            id: i64,
            start: i32,
            end: i32,
        ) -> Result<()>;
        fn input_commit_composition(self: Pin<&mut Engine>, id: i64, text: &str) -> Result<()>;
        fn class_names(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn set_class_names(self: Pin<&mut Engine>, id: i64, names: &str) -> Result<()>;
        fn element_address(
            self: Pin<&mut Engine>,
            id: i64,
            include_pseudo_classes: bool,
            include_parents: bool,
        ) -> Result<String>;
        fn element_contains(self: Pin<&mut Engine>, id: i64, other: i64) -> Result<bool>;
        fn element_matches_native_class(
            self: Pin<&mut Engine>,
            id: i64,
            exemplar: i64,
            include_derived: bool,
        ) -> Result<bool>;
        fn focus_leaf(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn offset_parent(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn closest_scrollable_container(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn element_visible(
            self: Pin<&mut Engine>,
            id: i64,
            include_ancestors: bool,
        ) -> Result<bool>;
        fn focus_visible(self: Pin<&mut Engine>, id: i64, focus_visible: bool) -> Result<bool>;
        fn attribute_count(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn all_child_count(self: Pin<&mut Engine>, id: i64, include_non_dom: bool) -> Result<i64>;
        fn element_child_snapshot(
            self: Pin<&mut Engine>,
            id: i64,
            index: i32,
            include_non_dom: bool,
            destination: usize,
            visitor: usize,
        ) -> Result<bool>;
        fn is_replaced(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn point_within(self: Pin<&mut Engine>, id: i64, x: f32, y: f32) -> Result<bool>;
        fn local_property(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<String>;
        fn dispatcher_summary(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn set_element_id(self: Pin<&mut Engine>, id: i64, value: &str) -> Result<()>;
        fn first_child(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn last_child(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn has_child_nodes(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn element_has_context(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn element_has_document(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn model_tree_node(
            self: Pin<&mut Engine>,
            id: i64,
            token: i64,
            type_: i32,
            secondary: i64,
            kind: i32,
            writable: bool,
        ) -> Result<()>;
        fn model_tree_registered_scalar(
            self: Pin<&mut Engine>,
            id: i64,
            token: i64,
            definition: i64,
            read: usize,
            write: usize,
        ) -> Result<()>;
        fn model_tree_variant_scalar(
            self: Pin<&mut Engine>,
            id: i64,
            token: i64,
            read: usize,
            write: usize,
        ) -> Result<()>;
        fn model_tree_add(
            self: Pin<&mut Engine>,
            id: i64,
            parent: i64,
            child: i64,
            name: &str,
        ) -> Result<()>;
        fn model_tree_bind(
            self: Pin<&mut Engine>,
            id: i64,
            token: i64,
            definition: i64,
            name: &str,
        ) -> Result<()>;
        fn model_tree_cancel(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn model_row_begin(self: Pin<&mut Engine>, id: i64, token: i64) -> Result<()>;
        fn model_row_member(
            self: Pin<&mut Engine>,
            id: i64,
            token: i64,
            name: &str,
            kind: i32,
            member: i64,
            writable: bool,
        ) -> Result<()>;
        fn model_row_bind(self: Pin<&mut Engine>, id: i64, token: i64, name: &str) -> Result<()>;
        fn model_row_cancel(self: Pin<&mut Engine>, id: i64, token: i64) -> Result<()>;
        fn snapshot_pseudo_classes(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn pseudo_class_at(self: Pin<&mut Engine>, index: i32) -> Result<String>;
        fn tween_name(incoming: i32, outgoing: i32) -> Result<String>;
        unsafe fn evaluate_tween(
            incoming: i32,
            outgoing: i32,
            callback: usize,
            progress: f32,
        ) -> Result<f32>;
        unsafe fn animate_property(
            self: Pin<&mut Engine>,
            id: i64,
            property: &str,
            target: &str,
            seconds: f32,
            incoming: i32,
            outgoing: i32,
            callback: usize,
            iterations: i32,
            alternate: bool,
            delay: f32,
            start: &str,
            has_start: bool,
            key: bool,
        ) -> Result<bool>;
        fn format_unit(self: Pin<&mut Engine>, unit: i32, fallback: &str) -> Result<String>;
        fn format_numeric_value(self: Pin<&mut Engine>, number: f32, unit: i32) -> Result<String>;
        fn format_variant(self: Pin<&mut Engine>, transfer: usize) -> Result<String>;
        fn parse_variant(
            self: Pin<&mut Engine>,
            text: &str,
            kind: i32,
            transfer: usize,
        ) -> Result<bool>;
        fn typed_attribute(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            transfer: usize,
            write: bool,
        ) -> Result<()>;
        fn snapshot_form_submission(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            value: &str,
            destination: usize,
        ) -> Result<()>;
        fn get_attributes(self: Pin<&mut Engine>, id: i64, destination: usize) -> Result<()>;
        fn set_attributes(self: Pin<&mut Engine>, id: i64, source: usize) -> Result<()>;
        fn element_position(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn element_display(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn element_float(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn style_property(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            local: bool,
            destination: usize,
        ) -> Result<()>;
        fn computed_style_properties(
            self: Pin<&mut Engine>,
            id: i64,
            destination: usize,
        ) -> Result<()>;
        fn computed_style_motion(
            self: Pin<&mut Engine>,
            id: i64,
            destination: usize,
            animation: usize,
            transition: usize,
            transform: usize,
        ) -> Result<i64>;
        fn inspect_element_style(
            self: Pin<&mut Engine>,
            id: i64,
            kind: i32,
            key: i32,
            name: &str,
            destination: usize,
        ) -> Result<()>;
        fn inspect_resolved_keyframe_property(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            index: i32,
            key: i32,
            destination: usize,
        ) -> Result<()>;
        fn copy_element_inline_styles(
            self: Pin<&mut Engine>,
            id: i64,
            dictionary: i64,
        ) -> Result<()>;
        fn element_style_is_dirty(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn resolve_element_relative_length(
            self: Pin<&mut Engine>,
            id: i64,
            number: f32,
            unit: i32,
            target: i32,
            result: &mut f32,
        ) -> Result<()>;
        fn resolve_property_relative_length(
            self: Pin<&mut Engine>,
            id: i64,
            property: i32,
            number: f32,
            unit: i32,
            result: &mut f32,
        ) -> Result<()>;
        fn local_style_properties(
            self: Pin<&mut Engine>,
            id: i64,
            destination: usize,
        ) -> Result<()>;
        fn iterate_local_properties(
            self: Pin<&mut Engine>,
            id: i64,
            filter: i64,
            destination: usize,
        ) -> Result<()>;
        fn property_dictionary_create(self: Pin<&mut Engine>) -> Result<i64>;
        fn local_property_dictionary_create(
            self: Pin<&mut Engine>,
            kind: i32,
            name: &str,
        ) -> Result<i64>;
        fn property_dictionary_release(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn property_dictionary_count(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn property_dictionary_empty(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn property_dictionary_prepare_parse_id(
            self: Pin<&mut Engine>,
            id: i64,
            key: i32,
            shorthand: bool,
            value: &str,
        ) -> Result<i64>;
        fn property_dictionary_set_defaults(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn property_dictionary_prepare_parse(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            value: &str,
        ) -> Result<i64>;
        fn property_dictionary_replace(
            self: Pin<&mut Engine>,
            target: i64,
            source: i64,
        ) -> Result<()>;
        fn property_dictionary_set(self: Pin<&mut Engine>, id: i64, property: i64) -> Result<()>;
        fn property_dictionary_retain_property(
            self: Pin<&mut Engine>,
            id: i64,
            property: i32,
            destination: usize,
        ) -> Result<i64>;
        fn element_apply_property_dictionary(
            self: Pin<&mut Engine>,
            id: i64,
            dictionary: i64,
        ) -> Result<()>;
        fn element_replace_inline_style_dictionary(
            self: Pin<&mut Engine>,
            id: i64,
            dictionary: i64,
        ) -> Result<()>;

        fn property_dictionary_read(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            destination: usize,
        ) -> Result<()>;
        fn property_dictionary_remove(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<bool>;
        fn property_dictionary_copy(
            self: Pin<&mut Engine>,
            target: i64,
            source: i64,
            name: &str,
        ) -> Result<bool>;
        fn local_property_dictionary_read_id(
            self: Pin<&mut Engine>,
            dictionary: i64,
            id: i32,
            shorthand: bool,
            destination: usize,
        ) -> Result<()>;
        fn local_property_dictionary_remove_id(
            self: Pin<&mut Engine>,
            dictionary: i64,
            id: i32,
            shorthand: bool,
        ) -> Result<bool>;
        fn local_property_dictionary_copy_id(
            self: Pin<&mut Engine>,
            target: i64,
            source: i64,
            id: i32,
            shorthand: bool,
        ) -> Result<bool>;
        fn property_dictionary_snapshot(
            self: Pin<&mut Engine>,
            id: i64,
            destination: usize,
        ) -> Result<()>;
        fn local_property_dictionary_snapshot(
            self: Pin<&mut Engine>,
            id: i64,
            properties: usize,
            custom: usize,
            shorthands: usize,
            ids: &mut [u8; 128],
            shorthand_ids: &mut [u8; 255],
        ) -> Result<()>;
        fn property_dictionary_format(
            self: Pin<&mut Engine>,
            id: i64,
            include_names: bool,
            delimiter: u8,
        ) -> Result<String>;
        fn property_dictionary_import(
            self: Pin<&mut Engine>,
            target: i64,
            source: i64,
            specificity: i32,
        ) -> Result<()>;
        fn property_dictionary_merge(
            self: Pin<&mut Engine>,
            target: i64,
            source: i64,
            offset: i32,
        ) -> Result<()>;
        fn property_dictionary_clear(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn property_dictionary_source(
            self: Pin<&mut Engine>,
            id: i64,
            path: &str,
            line: i32,
            rule: &str,
        ) -> Result<()>;
        fn parse_property_declaration(
            self: Pin<&mut Engine>,
            name: &str,
            value: &str,
            destination: usize,
        ) -> Result<bool>;
        fn parse_property_declaration_id(
            self: Pin<&mut Engine>,
            id: i32,
            shorthand: bool,
            value: &str,
            destination: usize,
        ) -> Result<bool>;
        fn registered_properties(
            self: Pin<&mut Engine>,
            group: i32,
            shorthand: i32,
            result: &mut [u8; 128],
        ) -> Result<i64>;
        fn describe_shorthand(
            self: Pin<&mut Engine>,
            id: i32,
            metadata: &mut [i32; 2],
        ) -> Result<i64>;
        fn shorthand_item(
            self: Pin<&mut Engine>,
            id: i32,
            index: i32,
            result: &mut [u8; 4],
        ) -> Result<()>;
        fn describe_property(
            self: Pin<&mut Engine>,
            id: i32,
            destination: usize,
            metadata: &mut [i32; 3],
        ) -> Result<bool>;
        unsafe fn animate_parsed_property(
            self: Pin<&mut Engine>,
            id: i64,
            target: i64,
            start: i64,
            seconds: f32,
            incoming: i32,
            outgoing: i32,
            callback: usize,
            iterations: i32,
            alternate: bool,
            delay: f32,
            key: bool,
        ) -> Result<bool>;
        fn has_element_instancer(self: Pin<&mut Engine>, tag: &str) -> Result<bool>;
        fn register_element_instancer(
            self: Pin<&mut Engine>,
            tag: &str,
            token: i64,
            create: usize,
            release: usize,
            notify: usize,
            intrinsic: usize,
            default_action: usize,
            render: usize,
        ) -> Result<()>;
        fn register_element_instancer_with_script(
            self: Pin<&mut Engine>,
            tag: &str,
            token: i64,
            create: usize,
            release: usize,
            notify: usize,
            intrinsic: usize,
            default_action: usize,
            render: usize,
        ) -> Result<()>;
        fn register_element_instancer_with_baseline(
            self: Pin<&mut Engine>,
            tag: &str,
            token: i64,
            create: usize,
            release: usize,
            notify: usize,
            intrinsic: usize,
            default_action: usize,
            render: usize,
            baseline: usize,
        ) -> Result<()>;
        fn register_element_instancer_with_hit_test(
            self: Pin<&mut Engine>,
            tag: &str,
            token: i64,
            create: usize,
            release: usize,
            notify: usize,
            intrinsic: usize,
            default_action: usize,
            render: usize,
            baseline: usize,
            hit_test: usize,
        ) -> Result<()>;
        fn replace_element_instancer(
            self: Pin<&mut Engine>,
            tag: &str,
            token: i64,
            create: usize,
            release: usize,
            notify: usize,
            intrinsic: usize,
            default_action: usize,
            render: usize,
            baseline: usize,
            hit_test: usize,
        ) -> Result<()>;
        fn element_script_object(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn invalidate_custom_layout(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn register_decorator_instancer(
            self: Pin<&mut Engine>,
            name: &str,
            token: i64,
            props: usize,
            count: usize,
            shorthand: i32,
            create: usize,
            release: usize,
            generate: usize,
            render: usize,
        ) -> Result<()>;
        fn register_decorator_instancer_with_resources(
            self: Pin<&mut Engine>,
            name: &str,
            token: i64,
            props: usize,
            count: usize,
            shorthand: i32,
            create: usize,
            release: usize,
            generate: usize,
            render: usize,
        ) -> Result<()>;
        fn register_filter_instancer(
            self: Pin<&mut Engine>,
            name: &str,
            token: i64,
            props: usize,
            count: usize,
            shorthand: i32,
            create: usize,
            release: usize,
            compile: usize,
            overflow: usize,
        ) -> Result<()>;
        fn register_font_effect_instancer(
            self: Pin<&mut Engine>,
            name: &str,
            token: i64,
            props: usize,
            count: usize,
            shorthand: i32,
            create: usize,
            release: usize,
            metrics: usize,
            generate: usize,
        ) -> Result<()>;
        fn register_style_parser(
            self: Pin<&mut Engine>,
            name: &str,
            token: i64,
            callback: usize,
        ) -> Result<()>;
        fn has_property_parser(self: Pin<&mut Engine>, name: &str) -> Result<bool>;
        fn parse_style_value(
            self: Pin<&mut Engine>,
            name: &str,
            value: &str,
            arguments: usize,
            count: usize,
            destination: usize,
        ) -> Result<bool>;
        fn apply_data_views_controllers(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn create_local_specification(self: Pin<&mut Engine>, name: &str) -> Result<()>;
        fn register_local_property(
            self: Pin<&mut Engine>,
            spec: &str,
            name: &str,
            value: &str,
            parsers: usize,
            count: usize,
            inherited: bool,
            layout: bool,
            relative: i32,
        ) -> Result<i64>;
        fn register_local_property_with_id(
            self: Pin<&mut Engine>,
            spec: &str,
            name: &str,
            value: &str,
            parsers: usize,
            count: usize,
            inherited: bool,
            layout: bool,
            relative: i32,
            id: i32,
        ) -> Result<i64>;
        fn register_local_shorthand_with_id(
            self: Pin<&mut Engine>,
            spec: &str,
            name: &str,
            properties: &str,
            type_: i32,
            id: i32,
        ) -> Result<i64>;
        fn add_local_property_parser(
            self: Pin<&mut Engine>,
            spec: &str,
            id: i32,
            parser: &str,
            parameters: &str,
        ) -> Result<()>;
        fn set_local_property_relative_target(
            self: Pin<&mut Engine>,
            spec: &str,
            id: i32,
            relative: i32,
        ) -> Result<()>;
        fn register_local_shorthand(
            self: Pin<&mut Engine>,
            spec: &str,
            name: &str,
            properties: &str,
            type_: i32,
        ) -> Result<i64>;
        fn register_style_property(
            self: Pin<&mut Engine>,
            name: &str,
            value: &str,
            parser: &str,
            parameters: &str,
            inherited: bool,
            layout: bool,
            relative: i32,
        ) -> Result<i64>;
        fn register_style_property_with_parsers(
            self: Pin<&mut Engine>,
            name: &str,
            value: &str,
            parsers: usize,
            count: usize,
            inherited: bool,
            layout: bool,
            relative: i32,
        ) -> Result<i64>;
        fn add_style_property_parser(
            self: Pin<&mut Engine>,
            id: i32,
            parser: &str,
            parameters: &str,
        ) -> Result<()>;
        fn set_style_property_relative_target(
            self: Pin<&mut Engine>,
            id: i32,
            relative: i32,
        ) -> Result<()>;
        fn register_style_shorthand(
            self: Pin<&mut Engine>,
            name: &str,
            properties: &str,
            type_: i32,
        ) -> Result<i64>;
        fn property_id(self: Pin<&mut Engine>, name: &str) -> Result<i64>;
        fn shorthand_id(self: Pin<&mut Engine>, name: &str) -> Result<i64>;
        fn property_name(self: Pin<&mut Engine>, id: i32) -> Result<String>;
        fn shorthand_name(self: Pin<&mut Engine>, id: i32) -> Result<String>;
        fn create_transform_property(
            self: Pin<&mut Engine>,
            input: usize,
            count: usize,
            destination: usize,
        ) -> Result<i64>;
        fn create_transition_property(
            self: Pin<&mut Engine>,
            mode: i32,
            input: usize,
            count: usize,
            destination: usize,
        ) -> Result<i64>;
        fn create_transition_property_with_tweens(
            self: Pin<&mut Engine>,
            mode: i32,
            input: usize,
            count: usize,
            callbacks: usize,
            callback_count: usize,
            destination: usize,
        ) -> Result<i64>;
        fn create_animation_property(
            self: Pin<&mut Engine>,
            input: usize,
            count: usize,
            names: usize,
            names_size: usize,
            destination: usize,
        ) -> Result<i64>;
        fn create_animation_property_with_tweens(
            self: Pin<&mut Engine>,
            input: usize,
            count: usize,
            names: usize,
            names_size: usize,
            callbacks: usize,
            callback_count: usize,
            destination: usize,
        ) -> Result<i64>;
        fn parse_property(
            self: Pin<&mut Engine>,
            id: i32,
            text: &str,
            destination: usize,
        ) -> Result<i64>;
        fn parsed_property_font_effects(
            self: Pin<&mut Engine>,
            handle: i64,
            destination: usize,
            writer: usize,
        ) -> Result<bool>;
        fn parsed_property_transform(
            self: Pin<&mut Engine>,
            handle: i64,
            destination: usize,
            writer: usize,
        ) -> Result<bool>;
        fn property_definition_value(
            self: Pin<&mut Engine>,
            handle: i64,
            converted: &mut i32,
        ) -> Result<String>;
        fn release_property(self: Pin<&mut Engine>, handle: i64) -> Result<()>;
        fn set_parsed_property(self: Pin<&mut Engine>, id: i64, handle: i64) -> Result<()>;
        fn instance_element_decorators(
            self: Pin<&mut Engine>,
            id: i64,
            declaration: i64,
        ) -> Result<i64>;
        fn remove_property_by_id(self: Pin<&mut Engine>, id: i64, property: i32) -> Result<()>;
        fn style_property_by_id(
            self: Pin<&mut Engine>,
            id: i64,
            property: i32,
            local: bool,
            destination: usize,
        ) -> Result<()>;
        fn retain_element_style_property(
            self: Pin<&mut Engine>,
            id: i64,
            property: i32,
            local: bool,
            destination: usize,
        ) -> Result<i64>;
        fn register_plugin(
            self: Pin<&mut Engine>,
            token: i64,
            events: i32,
            track_element_identity: bool,
        ) -> Result<()>;
        fn unregister_plugin(self: Pin<&mut Engine>, token: i64) -> Result<()>;
        fn load_style_sheet(self: Pin<&mut Engine>, path: &str) -> Result<i64>;
        fn load_style_sheet_stream(
            self: Pin<&mut Engine>,
            handle: usize,
            source: &str,
            line: i32,
        ) -> Result<i64>;
        fn load_style_sheet_text(
            self: Pin<&mut Engine>,
            text: &str,
            source: &str,
            line: i32,
        ) -> Result<i64>;
        fn clear_style_sheet_cache(self: Pin<&mut Engine>) -> Result<()>;
        fn clear_template_cache(self: Pin<&mut Engine>) -> Result<()>;
        fn release_style_sheet_container(self: Pin<&mut Engine>, handle: i64) -> Result<()>;
        fn combine_sheet_containers(self: Pin<&mut Engine>, first: i64, second: i64)
        -> Result<i64>;
        fn merge_sheet_container(self: Pin<&mut Engine>, first: i64, second: i64) -> Result<()>;
        fn update_compiled_style_sheet(
            self: Pin<&mut Engine>,
            handle: i64,
            context: &str,
        ) -> Result<bool>;
        fn document_style_sheet_container(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn media_query_block_count(
            self: Pin<&mut Engine>,
            id: i64,
            document_owned: bool,
            compiled: &mut i32,
        ) -> Result<i64>;
        fn media_query_block(
            self: Pin<&mut Engine>,
            id: i64,
            document_owned: bool,
            index: i32,
            destination: usize,
            active: &mut i32,
            negated: &mut i32,
        ) -> Result<bool>;
        fn media_style_sheet_block(
            self: Pin<&mut Engine>,
            id: i64,
            document_owned: bool,
            index: i32,
            destination: usize,
            active: &mut i32,
            negated: &mut i32,
        ) -> Result<()>;
        fn open_media_block_style_sheet(
            self: Pin<&mut Engine>,
            id: i64,
            document_owned: bool,
            index: i32,
        ) -> Result<i64>;
        fn set_document_style_sheet_container(
            self: Pin<&mut Engine>,
            id: i64,
            handle: i64,
        ) -> Result<()>;
        fn has_style_sheet(self: Pin<&mut Engine>, kind: i32, id: i64) -> Result<bool>;
        fn sprite_source(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            name: &str,
            definition: bool,
        ) -> Result<String>;
        fn sheet_properties(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            element: i64,
            destination: usize,
        ) -> Result<()>;
        fn copy_sheet_element_declarations(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            element: i64,
            dictionary: i64,
        ) -> Result<()>;
        fn combine_style_sheets(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            other_kind: i32,
            other_id: i64,
        ) -> Result<i64>;
        fn merge_style_sheet(
            self: Pin<&mut Engine>,
            owned: i64,
            other_kind: i32,
            other_id: i64,
        ) -> Result<()>;
        fn build_node_index(self: Pin<&mut Engine>, owned: i64) -> Result<()>;
        fn release_style_sheet(self: Pin<&mut Engine>, owned: i64) -> Result<()>;
        fn load_style_sheet_memory(
            self: Pin<&mut Engine>,
            data: &[u8],
            source: &str,
            line: i32,
        ) -> Result<i64>;
        fn keyframes(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            name: &str,
            ids: &mut [u8; 128],
            count: &mut i32,
        ) -> Result<i64>;
        fn keyframe_at(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            name: &str,
            index: i32,
            destination: usize,
            time: &mut f32,
        ) -> Result<()>;
        fn named_decorator(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            name: &str,
            destination: usize,
            ids: &mut [u8; 128],
        ) -> Result<String>;
        fn sheet_sprite(
            self: Pin<&mut Engine>,
            kind: i32,
            id: i64,
            name: &str,
            info: &mut [f32; 5],
            line: &mut i32,
        ) -> Result<String>;
        fn has_effect_specification(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
        ) -> Result<bool>;
        fn effect_property_id(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            name: &str,
        ) -> Result<i64>;
        fn is_structural_data_view(self: Pin<&mut Engine>, name: &str) -> Result<bool>;
        fn structural_attribute_count(self: Pin<&mut Engine>) -> Result<i64>;
        fn structural_attribute_at(self: Pin<&mut Engine>, index: i32) -> Result<String>;
        fn instance_element(
            self: Pin<&mut Engine>,
            parent: i64,
            instancer: &str,
            tag: &str,
            source: usize,
        ) -> Result<i64>;
        fn instance_element_text(self: Pin<&mut Engine>, parent: i64, text: &str) -> Result<bool>;
        fn instance_element_stream(
            self: Pin<&mut Engine>,
            parent: i64,
            handle: usize,
            source: &str,
        ) -> Result<bool>;
        fn instance_element_stream_with_cdata(
            self: Pin<&mut Engine>,
            parent: i64,
            handle: usize,
            source: &str,
            tags: &str,
        ) -> Result<bool>;
        fn describe_effect_property(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            id: i32,
            name: &str,
            destination: usize,
            metadata: &mut [i32; 3],
        ) -> Result<i64>;
        fn describe_effect_shorthand(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            id: i32,
            name: &str,
            metadata: &mut [i32; 2],
            count: &mut i32,
        ) -> Result<i64>;
        fn effect_shorthand_item(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            id: u8,
            index: i32,
            result: &mut [u8; 4],
        ) -> Result<()>;
        fn effect_registered_properties(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            group: i32,
            result: &mut [u8; 128],
        ) -> Result<i64>;
        fn parse_effect_declaration(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            id: u8,
            shorthand: bool,
            value: &str,
            destination: usize,
            ids: &mut [u8; 128],
        ) -> Result<bool>;
        fn effect_declaration_snapshot(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            id: i32,
            shorthand: bool,
            name: &str,
            value: &str,
            destination: usize,
            ids: &mut [u8; 128],
            property_count: &mut i32,
            variable_shorthand: &mut i32,
        ) -> Result<bool>;
        fn parse_effect_property_value(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            id: u8,
            value: &str,
            destination: usize,
            converted: &mut i32,
        ) -> Result<bool>;
        fn effect_properties(
            self: Pin<&mut Engine>,
            kind: i32,
            effect: &str,
            name: &str,
            value: &str,
            defaults: bool,
            destination: usize,
            ids: &mut [u8; 128],
        ) -> Result<bool>;
        fn version(self: Pin<&mut Engine>) -> Result<String>;
        fn resolve_style_value(
            self: Pin<&mut Engine>,
            id: i64,
            number: f32,
            unit: i32,
            base: f32,
            length: bool,
            result: &mut f32,
        ) -> Result<()>;
        fn box_count(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn element_box(
            self: Pin<&mut Engine>,
            id: i64,
            index: i32,
            data: &mut [f32; 14],
            offset: &mut [f32; 2],
        ) -> Result<()>;
        fn element_render_box(
            self: Pin<&mut Engine>,
            id: i64,
            area: i32,
            index: i32,
            data: &mut [f32; 12],
        ) -> Result<()>;
        fn set_element_box(
            self: Pin<&mut Engine>,
            id: i64,
            data: &[f32; 14],
            append: bool,
            x: f32,
            y: f32,
        ) -> Result<()>;
        fn clip_area(self: Pin<&mut Engine>, id: i64) -> Result<i64>;
        fn set_clip_area(self: Pin<&mut Engine>, id: i64, area: i32) -> Result<()>;
        fn set_overflow_rectangle(
            self: Pin<&mut Engine>,
            id: i64,
            width: f32,
            height: f32,
            clamp: bool,
        ) -> Result<()>;
        fn set_element_offset(
            self: Pin<&mut Engine>,
            id: i64,
            x: f32,
            y: f32,
            parent: i64,
            fixed_position: bool,
        ) -> Result<()>;
        fn element_offset(
            self: Pin<&mut Engine>,
            id: i64,
            area: i32,
            absolute: bool,
            output: &mut [f32; 2],
        ) -> Result<()>;
        fn font_face_handle(self: Pin<&mut Engine>, id: i64, output: &mut usize) -> Result<()>;
        unsafe fn element_font_metrics(
            self: Pin<&mut Engine>,
            id: i64,
            output: *mut Metrics,
        ) -> Result<bool>;
        fn element_measure_text(
            self: Pin<&mut Engine>,
            id: i64,
            text: &str,
            previous: u32,
            width: &mut i32,
        ) -> Result<()>;
        fn element_window_bounds(
            self: Pin<&mut Engine>,
            id: i64,
            area: i32,
            output: &mut [f32; 4],
        ) -> Result<bool>;
        fn element_scissor_region(
            self: Pin<&mut Engine>,
            id: i64,
            force_clip_self: bool,
            output: &mut [i32; 4],
        ) -> Result<bool>;
        fn format_element_layout(
            self: Pin<&mut Engine>,
            id: i64,
            width: f32,
            height: f32,
        ) -> Result<()>;
        fn build_element_box(
            self: Pin<&mut Engine>,
            id: i64,
            width: f32,
            height: f32,
            inline_element: bool,
            output: &mut [f32; 14],
        ) -> Result<()>;
        fn position_element_in_parent(
            self: Pin<&mut Engine>,
            id: i64,
            x: f32,
            y: f32,
            anchor: i32,
        ) -> Result<bool>;
        fn element_layout(self: Pin<&mut Engine>, id: i64, output: &mut [f32; 15]) -> Result<()>;
        fn intrinsic_dimensions(
            self: Pin<&mut Engine>,
            id: i64,
            dimensions: &mut [f32; 2],
            ratio: &mut f32,
        ) -> Result<bool>;
        fn run_extension_element_operation(
            self: Pin<&mut Engine>,
            id: i64,
            operation: usize,
        ) -> Result<i64>;
        fn project_point(self: Pin<&mut Engine>, id: i64, point: &mut [f32; 2]) -> Result<bool>;
        fn release_fonts(self: Pin<&mut Engine>) -> Result<()>;
        fn create(
            self: Pin<&mut Engine>,
            name: &str,
            width: i32,
            height: i32,
            renderer_id: i32,
            custom_input: bool,
        ) -> Result<()>;
        fn set_text_input_handler(self: Pin<&mut Engine>, binding: i32) -> Result<()>;
        fn context_text_input_binding(self: Pin<&mut Engine>, name: &str) -> Result<i64>;
        fn input_bounds(
            self: Pin<&mut Engine>,
            id: i64,
            x: &mut f32,
            y: &mut f32,
            width: &mut f32,
            height: &mut f32,
        ) -> Result<bool>;
        fn input_selection(
            self: Pin<&mut Engine>,
            id: i64,
            start: &mut i32,
            end: &mut i32,
        ) -> Result<()>;
        fn remove(self: Pin<&mut Engine>, name: &str) -> Result<()>;
        fn register_data_binding(
            self: Pin<&mut Engine>,
            type_: &str,
            registration: u64,
            create: usize,
            release: usize,
            view: usize,
            controller: usize,
        ) -> Result<()>;
        fn register_structural_data_view(
            self: Pin<&mut Engine>,
            type_: &str,
            registration: u64,
            create: usize,
            release: usize,
            view: usize,
        ) -> Result<()>;
        fn model_create(self: Pin<&mut Engine>, context_name: &str, name: &str) -> Result<i64>;
        fn model_create_allow_missing(
            self: Pin<&mut Engine>,
            context_name: &str,
            name: &str,
        ) -> Result<i64>;
        fn register_data_model_registry(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn model_create_with_registry(
            self: Pin<&mut Engine>,
            context_name: &str,
            name: &str,
            registry_id: i64,
            allow_missing_variables: bool,
        ) -> Result<i64>;
        fn snapshot_data_model_names(
            self: Pin<&mut Engine>,
            context_name: &str,
            destination: usize,
            visitor: usize,
        ) -> Result<()>;
        fn model_remove(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn remove_named_data_model(
            self: Pin<&mut Engine>,
            context_name: &str,
            name: &str,
        ) -> Result<bool>;
        fn model_bind_int_constant(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            value: i32,
        ) -> Result<()>;
        fn model_bind(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            kind: i32,
            text: &str,
            number: f64,
            boolean: bool,
        ) -> Result<()>;
        fn model_set(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            kind: i32,
            text: &str,
            number: f64,
            boolean: bool,
        ) -> Result<()>;
        fn model_text(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<String>;
        fn model_number(self: Pin<&mut Engine>, id: i64, name: &str, value: &mut f64)
        -> Result<()>;
        fn model_bool(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<bool>;
        fn model_dirty(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<bool>;
        fn model_dirty_all(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn debugger_init(self: Pin<&mut Engine>, name: &str) -> Result<i64>;
        fn debugger_shutdown(self: Pin<&mut Engine>, generation: i64) -> Result<()>;
        fn debugger_context(self: Pin<&mut Engine>, generation: i64, name: &str) -> Result<()>;
        fn debugger_clear_context(self: Pin<&mut Engine>, generation: i64) -> Result<()>;
        fn debugger_visible(self: Pin<&mut Engine>, generation: i64) -> Result<bool>;
        fn debugger_set_visible(
            self: Pin<&mut Engine>,
            generation: i64,
            visible: bool,
        ) -> Result<()>;
        fn create_document(self: Pin<&mut Engine>, name: &str, tag: &str) -> Result<i64>;
        fn theme(self: Pin<&mut Engine>, name: &str, theme: &str, active: bool) -> Result<()>;
        fn theme_active(self: Pin<&mut Engine>, name: &str, theme: &str) -> Result<bool>;
        fn cursor(self: Pin<&mut Engine>, name: &str, enabled: bool) -> Result<()>;
        fn mouse_interacting(self: Pin<&mut Engine>, name: &str) -> Result<bool>;
        fn context_root_element(self: Pin<&mut Engine>, name: &str) -> Result<i64>;
        fn context_element(self: Pin<&mut Engine>, name: &str, focus: bool) -> Result<i64>;
        fn element_at_point(
            self: Pin<&mut Engine>,
            name: &str,
            x: f32,
            y: f32,
            ignore: i64,
            root: i64,
        ) -> Result<i64>;
        fn context_target(
            self: Pin<&mut Engine>,
            name: &str,
            focus: bool,
            handle: &mut i64,
        ) -> Result<()>;
        fn context_hit_test(
            self: Pin<&mut Engine>,
            name: &str,
            x: f32,
            y: f32,
            ignore: i64,
            root: i64,
            handle: &mut i64,
        ) -> Result<()>;
        fn element_document(self: Pin<&mut Engine>, name: &str, id: i64) -> Result<i64>;
        fn event_element_document(self: Pin<&mut Engine>, name: &str, id: i64) -> Result<i64>;
        fn event_element_attachment(
            self: Pin<&mut Engine>,
            id: i64,
            owner: &mut String,
        ) -> Result<i64>;
        fn request_update(self: Pin<&mut Engine>, name: &str, delay: f64) -> Result<()>;
        fn touch(
            self: Pin<&mut Engine>,
            name: &str,
            phase: i32,
            ids: &[usize],
            xs: &[f32],
            ys: &[f32],
            modifiers: i32,
        ) -> Result<bool>;
        fn context_info(
            self: Pin<&mut Engine>,
            name: &str,
            width: &mut i32,
            height: &mut i32,
            scale: &mut f32,
            delay: &mut f64,
        ) -> Result<()>;
        fn relative(self: Pin<&mut Engine>, id: i64, relation: i32, index: i32) -> Result<i64>;
        fn closest(self: Pin<&mut Engine>, id: i64, selector: &str) -> Result<i64>;
        fn matches(self: Pin<&mut Engine>, id: i64, selector: &str) -> Result<bool>;
        fn pseudo(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<bool>;
        fn set_pseudo(self: Pin<&mut Engine>, id: i64, name: &str, value: bool) -> Result<()>;
        fn scroll(self: Pin<&mut Engine>, id: i64, left: &mut f32, top: &mut f32) -> Result<()>;
        fn set_scroll(self: Pin<&mut Engine>, id: i64, left: f32, top: f32) -> Result<()>;
        fn scrollbar_snapshot(
            self: Pin<&mut Engine>,
            id: i64,
            axis: i32,
            include_bounds: bool,
            bounds: &mut [f32; 4],
            size: &mut f32,
        ) -> Result<bool>;
        fn scrollbar_action(
            self: Pin<&mut Engine>,
            id: i64,
            action: i32,
            axis: i32,
            width: f32,
        ) -> Result<()>;
        fn set_scroll_left(self: Pin<&mut Engine>, id: i64, value: f32) -> Result<()>;
        fn set_scroll_top(self: Pin<&mut Engine>, id: i64, value: f32) -> Result<()>;
        fn resize(self: Pin<&mut Engine>, name: &str, width: i32, height: i32) -> Result<()>;
        fn scale(self: Pin<&mut Engine>, name: &str, ratio: f32) -> Result<()>;
        fn update(self: Pin<&mut Engine>, name: &str) -> Result<()>;
        fn render(self: Pin<&mut Engine>, name: &str) -> Result<()>;
        fn mouse_move(
            self: Pin<&mut Engine>,
            name: &str,
            x: i32,
            y: i32,
            modifiers: i32,
        ) -> Result<bool>;
        fn mouse_button(
            self: Pin<&mut Engine>,
            name: &str,
            button: i32,
            down: bool,
            modifiers: i32,
        ) -> Result<bool>;
        fn wheel(
            self: Pin<&mut Engine>,
            name: &str,
            x: f32,
            y: f32,
            modifiers: i32,
        ) -> Result<bool>;
        fn mouse_leave(self: Pin<&mut Engine>, name: &str) -> Result<bool>;
        fn key(
            self: Pin<&mut Engine>,
            name: &str,
            key: i32,
            down: bool,
            modifiers: i32,
        ) -> Result<bool>;
        fn text_input(self: Pin<&mut Engine>, name: &str, text: &str) -> Result<bool>;
        fn text_input_character(self: Pin<&mut Engine>, name: &str, scalar: i32) -> Result<bool>;
        fn text_input_ascii(self: Pin<&mut Engine>, name: &str, ascii: u8) -> Result<bool>;
        fn load(
            self: Pin<&mut Engine>,
            name: &str,
            source: &str,
            path: &str,
            file: bool,
        ) -> Result<i64>;
        fn load_stream(
            self: Pin<&mut Engine>,
            name: &str,
            data: &[u8],
            source: &str,
        ) -> Result<i64>;
        fn show(self: Pin<&mut Engine>, id: i64, modal: i32, focus: i32, scroll: i32)
        -> Result<()>;
        fn hide(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn close(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn title(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn set_title(self: Pin<&mut Engine>, id: i64, title: &str) -> Result<()>;
        fn reload_styles(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn query(self: Pin<&mut Engine>, id: i64, query: &str, by_id: bool) -> Result<i64>;
        fn append(self: Pin<&mut Engine>, id: i64, tag: &str) -> Result<i64>;
        fn tag(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn element_id(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn markup(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn set_markup(self: Pin<&mut Engine>, id: i64, value: &str) -> Result<()>;
        fn set_text(self: Pin<&mut Engine>, id: i64, text: &str) -> Result<()>;
        fn value(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn set_value(self: Pin<&mut Engine>, id: i64, value: &str) -> Result<()>;
        fn has_class(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<bool>;
        fn set_class(self: Pin<&mut Engine>, id: i64, name: &str, enabled: bool) -> Result<()>;
        fn has_attribute(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<bool>;
        fn attribute(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<String>;
        fn set_attribute(self: Pin<&mut Engine>, id: i64, name: &str, value: &str) -> Result<()>;
        fn remove_attribute(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<()>;
        fn property(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<String>;
        fn set_property(self: Pin<&mut Engine>, id: i64, name: &str, value: &str) -> Result<()>;
        fn remove_property(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<()>;
        fn blur(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn click(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn register_inline_event_instancer(
            self: Pin<&mut Engine>,
            create: usize,
            notify: usize,
            process: usize,
        ) -> Result<()>;
        fn register_context_instancer(
            self: Pin<&mut Engine>,
            create: usize,
            release: usize,
        ) -> Result<()>;
        fn register_event_instancer(
            self: Pin<&mut Engine>,
            create: usize,
            release: usize,
        ) -> Result<()>;
        fn listen(
            self: Pin<&mut Engine>,
            id: i64,
            owner: &str,
            kind: &str,
            token: u64,
            capture: bool,
        ) -> Result<()>;
        fn listen_with_elements(
            self: Pin<&mut Engine>,
            id: i64,
            owner: &str,
            kind: &str,
            token: u64,
            capture: bool,
        ) -> Result<()>;
        fn unlisten(self: Pin<&mut Engine>, token: u64) -> Result<()>;
    }
}

// RmlUi has global state, and all interaction belongs to its initializing thread.
static ACTIVE: AtomicBool = AtomicBool::new(false);
thread_local! {
    static ENGINE: RefCell<cxx::UniquePtr<ffi::Engine>> = RefCell::new(cxx::UniquePtr::null());
    static OUTPUT: RefCell<CString> = RefCell::default();
    static MATCHES: RefCell<Vec<i64>> = const { RefCell::new(Vec::new()) };
}

type ResultCode = Result<i64, String>;

fn output(text: String) -> ResultCode {
    let value = CString::new(text).map_err(|_| "Unexpected NUL in RmlUi output")?;
    OUTPUT.set(value);
    Ok(0)
}

// -1 signals failure. Text and arrays are borrowed until the next call on this thread.
fn boundary(f: impl FnOnce() -> ResultCode) -> i64 {
    match catch_unwind(AssertUnwindSafe(f)) {
        Ok(Ok(value)) => value,
        error => {
            let message = match error {
                Ok(Err(message)) => message,
                _ => "Panic at the rmlui-rs boundary".to_owned(),
            };
            OUTPUT.set(CString::new(message.replace('\0', "�")).unwrap_or_default());
            -1
        }
    }
}

fn with_engine(f: impl FnOnce(Pin<&mut ffi::Engine>) -> ResultCode) -> i64 {
    boundary(|| {
        ENGINE.with(|slot| {
            let mut slot = slot.try_borrow_mut().map_err(|_| "Cannot re-enter RmlUi")?;
            f(slot
                .as_mut()
                .ok_or("Initialize RmlUi on this thread first")?)
        })
    })
}

#[unsafe(no_mangle)]
extern "C" fn rml_output() -> *const c_char {
    OUTPUT.with_borrow(|value| value.as_ptr())
}

fn spans_overlap(start: usize, length: usize, other_start: usize, other_length: usize) -> bool {
    if length == 0 || other_length == 0 {
        return false;
    }
    if start <= other_start {
        other_start - start < length
    } else {
        start - other_start < other_length
    }
}

#[allow(clippy::too_many_arguments)] // The spans and pixel layouts describe a single synchronous native run.
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_run_convolution_filter(
    kernel: *const f32,
    kernel_length: usize,
    radius_x: i32,
    radius_y: i32,
    operation: i32,
    source: *const u8,
    source_length: usize,
    source_width: i32,
    source_height: i32,
    source_format: i32,
    destination: *mut u8,
    destination_length: usize,
    destination_width: i32,
    destination_height: i32,
    destination_stride: i32,
    destination_format: i32,
    offset_x: i32,
    offset_y: i32,
) -> i64 {
    boundary(|| {
        let kernel_bytes = kernel_length
            .checked_mul(size_of::<f32>())
            .ok_or("Invalid convolution kernel length")?;
        if kernel.is_null()
            || !kernel.is_aligned()
            || kernel_bytes > isize::MAX as usize
            || source_length > isize::MAX as usize
            || destination_length > isize::MAX as usize
            || (source_length != 0 && source.is_null())
            || (destination_length != 0 && destination.is_null())
            || (kernel as usize).checked_add(kernel_bytes).is_none()
            || (source as usize).checked_add(source_length).is_none()
            || (destination as usize)
                .checked_add(destination_length)
                .is_none()
            || spans_overlap(
                source as usize,
                source_length,
                destination as usize,
                destination_length,
            )
            || spans_overlap(
                kernel as usize,
                kernel_bytes,
                destination as usize,
                destination_length,
            )
        {
            return Err("Invalid or overlapping convolution buffers".into());
        }

        // LibraryImport pins the managed spans until the synchronous run completes.
        let kernel = unsafe { std::slice::from_raw_parts(kernel, kernel_length) };
        let source = if source_length == 0 {
            &[]
        } else {
            unsafe { std::slice::from_raw_parts(source, source_length) }
        };
        let destination = if destination_length == 0 {
            &mut []
        } else {
            unsafe { std::slice::from_raw_parts_mut(destination, destination_length) }
        };
        ffi::run_convolution_filter(
            kernel,
            radius_x,
            radius_y,
            operation,
            source,
            source_width,
            source_height,
            source_format,
            destination,
            destination_width,
            destination_height,
            destination_stride,
            destination_format,
            offset_x,
            offset_y,
        )
        .map(|_| 0)
        .map_err(|error| error.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_generate_mesh(
    kind: u8,
    data: *const f32,
    count: usize,
    colors: *const u32,
    color_count: usize,
    destination: usize,
    visitor: usize,
) -> i64 {
    boundary(|| {
        if data.is_null()
            || !matches!(count, 4 | 8 | 12)
            || colors.is_null()
            || !matches!(color_count, 1 | 5)
        {
            return Err("Invalid mesh buffers".into());
        }
        // SAFETY: LibraryImport pins both spans and the managed callback state stays
        // alive until the synchronous native call returns.
        unsafe {
            ffi::generate_mesh(
                kind,
                std::slice::from_raw_parts(data, count),
                std::slice::from_raw_parts(colors, color_count),
                destination,
                visitor,
            )
        }
        .map(|()| 0)
        .map_err(|error| error.to_string())
    })
}

// SAFETY: for non-empty input, the caller pins count readable bytes for the duration of 'a.
unsafe fn string_utility_utf8<'a>(bytes: *const u8, count: usize) -> Result<&'a str, String> {
    if count == 0 {
        return Ok("");
    }
    if bytes.is_null() || count > i32::MAX as usize {
        return Err("Invalid UTF-8 input buffer".into());
    }
    std::str::from_utf8(unsafe { std::slice::from_raw_parts(bytes, count) })
        .map_err(|error| error.to_string())
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_transform_entities(bytes: *const u8, count: usize, decode: u8) -> i64 {
    boundary(|| {
        let text = unsafe { string_utility_utf8(bytes, count) }?;
        if text.contains('\0') {
            return Err("NUL is not valid in RML entity input".into());
        }
        let result =
            ffi::rml_transform_entities(text, decode != 0).map_err(|error| error.to_string())?;
        output(result)
    })
}

type ExpandedStringVisitor = unsafe extern "C" fn(usize, *const u8, usize) -> i32;

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_expand_string(
    bytes: *const u8,
    count: usize,
    delimiter: u8,
    quote: u8,
    unquote: u8,
    ignore_repeated_delimiters: u8,
    destination: usize,
    visitor: Option<ExpandedStringVisitor>,
) -> i64 {
    boundary(|| {
        let text = unsafe { string_utility_utf8(bytes, count) }?;
        let visit = visitor.ok_or("Missing expanded string visitor")?;
        if destination == 0
            || !delimiter.is_ascii()
            || delimiter == 0
            || !quote.is_ascii()
            || !unquote.is_ascii()
            || (quote == 0) != (unquote == 0)
            || text.contains('\0')
        {
            return Err("Invalid string expansion arguments".into());
        }
        let values = ffi::rml_expand_string(
            text,
            delimiter,
            quote,
            unquote,
            ignore_repeated_delimiters != 0,
        )
        .map_err(|error| error.to_string())?;
        for value in values {
            // SAFETY: managed supplies the live visitor and destination for this synchronous call.
            if unsafe { visit(destination, value.as_ptr(), value.len()) } == 0 {
                return Err("Could not return an expanded string".into());
            }
        }
        Ok(0)
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_convert_utf8_offset(
    bytes: *const u8,
    count: usize,
    offset: i32,
    scalar_to_byte: u8,
) -> i64 {
    boundary(|| {
        let text = unsafe { string_utility_utf8(bytes, count) }?;
        let scalar_to_byte = scalar_to_byte != 0;
        if offset < 0
            || if scalar_to_byte {
                offset as usize > text.chars().count()
            } else {
                !text.is_char_boundary(offset as usize)
            }
        {
            // -1 is the regular native failure code. -2 indicates an invalid caller offset.
            return Ok(-2);
        }
        Ok(i64::from(ffi::rml_convert_utf8_offset(
            text,
            offset,
            scalar_to_byte,
        )))
    })
}

fn is_fixed_point_decimal(text: &str) -> bool {
    let unsigned = text.strip_prefix(['+', '-']).unwrap_or(text);
    let Some((integer, fraction)) = unsigned.split_once('.') else {
        return false;
    };
    (!integer.is_empty() || !fraction.is_empty())
        && integer
            .bytes()
            .chain(fraction.bytes())
            .all(|byte| byte.is_ascii_digit())
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_transform_string(bytes: *mut u8, count: usize, operation: u8) -> i64 {
    boundary(|| {
        let text = unsafe { string_utility_utf8(bytes, count) }?;
        // Operation tag shared with StringTransform in string_utilities.hpp.
        const TRIM_TRAILING_DOT_ZEROS: u8 = 2;
        if operation == TRIM_TRAILING_DOT_ZEROS && !is_fixed_point_decimal(text) {
            return Ok(-2);
        }
        let result =
            ffi::rml_transform_string(text, operation).map_err(|error| error.to_string())?;
        if result.len() > count {
            return Err("The string transformation unexpectedly increased byte length".into());
        }
        if !result.is_empty() {
            // SAFETY: the UTF-8 borrow is finished, the caller pins count writable bytes,
            // and result is separately owned.
            unsafe { std::ptr::copy_nonoverlapping(result.as_ptr(), bytes, result.len()) };
        }
        Ok(result.len() as i64)
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_compare_ascii_ignore_case(
    left: *const u8,
    left_count: usize,
    right: *const u8,
    right_count: usize,
) -> i64 {
    boundary(|| {
        let left = unsafe { string_utility_utf8(left, left_count) }?;
        let right = unsafe { string_utility_utf8(right, right_count) }?;
        Ok(i64::from(ffi::rml_compare_ascii_ignore_case(left, right)))
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_seek_utf8_boundary(
    bytes: *const u8,
    count: usize,
    offset: i32,
    forward: u8,
) -> i64 {
    boundary(|| {
        let text = unsafe { string_utility_utf8(bytes, count) }?;
        if offset < 0 || offset as usize > text.len() {
            return Ok(-2);
        }
        Ok(i64::from(ffi::rml_seek_utf8_boundary(
            text,
            offset,
            forward != 0,
        )))
    })
}

#[unsafe(no_mangle)]
extern "C" fn rml_random_real(maximum: f32) -> f32 {
    ffi::rml_random_real(maximum)
}

#[unsafe(no_mangle)]
extern "C" fn rml_random_integer(maximum: i32) -> i32 {
    ffi::rml_random_integer(maximum)
}

#[unsafe(no_mangle)]
extern "C" fn rml_random_bool() -> u8 {
    u8::from(ffi::rml_random_bool())
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_start(cb: *const ffi::Callbacks, size: usize, custom: u8) -> i64 {
    boundary(|| {
        ACTIVE
            .compare_exchange(false, true, Ordering::AcqRel, Ordering::Acquire)
            .map_err(
                |_| "RmlUi is already active. Create another context on the current instance.",
            )?;
        // SAFETY: the managed caller supplies a table of static callbacks. C++ copies it before returning.
        match unsafe { ffi::start(cb, size, custom != 0) } {
            Ok(engine) => {
                ENGINE.set(engine);
                Ok(0)
            }
            Err(error) => {
                ACTIVE.store(false, Ordering::Release);
                Err(error.to_string())
            }
        }
    })
}

#[unsafe(no_mangle)]
extern "C" fn rml_stop() -> i64 {
    let status = with_engine(|engine| engine.shutdown().map(|_| 0).map_err(|e| e.to_string()));
    if status == 0 {
        ENGINE.set(cxx::UniquePtr::null());
        ACTIVE.store(false, Ordering::Release);
    }
    status
}

// SAFETY: input strings are NUL-terminated UTF-8 provided by LibraryImport for the duration of a call.
unsafe fn utf8<'a>(ptr: *const c_char) -> Result<&'a str, String> {
    if ptr.is_null() {
        return Err("Missing string".into());
    }
    unsafe { CStr::from_ptr(ptr) }
        .to_str()
        .map_err(|e| e.to_string())
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_load_style_sheet_memory(
    data: *const u8,
    len: usize,
    source: *const c_char,
    line: i32,
) -> i64 {
    with_engine(|engine| {
        if (data.is_null() && len != 0) || len > isize::MAX as usize {
            return Err("Invalid stylesheet buffer".into());
        }
        let bytes = if len == 0 {
            &[]
        } else {
            // SAFETY: LibraryImport pins the input span until the synchronous parser returns.
            unsafe { std::slice::from_raw_parts(data, len) }
        };
        engine
            .load_style_sheet_memory(bytes, unsafe { utf8(source)? }, line)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_load_stream(
    name: *const c_char,
    data: *const u8,
    len: usize,
    source: *const c_char,
) -> i64 {
    with_engine(|engine| {
        if data.is_null() || len == 0 || len > isize::MAX as usize {
            return Err("Invalid document buffer".into());
        }
        // SAFETY: the managed caller pins the entire buffer for this synchronous load.
        let bytes = unsafe { std::slice::from_raw_parts(data, len) };
        engine
            .load_stream(unsafe { utf8(name)? }, bytes, unsafe { utf8(source)? })
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_measure_text(
    text: *const c_char,
    family: *const c_char,
    size: i32,
    style: i32,
    weight: i32,
    language: *const c_char,
    direction: i32,
    kerning: i32,
    spacing: f32,
    previous: u32,
    metrics: *mut ffi::Metrics,
    advance: *mut i32,
) -> i64 {
    with_engine(|engine| {
        let text = unsafe { utf8(text)? };
        let family = unsafe { utf8(family)? };
        let language = unsafe { utf8(language)? };
        if metrics.is_null()
            || advance.is_null()
            || family.trim().is_empty()
            || size <= 0
            || !(0..=1).contains(&style)
            || !(0..=1000).contains(&weight)
            || !(0..=2).contains(&direction)
            || !(0..=2).contains(&kerning)
            || !spacing.is_finite()
            || char::from_u32(previous).is_none()
        {
            return Err("Invalid text measurement arguments".into());
        }
        // The two outputs are borrowed from the managed caller for this call only.
        unsafe {
            engine.measure_text(
                text, family, size, style, weight, language, direction, kerning, spacing, previous,
                metrics, advance,
            )
        }
        .map(i64::from)
        .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_load_font(
    path: *const c_char,
    data: *const u8,
    len: usize,
    family: *const c_char,
    style: i32,
    weight: i32,
    fallback: u8,
    index: i32,
) -> i64 {
    with_engine(|engine| {
        if (len != 0 && data.is_null()) || len > isize::MAX as usize {
            return Err("Invalid font buffer".into());
        }
        // The managed span is pinned until C++ has copied the data.
        let bytes = if len == 0 {
            &[]
        } else {
            unsafe { std::slice::from_raw_parts(data, len) }
        };
        engine
            .load_font(
                unsafe { utf8(path)? },
                bytes,
                unsafe { utf8(family)? },
                style,
                weight,
                fallback != 0,
                index,
            )
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_query_all(
    id: i64,
    selector: *const c_char,
    mode: i32,
    data: *mut *const i64,
) -> i64 {
    unsafe { query_matches(id, selector, mode, c"".as_ptr(), data) }
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_query_tags_until(
    id: i64,
    tag: *const c_char,
    stop_tag: *const c_char,
    data: *mut *const i64,
) -> i64 {
    unsafe { query_matches(id, tag, 1, stop_tag, data) }
}

unsafe fn query_matches(
    id: i64,
    selector: *const c_char,
    mode: i32,
    stop_tag: *const c_char,
    data: *mut *const i64,
) -> i64 {
    with_engine(|engine| {
        if data.is_null() {
            return Err("Missing query output".into());
        }
        let stop_tag = unsafe { utf8(stop_tag)? };
        let matches = engine
            .query_all(id, unsafe { utf8(selector)? }, mode, stop_tag)
            .map_err(|e| e.to_string())?;
        let count = matches.len();
        unsafe { *data = matches.as_ptr() };
        MATCHES.set(matches);
        Ok(count as i64)
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_scale(id: i64, scale: &mut f32) -> i64 {
    with_engine(|engine| {
        engine
            .element_scale(id, scale)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_bounds(
    id: i64,
    x: &mut f32,
    y: &mut f32,
    w: &mut f32,
    h: &mut f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .bounds(id, x, y, w, h)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_input_bounds(
    id: i64,
    x: &mut f32,
    y: &mut f32,
    w: &mut f32,
    h: &mut f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .input_bounds(id, x, y, w, h)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_input_selection(id: i64, start: &mut i32, end: &mut i32) -> i64 {
    with_engine(|engine| {
        engine
            .input_selection(id, start, end)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_box(
    id: i64,
    index: i32,
    data: &mut [f32; 14],
    offset: &mut [f32; 2],
) -> i64 {
    with_engine(|engine| {
        engine
            .element_box(id, index, data, offset)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_render_box(
    id: i64,
    area: i32,
    index: i32,
    data: &mut [f32; 12],
) -> i64 {
    with_engine(|engine| {
        engine
            .element_render_box(id, area, index, data)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_set_element_box(
    id: i64,
    data: &[f32; 14],
    append: u8,
    x: f32,
    y: f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .set_element_box(id, data, append != 0, x, y)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_offset(
    id: i64,
    area: i32,
    absolute: u8,
    output: &mut [f32; 2],
) -> i64 {
    with_engine(|engine| {
        engine
            .element_offset(id, area, absolute != 0, output)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_resolve_element_relative_length(
    id: i64,
    number: f32,
    unit: i32,
    target: i32,
    result: &mut f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .resolve_element_relative_length(id, number, unit, target, result)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_resolve_style_value(
    id: i64,
    number: f32,
    unit: i32,
    base: f32,
    length: u8,
    result: &mut f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .resolve_style_value(id, number, unit, base, length != 0, result)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_font_face_handle(id: i64, output: &mut usize) -> i64 {
    with_engine(|engine| {
        engine
            .font_face_handle(id, output)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_font_metrics(id: i64, output: *mut ffi::Metrics) -> i64 {
    with_engine(|engine| {
        if output.is_null() {
            return Err("The font metrics output is required".into());
        }
        unsafe { engine.element_font_metrics(id, output) }
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_measure_text(
    id: i64,
    text: *const c_char,
    previous: u32,
    width: &mut i32,
) -> i64 {
    with_engine(|engine| {
        engine
            .element_measure_text(id, unsafe { utf8(text)? }, previous, width)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_window_bounds(id: i64, area: i32, output: &mut [f32; 4]) -> i64 {
    with_engine(|engine| {
        engine
            .element_window_bounds(id, area, output)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_scissor_region(
    id: i64,
    force_clip_self: u8,
    output: &mut [i32; 4],
) -> i64 {
    with_engine(|engine| {
        engine
            .element_scissor_region(id, force_clip_self != 0, output)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_format_element_layout(id: i64, width: f32, height: f32) -> i64 {
    with_engine(|engine| {
        engine
            .format_element_layout(id, width, height)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_build_element_box(
    id: i64,
    width: f32,
    height: f32,
    inline_element: u8,
    output: &mut [f32; 14],
) -> i64 {
    with_engine(|engine| {
        engine
            .build_element_box(id, width, height, inline_element != 0, output)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_position_element_in_parent(id: i64, x: f32, y: f32, anchor: i32) -> i64 {
    with_engine(|engine| {
        engine
            .position_element_in_parent(id, x, y, anchor)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_element_layout(id: i64, output: &mut [f32; 15]) -> i64 {
    with_engine(|engine| {
        engine
            .element_layout(id, output)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_intrinsic_dimensions(
    id: i64,
    dimensions: &mut [f32; 2],
    ratio: &mut f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .intrinsic_dimensions(id, dimensions, ratio)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_project_point(id: i64, point: &mut [f32; 2]) -> i64 {
    with_engine(|engine| {
        engine
            .project_point(id, point)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

trait ReturnCode {
    fn into_code(self) -> ResultCode;
}
impl ReturnCode for () {
    fn into_code(self) -> ResultCode {
        Ok(0)
    }
}
impl ReturnCode for bool {
    fn into_code(self) -> ResultCode {
        Ok(i64::from(self))
    }
}
impl ReturnCode for i64 {
    fn into_code(self) -> ResultCode {
        Ok(self)
    }
}
impl ReturnCode for String {
    fn into_code(self) -> ResultCode {
        output(self)
    }
}

// Keep type conversion at the boundary, leaving the cxx side entirely typed.
macro_rules! export {
    (@ty property_metadata) => { &mut [i32; 3] };
    (@ty shorthand_metadata) => { &mut [i32; 2] };
    (@ty shorthand_entry) => { &mut [u8; 4] };
    (@ty property_ids) => { &mut [u8; 128] };
    (@ty shorthand_ids) => { &mut [u8; 255] };
    (@ty sprite_info) => { &mut [f32; 5] };
    (@ty out_int) => { &mut i32 };
    (@ty out_i64) => { &mut i64 };
    (@ty out_float) => { &mut f32 };
    (@ty out_usize) => { &mut usize };
    (@ty str) => { *const c_char };
    (@ty bool) => { u8 };
    (@ty $t:ident) => { $t };
    (@arg $value:ident str) => { unsafe { utf8($value)? } };
    (@arg $value:ident bool) => { $value != 0 };
    (@arg $value:ident $t:ident) => { $value };
    ($name:ident($($arg:ident : $ty:ident),* $(,)?)) => {
        #[unsafe(export_name = concat!("rml_", stringify!($name)))]
        unsafe extern "C" fn $name($($arg: export!(@ty $ty)),*) -> i64 {
            with_engine(|engine| {
                engine.$name($(export!(@arg $arg $ty)),*).map_err(|e| e.to_string())?.into_code()
            })
        }
    }
}

export!(document_count(name: str));
export!(document_by_id(name: str, id: str));
export!(document_at(name: str, index: i32));
export!(unload_all(name: str));
export!(documents_base_tag(name: str));
export!(set_documents_base_tag(name: str, tag: str));
export!(register_document_root_tag(tag: str));
export!(source_url(id: i64));
export!(parse_resource_url(source: str, destination: usize, parts: usize, parameter: usize));
export!(report_assertion(message: str, file_name: str, line_number: i32));
export!(log_message(type_: i32, message: str));
export!(log_parse_error(file_name: str, line_number: i32, message: str));
export!(is_modal(id: i64));
export!(pull_to_front(id: i64));
export!(push_to_back(id: i64));
export!(update_document(id: i64));
export!(find_next_tab_element(id: i64, current: i64, forward: bool, wrap: bool));
export!(register_document_script_loader(loader: usize));
export!(load_inline_script(id: i64, content: str, path: str, line: i32));
export!(load_external_script(id: i64, path: str));
export!(process_document_header(id: i64, source: str, title: str, resources: usize, read: usize));
export!(
    process_parsed_document_header(id: i64, source: str, title: str, resources: usize, read: usize)
);
export!(load_document_stream(name: str, handle: usize, source: str));
export!(
    parse_rml_xml(
        handle: usize,
        source: str,
        cdata_tags: str,
        inner_xml_attributes: str,
        destination: usize,
        visitor: usize,
    )
);
export!(parse_rml_document_header(handle: usize, source: str, destination: usize, visitor: usize));
export!(register_xml_cdata_tag(tag: str));
export!(get_xml_node_handler(tag: str, managed_token: out_usize));
export!(unregister_xml_node_handler(tag: str, token: usize));
export!(
    replace_xml_node_handler(
        tag: str,
        expected_token: usize,
        token: usize,
        visitor: usize,
        start_visitor: usize,
        element_start_visitor: usize,
        include_context: bool,
        child_handler: str,
    )
);
export!(register_xml_node_handler(tag: str, token: usize, visitor: usize));
export!(register_xml_node_handler_with_context(tag: str, token: usize, visitor: usize));
export!(
    register_xml_node_handler_with_child_selector(
        tag: str,
        token: usize,
        visitor: usize,
        start_visitor: usize,
        include_context: bool,
        child_handler: str,
    )
);
export!(
    register_xml_node_handler_with_element_selector(
        tag: str,
        token: usize,
        visitor: usize,
        start_visitor: usize,
        include_context: bool,
        child_handler: str,
    )
);
export!(
    register_xml_node_handler_with_children(
        tag: str,
        token: usize,
        visitor: usize,
        include_context: bool,
        child_handler: str,
    )
);
export!(
    load_font_stream(
        handle: usize,
        family: str,
        style: i32,
        weight: i32,
        fallback: bool,
        index: i32,
    )
);
export!(context_count());
export!(context_at(index: i32));
export!(context_exists(name: str));
export!(register_renderer(id: i32));
export!(release_textures(id: i32));
export!(release_texture(source: str, id: i32));
export!(release_compiled_geometry(id: i32));
export!(release_render_managers());
export!(retire_renderer(id: i32));
export!(render_manager_identity(name: str, node_id: i64));
export!(manager_viewport(name: str, id: i64, width: out_int, height: out_int));
export!(
    manager_texture(
        name: str,
        id: i64,
        source: str,
        definition_source: str,
        read_dimensions: bool,
        width: out_int,
        height: out_int,
    )
);
export!(
    manager_textures_equal(
        name: str,
        id: i64,
        source: str,
        definition_source: str,
        other_source: str,
        other_definition_source: str,
    )
);
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_make_pixel_callback_texture(
    name: *const c_char,
    id: i64,
    pixels: *const u8,
    length: usize,
    width: i32,
    height: i32,
) -> i64 {
    with_engine(|engine| {
        if pixels.is_null() || length == 0 || length > isize::MAX as usize {
            return Err("Invalid callback texture buffer".into());
        }
        // SAFETY: the managed caller pins the buffer until the native copy returns.
        let data = unsafe { std::slice::from_raw_parts(pixels, length) };
        engine
            .make_pixel_callback_texture(unsafe { utf8(name)? }, id, data, width, height)
            .map_err(|e| e.to_string())
    })
}

export!(
    make_factory_callback_texture(
        name: str,
        id: i64,
        renderer_id: i32,
        state: usize,
        generate: usize,
        drop: usize,
        accepted: out_int,
    )
);
export!(
    make_context_callback_texture(
        name: str,
        id: i64,
        renderer_id: i32,
        state: usize,
        generate: usize,
        drop: usize,
        accepted: out_int,
    )
);
export!(
    callback_texture_dimensions(name: str, id: i64, texture: i64, width: out_int, height: out_int)
);
export!(release_callback_texture(id: i64, texture: i64));
export!(compile_manager_filter(context_name: str, id: i64, name: str, source: usize));
export!(release_manager_filter(id: i64, filter: i64));
export!(compile_manager_shader(context_name: str, id: i64, name: str, source: usize));

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_draw_decorator_texture_with_shader(
    writer: usize,
    index: i32,
    shader: i64,
    manager: i64,
    texture: i64,
    source: *const u8,
    source_length: usize,
    definition: *const u8,
    definition_length: usize,
    x: f32,
    y: f32,
) -> i32 {
    // The active render already holds the engine. Use only its synchronous callback writer.
    unsafe {
        ffi::draw_decorator_texture_with_shader(
            writer,
            index,
            shader,
            manager,
            texture,
            source,
            source_length,
            definition,
            definition_length,
            x,
            y,
        )
    }
}
export!(release_manager_shader(id: i64, shader: i64));
unsafe fn with_manager_mesh_buffers(
    vertices: *const u8,
    vertex_length: usize,
    indices: *const i32,
    index_count: usize,
    use_mesh: impl FnOnce(&[u8], &[i32]) -> Result<i64, String>,
) -> Result<i64, String> {
    if vertices.is_null()
        || vertex_length == 0
        || vertex_length > isize::MAX as usize
        || indices.is_null()
        || !indices.is_aligned()
        || index_count == 0
        || index_count > isize::MAX as usize / std::mem::size_of::<i32>()
    {
        return Err("Invalid native mesh buffers".into());
    }
    // SAFETY: the managed callers pin both spans until the synchronous native copies return.
    let vertices = unsafe { std::slice::from_raw_parts(vertices, vertex_length) };
    let indices = unsafe { std::slice::from_raw_parts(indices, index_count) };
    use_mesh(vertices, indices)
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_make_manager_geometry(
    name: *const c_char,
    id: i64,
    vertices: *const u8,
    vertex_length: usize,
    indices: *const i32,
    index_count: usize,
) -> i64 {
    with_engine(|engine| {
        let use_mesh = |vertices: &[u8], indices: &[i32]| {
            engine
                .make_manager_geometry(unsafe { utf8(name)? }, id, vertices, indices)
                .map_err(|e| e.to_string())
        };
        unsafe {
            with_manager_mesh_buffers(vertices, vertex_length, indices, index_count, use_mesh)
        }
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_replace_manager_geometry(
    id: i64,
    geometry: i64,
    vertices: *const u8,
    vertex_length: usize,
    indices: *const i32,
    index_count: usize,
) -> i64 {
    with_engine(|engine| unsafe {
        with_manager_mesh_buffers(
            vertices,
            vertex_length,
            indices,
            index_count,
            |vertices, indices| {
                engine
                    .replace_manager_geometry(id, geometry, vertices, indices)
                    .map(|()| 0)
                    .map_err(|e| e.to_string())
            },
        )
    })
}

export!(release_manager_geometry(id: i64, geometry: i64));
export!(snapshot_textures());
export!(texture_source(index: i32));
export!(register_event_type(name: str, interruptible: bool, bubbles: bool, phase: i32));
export!(registered_event_name(id: i32));
export!(dispatch_event(id: i64, kind: str, value: str, present: bool));
export!(create_element(doc: i64, tag: str));
export!(create_text_node(doc: i64, text: str));
export!(clone_element(id: i64));
export!(import_element(destination: i64, source: i64));
export!(adopt_element(destination: i64, source: i64));

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_adoption_handles(
    destination: i64,
    source: i64,
    data: *mut *const i64,
) -> i64 {
    with_engine(|engine| {
        if data.is_null() {
            return Err("Missing adoption handle output".into());
        }
        let handles = engine
            .adoption_handles(destination, source)
            .map_err(|error| error.to_string())?;
        let count = handles.len();
        unsafe { *data = handles.as_ptr() };
        MATCHES.set(handles);
        Ok(count as i64)
    })
}
export!(append_child(parent: i64, child: i64, dom: bool));
export!(insert_before(parent: i64, child: i64, adjacent: i64));
export!(replace_child(parent: i64, inserted: i64, replaced: i64));
export!(remove_child(parent: i64, child: i64));
export!(element_is_alive(id: i64));
export!(is_detached(id: i64));
export!(release_detached(id: i64));
export!(get_text(id: i64));
export!(is_text_node(id: i64));
export!(get_text_node_text(id: i64));
export!(
    generate_text_line(
        id: i64,
        offset: i32,
        maximum_width: f32,
        right_spacing: f32,
        flags: u8,
        destination: usize,
        visitor: usize,
    )
);
export!(clear_text_lines(id: i64));
export!(add_text_line(id: i64, text: str, x: f32, y: f32));
export!(suppress_text_auto_layout(id: i64));
export!(snapshot_text_lines(id: i64, destination: usize, visitor: usize));
export!(model_bind_property(id: i64, name: str, kind: i32, token: i64, writable: bool));
export!(model_bind_map(id: i64, name: str, source: usize, writable: bool));
export!(model_replace_map(id: i64, name: str, source: usize));
export!(model_bind_map_rows(id: i64, name: str, source: usize, read: usize, writable: bool));
export!(model_replace_map_rows(id: i64, name: str, source: usize, read: usize));
export!(model_publish_data_tree(id: i64, name: str, source: usize, read: usize, replace: bool));
export!(model_bind_writable_data_tree(id: i64, name: str, source: usize, read: usize));
export!(
    model_publish_live_data_tree(
        id: i64,
        name: str,
        source: usize,
        read: usize,
        read_scalar: usize,
        write_scalar: usize,
        replace: bool,
    )
);
export!(model_bind_dynamic_data_tree(id: i64, name: str, kind: i32, token: i64, access: usize));
export!(model_register_list_map_definition(id: i64, name: str, source: usize, read: usize));
export!(model_bind_list_map(id: i64, name: str, definition: str, source: usize, read: usize));
export!(model_replace_list_map(id: i64, name: str, source: usize, read: usize));
export!(model_register_scalar(id: i64, token: i64, kind: i32, read: usize, write: usize));
export!(model_bind_scalar(id: i64, name: str, definition: i64, token: i64, writable: bool));
export!(
    model_bind_typed_func(
        id: i64,
        name: str,
        token: i64,
        kind: i32,
        read: usize,
        write: usize,
        writable: bool,
    )
);
export!(model_dirty_variable(id: i64, name: str));
export!(snapshot_data_variable_kinds(id: i64, destination: usize, visitor: usize));
export!(
    snapshot_named_data_variable_kinds(
        context_name: str,
        model_name: str,
        destination: usize,
        visitor: usize,
    )
);
export!(named_data_variable_dirty(context_name: str, model_name: str, root: str, mark: bool));
export!(
    read_named_data_variable(
        context_name: str,
        model_name: str,
        root: str,
        transfer: usize,
        read: usize,
        write: usize,
    )
);
export!(
    inspect_named_data_variable(
        context_name: str,
        model_name: str,
        root: str,
        operation: i32,
        transfer: usize,
        read: usize,
        write: usize,
    )
);
export!(
    write_named_data_variable(
        context_name: str,
        model_name: str,
        root: str,
        transfer: usize,
        read: usize,
    )
);
export!(
    materialize_named_lua_data_variable(
        context_name: str,
        model_name: str,
        root: str,
        transfer: usize,
        read: usize,
    )
);
export!(register_lua_data_variable_path_materializer(materializer: usize));
export!(register_lua_data_variable_writer(writer: usize));
export!(register_lua_data_variable_inspector(inspector: usize));
export!(register_lua_data_variable_path_writer(writer: usize));
export!(
    model_access_variable(
        id: i64,
        root: str,
        operation: i32,
        transfer: usize,
        read: usize,
        write: usize,
    )
);
export!(model_bind_array(id: i64, name: str, kind: i32, token: i64));
export!(default_scroll(name: str, behavior: i32, speed: f32));
export!(scroll_into_view(id: i64, vertical: i32, horizontal: i32, behavior: i32, parentage: i32));
export!(scroll_to(id: i64, x: f32, y: f32, behavior: i32));
export!(unfocus_document(name: str, id: i64));
export!(dispatch_parameters_by_id(id: i64, event_id: i32, source: usize));
export!(dispatch_parameters(id: i64, kind: str, source: usize));
export!(
    dispatch_parameters_with_flags(
        id: i64,
        kind: str,
        source: usize,
        interruptible: bool,
        bubbles: bool,
    )
);
export!(
    project_event(
        id: i64,
        current: i64,
        kind: str,
        phase: i32,
        source: usize,
        destination: usize,
        visitor: usize,
    )
);
export!(model_bind_event(id: i64, name: str, token: i64));
export!(model_invoke_transform(id: i64, name: str, transfer: usize, read: usize, write: usize));
export!(model_register_transform(id: i64, name: str, token: i64));
export!(registry_invoke_transform(id: i64, name: str, transfer: usize, read: usize, write: usize));
export!(registry_register_transform(id: i64, name: str, token: i64));
export!(input_set_selection(id: i64, start: i32, end: i32));
export!(input_set_cursor(id: i64, position: i32));
export!(input_set_text(id: i64, text: str, start: i32, end: i32));
export!(input_set_composition(id: i64, start: i32, end: i32));
export!(input_commit_composition(id: i64, text: str));
export!(class_names(id: i64));
export!(set_class_names(id: i64, names: str));
export!(element_address(id: i64, include_pseudo_classes: bool, include_parents: bool));
export!(run_extension_element_operation(id: i64, operation: usize));
export!(element_contains(id: i64, other: i64));
export!(element_matches_native_class(id: i64, exemplar: i64, include_derived: bool));
export!(focus_leaf(id: i64));
export!(offset_parent(id: i64));
export!(closest_scrollable_container(id: i64));
export!(element_visible(id: i64, include_ancestors: bool));
export!(focus_visible(id: i64, focus_visible: bool));
export!(attribute_count(id: i64));
export!(all_child_count(id: i64, include_non_dom: bool));
export!(
    element_child_snapshot(
        id: i64,
        index: i32,
        include_non_dom: bool,
        destination: usize,
        visitor: usize,
    )
);
export!(is_replaced(id: i64));
export!(point_within(id: i64, x: f32, y: f32));
export!(local_property(id: i64, name: str));
export!(dispatcher_summary(id: i64));
export!(set_element_id(id: i64, value: str));
export!(first_child(id: i64));
export!(last_child(id: i64));
export!(has_child_nodes(id: i64));
export!(element_has_context(id: i64));
export!(element_has_document(id: i64));
export!(
    model_tree_node(id: i64, token: i64, type_: i32, secondary: i64, kind: i32, writable: bool)
);
export!(
    model_tree_registered_scalar(id: i64, token: i64, definition: i64, read: usize, write: usize)
);
export!(model_tree_variant_scalar(id: i64, token: i64, read: usize, write: usize));
export!(model_tree_add(id: i64, parent: i64, child: i64, name: str));
export!(model_tree_bind(id: i64, token: i64, definition: i64, name: str));
export!(model_tree_cancel(id: i64));
export!(model_row_begin(id: i64, token: i64));
export!(model_row_member(id: i64, token: i64, name: str, kind: i32, member: i64, writable: bool));
export!(model_row_bind(id: i64, token: i64, name: str));
export!(model_row_cancel(id: i64, token: i64));
export!(snapshot_pseudo_classes(id: i64));
export!(pseudo_class_at(index: i32));
#[unsafe(no_mangle)]
extern "C" fn rml_tween_name(incoming: i32, outgoing: i32) -> i64 {
    boundary(|| output(ffi::tween_name(incoming, outgoing).map_err(|e| e.to_string())?))
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_evaluate_tween(
    incoming: i32,
    outgoing: i32,
    callback: usize,
    progress: f32,
    result: &mut f32,
) -> i64 {
    boundary(|| {
        // SAFETY: for custom curves the caller keeps the cdecl float(float) delegate alive for this call.
        *result = unsafe { ffi::evaluate_tween(incoming, outgoing, callback, progress) }
            .map_err(|e| e.to_string())?;
        Ok(0)
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_animate_property(
    id: i64,
    property: *const c_char,
    target: *const c_char,
    seconds: f32,
    incoming: i32,
    outgoing: i32,
    callback: usize,
    iterations: i32,
    alternate: u8,
    delay: f32,
    start: *const c_char,
    has_start: u8,
    key: u8,
) -> i64 {
    with_engine(|engine| {
        // SAFETY: C# supplies UTF-8 strings for this call and roots custom callbacks until engine shutdown.
        unsafe {
            engine.animate_property(
                id,
                utf8(property)?,
                utf8(target)?,
                seconds,
                incoming,
                outgoing,
                callback,
                iterations,
                alternate != 0,
                delay,
                utf8(start)?,
                has_start != 0,
                key != 0,
            )
        }
        .map_err(|e| e.to_string())?
        .into_code()
    })
}
export!(format_unit(unit: i32, fallback: str));
export!(format_numeric_value(number: f32, unit: i32));
export!(format_variant(transfer: usize));
export!(parse_variant(text: str, kind: i32, transfer: usize));

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_convert_owned_variant(
    source: usize,
    kind: i32,
    destination: usize,
    visitor: usize,
) -> i32 {
    // The conversion owns its result until the visitor returns. Neither the engine nor OUTPUT is borrowed.
    unsafe { ffi::convert_owned_variant(source, kind, destination, visitor) }
}

export!(typed_attribute(id: i64, name: str, transfer: usize, write: bool));
export!(snapshot_form_submission(id: i64, name: str, value: str, destination: usize));
export!(get_attributes(id: i64, destination: usize));
export!(set_attributes(id: i64, source: usize));
export!(element_position(id: i64));
export!(element_display(id: i64));
export!(element_float(id: i64));
export!(style_property(id: i64, name: str, local: bool, destination: usize));
export!(computed_style_properties(id: i64, destination: usize));
export!(
    computed_style_motion(
        id: i64,
        destination: usize,
        animation: usize,
        transition: usize,
        transform: usize,
    )
);
export!(inspect_element_style(id: i64, kind: i32, key: i32, name: str, destination: usize));
export!(
    inspect_resolved_keyframe_property(
        id: i64,
        name: str,
        index: i32,
        key: i32,
        destination: usize,
    )
);
export!(copy_element_inline_styles(id: i64, dictionary: i64));
export!(element_style_is_dirty(id: i64));
export!(
    resolve_property_relative_length(
        id: i64,
        property: i32,
        number: f32,
        unit: i32,
        result: out_float,
    )
);
export!(local_style_properties(id: i64, destination: usize));
export!(iterate_local_properties(id: i64, filter: i64, destination: usize));
export!(property_dictionary_create());
export!(local_property_dictionary_create(kind: i32, name: str));
export!(property_dictionary_release(id: i64));
export!(property_dictionary_count(id: i64));
export!(property_dictionary_empty(id: i64));
export!(property_dictionary_prepare_parse(id: i64, name: str, value: str));
export!(property_dictionary_prepare_parse_id(id: i64, key: i32, shorthand: bool, value: str));
export!(property_dictionary_set_defaults(id: i64));
export!(property_dictionary_replace(target: i64, source: i64));
export!(property_dictionary_set(id: i64, property: i64));
export!(property_dictionary_retain_property(id: i64, property: i32, destination: usize));
export!(element_apply_property_dictionary(id: i64, dictionary: i64));
export!(element_replace_inline_style_dictionary(id: i64, dictionary: i64));
export!(property_dictionary_read(id: i64, name: str, destination: usize));
export!(property_dictionary_remove(id: i64, name: str));
export!(property_dictionary_copy(target: i64, source: i64, name: str));
export!(
    local_property_dictionary_read_id(
        dictionary: i64,
        id: i32,
        shorthand: bool,
        destination: usize,
    )
);
export!(local_property_dictionary_remove_id(dictionary: i64, id: i32, shorthand: bool));
export!(local_property_dictionary_copy_id(target: i64, source: i64, id: i32, shorthand: bool));
export!(property_dictionary_snapshot(id: i64, destination: usize));
export!(
    local_property_dictionary_snapshot(
        id: i64,
        properties: usize,
        custom: usize,
        shorthands: usize,
        ids: property_ids,
        shorthand_keys: shorthand_ids,
    )
);
export!(property_dictionary_format(id: i64, include_names: bool, delimiter: u8));
export!(property_dictionary_import(target: i64, source: i64, specificity: i32));
export!(property_dictionary_merge(target: i64, source: i64, offset: i32));
export!(property_dictionary_clear(id: i64));
export!(property_dictionary_source(id: i64, path: str, line: i32, rule: str));
export!(parse_property_declaration(name: str, value: str, destination: usize));
export!(parse_property_declaration_id(id: i32, shorthand: bool, value: str, destination: usize));
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_registered_properties(
    group: i32,
    shorthand: i32,
    result: &mut [u8; 128],
) -> i64 {
    with_engine(|engine| {
        engine
            .registered_properties(group, shorthand, result)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_describe_property(
    id: i32,
    destination: usize,
    metadata: &mut [i32; 3],
) -> i64 {
    with_engine(|engine| {
        engine
            .describe_property(id, destination, metadata)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_animate_parsed_property(
    id: i64,
    target: i64,
    start: i64,
    seconds: f32,
    incoming: i32,
    outgoing: i32,
    callback: usize,
    iterations: i32,
    alternate: u8,
    delay: f32,
    key: u8,
) -> i64 {
    with_engine(|engine| {
        // SAFETY: the managed session retains the callback through shutdown, including all animation keys.
        unsafe {
            engine.animate_parsed_property(
                id,
                target,
                start,
                seconds,
                incoming,
                outgoing,
                callback,
                iterations,
                alternate != 0,
                delay,
                key != 0,
            )
        }
        .map(i64::from)
        .map_err(|e| e.to_string())
    })
}

export!(has_element_instancer(tag: str));
export!(
    register_element_instancer(
        tag: str,
        token: i64,
        create: usize,
        release: usize,
        notify: usize,
        intrinsic: usize,
        default_action: usize,
        render: usize,
    )
);
export!(
    register_element_instancer_with_script(
        tag: str,
        token: i64,
        create: usize,
        release: usize,
        notify: usize,
        intrinsic: usize,
        default_action: usize,
        render: usize,
    )
);
export!(
    register_element_instancer_with_baseline(
        tag: str,
        token: i64,
        create: usize,
        release: usize,
        notify: usize,
        intrinsic: usize,
        default_action: usize,
        render: usize,
        baseline: usize,
    )
);
export!(
    register_element_instancer_with_hit_test(
        tag: str,
        token: i64,
        create: usize,
        release: usize,
        notify: usize,
        intrinsic: usize,
        default_action: usize,
        render: usize,
        baseline: usize,
        hit_test: usize,
    )
);
export!(element_script_object(id: i64));
export!(invalidate_custom_layout(id: i64));
export!(
    replace_element_instancer(
        tag: str,
        token: i64,
        create: usize,
        release: usize,
        notify: usize,
        intrinsic: usize,
        default_action: usize,
        render: usize,
        baseline: usize,
        hit_test: usize,
    )
);
export!(
    register_decorator_instancer(
        name: str,
        token: i64,
        props: usize,
        count: usize,
        shorthand: i32,
        create: usize,
        release: usize,
        generate: usize,
        render: usize,
    )
);
export!(
    register_decorator_instancer_with_resources(
        name: str,
        token: i64,
        props: usize,
        count: usize,
        shorthand: i32,
        create: usize,
        release: usize,
        generate: usize,
        render: usize,
    )
);
export!(
    register_filter_instancer(
        name: str,
        token: i64,
        props: usize,
        count: usize,
        shorthand: i32,
        create: usize,
        release: usize,
        compile: usize,
        overflow: usize,
    )
);
export!(
    register_font_effect_instancer(
        name: str,
        token: i64,
        props: usize,
        count: usize,
        shorthand: i32,
        create: usize,
        release: usize,
        metrics: usize,
        generate: usize,
    )
);
export!(register_style_parser(name: str, token: i64, callback: usize));
export!(has_property_parser(name: str));
export!(
    parse_style_value(name: str, value: str, arguments: usize, count: usize, destination: usize)
);
export!(apply_data_views_controllers(id: i64));
export!(create_local_specification(name: str));
export!(
    register_local_property(
        spec: str,
        name: str,
        value: str,
        parsers: usize,
        count: usize,
        inherited: bool,
        layout: bool,
        relative: i32,
    )
);
export!(register_local_shorthand(spec: str, name: str, properties: str, type_: i32));
export!(
    register_local_property_with_id(
        spec: str,
        name: str,
        value: str,
        parsers: usize,
        count: usize,
        inherited: bool,
        layout: bool,
        relative: i32,
        id: i32,
    )
);
export!(
    register_local_shorthand_with_id(spec: str, name: str, properties: str, type_: i32, id: i32)
);
export!(set_local_property_relative_target(spec: str, id: i32, relative: i32));
export!(add_local_property_parser(spec: str, id: i32, parser: str, parameters: str));
export!(
    register_style_property(
        name: str,
        value: str,
        parser: str,
        parameters: str,
        inherited: bool,
        layout: bool,
        relative: i32,
    )
);
export!(
    register_style_property_with_parsers(
        name: str,
        value: str,
        parsers: usize,
        count: usize,
        inherited: bool,
        layout: bool,
        relative: i32,
    )
);
export!(add_style_property_parser(id: i32, parser: str, parameters: str));
export!(set_style_property_relative_target(id: i32, relative: i32));
export!(register_style_shorthand(name: str, properties: str, type_: i32));
export!(property_id(name: str));
export!(shorthand_id(name: str));
export!(property_name(id: i32));
export!(shorthand_name(id: i32));
export!(create_transform_property(input: usize, count: usize, destination: usize));
export!(create_transition_property(mode: i32, input: usize, count: usize, destination: usize));
export!(
    create_transition_property_with_tweens(
        mode: i32,
        input: usize,
        count: usize,
        callbacks: usize,
        callback_count: usize,
        destination: usize,
    )
);
export!(
    create_animation_property(
        input: usize,
        count: usize,
        names: usize,
        names_size: usize,
        destination: usize,
    )
);
export!(
    create_animation_property_with_tweens(
        input: usize,
        count: usize,
        names: usize,
        names_size: usize,
        callbacks: usize,
        callback_count: usize,
        destination: usize,
    )
);
export!(parse_property(id: i32, text: str, destination: usize));
export!(property_definition_value(handle: i64, converted: out_int));
export!(parsed_property_transform(handle: i64, destination: usize, writer: usize));
export!(parsed_property_font_effects(handle: i64, destination: usize, writer: usize));
export!(release_property(handle: i64));
export!(set_parsed_property(id: i64, handle: i64));
export!(instance_element_decorators(id: i64, declaration: i64));
export!(remove_property_by_id(id: i64, property: i32));
export!(style_property_by_id(id: i64, property: i32, local: bool, destination: usize));
export!(retain_element_style_property(id: i64, property: i32, local: bool, destination: usize));
export!(register_plugin(token: i64, events: i32, track_element_identity: bool));
export!(unregister_plugin(token: i64));
export!(load_style_sheet(path: str));
export!(load_style_sheet_stream(handle: usize, source: str, line: i32));
export!(load_style_sheet_text(text: str, source: str, line: i32));
export!(clear_style_sheet_cache());
export!(clear_template_cache());
export!(release_style_sheet_container(handle: i64));
export!(combine_sheet_containers(first: i64, second: i64));
export!(merge_sheet_container(first: i64, second: i64));
export!(update_compiled_style_sheet(handle: i64, context: str));
export!(document_style_sheet_container(id: i64));
export!(media_query_block_count(id: i64, document_owned: bool, compiled: out_int));
export!(
    media_query_block(
        id: i64,
        document_owned: bool,
        index: i32,
        destination: usize,
        active: out_int,
        negated: out_int,
    )
);
export!(
    media_style_sheet_block(
        id: i64,
        document_owned: bool,
        index: i32,
        destination: usize,
        active: out_int,
        negated: out_int,
    )
);
export!(open_media_block_style_sheet(id: i64, document_owned: bool, index: i32));
export!(set_document_style_sheet_container(id: i64, handle: i64));
export!(has_style_sheet(kind: i32, id: i64));
export!(sprite_source(kind: i32, id: i64, name: str, definition: bool));
export!(sheet_properties(kind: i32, id: i64, element: i64, destination: usize));
export!(copy_sheet_element_declarations(kind: i32, id: i64, element: i64, dictionary: i64));
export!(combine_style_sheets(kind: i32, id: i64, other_kind: i32, other_id: i64));
export!(merge_style_sheet(owned: i64, other_kind: i32, other_id: i64));
export!(build_node_index(owned: i64));
export!(release_style_sheet(owned: i64));
export!(keyframes(kind: i32, id: i64, name: str, ids: property_ids, count: out_int));
export!(
    keyframe_at(kind: i32, id: i64, name: str, index: i32, destination: usize, time: out_float)
);
export!(named_decorator(kind: i32, id: i64, name: str, destination: usize, ids: property_ids));
export!(sheet_sprite(kind: i32, id: i64, name: str, info: sprite_info, line: out_int));
export!(has_effect_specification(kind: i32, effect: str));
export!(
    describe_effect_property(
        kind: i32,
        effect: str,
        id: i32,
        name: str,
        destination: usize,
        metadata: property_metadata,
    )
);
export!(
    describe_effect_shorthand(
        kind: i32,
        effect: str,
        id: i32,
        name: str,
        metadata: shorthand_metadata,
        count: out_int,
    )
);
export!(effect_shorthand_item(kind: i32, effect: str, id: u8, index: i32, result: shorthand_entry));
export!(effect_registered_properties(kind: i32, effect: str, group: i32, result: property_ids));
export!(
    parse_effect_declaration(
        kind: i32,
        effect: str,
        id: u8,
        shorthand: bool,
        value: str,
        destination: usize,
        ids: property_ids,
    )
);
export!(effect_property_id(kind: i32, effect: str, name: str));
export!(
    parse_effect_property_value(
        kind: i32,
        effect: str,
        id: u8,
        value: str,
        destination: usize,
        converted: out_int,
    )
);
export!(is_structural_data_view(name: str));
export!(structural_attribute_count());
export!(structural_attribute_at(index: i32));
export!(instance_element(parent: i64, instancer: str, tag: str, source: usize));
export!(instance_element_text(parent: i64, text: str));
export!(instance_element_stream(parent: i64, handle: usize, source: str));
export!(instance_element_stream_with_cdata(parent: i64, handle: usize, source: str, tags: str));
export!(
    effect_declaration_snapshot(
        kind: i32,
        effect: str,
        id: i32,
        shorthand: bool,
        name: str,
        value: str,
        destination: usize,
        ids: property_ids,
        property_count: out_int,
        variable_shorthand: out_int,
    )
);
export!(
    effect_properties(
        kind: i32,
        effect: str,
        name: str,
        value: str,
        defaults: bool,
        destination: usize,
        ids: property_ids,
    )
);
export!(describe_shorthand(id: i32, metadata: shorthand_metadata));
export!(shorthand_item(id: i32, index: i32, result: shorthand_entry));
export!(version());
export!(box_count(id: i64));
export!(clip_area(id: i64));
export!(set_clip_area(id: i64, area: i32));
export!(set_overflow_rectangle(id: i64, width: f32, height: f32, clamp: bool));
export!(set_element_offset(id: i64, x: f32, y: f32, parent: i64, fixed_position: bool));
export!(release_fonts());
export!(create(name: str, width: i32, height: i32, renderer_id: i32, custom_input: bool));
export!(set_text_input_handler(binding: i32));
export!(context_text_input_binding(name: str));
export!(remove(name: str));
export!(
    register_data_binding(
        type_: str,
        registration: u64,
        create: usize,
        release: usize,
        view: usize,
        controller: usize,
    )
);
export!(
    register_structural_data_view(
        type_: str,
        registration: u64,
        create: usize,
        release: usize,
        view: usize,
    )
);
export!(model_create(context_name: str, name: str));
export!(model_create_allow_missing(context_name: str, name: str));
export!(register_data_model_registry(id: i64));
export!(
    model_create_with_registry(
        context_name: str,
        name: str,
        registry_id: i64,
        allow_missing_variables: bool,
    )
);
export!(snapshot_data_model_names(context_name: str, destination: usize, visitor: usize));
export!(model_remove(id: i64));
export!(remove_named_data_model(context_name: str, name: str));
export!(model_bind(id: i64, name: str, kind: i32, text: str, number: f64, boolean: bool));
export!(model_bind_int_constant(id: i64, name: str, value: i32));
export!(model_set(id: i64, name: str, kind: i32, text: str, number: f64, boolean: bool));
export!(model_text(id: i64, name: str));
export!(model_bool(id: i64, name: str));
export!(model_dirty(id: i64, name: str));
export!(model_dirty_all(id: i64));
export!(debugger_init(name: str));
export!(debugger_shutdown(generation: i64));
export!(debugger_context(generation: i64, name: str));
export!(debugger_clear_context(generation: i64));
export!(debugger_visible(generation: i64));
export!(debugger_set_visible(generation: i64, visible: bool));
export!(create_document(name: str, tag: str));
export!(theme(name: str, theme: str, active: bool));
export!(theme_active(name: str, theme: str));
export!(cursor(name: str, enabled: bool));
export!(mouse_interacting(name: str));
export!(context_root_element(name: str));
export!(context_element(name: str, focus: bool));
export!(element_at_point(name: str, x: f32, y: f32, ignore: i64, root: i64));
export!(context_target(name: str, focus: bool, handle: out_i64));
export!(context_hit_test(name: str, x: f32, y: f32, ignore: i64, root: i64, handle: out_i64));
export!(element_document(name: str, id: i64));
export!(event_element_document(name: str, id: i64));
#[unsafe(no_mangle)]
extern "C" fn rml_event_element_attachment(id: i64) -> i64 {
    with_engine(|engine| {
        let mut owner = String::new();
        let document = engine
            .event_element_attachment(id, &mut owner)
            .map_err(|error| error.to_string())?;
        if document != 0 {
            output(owner)?;
        }
        Ok(document)
    })
}
export!(request_update(name: str, delay: f64));
export!(relative(id: i64, relation: i32, index: i32));
export!(closest(id: i64, selector: str));
export!(matches(id: i64, selector: str));
export!(pseudo(id: i64, name: str));
export!(set_pseudo(id: i64, name: str, value: bool));
export!(set_scroll(id: i64, left: f32, top: f32));
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_scrollbar_snapshot(
    id: i64,
    axis: i32,
    include_bounds: bool,
    bounds: &mut [f32; 4],
    size: &mut f32,
) -> i64 {
    with_engine(|engine| {
        engine
            .scrollbar_snapshot(id, axis, include_bounds, bounds, size)
            .map(i64::from)
            .map_err(|e| e.to_string())
    })
}

export!(scrollbar_action(id: i64, action: i32, axis: i32, width: f32));
export!(set_scroll_left(id: i64, value: f32));
export!(set_scroll_top(id: i64, value: f32));
export!(resize(name: str, width: i32, height: i32));
export!(scale(name: str, ratio: f32));
export!(update(name: str));
export!(render(name: str));
export!(mouse_move(name: str, x: i32, y: i32, modifiers: i32));
export!(mouse_button(name: str, button: i32, down: bool, modifiers: i32));
export!(wheel(name: str, x: f32, y: f32, modifiers: i32));
export!(mouse_leave(name: str));
export!(key(name: str, key: i32, down: bool, modifiers: i32));
export!(text_input(name: str, text: str));
export!(text_input_character(name: str, scalar: i32));
export!(text_input_ascii(name: str, ascii: u8));
export!(load(name: str, source: str, path: str, file: bool));
export!(show(id: i64, modal: i32, focus: i32, scroll: i32));
export!(hide(id: i64));
export!(close(id: i64));
export!(title(id: i64));
export!(set_title(id: i64, title: str));
export!(reload_styles(id: i64));
export!(query(id: i64, query: str, by_id: bool));
export!(exact_element_id(id: i64, value: str));
export!(append(id: i64, tag: str));
export!(tag(id: i64));
export!(element_id(id: i64));
export!(markup(id: i64));
export!(set_markup(id: i64, value: str));
export!(set_text(id: i64, text: str));
export!(value(id: i64));
export!(set_value(id: i64, value: str));
export!(has_class(id: i64, name: str));
export!(set_class(id: i64, name: str, enabled: bool));
export!(has_attribute(id: i64, name: str));
export!(attribute(id: i64, name: str));
export!(set_attribute(id: i64, name: str, value: str));
export!(remove_attribute(id: i64, name: str));
export!(property(id: i64, name: str));
export!(set_property(id: i64, name: str, value: str));
export!(remove_property(id: i64, name: str));
export!(blur(id: i64));
export!(click(id: i64));
export!(register_inline_event_instancer(create: usize, notify: usize, process: usize));
export!(register_context_instancer(create: usize, release: usize));
export!(register_event_instancer(create: usize, release: usize));
export!(listen(id: i64, owner: str, kind: str, token: u64, capture: bool));
export!(listen_with_elements(id: i64, owner: str, kind: str, token: u64, capture: bool));
export!(unlisten(token: u64));

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_context_info(
    name: *const c_char,
    width: *mut i32,
    height: *mut i32,
    scale: *mut f32,
    delay: *mut f64,
) -> i64 {
    with_engine(|engine| {
        if width.is_null() || height.is_null() || scale.is_null() || delay.is_null() {
            return Err("Missing output".into());
        }
        engine
            .context_info(
                unsafe { utf8(name)? },
                unsafe { &mut *width },
                unsafe { &mut *height },
                unsafe { &mut *scale },
                unsafe { &mut *delay },
            )
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_scroll(id: i64, left: *mut f32, top: *mut f32) -> i64 {
    with_engine(|engine| {
        if left.is_null() || top.is_null() {
            return Err("Missing output".into());
        }
        engine
            .scroll(id, unsafe { &mut *left }, unsafe { &mut *top })
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_model_number(id: i64, name: *const c_char, value: *mut f64) -> i64 {
    with_engine(|engine| {
        if value.is_null() {
            return Err("Missing output".into());
        }
        engine
            .model_number(id, unsafe { utf8(name)? }, unsafe { &mut *value })
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_touch(
    name: *const c_char,
    phase: i32,
    ids: *const usize,
    xs: *const f32,
    ys: *const f32,
    len: usize,
    modifiers: i32,
) -> i64 {
    with_engine(|engine| {
        let (ids, xs, ys) = if len == 0 {
            (&[][..], &[][..], &[][..])
        } else {
            if ids.is_null() || xs.is_null() || ys.is_null() {
                return Err("Missing touch arrays".into());
            }
            unsafe {
                (
                    std::slice::from_raw_parts(ids, len),
                    std::slice::from_raw_parts(xs, len),
                    std::slice::from_raw_parts(ys, len),
                )
            }
        };
        engine
            .touch(unsafe { utf8(name)? }, phase, ids, xs, ys, modifiers)
            .map_err(|e| e.to_string())?
            .into_code()
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn last_output() -> String {
        unsafe { CStr::from_ptr(rml_output()) }
            .to_str()
            .unwrap()
            .into()
    }

    #[test]
    fn rejects_invalid_callback_table_and_releases_startup_lock() {
        for _ in 0..2 {
            assert_eq!(unsafe { rml_start(std::ptr::null(), 0, 0) }, -1);
            assert!(last_output().contains("callback ABI"));
        }
    }

    #[test]
    fn missing_session_returns_a_diagnostic_instead_of_dereferencing() {
        assert_eq!(unsafe { update(c"missing".as_ptr()) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
        assert_eq!(rml_stop(), -1);
    }

    #[test]
    fn render_resource_exports_preserve_caller_outputs_without_a_session() {
        let context = c"missing".as_ptr();
        let effect = c"custom".as_ptr();
        let mut accepted = 27;
        let mut width = 31;
        let mut height = 37;
        assert_eq!(
            unsafe { make_factory_callback_texture(context, 1, 0, 0, 0, 0, &mut accepted) },
            -1
        );
        assert_eq!(accepted, 27);
        assert_eq!(
            unsafe { callback_texture_dimensions(context, 1, 2, &mut width, &mut height) },
            -1
        );
        assert_eq!((width, height), (31, 37));
        assert_eq!(unsafe { compile_manager_filter(context, 1, effect, 0) }, -1);
        assert_eq!(unsafe { compile_manager_shader(context, 1, effect, 0) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn element_queries_do_not_write_outputs_without_a_session() {
        let mut data = [1.0; 14];
        let mut offset = [2.0; 2];
        let mut handle = usize::MAX;
        let mut endpoint = 7;
        let mut matches = std::ptr::null();
        assert_eq!(
            unsafe { rml_element_box(1, i32::MIN, &mut data, &mut offset) },
            -1
        );
        assert_eq!(
            unsafe { rml_element_render_box(1, 2, 0, &mut [0.0; 12]) },
            -1
        );
        assert_eq!(unsafe { rml_set_element_box(1, &data, 1, 3.0, 4.0) }, -1);
        assert_eq!(
            unsafe { rml_build_element_box(1, 120.0, 100.0, 0, &mut data) },
            -1
        );
        assert_eq!(unsafe { rml_element_offset(1, 1, 1, &mut offset) }, -1);
        assert_eq!(unsafe { rml_font_face_handle(1, &mut handle) }, -1);
        assert_eq!(unsafe { set_scroll_left(1, 15.0) }, -1);
        assert_eq!(unsafe { scrollbar_action(1, 0, 0, 15.0) }, -1);
        assert_eq!(unsafe { set_scroll_top(1, 20.0) }, -1);
        assert_eq!(
            unsafe { rml_query_all(1, c"div".as_ptr(), 1, &mut matches) },
            -1
        );
        assert_eq!(
            unsafe { context_target(c"hud".as_ptr(), 1, &mut endpoint) },
            -1
        );
        assert_eq!(
            unsafe { context_hit_test(c"hud".as_ptr(), 5.0, 5.0, 0, 0, &mut endpoint) },
            -1
        );
        assert_eq!(data, [1.0; 14]);
        assert_eq!(offset, [2.0; 2]);
        assert_eq!(handle, usize::MAX);
        assert_eq!(endpoint, 7);
        assert!(matches.is_null());
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn plugin_registration_requires_an_active_session() {
        assert_eq!(unsafe { register_plugin(1, 15, 0) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
        assert_eq!(unsafe { unregister_plugin(1) }, -1);
    }

    #[test]
    fn renderer_calls_require_the_owning_session() {
        assert_eq!(unsafe { register_renderer(1) }, -1);
        assert_eq!(unsafe { retire_renderer(1) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
        assert_eq!(unsafe { create(c"hud".as_ptr(), 80, 60, 1, 0) }, -1);
        assert_eq!(unsafe { release_textures(-1) }, -1);
        assert_eq!(unsafe { release_texture(c"hud.tga".as_ptr(), 1) }, -1);
        assert_eq!(unsafe { release_compiled_geometry(0) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn property_transfers_preserve_buffers_when_the_engine_is_absent() {
        let mut ids = [255; 128];
        let mut metadata = [-1; 3];
        assert_eq!(unsafe { rml_registered_properties(0, 0, &mut ids) }, -1);
        assert_eq!(unsafe { rml_describe_property(1, 0, &mut metadata) }, -1);
        assert_eq!(ids, [255; 128]);
        assert_eq!(metadata, [-1; 3]);
        let mut shorthand = [-1; 2];
        let mut entry = [255; 4];
        assert_eq!(unsafe { describe_shorthand(1, &mut shorthand) }, -1);
        assert_eq!(unsafe { shorthand_item(1, 0, &mut entry) }, -1);
        assert_eq!(shorthand, [-1; 2]);
        assert_eq!(entry, [255; 4]);
        assert_eq!(unsafe { parse_property(1, c"20px".as_ptr(), 0) }, -1);
        assert_eq!(unsafe { retain_element_style_property(1, 1, 0, 0) }, -1);
        assert_eq!(unsafe { set_parsed_property(1, 1) }, -1);
        assert_eq!(unsafe { release_property(1) }, -1);
    }

    #[test]
    fn stylesheet_calls_preserve_output_without_a_session() {
        let mut ids = [255; 128];
        let mut count = 17;
        let mut info = [1.0; 5];
        let name = c"theme".as_ptr();
        assert_eq!(unsafe { keyframes(1, 1, name, &mut ids, &mut count) }, -1);
        assert_eq!(
            unsafe { sheet_sprite(0, 1, name, &mut info, &mut count) },
            -1
        );
        assert_eq!(unsafe { named_decorator(1, 1, name, 0, &mut ids) }, -1);
        assert_eq!(
            unsafe { effect_properties(1, name, name, name, 1, 0, &mut ids) },
            -1
        );
        assert_eq!(info, [1.0; 5]);
        assert_eq!(ids, [255; 128]);
        assert_eq!(count, 17);
        assert_eq!(
            unsafe { rml_load_style_sheet_memory(std::ptr::null(), 0, name, 1) },
            -1
        );
        assert_eq!(unsafe { load_style_sheet(name) }, -1);
        assert_eq!(unsafe { instance_element(1, name, name, 0) }, -1);
        assert_eq!(unsafe { instance_element_stream(1, 1, name) }, -1);
        assert_eq!(unsafe { instance_element_text(1, name) }, -1);
        assert_eq!(unsafe { structural_attribute_count() }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn data_tree_exports_reject_missing_session() {
        let name = c"tree".as_ptr();
        assert_eq!(unsafe { model_tree_node(1, 1, 0, 0, 0, 0) }, -1);
        assert_eq!(unsafe { model_tree_add(1, 1, 2, name) }, -1);
        assert_eq!(unsafe { model_tree_bind(1, 1, 2, name) }, -1);
        assert_eq!(unsafe { model_tree_cancel(1) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn custom_element_exports_reject_missing_session() {
        let name = c"custom-element".as_ptr();
        assert_eq!(unsafe { has_element_instancer(name) }, -1);
        assert_eq!(unsafe { computed_style_properties(1, 0) }, -1);
        assert_eq!(unsafe { computed_style_motion(1, 0, 0, 0, 0) }, -1);
        assert_eq!(
            unsafe { register_font_effect_instancer(name, 1, 0, 0, 0, 0, 0, 0, 0) },
            -1
        );
        assert_eq!(
            unsafe { register_filter_instancer(name, 1, 0, 0, 0, 0, 0, 0, 0) },
            -1
        );
        assert_eq!(
            unsafe { register_decorator_instancer(name, 1, 0, 0, 0, 0, 0, 0, 0) },
            -1
        );
        assert_eq!(
            unsafe { register_element_instancer(name, 1, 0, 0, 0, 0, 0, 0) },
            -1
        );
        assert_eq!(
            unsafe { register_element_instancer_with_hit_test(name, 1, 0, 0, 0, 0, 0, 0, 0, 0) },
            -1
        );
        assert_eq!(
            unsafe { replace_element_instancer(name, 1, 0, 0, 0, 0, 0, 0, 0, 0) },
            -1
        );
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn custom_style_exports_reject_missing_session() {
        let name = c"custom".as_ptr();
        assert_eq!(unsafe { create_local_specification(name) }, -1);
        let value = c"0px".as_ptr();
        let parser = c"length".as_ptr();
        assert_eq!(unsafe { register_style_parser(name, 1, 0) }, -1);
        assert_eq!(unsafe { has_property_parser(parser) }, -1);
        assert_eq!(
            unsafe { register_style_property(name, value, parser, c"".as_ptr(), 0, 0, 0) },
            -1
        );
        assert_eq!(unsafe { register_style_shorthand(name, name, 1) }, -1);
        assert_eq!(unsafe { set_style_property_relative_target(100, 1) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
    }

    #[test]
    fn evaluates_and_formats_tweens_without_an_engine() {
        let mut value = -1.0;
        assert_eq!(rml_tween_name(8, 4), 0);
        assert_eq!(last_output(), "quadratic-in-cubic-out");
        assert_eq!(unsafe { rml_evaluate_tween(8, 4, 0, 0.25, &mut value) }, 0);
        assert_eq!(value, 0.125);
        for (incoming, outgoing, progress) in [
            (12, 0, 0.5),
            (2, 12, 0.5),
            (-1, 0, 0.5),
            (0, 13, 0.5),
            (0, 0, f32::NAN),
        ] {
            assert_eq!(
                unsafe { rml_evaluate_tween(incoming, outgoing, 0, progress, &mut value) },
                -1
            );
            assert_eq!(value, 0.125);
        }
        extern "C" fn square(t: f32) -> f32 {
            t * t
        }
        let callback = square as extern "C" fn(f32) -> f32 as usize;
        assert_eq!(
            unsafe { rml_evaluate_tween(0, 12, callback, 0.5, &mut value) },
            0
        );
        assert_eq!(value, 0.75);
    }

    #[test]
    fn preserves_unicode_and_isolates_threads() {
        output("测试 🚀".into()).unwrap();
        std::thread::spawn(|| {
            output("child".into()).unwrap();
            assert_eq!(last_output(), "child");
        })
        .join()
        .unwrap();
        assert_eq!(last_output(), "测试 🚀");
        assert_eq!(unsafe { utf8(c"日本語".as_ptr()) }.unwrap(), "日本語");
    }

    #[test]
    fn rejects_null_invalid_utf8_and_interior_nul() {
        assert!(unsafe { utf8(std::ptr::null()) }.is_err());
        assert!(unsafe { utf8(c"\xff".as_ptr()) }.is_err());
        assert_eq!(boundary(|| output("a\0b".into())), -1);
        assert!(last_output().contains("NUL"));
    }

    #[test]
    fn traps_panics_and_preserves_return_conventions() {
        assert_eq!(boundary(|| panic!("simulated internal error")), -1);
        assert!(last_output().contains("Panic"));
        assert_eq!(boundary(|| true.into_code()), 1);
        assert_eq!(boundary(|| false.into_code()), 0);
        assert_eq!(boundary(|| 58_i64.into_code()), 58);
    }
}

mod controls;
