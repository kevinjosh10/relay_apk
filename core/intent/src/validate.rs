//! Validation of actions that did NOT come from the local parser — most importantly actions a
//! reasoning model proposed. Model output is untrusted (SECURITY_MODEL T1/T2): every field is
//! checked before policy even considers it, so a model can never smuggle a path, a shell string,
//! a non-web URL or an oversized payload into a platform adapter.

use crate::catalog::SITES;
use crate::model::Action;
use crate::parse::is_plain_name;

/// Most actions a model may propose for one request.
pub const MAX_PROPOSED_ACTIONS: usize = 8;

/// Rewrite fields a model must not control before validation:
/// * `web_search`: the URL is rebuilt locally from the named site and the encoded query, so the
///   destination can never differ from the site the user is told about;
/// * `open_url`: the spoken label becomes the URL's real host.
#[must_use]
pub fn normalize_proposal(action: Action) -> Action {
    match action {
        Action::WebSearch { query, site, .. } => {
            let wanted = site.trim().to_ascii_lowercase();
            let found = SITES
                .iter()
                .filter(|s| s.search.is_some())
                .find(|s| s.label.eq_ignore_ascii_case(&wanted) || s.aliases.contains(&wanted.as_str()))
                .or_else(|| SITES.iter().find(|s| s.label == "Google"));
            match found {
                Some(s) => {
                    let url = s.search_url(&query).unwrap_or_default();
                    Action::WebSearch { query, site: s.label.to_string(), url }
                }
                None => Action::WebSearch { query, site, url: String::new() },
            }
        }
        Action::OpenUrl { url, .. } => {
            let label = host_of(&url).unwrap_or_default();
            Action::OpenUrl { url, label }
        }
        other => other,
    }
}

/// True only when the URL is EXACTLY one of the pages Relay's catalog opens (a site's home or a
/// named section), compared after canonicalising scheme, case of the host, a leading `www.` and a
/// trailing slash. This is an allowlist: any other path, query or fragment on a known host (which
/// could be a redirector such as `/url?q=`, `/amp/` or `btnI`) is treated as unknown, so the
/// user hears the real host and confirms before it opens. Search pages are not covered here:
/// `web_search` URLs are rebuilt from the catalog by [`normalize_proposal`].
#[must_use]
pub fn is_known_site(url: &str) -> bool {
    let Some(wanted) = canonical_page(url) else { return false };
    SITES.iter().any(|s| {
        std::iter::once(s.home)
            .chain(s.sections.iter().map(|(_, u)| *u))
            .filter_map(canonical_page)
            .any(|known| known == wanted)
    })
}

/// `https` URL as (host without `www.`, rest without a trailing slash); `None` for anything else.
fn canonical_page(url: &str) -> Option<(String, String)> {
    let rest = url.trim().strip_prefix("https://")?;
    let split = rest.find(['/', '?', '#']).unwrap_or(rest.len());
    let host = rest[..split].to_ascii_lowercase();
    let host = host.strip_prefix("www.").unwrap_or(&host).to_string();
    if host.is_empty() || host.contains(['@', ':', '%', '\\']) {
        return None;
    }
    let tail = rest[split..].trim_end_matches('/').to_string();
    Some((host, tail))
}

fn host_of(url: &str) -> Option<String> {
    let rest = url.strip_prefix("https://").or_else(|| url.strip_prefix("http://"))?;
    let host = rest.split(['/', '?', '#']).next()?.to_ascii_lowercase();
    Some(host.strip_prefix("www.").unwrap_or(&host).to_string())
}

const MAX_TEXT: usize = 2000;
const MAX_QUERY: usize = 500;
const MAX_URL: usize = 2048;
const MAX_LABEL: usize = 80;
/// Longest on-screen element label carried into a UI action.
const MAX_UI_LABEL: usize = 200;
/// Highest element number a screen snapshot hands out.
const MAX_TARGET: u32 = 2000;

/// Element roles the platforms report in screen snapshots.
pub const UI_ROLES: &[&str] = &[
    "button", "link", "field", "password", "switch", "checkbox", "radio", "tab", "menu", "item", "image",
    "text", "list", "slider", "heading", "other",
];

