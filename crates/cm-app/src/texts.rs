//! What the rest of the app reports as types, said in the user's language. A problem says what happened
//! and what to do about it; its technical side stays behind "Show details".

use cm_core::{
    config::{Config, SaveError},
    display::{Connection, Mode, Screen, SuggestionReason},
    games::GameKey,
    launcher::{LaunchError, LauncherId, PathProblem},
    session::{Part, Phase, Problem, Step},
    shortcuts::Slot,
    tv::{TvError, TvStage},
};
use cm_platform::update::UpdateError;
use gpui::SharedString;

use crate::{
    i18n::{language, t, tf},
    model::Model,
};

pub fn launcher(id: &LauncherId, config: &Config) -> SharedString {
    match id {
        LauncherId::BigPicture => "Steam Big Picture".into(),
        LauncherId::Playnite => "Playnite".into(),
        LauncherId::Xbox => t("LauncherXbox"),
        LauncherId::Store(store) => store.name().into(),
        LauncherId::Custom(id) => config.custom_app(id).map_or_else(|| t("LauncherGone"), |app| app.title().into()),
        LauncherId::Menu => t("LauncherNone"),
    }
}

/// What a launcher does, for its options.
pub fn about_launcher(id: &LauncherId) -> SharedString {
    match id {
        LauncherId::BigPicture => t("AboutBigPicture"),
        LauncherId::Playnite => t("AboutPlaynite"),
        LauncherId::Xbox => t("AboutXbox"),
        LauncherId::Store(_) => t("AboutStore"),
        LauncherId::Custom(_) => t("AboutCustom"),
        LauncherId::Menu => t("AboutNoLauncher"),
    }
}

pub fn phase(phase: Phase) -> SharedString {
    match phase {
        Phase::Desktop => t("PhaseDesktop"),
        Phase::Entering => t("PhaseEntering"),
        Phase::Console => t("PhaseConsole"),
        Phase::Restoring => t("PhaseRestoring"),
        Phase::Recovery => t("PhaseRecovery"),
    }
}

/// Why a screen is offered first.
pub fn suggestion(reason: SuggestionReason) -> SharedString {
    match reason {
        SuggestionReason::OnlyScreen => t("SuggestedOnly"),
        SuggestionReason::Largest => t("SuggestedLargest"),
        SuggestionReason::Standby => t("SuggestedStandby"),
        SuggestionReason::Main => t("SuggestedMain"),
    }
}

pub fn step(step: Step) -> SharedString {
    match step {
        Step::Checking => t("StepChecking"),
        Step::SavingDesktop => t("StepSaving"),
        Step::TurningOnTv => t("StepTv"),
        Step::Screens => t("StepScreens"),
        Step::Picture => t("StepPicture"),
        Step::Sound => t("StepSound"),
        Step::Extras => t("StepExtras"),
        Step::OpeningLauncher => t("StepLauncher"),
        Step::ClosingLauncher => t("StepClosing"),
        Step::RestoringScreens => t("StepScreensBack"),
        Step::RestoringSound => t("StepSoundBack"),
        Step::RestoringRest => t("StepRestBack"),
    }
}

pub fn part(part: Part) -> SharedString {
    match part {
        Part::Screens => t("PartScreens"),
        Part::Sound => t("PartSound"),
        Part::Icons => t("PartIcons"),
        Part::Pointer => t("PartPointer"),
        Part::Hdr => t("PartHdr"),
        Part::RefreshRate => t("PartVrr"),
        Part::FrameLimit => t("PartLimit"),
        Part::PowerPlan => t("PartPower"),
        Part::Notifications => t("PartNotifications"),
        Part::Curtains => t("PartCurtains"),
        Part::Launcher => t("PartLauncher"),
        Part::Television => t("PartTv"),
        Part::GameSettings => t("PartGame"),
        Part::PictureTest => t("PartPicture"),
        Part::Record => t("PartRecord"),
    }
}

/// "Sound, power plan". Each part is written so that it can stand in a list.
pub fn parts(parts: &[Part]) -> SharedString {
    parts.iter().map(|each| part(*each).to_string()).collect::<Vec<_>>().join(", ").into()
}

