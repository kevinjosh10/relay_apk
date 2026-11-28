use crate::catalog::{self, Site, SITES};
use crate::model::{Action, Key, MediaCommand, Plan, ScrollDirection, VolumeChange};
use crate::text::{after_prefix, drop_article, fold, starts_with_word, strip_fillers, tidy};

/// What earlier clauses in the same utterance established ("open yt and go to shorts").
#[derive(Default)]
struct Context {
    site: Option<&'static Site>,
}

/// Parse a finalized utterance into ordered actions. Clauses that cannot be mapped are
/// returned in `unresolved`; nothing is guessed.
#[must_use]
pub fn parse(utterance: &str) -> Plan {
    let mut ctx = Context::default();
    let mut steps = Vec::new();
    let mut unresolved = Vec::new();
    for raw in split_clauses(strip_fillers(tidy(utterance))) {
        let clause = strip_fillers(tidy(raw));
        if clause.is_empty() {
            continue;
        }
        match parse_clause(clause, &mut ctx) {
            Some(action) => steps.push(action),
            None => unresolved.push(clause.to_string()),
        }
    }
    Plan { utterance: utterance.to_string(), steps, unresolved }
}

/// Words that begin a new command. A separator only splits when one of these follows it.
const COMMAND_STARTS: &[&str] = &[
    "open", "launch", "start", "run", "go to", "go back to", "navigate to", "take me to", "head to",
    "switch to", "switch back to", "bring up", "show me", "close", "quit", "exit", "search", "look up",
    "google", "find", "type", "dictate", "write", "play", "pause", "resume", "skip", "next", "previous",
    "volume", "turn", "mute", "unmute", "louder", "quieter", "what", "who", "when", "where", "why", "how",
    "tell me", "stop", "cancel", "tap", "press", "click", "select", "choose", "hit", "scroll", "go back",
    "go home", "read",
];

const SEPARATORS: &[&str] = &[", and then ", " and then ", ", then ", ", and ", " then ", " and ", ", "];

fn split_clauses(s: &str) -> Vec<&str> {
    let lower = fold(s);
    let mut clauses = Vec::new();
    let mut start = 0;
    let mut i = 0;
    while i < lower.len() {
        let hit = SEPARATORS.iter().find(|sep| {
            lower[i..].starts_with(*sep)
                && COMMAND_STARTS.iter().any(|v| starts_with_word(&lower[i + sep.len()..], v))
        });
        if let Some(sep) = hit {
            clauses.push(&s[start..i]);
            i += sep.len();
            start = i;
        } else {
            // Separators are ASCII, so advancing by whole chars keeps us on boundaries.
            i += lower[i..].chars().next().map_or(1, char::len_utf8);
        }
    }
    clauses.push(&s[start..]);
    clauses
}

fn parse_clause(clause: &str, ctx: &mut Context) -> Option<Action> {
    let lower = fold(clause);
    let l = lower.as_str();

    if let Some(a) = control(l) {
        return Some(a);
    }
    if let Some(a) = time_or_date(l) {
        return Some(a);
    }
    if let Some(a) = volume_or_media(l) {
        return Some(a);
    }
    if let Some(a) = screen_command(clause, l) {
        return Some(a);
    }
    if let Some(text) = after_prefix(clause, &["type out", "type", "dictate", "write"]) {
        return (!text.is_empty()).then(|| Action::TypeText { text: text.to_string() });
    }
    if let Some(a) = search(clause, ctx) {
        return Some(a);
    }
    if let Some(target) = after_prefix(clause, &["open up", "open", "launch", "start", "run"]) {
        return open(strip_app_words(drop_article(target)), ctx);
    }
    if let Some(target) = after_prefix(
        clause,
        &["go back to", "go to", "navigate to", "take me to", "head to", "show me"],
    ) {
        return go_to(drop_article(target), ctx);
    }
    if let Some(target) = after_prefix(clause, &["switch back to", "switch to", "bring up", "focus on"]) {
        let target = drop_article(target);
        return app(target).map(|app| Action::SwitchTo { app });
    }
    if let Some(target) = after_prefix(clause, &["close down", "close", "quit", "exit"]) {
        return close(drop_article(target));
    }
    if is_question(l) {
        return Some(Action::Ask { question: clause.to_string() });
    }
    None
}

