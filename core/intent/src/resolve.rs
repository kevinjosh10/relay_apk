//! Typo-tolerant matching of a spoken name against things that really exist (installed apps,
//! open windows). Used so "open spotfy" finds Spotify — and so Relay can ask
//! "did you mean Spotify?" instead of guessing when the match is weak.

use serde::{Deserialize, Serialize};

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct NameMatch {
    pub candidate: String,
    /// 0.0 (unrelated) to 1.0 (identical after normalization).
    pub score: f32,
}

/// Rank `candidates` by similarity to `spoken`; best first, at most `limit`.
#[must_use]
pub fn resolve_name(spoken: &str, candidates: &[String], limit: usize) -> Vec<NameMatch> {
    let target = normalize(spoken);
    if target.is_empty() {
        return Vec::new();
    }
    let mut scored: Vec<NameMatch> = candidates
        .iter()
        .map(|c| NameMatch { candidate: c.clone(), score: similarity(&target, &normalize(c)) })
        .filter(|m| m.score > 0.0)
        .collect();
    scored.sort_by(|a, b| b.score.total_cmp(&a.score).then_with(|| a.candidate.len().cmp(&b.candidate.len())));
    scored.truncate(limit);
    scored
}

fn normalize(s: &str) -> String {
    s.chars()
        .filter(|c| c.is_alphanumeric() || c.is_whitespace())
        .flat_map(char::to_lowercase)
        .collect::<String>()
        .split_whitespace()
        .collect::<Vec<_>>()
        .join(" ")
}

fn similarity(target: &str, candidate: &str) -> f32 {
    if candidate.is_empty() {
        return 0.0;
    }
    if target == candidate {
        return 1.0;
    }
    // A whole-word match inside a longer name ("code" in "visual studio code") is strong;
    // a bare prefix ("code" in "codecademy") is weaker.
    if candidate.split(' ').any(|w| w == target) {
        return 0.92;
    }
    if candidate.starts_with(target) {
        return 0.85;
    }
    let distance = damerau_levenshtein(target, candidate) as f32;
    let longest = target.chars().count().max(candidate.chars().count()) as f32;
    (1.0 - distance / longest).max(0.0)
}

/// Optimal string alignment distance (adjacent transpositions count as one edit).
fn damerau_levenshtein(a: &str, b: &str) -> usize {
    let a: Vec<char> = a.chars().collect();
    let b: Vec<char> = b.chars().collect();
    let (n, m) = (a.len(), b.len());
    let mut d = vec![vec![0usize; m + 1]; n + 1];
    for (i, row) in d.iter_mut().enumerate() {
        row[0] = i;
    }
    for (j, cell) in d[0].iter_mut().enumerate() {
        *cell = j;
    }
    for i in 1..=n {
        for j in 1..=m {
            let cost = usize::from(a[i - 1] != b[j - 1]);
            let mut best = (d[i - 1][j] + 1).min(d[i][j - 1] + 1).min(d[i - 1][j - 1] + cost);
            if i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1] {
                best = best.min(d[i - 2][j - 2] + 1);
            }
            d[i][j] = best;
        }
    }
    d[n][m]
}

#[cfg(test)]
mod tests {
    use super::*;

    fn names(v: &[&str]) -> Vec<String> {
        v.iter().map(|s| (*s).to_string()).collect()
    }

    #[test]
    fn misspelling_finds_the_installed_app() {
        let apps = names(&["Spotify", "Steam", "Skype", "Notepad"]);
        let best = &resolve_name("spotfy", &apps, 3)[0];
        assert_eq!(best.candidate, "Spotify");
        assert!(best.score > 0.8, "score {}", best.score);
    }

    #[test]
    fn transposition_is_one_edit() {
        assert_eq!(damerau_levenshtein("notpead", "notepad"), 1);
    }

    #[test]
    fn word_inside_longer_name_matches() {
        let apps = names(&["Visual Studio Code", "Codecademy"]);
        assert_eq!(resolve_name("code", &apps, 1)[0].candidate, "Visual Studio Code");
    }

    #[test]
    fn unrelated_name_scores_low() {
        let apps = names(&["Calculator"]);
        let m = resolve_name("spotify", &apps, 1);
        assert!(m.is_empty() || m[0].score < 0.5);
    }
}