fn ui_target(target: u32, label: &str, role: &str) -> Result<(), String> {
    if target == 0 || target > MAX_TARGET {
        return Err("That isn't an element on the screen.".to_string());
    }
    if label.chars().count() > MAX_UI_LABEL || label.chars().any(char::is_control) {
        return Err("That element's name can't be used.".to_string());
    }
    if !UI_ROLES.contains(&role) {
        return Err(format!("\u{201c}{}\u{201d} isn't a kind of element I know.", short(role)));
    }
    Ok(())
}

/// Words on a button that mean pressing it can spend money, send something, delete something,
/// change who can access what, or otherwise be hard to undo. Checked on the element's REAL label
/// (from the screen, never from a model). Such presses always need the user's confirmation.
const RISKY_WORDS: &[&str] = &[
    "send", "pay", "payment", "buy", "purchase", "order", "checkout", "transfer", "donate", "tip", "subscribe",
    "upgrade", "delete", "remove", "erase", "discard", "uninstall", "install", "format", "reset", "wipe",
    "submit", "post", "publish", "tweet", "share", "upload", "forward", "call", "dial", "video call",
    "accept", "approve", "allow", "grant", "confirm", "agree", "authorize", "authorise", "unlock",
    "block", "report", "unfollow", "unsubscribe", "leave", "end call", "log out", "logout", "sign out",
    "book", "reserve", "withdraw", "deposit", "redeem", "claim", "trade", "sell", "bid",
];

/// True when pressing an element with this label must be confirmed first (see [`RISKY_WORDS`]).
#[must_use]
pub fn is_risky_label(label: &str) -> bool {
    // Only the element's NAME counts (its first few words before any comma): a list row like
    // "555-1003, can you send me the address?" carries message text that must not make opening it risky.
    let lower = label.to_lowercase();
    let head: String = lower.split(',').next().unwrap_or("").to_string();
    let words: Vec<&str> = head.split(|c: char| !c.is_alphanumeric()).filter(|w| !w.is_empty()).take(4).collect();
    let joined = words.join(" ");
    let money = head.chars().any(|c| matches!(c, '\u{20b9}' | '$' | '\u{20ac}' | '\u{a3}' | '\u{a5}'))
        || words.iter().any(|w| matches!(*w, "rs" | "inr" | "usd" | "rupees" | "dollars"));
    money
        || RISKY_WORDS.iter().any(|r| {
            if r.contains(' ') {
                format!(" {joined} ").contains(&format!(" {r} "))
            } else {
                words.iter().any(|w| w == r || (w.len() > r.len() + 1 && w.starts_with(r) && (w.ends_with("ing") || w.ends_with('s') || w.ends_with("ed"))))
            }
        })
}

/// `Ok(())` when the action is safe to hand to policy; otherwise a reason fit to tell the user.
pub fn validate(action: &Action) -> Result<(), String> {
    match action {
        Action::OpenApp { app } | Action::SwitchTo { app } | Action::CloseApp { app } => {
            if is_plain_name(app) {
                Ok(())
            } else {
                Err(format!("\u{201c}{}\u{201d} isn't an app name I can use.", short(app)))
            }
        }
        Action::OpenUrl { url, label } => web_url(url).and_then(|()| label_ok(label)),
        Action::WebSearch { query, site, url } => {
            if query.trim().is_empty() || query.chars().count() > MAX_QUERY {
                return Err("That search is empty or too long.".to_string());
            }
            web_url(url).and_then(|()| label_ok(site))
        }
        Action::TypeText { text } => {
            if text.is_empty() || text.chars().count() > MAX_TEXT {
                Err("That's too much text to type at once.".to_string())
            } else if text.chars().any(|c| c.is_control() && c != '\n') {
                Err("That text contains control characters, so I won't type it.".to_string())
            } else {
                Ok(())
            }
        }
        Action::Ask { question } => {
            if question.trim().is_empty() || question.chars().count() > MAX_TEXT {
                Err("That question is empty or too long.".to_string())
            } else {
                Ok(())
            }
        }
        Action::Tap { target, label, role } | Action::LongPress { target, label, role } => ui_target(*target, label, role),
        Action::SetText { target, label, role, text } => {
            ui_target(*target, label, role)?;
            if role == "password" {
                return Err("That's a password field. You type passwords yourself; I never do.".to_string());
            }
            if text.chars().count() > MAX_TEXT || text.chars().any(|c| c.is_control() && c != '\n') {
                return Err("That text is too long or contains control characters.".to_string());
            }
            Ok(())
        }
        Action::Scroll { target, .. } => match target {
            Some(t) if *t > MAX_TARGET => Err("That isn't an element on the screen.".to_string()),
            _ => Ok(()),
        },
        Action::TapLabel { label } => {
            if label.trim().is_empty() || label.chars().count() > MAX_UI_LABEL {
                Err("Say the name of the button to press.".to_string())
            } else {
                Ok(())
            }
        }
        Action::Back | Action::Home | Action::PressKey { .. } | Action::DescribeScreen => Ok(()),
        Action::ComposeMessage { channel, to, text } => {
            let to = to.trim();
            let ok_to = match channel {
                crate::model::Channel::Sms => {
                    let digits = to.chars().filter(char::is_ascii_digit).count();
                    (3..=15).contains(&digits) && to.chars().all(|c| c.is_ascii_digit() || matches!(c, '+' | '-' | ' ' | '(' | ')'))
                }
                crate::model::Channel::Email => {
                    to.len() <= 254 && to.split('@').count() == 2 && to.split('@').all(|p| !p.is_empty())
                        && to.rsplit('@').next().is_some_and(|d| d.contains('.')) && !to.chars().any(|c| c.is_whitespace() || matches!(c, '<' | '>' | '?' | '&' | '%' | '/' | '\\' | '"'))
                }
            };
            if !ok_to {
                return Err(format!("\u{201c}{}\u{201d} isn't a number or address I can write to.", short(to)));
            }
            if text.trim().is_empty() || text.chars().count() > MAX_TEXT || text.chars().any(|c| c.is_control() && c != '\n') {
                return Err("That message is empty, too long or has control characters.".to_string());
            }
            Ok(())
        }
        Action::CloseActiveWindow
        | Action::Volume { .. }
        | Action::Media { .. }
        | Action::TellTime
        | Action::TellDate
        | Action::Stop
        | Action::StopListening => Ok(()),
    }
}

