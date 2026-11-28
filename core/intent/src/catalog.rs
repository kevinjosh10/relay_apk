//! Built-in knowledge: well-known web destinations and common application names.
//! Kept as plain data so it can be reviewed, extended and localized without touching the parser.

use crate::text::encode_query;

/// A web destination Relay can open, navigate within and search.
#[derive(Debug)]
pub struct Site {
    /// Name Relay speaks.
    pub label: &'static str,
    /// Spoken/typed names that refer to it (lowercase).
    pub aliases: &'static [&'static str],
    pub home: &'static str,
    /// Named places inside the site: (aliases, absolute URL).
    pub sections: &'static [(&'static [&'static str], &'static str)],
    /// Search URL with `{q}` where the encoded query goes.
    pub search: Option<&'static str>,
}

impl Site {
    #[must_use]
    pub fn search_url(&self, query: &str) -> Option<String> {
        self.search.map(|t| t.replace("{q}", &encode_query(query)))
    }

    #[must_use]
    pub fn section(&self, name: &str) -> Option<(&'static str, &'static str)> {
        let name = name.trim();
        self.sections
            .iter()
            .find(|(aliases, _)| aliases.contains(&name))
            .map(|(aliases, url)| (aliases[0], *url))
    }
}

pub static SITES: &[Site] = &[
    Site {
        label: "YouTube",
        aliases: &["youtube", "yt", "you tube"],
        home: "https://www.youtube.com/",
        sections: &[
            (&["shorts", "youtube shorts"], "https://www.youtube.com/shorts"),
            (&["subscriptions", "my subscriptions", "subs"], "https://www.youtube.com/feed/subscriptions"),
            (&["history", "watch history"], "https://www.youtube.com/feed/history"),
            (&["watch later"], "https://www.youtube.com/playlist?list=WL"),
            (&["liked videos", "likes"], "https://www.youtube.com/playlist?list=LL"),
            (&["home", "home page"], "https://www.youtube.com/"),
        ],
        search: Some("https://www.youtube.com/results?search_query={q}"),
    },
    Site {
        label: "Google",
        aliases: &["google", "the web", "web", "internet", "the internet"],
        home: "https://www.google.com/",
        sections: &[(&["images", "google images"], "https://images.google.com/")],
        search: Some("https://www.google.com/search?q={q}"),
    },
    Site {
        label: "Gmail",
        aliases: &["gmail", "google mail"],
        home: "https://mail.google.com/",
        sections: &[
            (&["inbox"], "https://mail.google.com/mail/u/0/#inbox"),
            (&["sent", "sent mail"], "https://mail.google.com/mail/u/0/#sent"),
            (&["drafts"], "https://mail.google.com/mail/u/0/#drafts"),
        ],
        search: Some("https://mail.google.com/mail/u/0/#search/{q}"),
    },
    Site {
        label: "Wikipedia",
        aliases: &["wikipedia", "wiki"],
        home: "https://en.wikipedia.org/",
        sections: &[],
        search: Some("https://en.wikipedia.org/w/index.php?search={q}"),
    },
    Site {
        label: "Google Maps",
        aliases: &["maps", "google maps", "map"],
        home: "https://www.google.com/maps",
        sections: &[],
        search: Some("https://www.google.com/maps/search/{q}"),
    },
    Site {
        label: "GitHub",
        aliases: &["github", "git hub"],
        home: "https://github.com/",
        sections: &[],
        search: Some("https://github.com/search?q={q}"),
    },
    Site {
        label: "Instagram",
        aliases: &["instagram", "insta"],
        home: "https://www.instagram.com/",
        sections: &[(&["reels"], "https://www.instagram.com/reels/")],
        search: None,
    },
    Site {
        label: "X",
        aliases: &["twitter", "x dot com", "x.com"],
        home: "https://x.com/",
        sections: &[],
        search: Some("https://x.com/search?q={q}"),
    },
    Site {
        label: "Amazon",
        aliases: &["amazon"],
        home: "https://www.amazon.in/",
        sections: &[],
        search: Some("https://www.amazon.in/s?k={q}"),
    },
];

/// Find a site by any of its aliases (input already lowercase and trimmed).
#[must_use]
pub fn site(name: &str) -> Option<&'static Site> {
    let name = name.trim();
    SITES.iter().find(|s| s.aliases.contains(&name))
}

/// Common application names: (canonical name, spoken aliases). Unknown names pass through
/// unchanged and are resolved by the platform against what is actually installed.
static APPS: &[(&str, &[&str])] = &[
    ("Notepad", &["notepad", "note pad"]),
    ("Calculator", &["calculator", "calc"]),
    ("File Explorer", &["file explorer", "explorer", "files", "my files", "this pc", "my computer"]),
    ("Settings", &["settings", "windows settings", "system settings"]),
    ("Google Chrome", &["chrome", "google chrome"]),
    ("Microsoft Edge", &["edge", "microsoft edge"]),
    ("Firefox", &["firefox", "mozilla firefox"]),
    ("Visual Studio Code", &["vs code", "vscode", "visual studio code", "code editor"]),
    ("Spotify", &["spotify"]),
    ("WhatsApp", &["whatsapp", "whats app"]),
    ("Telegram", &["telegram"]),
    ("Discord", &["discord"]),
    ("Zoom", &["zoom"]),
    ("Microsoft Teams", &["teams", "microsoft teams", "ms teams"]),
    ("Word", &["word", "microsoft word", "ms word"]),
    ("Excel", &["excel", "microsoft excel", "ms excel"]),
    ("PowerPoint", &["powerpoint", "power point", "ppt"]),
    ("Outlook", &["outlook", "microsoft outlook"]),
    ("Terminal", &["terminal", "windows terminal"]),
    ("Paint", &["paint", "ms paint"]),
    ("Camera", &["camera"]),
    ("Calendar", &["calendar"]),
    ("Photos", &["photos", "pictures", "gallery"]),
    ("Task Manager", &["task manager"]),
    ("Snipping Tool", &["snipping tool", "snip"]),
];

/// Canonical application name for a spoken name.
#[must_use]
pub fn app_name(spoken: &str) -> String {
    let lower = spoken.trim().to_ascii_lowercase();
    APPS.iter()
        .find(|(_, aliases)| aliases.iter().any(|a| *a == lower))
        .map_or_else(|| spoken.trim().to_string(), |(canonical, _)| (*canonical).to_string())
}
