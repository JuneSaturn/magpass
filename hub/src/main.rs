// Prevent console window in addition to Slint window in Windows release builds when, e.g., starting the app via file manager. Ignored on other platforms.
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use std::error::Error;
use std::path::Path;

slint::include_modules!();
fn main() -> Result<(), Box<dyn Error>> {
    let ui = AppWindow::new()?;
    ui.set_user_name("John Doe".into());

    let profile_image = slint::Image::load_from_path(Path::new("./assets/images/logo-junesaturn-black.png"))
        .expect("프로필 사진을 불러오지 못했습니다");
    ui.set_profile_image(profile_image);

    /*
    let ui_handle = ui.as_weak();
    ui.on_request_increase_value(move || {
        let ui = ui_handle.unwrap();
        ui.set_counter(ui.get_counter() + 1);
    });
    */

    ui.run()?;

    Ok(())
}

/*
템플릿 구조
    Cargo.toml: slint 의존성
    build.rs: 빌드할 때 .slint 파일을 Rust 코드로 컴파일
    src/main.rs: 로직. UI의 콜백을 받아 처리합니다.
    ui/ 안의 .slint 파일: 화면
*/