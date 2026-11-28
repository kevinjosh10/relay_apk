//! Small text helpers. All case folding is ASCII-only so byte offsets in the lowercase copy
//! line up with the original; non-ASCII text (Indic scripts, accents) passes through untouched.

/// Lowercase ASCII letters only; byte length is preserved.
pub(crate) fn fold(s: &str) -> String {
    s.to_ascii_lowercase()
}

/// Trim whitespace and trailing sentence punctuation.
pub(crate) fn tidy(s: &str) -> &str {
    s.trim().trim_end_matches(['.', '!', '?', ',', ';']).trim()
}

/// Remove leading politeness and wake phrases, case-insensitively.
pub(crate) fn strip_fillers(s: &str) -> &str {
    const LEADING: &[&str] = &[
        "hey relay", "ok relay", "okay relay", "relay", "please", "can you", "could you", "would you",
        "will you", "i want you to", "i want to", "i'd like to", "let's", "lets",
    ];
    let mut rest = s.trim();
    loop {
        let lower = fold(rest);
        let hit = LEADING.iter().find(|p| starts_with_word(&lower, p));
        match hit {
            Some(p) => rest = rest[p.len()..].trim_start_matches([',', ' ']).trim(),
            None => break,
        }
    }
    let lower = fold(rest);
    if let Some(stripped) = lower.strip_suffix(" please") {
        rest = rest[..stripped.len()].trim();
    }
    rest
}

/// `haystack` starts with `word` followed by a word boundary (end, space or punctuation).
pub(crate) fn starts_with_word(haystack: &str, word: &str) -> bool {
    haystack.starts_with(word)
        && haystack[word.len()..]
            .chars()
            .next()
            .map_or(true, |c| !c.is_ascii_alphanumeric())
}

/// If the folded clause starts with any of `prefixes` (as whole words), return the rest of the
/// ORIGINAL clause after it, trimmed.
pub(crate) fn after_prefix<'a>(original: &'a str, prefixes: &[&str]) -> Option<&'a str> {
    let lower = fold(original);
    prefixes
        .iter()
        .filter(|p| starts_with_word(&lower, p))
        .max_by_key(|p| p.len())
        .map(|p| original[p.len()..].trim())
}

/// Percent-encode for a URL query component (RFC 3986 unreserved characters kept).
pub(crate) fn encode_query(s: &str) -> String {
    let mut out = String::with_capacity(s.len() * 3);
    for b in s.trim().bytes() {
        match b {
            b'A'..=b'Z' | b'a'..=b'z' | b'0'..=b'9' | b'-' | b'.' | b'_' | b'~' => out.push(b as char),
            b' ' => out.push('+'),
            _ => out.push_str(&format!("%{b:02X}")),
        }
    }
    out
}

/// Remove a leading article ("the", "a", "my") from a name.
pub(crate) fn drop_article(s: &str) -> &str {
    let lower = fold(s);
    for a in ["the ", "a ", "an ", "my "] {
        if lower.starts_with(a) {
            return s[a.len()..].trim();
        }
    }
    s
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn fillers_and_punctuation_are_removed() {
        assert_eq!(strip_fillers("Hey Relay, please open Notepad please"), "open Notepad");
        assert_eq!(tidy("what time is it?"), "what time is it");
    }

    #[test]
    fn word_boundaries_are_respected() {
        assert!(starts_with_word("open notepad", "open"));
        assert!(!starts_with_word("opener", "open"));
    }

    #[test]
    fn queries_are_encoded() {
        assert_eq!(encode_query("lo-fi beats & chill"), "lo-fi+beats+%26+chill");
        assert_eq!(encode_query("नमस्ते"), "%E0%A4%A8%E0%A4%AE%E0%A4%B8%E0%A5%8D%E0%A4%A4%E0%A5%87");
    }
}
