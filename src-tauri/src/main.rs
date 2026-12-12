#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

fn main() {
    let args: Vec<String> = std::env::args().collect();
    if args.iter().any(|a| a == "--probe" || a == "--self-test") {
        parla_lib::probe_cli();
        return;
    }
    parla_lib::run();
}
