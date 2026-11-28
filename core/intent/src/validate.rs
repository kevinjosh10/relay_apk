//! Validation of actions that did NOT come from the local parser — most importantly actions a
//! reasoning model proposed. Model output is untrusted (SECURITY_MODEL T1/T2): every field is
//! checked before policy even considers it, so a model can never smuggle a path, a shell string,
//! a non-web URL or an oversized payload into a platform adapter.

use crate::model::Action;
use crate::parse::is_plain_name;

const MAX_TEXT: usize = 2000;
const MAX_QUERY: usize = 500;
const MAX_URL: usize = 2048;
const MAX_LABEL: usize = 80;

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
        Action::CloseActiveWindow
        | Action::Volume { .. }
        | Action::Media { .. }
        | Action::TellTime
        | Action::TellDate
        | Action::Stop
        | Action::StopListening => Ok(()),
    }
}

fn web_url(url: &str) -> Result<(), String> {
    let lower = url.to_ascii_lowercase();
    let rest = lower.strip_prefix("https://").or_else(|| lower.strip_prefix("http://"));
    let host = rest.and_then(|r| r.split(['/', '?', '#']).next()).unwrap_or("");
    let host_ok = !host.is_empty()
        && host.contains('.')
        && !host.contains('@') // no credentials-in-URL tricks
        && host.chars().all(|c| c.is_ascii_alphanumeric() || c == '.' || c == '-' || c == ':');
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
        ] {
            assert!(validate(&Action::OpenUrl { url: url.into(), label: "x".into() }).is_err(), "{url}");
        }
    }

    #[test]
    fn typing_rejects_control_characters_and_floods() {
        assert!(validate(&Action::TypeText { text: "rm -rf /\u{1b}[2J".into() }).is_err());
        assert!(validate(&Action::TypeText { text: "a".repeat(MAX_TEXT + 1) }).is_err());
    }
}