pub fn skipped(skipped: Part) -> SharedString {
    tf("PartSkipped", &[&part(skipped)])
}

/// What went wrong, and what the user can do. The buttons beside it are the page's.
pub fn problem(problem: &Problem, model: &Model) -> (SharedString, SharedString) {
    let screen = || model.game_screen().map_or_else(|| t("GameScreenName"), |display| display.screen.title().into());
    let both = |title: &'static str, text: &'static str| (t(title), t(text));
    match problem {
        Problem::NotAtThePc => both("ProblemLocked", "ProblemLockedAbout"),
        Problem::ScreensInUse => both("ProblemInUse", "ProblemInUseAbout"),
        Problem::RestoreFirst => both("ProblemRestoreFirst", "ProblemRestoreFirstAbout"),
        Problem::NoScreenChosen => both("ProblemNoScreen", "ProblemNoScreenAbout"),
        Problem::ScreenMissing => (tf("ProblemScreenMissing", &[&screen()]), t("ProblemScreenMissingAbout")),
        Problem::ScreenDidNotTurnOn => (tf("ProblemScreenOff", &[&screen()]), t("ProblemScreenOffAbout")),
        Problem::ModeRefused(refused) => (tf("ProblemMode", &[&screen(), &mode(refused)]), t("ProblemModeAbout")),
        Problem::NotConfirmed => (tf("ProblemNotConfirmed", &[&screen()]), t("ProblemNotConfirmedAbout")),
        Problem::DesktopUnreadable => both("ProblemDesktop", "ProblemDesktopAbout"),
        Problem::RecordNotSaved(_) => both("ProblemRecord", "ProblemRecordAbout"),
        Problem::CurtainsRefused => both("ProblemCurtains", "ProblemCurtainsAbout"),
        Problem::Television(problem) => (t("ProblemTv"), tv_problem(problem)),
        Problem::Launcher(id, problem) => launch_problem(&launcher(id, &model.config), problem),
        Problem::CalledOff => both("ProblemCalledOff", "ProblemCalledOffAbout"),
        Problem::NotNow => both("ProblemNotNow", "ProblemNotNowAbout"),
        Problem::Failed(_) => both("ProblemFailed", "ProblemFailedAbout"),
    }
}

/// The technical side of a problem, for whoever wants to look into it.
pub fn details(problem: &Problem) -> Option<String> {
    match problem {
        Problem::RecordNotSaved(details) | Problem::Failed(details) | Problem::Launcher(_, LaunchError::Failed(details)) => {
            Some(details.clone())
        }
        Problem::Television(problem) => Some(problem.describe()),
        _ => None,
    }
    .filter(|details| !details.trim().is_empty())
}

fn launch_problem(name: &str, problem: &LaunchError) -> (SharedString, SharedString) {
    match problem {
        LaunchError::NotInstalled => (tf("LaunchNotInstalled", &[&name]), t("LaunchNotInstalledAbout")),
        LaunchError::Program(problem) => (tf("LaunchProgram", &[&name]), path_problem(*problem)),
        LaunchError::Refused => (tf("LaunchRefused", &[&name]), t("LaunchRefusedAbout")),
        LaunchError::Failed(_) => (tf("LaunchFailed", &[&name]), t("LaunchFailedAbout")),
    }
}

pub fn path_problem(problem: PathProblem) -> SharedString {
    match problem {
        PathProblem::Missing => t("PathMissing"),
        PathProblem::NotExe => t("PathNotExe"),
        PathProblem::NotFound => t("PathNotFound"),
    }
}

pub fn tv_problem(problem: &TvError) -> SharedString {
    match problem {
        TvError::NotConfigured => t("TvNotConfigured"),
        TvError::HostMissing => t("TvHostMissing"),
        TvError::Unreachable(host) => tf("TvUnreachable", &[host]),
        TvError::NotAllowed => t("TvNotAllowed"),
        TvError::TlsUnsupported => t("TvTls"),
        TvError::TimedOut => t("TvTimedOut"),
        TvError::Cancelled => t("TvCancelled"),
        TvError::SamsungNotFound => t("TvSamsungNotFound"),
        TvError::SamsungMacInvalid => t("TvMacInvalid"),
        TvError::SamsungUnavailable => t("TvSamsungUnavailable"),
        TvError::SamsungPairRequired => t("TvPairRequired"),
        TvError::SamsungPowerUnconfirmed => t("TvPowerUnconfirmed"),
        TvError::SamsungInputUnsupported => t("TvInputUnsupported"),
        TvError::SamsungInputUnconfirmed(input) => tf("TvInputUnconfirmed", &[input]),
        TvError::SamsungInputUnknown => t("TvInputUnknown"),
        TvError::Other(_) => t("TvOther"),
    }
}

