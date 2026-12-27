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
        type Engine;
        type Callbacks;
        unsafe fn start(
            cb: *const Callbacks,
            size: usize,
            custom_fonts: bool,
        ) -> Result<UniquePtr<Engine>>;
        fn shutdown(self: Pin<&mut Engine>) -> Result<()>;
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
        fn query_all(self: Pin<&mut Engine>, id: i64, selector: &str) -> Result<Vec<i64>>;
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
        fn source_url(self: Pin<&mut Engine>, id: i64) -> Result<String>;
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
        fn load_inline_script(
            self: Pin<&mut Engine>,
            id: i64,
            content: &str,
            path: &str,
            line: i32,
        ) -> Result<()>;
        fn load_external_script(self: Pin<&mut Engine>, id: i64, path: &str) -> Result<()>;
        fn load_document_stream(
            self: Pin<&mut Engine>,
            name: &str,
            handle: usize,
            source: &str,
        ) -> Result<i64>;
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
        fn snapshot_textures(self: Pin<&mut Engine>) -> Result<i64>;
        fn texture_source(self: Pin<&mut Engine>, index: i32) -> Result<String>;
        fn register_event_type(
            self: Pin<&mut Engine>,
            name: &str,
            interruptible: bool,
            bubbles: bool,
            phase: i32,
        ) -> Result<i64>;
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
        fn is_detached(self: Pin<&mut Engine>, id: i64) -> Result<bool>;
        fn release_detached(self: Pin<&mut Engine>, id: i64) -> Result<()>;
        fn get_text(self: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn model_bind_property(
            self: Pin<&mut Engine>,
            id: i64,
            name: &str,
            kind: i32,
            token: i64,
            writable: bool,
        ) -> Result<()>;
        fn model_dirty_variable(self: Pin<&mut Engine>, id: i64, name: &str) -> Result<()>;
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
        fn model_bind_event(self: Pin<&mut Engine>, id: i64, name: &str, token: i64) -> Result<()>;
        fn model_register_transform(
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
        fn version(self: Pin<&mut Engine>) -> Result<String>;
        fn element_layout(self: Pin<&mut Engine>, id: i64, output: &mut [f32; 15]) -> Result<()>;
        fn intrinsic_dimensions(
            self: Pin<&mut Engine>,
            id: i64,
            dimensions: &mut [f32; 2],
            ratio: &mut f32,
        ) -> Result<bool>;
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
        fn model_create(self: Pin<&mut Engine>, context_name: &str, name: &str) -> Result<i64>;
        fn model_remove(self: Pin<&mut Engine>, id: i64) -> Result<()>;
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
        fn context_element(self: Pin<&mut Engine>, name: &str, focus: bool) -> Result<i64>;
        fn element_at_point(
            self: Pin<&mut Engine>,
            name: &str,
            x: f32,
            y: f32,
            ignore: i64,
            root: i64,
        ) -> Result<i64>;
        fn element_document(self: Pin<&mut Engine>, name: &str, id: i64) -> Result<i64>;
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
        fn listen(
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
unsafe extern "C" fn rml_query_all(id: i64, selector: *const c_char, data: *mut *const i64) -> i64 {
    with_engine(|engine| {
        let matches = engine
            .query_all(id, unsafe { utf8(selector)? })
            .map_err(|e| e.to_string())?;
        let count = matches.len();
        unsafe { *data = matches.as_ptr() };
        MATCHES.set(matches);
        Ok(count as i64)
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
export!(source_url(id: i64));
export!(is_modal(id: i64));
export!(pull_to_front(id: i64));
export!(push_to_back(id: i64));
export!(update_document(id: i64));
export!(find_next_tab_element(id: i64, current: i64, forward: bool, wrap: bool));
export!(load_inline_script(id: i64, content: str, path: str, line: i32));
export!(load_external_script(id: i64, path: str));
export!(load_document_stream(name: str, handle: usize, source: str));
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
export!(snapshot_textures());
export!(texture_source(index: i32));
export!(register_event_type(name: str, interruptible: bool, bubbles: bool, phase: i32));
export!(dispatch_event(id: i64, kind: str, value: str, present: bool));
export!(create_element(doc: i64, tag: str));
export!(create_text_node(doc: i64, text: str));
export!(clone_element(id: i64));
export!(append_child(parent: i64, child: i64, dom: bool));
export!(insert_before(parent: i64, child: i64, adjacent: i64));
export!(replace_child(parent: i64, inserted: i64, replaced: i64));
export!(remove_child(parent: i64, child: i64));
export!(is_detached(id: i64));
export!(release_detached(id: i64));
export!(get_text(id: i64));
export!(model_bind_property(id: i64, name: str, kind: i32, token: i64, writable: bool));
export!(model_dirty_variable(id: i64, name: str));
export!(model_bind_array(id: i64, name: str, kind: i32, token: i64));
export!(default_scroll(name: str, behavior: i32, speed: f32));
export!(scroll_into_view(id: i64, vertical: i32, horizontal: i32, behavior: i32, parentage: i32));
export!(scroll_to(id: i64, x: f32, y: f32, behavior: i32));
export!(unfocus_document(name: str, id: i64));
export!(dispatch_parameters(id: i64, kind: str, source: usize));
export!(model_bind_event(id: i64, name: str, token: i64));
export!(model_register_transform(id: i64, name: str, token: i64));
export!(input_set_selection(id: i64, start: i32, end: i32));
export!(input_set_cursor(id: i64, position: i32));
export!(input_set_text(id: i64, text: str, start: i32, end: i32));
export!(input_set_composition(id: i64, start: i32, end: i32));
export!(input_commit_composition(id: i64, text: str));
export!(class_names(id: i64));
export!(set_class_names(id: i64, names: str));
export!(element_address(id: i64, include_pseudo_classes: bool, include_parents: bool));
export!(element_contains(id: i64, other: i64));
export!(focus_leaf(id: i64));
export!(offset_parent(id: i64));
export!(closest_scrollable_container(id: i64));
export!(element_visible(id: i64, include_ancestors: bool));
export!(focus_visible(id: i64, focus_visible: bool));
export!(attribute_count(id: i64));
export!(all_child_count(id: i64, include_non_dom: bool));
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
export!(model_row_begin(id: i64, token: i64));
export!(model_row_member(id: i64, token: i64, name: str, kind: i32, member: i64, writable: bool));
export!(model_row_bind(id: i64, token: i64, name: str));
export!(model_row_cancel(id: i64, token: i64));
export!(version());
export!(release_fonts());
export!(create(name: str, width: i32, height: i32, renderer_id: i32, custom_input: bool));
export!(remove(name: str));
export!(model_create(context_name: str, name: str));
export!(model_remove(id: i64));
export!(model_bind(id: i64, name: str, kind: i32, text: str, number: f64, boolean: bool));
export!(model_set(id: i64, name: str, kind: i32, text: str, number: f64, boolean: bool));
export!(model_text(id: i64, name: str));
export!(model_bool(id: i64, name: str));
export!(model_dirty(id: i64, name: str));
export!(model_dirty_all(id: i64));
export!(debugger_init(name: str));
export!(debugger_shutdown(generation: i64));
export!(debugger_context(generation: i64, name: str));
export!(debugger_visible(generation: i64));
export!(debugger_set_visible(generation: i64, visible: bool));
export!(create_document(name: str, tag: str));
export!(theme(name: str, theme: str, active: bool));
export!(theme_active(name: str, theme: str));
export!(cursor(name: str, enabled: bool));
export!(mouse_interacting(name: str));
export!(context_element(name: str, focus: bool));
export!(element_at_point(name: str, x: f32, y: f32, ignore: i64, root: i64));
export!(element_document(name: str, id: i64));
export!(request_update(name: str, delay: f64));
export!(relative(id: i64, relation: i32, index: i32));
export!(closest(id: i64, selector: str));
export!(matches(id: i64, selector: str));
export!(pseudo(id: i64, name: str));
export!(set_pseudo(id: i64, name: str, value: bool));
export!(set_scroll(id: i64, left: f32, top: f32));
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
export!(listen(id: i64, owner: str, kind: str, token: u64, capture: bool));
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
    fn renderer_calls_require_the_owning_session() {
        assert_eq!(unsafe { register_renderer(1) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
        assert_eq!(unsafe { create(c"hud".as_ptr(), 80, 60, 1, 0) }, -1);
        assert_eq!(unsafe { release_textures(-1) }, -1);
        assert_eq!(unsafe { release_texture(c"hud.tga".as_ptr(), 1) }, -1);
        assert_eq!(unsafe { release_compiled_geometry(0) }, -1);
        assert!(last_output().contains("Initialize RmlUi"));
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