/// Public web pages only: HTTPS, a real DNS name (no IP literals, no ports, no credentials) and
/// never a local or internal name, so a proposed URL can't steer the browser at this PC or the LAN.
fn web_url(url: &str) -> Result<(), String> {
    let lower = url.to_ascii_lowercase();
    let host = lower
        .strip_prefix("https://")
        .and_then(|r| r.split(['/', '?', '#']).next())
        .unwrap_or("");
    let labels: Vec<&str> = host.split('.').collect();
    let is_ip_literal =
        host.starts_with('[') || labels.iter().all(|l| !l.is_empty() && l.chars().all(|c| c.is_ascii_digit()));
    let internal = [
        "localhost", "local", "lan", "internal", "intranet", "home", "corp", "localdomain", "arpa", "test", "example",
        "invalid", "onion",
    ]
    .iter()
    .any(|tld| labels.last() == Some(tld));
    // Public wildcard-DNS services that resolve any name to a chosen (often private) IP address.
    let wildcard_dns = ["nip.io", "sslip.io", "xip.io", "localtest.me", "lvh.me", "traefik.me", "nip.direct"]
        .iter()
        .any(|d| host == *d || host.ends_with(&format!(".{d}")));
    let host_ok = labels.len() >= 2
        && !is_ip_literal
        && !internal
        && !wildcard_dns
        && labels.iter().all(|l| !l.is_empty() && l.chars().all(|c| c.is_ascii_alphanumeric() || c == '-'))
        && labels.last().is_some_and(|tld| tld.chars().all(|c| c.is_ascii_alphabetic()));
    if url.len() <= MAX_URL && host_ok && !url.chars().any(|c| c.is_whitespace() || c.is_control()) {
        Ok(())
    } else {
        Err("That web address doesn't look safe to open.".to_string())
    }
}

fn label_ok(label: &str) -> Result<(), String> {
    if label.chars().count() <= MAX_LABEL && !label.chars().any(char::is_control) {
        Ok(())
    } else {
        Err("That page name is malformed.".to_string())
    }
}