pub fn tv_stage(stage: Option<TvStage>) -> SharedString {
    match stage {
        None => t("TvStageStart"),
        Some(TvStage::Waking) => t("TvStageWaking"),
        Some(TvStage::Found) => t("TvStageFound"),
        Some(TvStage::Connected) => t("TvStageConnected"),
        Some(TvStage::On) => t("TvStageOn"),
        Some(TvStage::Input) => t("TvStageInput"),
    }
}

pub fn save_problem(problem: &SaveError) -> SharedString {
    match problem {
        SaveError::Changed => t("SaveChanged"),
        SaveError::TooLarge => t("SaveTooLarge"),
        SaveError::Unread(_) => t("SaveUnread"),
        SaveError::Io(_) => t("SaveIo"),
    }
}

pub fn update_problem(problem: &UpdateError) -> SharedString {
    match problem {
        UpdateError::Web(_) => t("UpdateWeb"),
        UpdateError::WrongFile => t("UpdateWrongFile"),
        UpdateError::Disk(_) => t("UpdateDisk"),
        UpdateError::NotStarted => t("UpdateNotStarted"),
    }
}

/// "3840 × 2160, 119.88 Hz", or only the part that is set.
pub fn mode(mode: &Mode) -> SharedString {
    let size = (mode.width > 0 && mode.height > 0).then(|| format!("{} × {}", mode.width, mode.height));
    let rate = (mode.frequency > 0).then(|| format!("{} Hz", mode.rate_text(language().decimal)));
    [size, rate].into_iter().flatten().collect::<Vec<_>>().join(", ").into()
}

pub fn connection(connection: Connection) -> Option<SharedString> {
    Some(match connection {
        Connection::Internal => t("ConnectionInternal"),
        Connection::Hdmi => "HDMI".into(),
        Connection::DisplayPort => "DisplayPort".into(),
        Connection::Dvi => "DVI".into(),
        Connection::Vga => "VGA".into(),
        Connection::Wireless => t("ConnectionWireless"),
        Connection::Virtual => t("ConnectionVirtual"),
        Connection::Other => return None,
    })
}

/// How a screen is connected and what it shows right now.
pub fn screen(screen: &Screen) -> SharedString {
    if screen.saved_only {
        return t("ScreenNotConnected");
    }
    let now = if screen.active { screen.mode().map(|now| mode(&now)) } else { Some(t("ScreenOff")) };
    [connection(screen.connection), now].into_iter().flatten().map(|part| part.to_string()).collect::<Vec<_>>().join(", ").into()
}

pub fn game(key: &GameKey, name: Option<&str>) -> SharedString {
    match (name, key) {
        (Some(name), _) if !name.trim().is_empty() => name.to_owned().into(),
        (_, GameKey::Steam(id)) => tf("GameOnSteam", &[id]),
        _ => t("GameUnnamed"),
    }
}

/// How long something was played.
pub fn duration(seconds: i64) -> SharedString {
    let minutes = (seconds + 30) / 60;
    match (minutes / 60, minutes % 60) {
        (0, minutes) => tf("DurationMinutes", &[&minutes.max(1)]),
        (hours, 0) => tf("DurationHours", &[&hours]),
        (hours, minutes) => tf("DurationBoth", &[&hours, &minutes]),
    }
}

pub fn shortcut(slot: Slot) -> SharedString {
    match slot {
        Slot::Home => t("ShortcutHome"),
        Slot::Menu => t("ShortcutMenu"),
        Slot::Exit => t("ShortcutExit"),
        Slot::TaskView => t("ShortcutTaskView"),
    }
}