fn control(l: &str) -> Option<Action> {
    match l {
        "stop" | "cancel" | "never mind" | "nevermind" | "stop it" | "shut up" | "be quiet" | "quiet"
        | "stop talking" => Some(Action::Stop),
        "stop listening" | "go to sleep" | "sleep" | "turn off listening" | "stop always on" => {
            Some(Action::StopListening)
        }
        _ => None,
    }
}

/// Acting on what is on screen without a model: "tap switch camera", "scroll down", "go back",
/// "press enter", "what's on my screen".
fn screen_command(clause: &str, l: &str) -> Option<Action> {
    let l = l.trim_end_matches(['.', '!', '?']);
    match l {
        "back" | "go back" | "go back a screen" | "previous screen" | "press back" | "navigate back" => return Some(Action::Back),
        "home" | "go home" | "go to home" | "go to the home screen" | "home screen" | "show the desktop" | "press home" => {
            return Some(Action::Home)
        }
        "what's on my screen" | "what is on my screen" | "what's on the screen" | "what is on the screen" | "what's on screen"
        | "what is on screen" | "read the screen" | "read my screen" | "read the page" | "read this" | "describe the screen"
        | "describe my screen" | "describe this screen" | "where am i" | "what can i do here" | "what can i do"
        | "what's here" | "what is this" | "what is this screen" | "what am i looking at" | "what should i do next"
        | "what do i do next" | "what next" => return Some(Action::DescribeScreen),
        _ => {}
    }
    if let Some(rest) = l.strip_prefix("scroll") {
        let rest = rest.trim();
        let direction = match rest {
            "" | "down" | "down a bit" | "down a little" | "further" | "more" => ScrollDirection::Down,
            "up" | "up a bit" | "up a little" | "back up" => ScrollDirection::Up,
            "left" => ScrollDirection::Left,
            "right" => ScrollDirection::Right,
            _ => return None,
        };
        return Some(Action::Scroll { direction, target: None });
    }
    if let Some(key) = after_prefix(clause, &["press the", "press", "hit the", "hit"]) {
        let k = match fold(key).trim_end_matches(" key").trim() {
            "enter" | "return" => Some(Key::Enter),
            "tab" => Some(Key::Tab),
            "escape" | "esc" => Some(Key::Escape),
            "space" | "spacebar" | "space bar" => Some(Key::Space),
            "up arrow" | "up" => Some(Key::Up),
            "down arrow" | "down" => Some(Key::Down),
            "left arrow" | "left" => Some(Key::Left),
            "right arrow" | "right" => Some(Key::Right),
            _ => None,
        };
        if let Some(key) = k {
            return Some(Action::PressKey { key });
        }
    }
    let label = after_prefix(clause, &["tap on", "tap", "click on", "click", "press on", "press", "select", "choose", "hit"])?;
    let label = drop_article(label.trim().trim_end_matches(" button").trim_end_matches(['.', '!', '?']));
    (!label.is_empty()).then(|| Action::TapLabel { label: label.to_string() })
}

fn has_word(l: &str, word: &str) -> bool {
    l.split(|c: char| !c.is_ascii_alphanumeric() && c != '\'').any(|w| w == word)
}

fn time_or_date(l: &str) -> Option<Action> {
    let asks = ["what", "what's", "whats", "tell me", "current", "the "].iter().any(|p| l.starts_with(p));
    if has_word(l, "time") && (asks || l == "time") && !l.starts_with("set") {
        return Some(Action::TellTime);
    }
    if (has_word(l, "date") && (asks || l == "date")) || l.starts_with("what day") || l.starts_with("which day") {
        return Some(Action::TellDate);
    }
    None
}