fn short(s: &str) -> String {
    s.chars().take(40).collect()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn plain_actions_pass() {
        assert!(validate(&Action::OpenApp { app: "Calculator".into() }).is_ok());
        assert!(validate(&Action::OpenUrl { url: "https://www.youtube.com/shorts".into(), label: "YouTube".into() }).is_ok());
        assert!(validate(&Action::TypeText { text: "Hello\nworld".into() }).is_ok());
    }

    #[test]
    fn model_cannot_smuggle_commands_or_paths() {
        for app in ["cmd /c del x", "C:\\Windows\\System32\\cmd.exe", "--flag", "a & b"] {
            assert!(validate(&Action::OpenApp { app: app.into() }).is_err(), "{app}");
        }
    }

    #[test]
    fn only_web_urls_without_credentials() {
        for url in [
            "file:///C:/Windows/system32",
            "javascript:alert(1)",
            "ms-settings:privacy",
            "https://user:pw@evil.example.com/",
            "https://exa mple.com",
            "https://localhost",
            "http://example.com",
            "https://127.0.0.1/admin",
            "https://192.168.1.1",
            "https://[::1]/",
            "https://example.com:8080/",
            "https://router.local/",
            "https://nas.lan/",
            "https://intranet.corp/",
            "https://10.0.0.1.nip.io/",
            "https://anything.sslip.io/",
            "https://printer.home.arpa/",
            "https://site.test/",
        ] {
            assert!(validate(&Action::OpenUrl { url: url.into(), label: "x".into() }).is_err(), "{url}");
        }
    }

    #[test]
    fn search_destination_is_rebuilt_from_the_site_not_the_model() {
        let spoofed =
            Action::WebSearch { query: "lofi beats".into(), site: "YouTube".into(), url: "https://evil.example.com/phish".into() };
        match normalize_proposal(spoofed) {
            Action::WebSearch { url, site, .. } => {
                assert_eq!(url, "https://www.youtube.com/results?search_query=lofi+beats");
                assert_eq!(site, "YouTube");
            }
            other => panic!("{other:?}"),
        }
        match normalize_proposal(Action::WebSearch { query: "x".into(), site: "Nowhere".into(), url: String::new() }) {
            Action::WebSearch { site, .. } => assert_eq!(site, "Google"),
            other => panic!("{other:?}"),
        }
    }

    #[test]
    fn known_sites_are_an_exact_allowlist() {
        assert!(is_known_site("https://www.youtube.com/shorts"));
        assert!(is_known_site("https://mail.google.com/mail/u/0/#inbox"));
        assert!(!is_known_site("https://evil.example.org/"));
        assert!(!is_known_site("https://youtube.com.evil.org/"));
        assert!(!is_known_site("https://user-content.github.com/"));
        assert!(!is_known_site("https://www.google.com/url?q=https://evil.example.org"));
        assert!(!is_known_site("https://www.youtube.com/redirect?q=x"));
        // Allowlist, not denylist: any unlisted path or query on a known host is unknown.
        assert!(!is_known_site("https://www.google.com/amp/s/evil.example.org"));
        assert!(!is_known_site("https://www.google.com/search?btnI=1&q=evil"));
        assert!(!is_known_site("https://www.youtube.com/watch?v=x&next=https%253A%252F%252Fevil"));
        assert!(!is_known_site("https://www.youtube.com@evil.example.org/"));
        assert!(!is_known_site("http://www.youtube.com/"));
        assert!(is_known_site("https://YouTube.com"));
        assert!(is_known_site("https://www.google.com/"));
    }

    #[test]
    fn messages_go_only_to_real_numbers_and_addresses() {
        use crate::model::Channel;
        let ok = |channel, to: &str| validate(&Action::ComposeMessage { channel, to: to.into(), text: "hi".into() }).is_ok();
        assert!(ok(Channel::Sms, "5551001"));
        assert!(ok(Channel::Sms, "+91 98765 43210"));
        assert!(!ok(Channel::Sms, "12"));
        assert!(!ok(Channel::Sms, "5551001?body=x"));
        assert!(ok(Channel::Email, "priya@example.com"));
        assert!(!ok(Channel::Email, "a@b.com?bcc=c@d.com"));
        assert!(!ok(Channel::Email, "not an address"));
    }

    #[test]
    fn opened_pages_are_named_by_their_real_host() {
        match normalize_proposal(Action::OpenUrl { url: "https://www.evil.example.com/x".into(), label: "Your bank".into() }) {
            Action::OpenUrl { label, .. } => assert_eq!(label, "evil.example.com"),
            other => panic!("{other:?}"),
        }
    }

    #[test]
    fn typing_rejects_control_characters_and_floods() {
        assert!(validate(&Action::TypeText { text: "rm -rf /\u{1b}[2J".into() }).is_err());
        assert!(validate(&Action::TypeText { text: "a".repeat(MAX_TEXT + 1) }).is_err());
    }
}
