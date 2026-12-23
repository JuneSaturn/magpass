// Prevent console window in addition to Slint window in Windows release builds when, e.g., starting the app via file manager. Ignored on other platforms.
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use std::error::Error;
use std::path::Path;

slint::include_modules!();
fn main() -> Result<(), Box<dyn Error>> {
    let ui = AppWindow::new()?;
    ui.set_user_name("John Doe".into());

    let profile_image = slint::Image::load_from_path(Path::new("./assets/images/logo-junesaturn-black.png"))
        .expect("Cannot find the avatar image");
    ui.set_profile_image(profile_image);

    ui.run()?;

    Ok(())
}