fn volume_or_media(l: &str) -> Option<Action> {
    let v = |change| Some(Action::Volume { change });
    let m = |command| Some(Action::Media { command });
    match l {
        "volume up" | "turn up the volume" | "turn the volume up" | "turn it up" | "louder" | "increase volume"
        | "increase the volume" | "raise the volume" | "raise volume" => v(VolumeChange::Up),
        "volume down" | "turn down the volume" | "turn the volume down" | "turn it down" | "quieter" | "softer"
        | "decrease volume" | "decrease the volume" | "lower the volume" | "lower volume" => v(VolumeChange::Down),
        "mute" | "mute the volume" | "mute volume" | "mute sound" | "mute the sound" => v(VolumeChange::Mute),
        "unmute" | "unmute the volume" | "unmute sound" | "unmute the sound" => v(VolumeChange::Unmute),
        "pause" | "pause music" | "pause the music" | "pause video" | "pause the video" | "resume"
        | "resume music" | "play" | "play music" | "continue playing" => m(MediaCommand::PlayPause),
        "next" | "next song" | "next track" | "skip" | "skip song" | "skip this song" | "next video" => {
            m(MediaCommand::Next)
        }
        "previous" | "previous song" | "previous track" | "last song" | "go back a song" => m(MediaCommand::Previous),
        _ => None,
    }
}

