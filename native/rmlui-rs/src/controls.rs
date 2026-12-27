use super::*;

#[cxx::bridge(namespace = "sharp")]
mod ffi {
    unsafe extern "C++" {
        include!("bridge.hpp");
        type Engine = crate::ffi::Engine;
        fn control_int(engine: Pin<&mut Engine>, id: i64, op: i32) -> Result<i32>;
        fn control_float(engine: Pin<&mut Engine>, id: i64, op: i32) -> Result<f32>;
        fn control_name(engine: Pin<&mut Engine>, id: i64) -> Result<String>;
        fn control_selection(
            engine: Pin<&mut Engine>,
            id: i64,
            start: &mut i32,
            end: &mut i32,
        ) -> Result<String>;
        fn control_option(engine: Pin<&mut Engine>, id: i64, index: i32) -> Result<i64>;
        fn control_add_option(
            engine: Pin<&mut Engine>,
            id: i64,
            rml: &str,
            value: &str,
            before: i32,
            selectable: bool,
        ) -> Result<i32>;
        fn control_set_float(engine: Pin<&mut Engine>, id: i64, op: i32, value: f32) -> Result<()>;
        fn control_set(
            engine: Pin<&mut Engine>,
            id: i64,
            op: i32,
            a: i32,
            b: i32,
            text: &str,
            extra: &str,
        ) -> Result<()>;
    }
}

#[unsafe(no_mangle)]
unsafe extern "C" fn rml_control_int(id: i64, op: i32, result: *mut i32) -> i64 {
    with_engine(|engine| {
        if result.is_null() {
            return Err("Missing output".into());
        }
        let value = ffi::control_int(engine, id, op).map_err(|e| e.to_string())?;
        unsafe {
            *result = value;
        }
        Ok(0)
    })
}
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_control_float(id: i64, op: i32, result: *mut f32) -> i64 {
    with_engine(|engine| {
        if result.is_null() {
            return Err("Missing output".into());
        }
        let value = ffi::control_float(engine, id, op).map_err(|e| e.to_string())?;
        unsafe {
            *result = value;
        }
        Ok(0)
    })
}
#[unsafe(no_mangle)]
extern "C" fn rml_control_name(id: i64) -> i64 {
    with_engine(|engine| output(ffi::control_name(engine, id).map_err(|e| e.to_string())?))
}
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_control_selection(id: i64, start: *mut i32, end: *mut i32) -> i64 {
    with_engine(|engine| {
        if start.is_null() || end.is_null() {
            return Err("Missing output".into());
        }
        let mut a = 0;
        let mut b = 0;
        let text = ffi::control_selection(engine, id, &mut a, &mut b).map_err(|e| e.to_string())?;
        unsafe {
            *start = a;
            *end = b;
        }
        output(text)
    })
}
#[unsafe(no_mangle)]
extern "C" fn rml_control_option(id: i64, index: i32) -> i64 {
    with_engine(|engine| ffi::control_option(engine, id, index).map_err(|e| e.to_string()))
}
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_control_add_option(
    id: i64,
    rml: *const c_char,
    value: *const c_char,
    before: i32,
    selectable: u8,
    result: *mut i32,
) -> i64 {
    with_engine(|engine| {
        if result.is_null() {
            return Err("Missing output".into());
        }
        let index = ffi::control_add_option(
            engine,
            id,
            unsafe { utf8(rml)? },
            unsafe { utf8(value)? },
            before,
            selectable != 0,
        )
        .map_err(|e| e.to_string())?;
        unsafe {
            *result = index;
        }
        Ok(0)
    })
}
#[unsafe(no_mangle)]
extern "C" fn rml_control_set_float(id: i64, op: i32, value: f32) -> i64 {
    with_engine(|engine| {
        ffi::control_set_float(engine, id, op, value)
            .map(|_| 0)
            .map_err(|e| e.to_string())
    })
}
#[unsafe(no_mangle)]
unsafe extern "C" fn rml_control_set(
    id: i64,
    op: i32,
    a: i32,
    b: i32,
    text: *const c_char,
    extra: *const c_char,
) -> i64 {
    with_engine(|engine| {
        ffi::control_set(engine, id, op, a, b, unsafe { utf8(text)? }, unsafe {
            utf8(extra)?
        })
        .map(|_| 0)
        .map_err(|e| e.to_string())
    })
}
