//! What a start, a link and another program may ask for, and the answers they get.

use cm_core::control::{Command, MAX_REQUEST, Request, Status, answer, from_address, from_arguments, parse_request};

#[test]
fn a_start_says_what_it_is_for() {
    for (arguments, expected) in [
        (&[][..], Command::Show),
        (&["--tray"], Command::Tray),
        (&["--TRAY"], Command::Tray),
        (&["--recover"], Command::Tray),
        (&["--start"], Command::Start),
        (&["--tray", "--start"], Command::Start),
        (&["--stop"], Command::Stop),
        (&["consolemode://menu"], Command::Menu),
        (&["consolemode://stop", "--start"], Command::Stop),
        // nothing else is a word of ours, and an unknown one only opens the window
        (&["--menu"], Command::Show),
        (&["--show"], Command::Show),
        (&["C:\\file.txt"], Command::Show),
        (&["steam://run/1"], Command::Show),
    ] {
        assert_eq!(from_arguments(arguments.iter().copied()), expected, "{arguments:?}");
    }
}

#[test]
fn what_is_passed_on_is_understood() {
    for command in Command::SENT.into_iter().chain([Command::Tray]) {
        assert_eq!(from_arguments(command.argument().as_deref()), command);
    }
}

#[test]
fn links_come_in_several_shapes() {
    for link in ["consolemode://start", "consolemode://start/", "consolemode:start", "CONSOLEMODE://START?x=1", "consolemode://start#x"] {
        assert_eq!(from_address(link), Some(Command::Start), "{link}");
    }
    for link in ["consolemode://", "consolemode", "consolemode://run/calc.exe", "consolemode://start%20", "other://start", ""] {
        assert_eq!(from_address(link), None, "{link}");
    }
}

#[test]
fn a_request_names_one_command_once() {
    assert_eq!(parse_request(br#"{"cmd":"status"}"#), Some(Request::Status));
    assert_eq!(parse_request(br#"{"cmd":" Start "}"#), Some(Request::Do(Command::Start)));
    assert_eq!(parse_request("{\"from\":\"pad 🎮\",\"cmd\":\"show\"}".as_bytes()), Some(Request::Do(Command::Show)));
    for refused in [
        r#"{"cmd":"show","cmd":"start"}"#,
        r#"{"cmd":"\ud800"}"#,
        r#"{"cmd":"menu"}"#,
        r#"{"cmd":"tray"}"#,
        r#"{"cmd":"format c:"}"#,
        r#"{"cmd":1}"#,
        r#"["start","stop"]"#,
        r#"{"cmd":"start""#,
        "start",
        "",
    ] {
        assert_eq!(parse_request(refused.as_bytes()), None, "{refused}");
    }
    assert_eq!(parse_request(br#"{"cmd":"status","c\u006dd":"stop"}"#), None, "the same name for JSON");
    let mut broken = br#"{"cmd":"start","from":""#.to_vec();
    broken.extend([0xff, b'"', b'}']);
    assert_eq!(parse_request(&broken), None);
}

#[test]
fn a_request_has_a_size() {
    let mut line = br#"{"cmd":"start"}"#.to_vec();
    line.resize(MAX_REQUEST, b' ');
    assert_eq!(parse_request(&line), Some(Request::Do(Command::Start)));
    line.push(b' ');
    assert_eq!(parse_request(&line), None);
}

#[test]
fn an_answer_tells_how_it_ended() {
    let (stop, start) = (Some(Request::Do(Command::Stop)), Some(Request::Do(Command::Start)));
    let status = |active, starting, restoring, restore_pending| Status {
        active,
        starting,
        restoring,
        restore_pending,
        mode: "xboxMode".into(),
        interactive: true,
    };
    for (request, status, ok) in [
        (stop, status(false, false, false, false), true),
        (stop, status(false, false, true, false), false),
        (stop, status(false, true, false, false), false),
        (stop, status(false, false, false, true), false),
        (Some(Request::Status), status(false, false, false, true), true),
        (start, status(true, false, false, false), true),
        (start, status(true, true, false, false), false),
        (start, status(false, false, false, false), false),
        (start, Status { interactive: false, ..status(true, false, false, false) }, false),
        (None, status(false, false, false, false), false),
    ] {
        let reply: serde_json::Value = serde_json::from_str(&answer(request, &status, "2.0.0")).unwrap();
        assert_eq!(reply["ok"], ok, "{request:?} {status:?}");
        assert_eq!(reply.get("error").is_some(), !ok);
        assert_eq!(reply.get("restorePending").is_some(), status.restore_pending);
        assert_eq!((&reply["mode"], &reply["version"]), (&"xboxMode".into(), &"2.0.0".into()));
    }
}