/// "X on youtube", "X in yt" → ("X", YouTube). Longest matching site alias wins.
fn split_site_suffix(original: &str) -> Option<(&str, &'static Site)> {
    let lower = fold(original);
    let mut best: Option<(usize, &'static Site)> = None;
    for site in SITES {
        for alias in site.aliases {
            for conn in [" on ", " in ", " at ", " from "] {
                let suffix_len = conn.len() + alias.len();
                if lower.len() > suffix_len
                    && lower.ends_with(alias)
                    && lower[..lower.len() - alias.len()].ends_with(conn)
                    && best.map_or(true, |(len, _)| suffix_len > len)
                {
                    best = Some((suffix_len, site));
                }
            }
        }
    }
    best.map(|(len, site)| (original[..original.len() - len].trim(), site))
}

fn search(clause: &str, ctx: &mut Context) -> Option<Action> {
    // "play <something>" that is not a media key: a YouTube search, or the named site.
    if let Some(rest) = after_prefix(clause, &["play"]) {
        if rest.is_empty() {
            return None;
        }
        let (query, site) = split_site_suffix(rest).unwrap_or((rest, catalog::site("youtube")?));
        return web_search(query, site, ctx);
    }
    if let Some(rest) = after_prefix(clause, &["google"]) {
        return web_search(rest, catalog::site("google")?, ctx);
    }
    let rest = after_prefix(clause, &["search for", "search up", "search", "look up", "find"])?;
    // "search youtube for X"
    let lower = fold(rest);
    for site in SITES {
        for alias in site.aliases {
            let lead = format!("{alias} for ");
            if lower.starts_with(&lead) {
                return web_search(&rest[lead.len()..], site, ctx);
            }
        }
    }
    let (query, site) = match split_site_suffix(rest) {
        Some(found) => found,
        None => {
            let fallback = ctx.site.filter(|s| s.search.is_some()).or_else(|| catalog::site("google"));
            (rest, fallback?)
        }
    };
    web_search(query, site, ctx)
}

/// Spoken filler at the start of a search ("find ME SOME lofi music") is not part of the query.
fn strip_search_filler(q: &str) -> &str {
    const FILLER: &[&str] = &["me some", "me a", "me an", "me the", "me", "for me", "some", "us some", "us"];
    let mut rest = q.trim();
    loop {
        let lower = fold(rest);
        match FILLER.iter().filter(|f| starts_with_word(&lower, f)).max_by_key(|f| f.len()) {
            Some(f) => rest = rest[f.len()..].trim_start(),
            None => return rest,
        }
    }
}

/// "the app called Spotify", "an application named Obsidian" -> "Spotify" / "Obsidian".
fn strip_app_words(name: &str) -> &str {
    let lower = fold(name);
    for lead in ["app called ", "app named ", "application called ", "application named ", "program called "] {
        if lower.starts_with(lead) {
            return name[lead.len()..].trim();
        }
    }
    name
}

fn web_search(query: &str, site: &'static Site, ctx: &mut Context) -> Option<Action> {
    let query = tidy(strip_search_filler(query));
    if query.is_empty() {
        return None;
    }
    let url = site.search_url(query)?;
    ctx.site = Some(site);
    Some(Action::WebSearch { query: query.to_string(), site: site.label.to_string(), url })
}

/// A bare hostname such as `example.com` or `docs.rs`: letters, digits, dots and hyphens only,
/// alphabetic top-level label. Anything else (paths, schemes, file names) is not a domain.
fn looks_like_domain(s: &str) -> bool {
    let host = s.strip_prefix("https://").or_else(|| s.strip_prefix("http://")).unwrap_or(s);
    let host = host.trim_end_matches('/');
    let labels: Vec<&str> = host.split('.').collect();
    labels.len() >= 2
        && labels.iter().all(|l| {
            !l.is_empty() && !l.starts_with('-') && !l.ends_with('-') && l.chars().all(|c| c.is_ascii_alphanumeric() || c == '-')
        })
        && labels.last().is_some_and(|tld| tld.len() >= 2 && tld.chars().all(|c| c.is_ascii_alphabetic()))
}

/// An application or window name as spoken: words only. Rejects anything that could be read
/// as a path, a command-line flag or shell syntax, so it can never be smuggled into a launcher.
pub(crate) fn is_plain_name(s: &str) -> bool {
    const FORBIDDEN: &[char] = &[
        '/', '\\', ':', '&', '|', ';', '<', '>', '`', '$', '%', '"', '\'', '^', '(', ')', '{', '}', '[', ']', '*', '?',
        '=', '~', '!', '@', '#',
    ];
    let s = s.trim();
    !s.is_empty() && !s.starts_with('-') && s.chars().count() <= 64 && !s.chars().any(|c| FORBIDDEN.contains(&c) || c.is_control())
}

fn app(name: &str) -> Option<String> {
    is_plain_name(name).then(|| catalog::app_name(name))
}

fn domain_url(s: &str) -> String {
    if s.starts_with("http://") || s.starts_with("https://") {
        s.to_string()
    } else {
        format!("https://{s}")
    }
}

/// A named place inside a site, trying "shorts", "shorts page", "the shorts tab"...
fn section_of(site: &'static Site, name: &str) -> Option<Action> {
    let lower = fold(drop_article(name));
    let candidates = [
        lower.as_str(),
        lower.trim_end_matches(" page"),
        lower.trim_end_matches(" tab"),
        lower.trim_end_matches(" section"),
    ];
    candidates.iter().find_map(|c| site.section(c)).map(|(label, url)| Action::OpenUrl {
        url: url.to_string(),
        label: format!("{} {}", site.label, label),
    })
}

fn open(target: &str, ctx: &mut Context) -> Option<Action> {
    if target.is_empty() {
        return None;
    }
    if let Some((place, site)) = split_site_suffix(target) {
        if let Some(a) = section_of(site, place) {
            ctx.site = Some(site);
            return Some(a);
        }
    }
    if let Some(site) = catalog::site(&fold(target)) {
        ctx.site = Some(site);
        return Some(Action::OpenUrl { url: site.home.to_string(), label: site.label.to_string() });
    }
    if looks_like_domain(target) {
        ctx.site = None;
        return Some(Action::OpenUrl { url: domain_url(target), label: target.to_string() });
    }
    ctx.site = None;
    app(target).map(|app| Action::OpenApp { app })
}

fn go_to(target: &str, ctx: &mut Context) -> Option<Action> {
    if target.is_empty() {
        return None;
    }
    if let Some((place, site)) = split_site_suffix(target) {
        if let Some(a) = section_of(site, place) {
            ctx.site = Some(site);
            return Some(a);
        }
    }
    if let Some(site) = ctx.site {
        if let Some(a) = section_of(site, target) {
            return Some(a);
        }
    }
    if let Some(site) = catalog::site(&fold(target)) {
        ctx.site = Some(site);
        return Some(Action::OpenUrl { url: site.home.to_string(), label: site.label.to_string() });
    }
    if looks_like_domain(target) {
        return Some(Action::OpenUrl { url: domain_url(target), label: target.to_string() });
    }
    app(target).map(|app| Action::SwitchTo { app })
}

fn close(target: &str) -> Option<Action> {
    let lower = fold(target);
    match lower.as_str() {
        "" | "this" | "it" | "window" | "this window" | "current window" | "this app" | "the app" => {
            Some(Action::CloseActiveWindow)
        }
        // Tabs are a browser concept the platform must handle explicitly; do not guess.
        "tab" | "this tab" | "current tab" => None,
        _ => app(target).map(|app| Action::CloseApp { app }),
    }
}

fn is_question(l: &str) -> bool {
    const STARTS: &[&str] = &[
        "who", "who's", "what", "what's", "whats", "when", "where", "where's", "why", "how", "how's", "which",
        "whose", "is", "are", "can", "could", "does", "do", "did", "will", "should", "explain", "tell me",
        "define", "describe",
    ];
    STARTS.iter().any(|w| starts_with_word(l, w))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn steps(u: &str) -> Vec<Action> {
        let plan = parse(u);
        assert!(plan.unresolved.is_empty(), "unresolved {:?} in {u:?}", plan.unresolved);
        plan.steps
    }

    fn url(a: &Action) -> &str {
        match a {
            Action::OpenUrl { url, .. } | Action::WebSearch { url, .. } => url,
            other => panic!("expected a URL action, got {other:?}"),
        }
    }

    #[test]
    fn on_screen_commands_work_offline() {
        assert_eq!(steps("tap switch camera"), vec![Action::TapLabel { label: "switch camera".into() }]);
        assert_eq!(steps("press the Shutter button"), vec![Action::TapLabel { label: "Shutter".into() }]);
        assert_eq!(steps("scroll down"), vec![Action::Scroll { direction: ScrollDirection::Down, target: None }]);
        assert_eq!(steps("go back"), vec![Action::Back]);
        assert_eq!(steps("press enter"), vec![Action::PressKey { key: Key::Enter }]);
        assert_eq!(steps("what's on my screen?"), vec![Action::DescribeScreen]);
        assert_eq!(steps("where am I"), vec![Action::DescribeScreen]);
        let s = steps("open camera and tap switch camera");
        assert_eq!(s[1], Action::TapLabel { label: "switch camera".into() });
        // "go back to X" still means switching to X.
        assert!(matches!(steps("go back to youtube")[0], Action::OpenUrl { .. }));
    }

    #[test]
    fn multi_step_site_navigation() {
        let s = steps("open yt, and go to shorts in yt");
        assert_eq!(s.len(), 2);
        assert_eq!(url(&s[0]), "https://www.youtube.com/");
        assert_eq!(url(&s[1]), "https://www.youtube.com/shorts");
    }

    #[test]
    fn section_uses_site_from_earlier_clause() {
        let s = steps("Open YouTube and then go to my subscriptions");
        assert_eq!(url(&s[1]), "https://www.youtube.com/feed/subscriptions");
    }

    #[test]
    fn typed_text_keeps_its_case() {
        let s = steps("open notepad and type Hello World from Relay");
        assert_eq!(s[0], Action::OpenApp { app: "Notepad".into() });
        assert_eq!(s[1], Action::TypeText { text: "Hello World from Relay".into() });
    }

    #[test]
    fn and_inside_a_query_does_not_split() {
        let s = steps("search for salt and pepper shakers on amazon");
        assert_eq!(s.len(), 1);
        assert!(matches!(&s[0], Action::WebSearch { query, site, .. } if query == "salt and pepper shakers" && site == "Amazon"));
    }

    #[test]
    fn site_first_search_form() {
        let s = steps("search youtube for lo-fi beats");
        assert_eq!(url(&s[0]), "https://www.youtube.com/results?search_query=lo-fi+beats");
    }

    #[test]
    fn google_keeps_place_names_in_the_query() {
        let s = steps("google best biryani in hyderabad");
        assert!(matches!(&s[0], Action::WebSearch { query, site, .. } if query == "best biryani in hyderabad" && site == "Google"));
    }

    #[test]
    fn plain_search_uses_the_site_in_context() {
        let s = steps("open youtube and search for cooking videos");
        assert_eq!(url(&s[1]), "https://www.youtube.com/results?search_query=cooking+videos");
    }

    #[test]
    fn search_filler_is_not_part_of_the_query() {
        let s = steps("find me some lofi music to study to");
        assert!(matches!(&s[0], Action::WebSearch { query, .. } if query == "lofi music to study to"), "{s:?}");
        let s = steps("look up for me the weather in chennai");
        assert!(matches!(&s[0], Action::WebSearch { query, .. } if query == "the weather in chennai"), "{s:?}");
    }

    #[test]
    fn app_called_wording_is_dropped() {
        assert_eq!(steps("open the app called Spotify"), vec![Action::OpenApp { app: "Spotify".into() }]);
    }

    #[test]
    fn play_something_searches_youtube() {
        let s = steps("play arijit singh songs");
        assert!(matches!(&s[0], Action::WebSearch { site, .. } if site == "YouTube"));
    }

    #[test]
    fn bare_play_is_a_media_key() {
        assert_eq!(steps("play"), vec![Action::Media { command: MediaCommand::PlayPause }]);
    }

    #[test]
    fn app_aliases_are_canonicalized() {
        assert_eq!(steps("please open calc"), vec![Action::OpenApp { app: "Calculator".into() }]);
        assert_eq!(steps("switch to vs code"), vec![Action::SwitchTo { app: "Visual Studio Code".into() }]);
        assert_eq!(steps("close chrome"), vec![Action::CloseApp { app: "Google Chrome".into() }]);
    }

    #[test]
    fn unknown_apps_pass_through_for_the_platform_to_resolve() {
        assert_eq!(steps("open Obsidian"), vec![Action::OpenApp { app: "Obsidian".into() }]);
    }

    #[test]
    fn close_this_targets_the_foreground_window() {
        assert_eq!(steps("close this"), vec![Action::CloseActiveWindow]);
    }

    #[test]
    fn close_tab_is_not_guessed() {
        assert_eq!(parse("close this tab").unresolved, vec!["close this tab".to_string()]);
    }

    #[test]
    fn domains_open_directly() {
        assert_eq!(url(&steps("open example.com")[0]), "https://example.com");
        assert_eq!(url(&steps("go to docs.rs")[0]), "https://docs.rs");
    }

    #[test]
    fn shell_paths_and_flags_never_become_app_names() {
        for u in [
            "open notepad & del important.txt",
            "open c:\\windows\\system32\\cmd.exe",
            "launch calc | evil",
            "open --remote-debugging-port=9222",
            "switch to $(whoami)",
            "close `rm`",
            "open ../../secret",
        ] {
            let plan = parse(u);
            assert!(
                !plan.steps.iter().any(|a| matches!(a, Action::OpenApp { .. } | Action::SwitchTo { .. } | Action::CloseApp { .. })),
                "{u:?} produced {:?}",
                plan.steps
            );
        }
    }

    #[test]
    fn file_names_are_not_domains() {
        assert!(!looks_like_domain("cmd.exe1"));
        assert!(!looks_like_domain("c:\\x.com"));
        assert!(!looks_like_domain("a.b/../c"));
        assert!(looks_like_domain("relay.example.co"));
    }

    #[test]
    fn time_date_and_questions() {
        assert_eq!(steps("what time is it?"), vec![Action::TellTime]);
        assert_eq!(steps("what's the date today"), vec![Action::TellDate]);
        assert_eq!(
            steps("who invented the telephone?"),
            vec![Action::Ask { question: "who invented the telephone".into() }]
        );
    }

    #[test]
    fn set_a_timer_is_not_the_time() {
        assert_ne!(parse("set a timer for ten minutes").steps, vec![Action::TellTime]);
    }

    #[test]
    fn volume_media_and_control() {
        assert_eq!(steps("turn up the volume"), vec![Action::Volume { change: VolumeChange::Up }]);
        assert_eq!(steps("next song"), vec![Action::Media { command: MediaCommand::Next }]);
        assert_eq!(steps("stop"), vec![Action::Stop]);
        assert_eq!(steps("stop listening"), vec![Action::StopListening]);
    }

    #[test]
    fn nonsense_is_unresolved_not_guessed() {
        let plan = parse("fly me to the moon");
        assert!(plan.steps.is_empty());
        assert_eq!(plan.unresolved, vec!["fly me to the moon".to_string()]);
    }

    #[test]
    fn non_latin_input_is_reported_not_mangled() {
        let plan = parse("नोटपैड खोलो");
        assert!(plan.steps.is_empty());
        assert_eq!(plan.unresolved, vec!["नोटपैड खोलो".to_string()]);
    }
}
