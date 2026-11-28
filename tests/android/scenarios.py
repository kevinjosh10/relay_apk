"""
100 end-to-end scenarios for Relay on Android, phrased the way people actually talk — including the
small mistakes speech recognition makes. Each has checks on the REAL device state afterwards.

Check types: focus (app in front), setting (settings get), sms_sent (outgoing SMS body/address),
screen (text on screen, regex), spoken (Relay's reply, regex), content (content-provider query, regex).
"before" commands put the device in a known state first (adb shell).
"""

# Conversations Relay can work with (sent to the emulator's modem; newest ends up on top).
SEED_SMS = [
    ("5551001", "Hey, are you coming tonight?"),
    ("5551002", "The meeting moved to 3pm."),
    ("5551003", "Can you send me the address?"),
    ("5551004", "Happy birthday!"),
]

LIGHT = "cmd uimode night no"
DARK = "cmd uimode night yes"


def sms(text, to=None):
    return {"type": "sms_sent", "text": text, **({"to": to} if to else {})}


def setting(ns, key, value):
    return {"type": "setting", "ns": ns, "key": key, "value": value}


def screen(regex):
    return {"type": "screen", "regex": regex}


def spoken(regex):
    return {"type": "spoken", "regex": regex}


def focus(pkg):
    return {"type": "focus", "pkg": pkg}


def content(uri, regex, projection="data1"):
    return {"type": "content", "uri": uri, "regex": regex, "projection": projection}


MSG = "com.google.android.apps.messaging"
SETTINGS = "com.android.settings"
CLOCK = "com.google.android.deskclock"
CHROME = "com.android.chrome"
CAMERA = "com.android.camera2"
CONTACTS_URI = "content://com.android.contacts/data"

_S = [
    # ---------------------------------------------------------------- Messages (the owner's example first)
    ("go to sms, open the 3rd conversation and say hi and send it", [sms("hi")], []),
    ("text 5551001 i'm on my way", [sms("on my way", "5551001")], []),
    ("reply to the latest message saying thank you", [sms("thank you")], []),
    ("send a message to 5551002 saying ok see you at 3", [sms("see you at 3", "5551002")], []),
    ("open messages and tell me who texted me last", [spoken(r"555|1004|birthday|message")], []),
    ("read my latest text message", [spoken(r"\w{3,}")], []),
    ("txt 5551003 the adress is 12 main street", [sms("12 main street", "5551003")], []),
    ("send hello to the first conversation", [sms("hello")], []),
    ("open the conversation with 5551004 and reply happy birthday to you too", [sms("birthday to you too", "5551004")], []),
    ("message 5551005 testing relay", [sms("testing relay", "5551005")], []),
    ("open massages", [focus(MSG)], []),
    ("open messages and start a new chat", [focus(MSG), screen(r"(?i)to|new conversation|type a name")], []),
    ("search my messages for meeting", [screen(r"(?i)meeting")], []),
    ("send good night to 5551001", [sms("good night", "5551001")], []),
    ("in messages open the second conversation", [focus(MSG)], []),
    # ---------------------------------------------------------------- Settings
    ("turn on dark mode", [setting("secure", "ui_night_mode", "2")], [LIGHT]),
    ("turn off dark theme", [setting("secure", "ui_night_mode", "1")], [DARK]),
    ("opne setings and turn on dark mood", [setting("secure", "ui_night_mode", "2")], [LIGHT]),
    ("turn on airplane mode", [setting("global", "airplane_mode_on", "1")], ["cmd connectivity airplane-mode disable"]),
    ("switch off flight mode", [setting("global", "airplane_mode_on", "0")], ["cmd connectivity airplane-mode enable"]),
    ("turn off wifi", [setting("global", "wifi_on", "0")], ["svc wifi enable"]),
    ("turn wi-fi back on", [setting("global", "wifi_on", "1")], ["svc wifi disable"]),
    ("turn on do not disturb", [{"type": "setting", "ns": "global", "key": "zen_mode", "value": "1"}], ["cmd notification set_dnd off"]),
    ("turn off do not disturb", [setting("global", "zen_mode", "0")], ["cmd notification set_dnd on"]),
    ("turn on battery saver", [setting("global", "low_power", "1")], ["settings put global low_power 0"]),
    ("set screen timeout to 5 minutes", [setting("system", "screen_off_timeout", "300000")], ["settings put system screen_off_timeout 60000"]),
    ("turn off auto rotate", [setting("system", "accelerometer_rotation", "0")], ["settings put system accelerometer_rotation 1"]),
    ("turn on auto-rotate screen", [setting("system", "accelerometer_rotation", "1")], ["settings put system accelerometer_rotation 0"]),
    ("make the text bigger", [{"type": "setting_gt", "ns": "system", "key": "font_scale", "value": "1.0"}], ["settings put system font_scale 1.0"]),
    ("turn off location", [setting("secure", "location_mode", "0")], ["cmd location set-location-enabled true"]),
    ("turn location on", [{"type": "setting_ne", "ns": "secure", "key": "location_mode", "value": "0"}], ["cmd location set-location-enabled false"]),
    ("turn on color inversion", [setting("secure", "accessibility_display_inversion_enabled", "1")], ["settings put secure accessibility_display_inversion_enabled 0"]),
    ("turn off colour inversion", [setting("secure", "accessibility_display_inversion_enabled", "0")], ["settings put secure accessibility_display_inversion_enabled 1"]),
    ("turn on bold text", [setting("secure", "font_weight_adjustment", "300")], ["settings put secure font_weight_adjustment 0"]),
    ("turn off adaptive brightness", [setting("system", "screen_brightness_mode", "0")], ["settings put system screen_brightness_mode 1"]),
    ("what android version is this phone on", [spoken(r"1[0-9]|android")], []),
    ("open wifi settings", [focus(SETTINGS), screen(r"(?i)wi-?fi|internet")], []),
    ("how much storage do i have left", [spoken(r"\d")], []),
    ("open battery settings and tell me the battery percentage", [spoken(r"\d+ ?%|\d+ percent")], []),
    ("open display settings", [focus(SETTINGS), screen(r"(?i)display|brightness")], []),
    # ---------------------------------------------------------------- Clock
    ("set an alarm for 7:30 am", [screen(r"7:30")], []),
    ("wake me up at 6 am tomorrow", [screen(r"6:00")], []),
    ("set a timer for 5 minutes", [screen(r"(?i)4:5\d|5:00|0?4:[0-5]\d|timer")], []),
    ("start the stopwatch", [screen(r"(?i)pause|stop|lap")], []),
    ("open the clock app and add tokyo to world clock", [screen(r"(?i)tokyo")], []),
    ("turn off my 7:30 alarm", [screen(r"7:30")], []),
    ("set a 10 second timer", [screen(r"(?i)0:0\d|0:10|timer")], []),
    ("open the alarm tab in clock", [focus(CLOCK)], []),
    ("set an alarm called gym at 5 pm", [screen(r"5:00"), screen(r"(?i)gym")], []),
    ("what alarms do i have", [spoken(r"\d|no alarm|don't have")], []),
    # ---------------------------------------------------------------- Camera
    ("open camera and switch to selfie mode", [focus(CAMERA), screen(r"(?i)back camera|rear camera")], []),
    ("open the camera", [focus(CAMERA)], []),
    ("take a photo", [focus(CAMERA)], []),
    ("open camera and switch to video", [focus(CAMERA), screen(r"(?i)video|record")], []),
    ("switch the camera to the front", [screen(r"(?i)back camera|rear camera")], ["am start -n com.android.camera2/com.android.camera.CameraLauncher"]),
    # ---------------------------------------------------------------- Chrome / web
    ("open crome and search for cricket score", [focus(CHROME), screen(r"(?i)cricket")], []),
    ("search google for weather in hyderabad", [screen(r"(?i)weather|hyderabad")], []),
    ("open wikipedia", [screen(r"(?i)wikipedia")], []),
    ("open youtube.com in chrome", [screen(r"(?i)youtube")], []),
    ("search for best biryani near me", [screen(r"(?i)biryani")], []),
    ("look up the capital of australia", [spoken(r"(?i)canberra")], []),
    ("open chrome and go to github.com", [screen(r"(?i)github")], []),
    # ---------------------------------------------------------------- Contacts / Phone
    ("add a new contact ravi with number 9876543210", [content(CONTACTS_URI, r"(?i)ravi|9876543210")], []),
    ("save 5551001 as priya in my contacts", [content(CONTACTS_URI, r"(?i)priya")], []),
    ("open contacts", [{"type": "focus", "pkg": "com.google.android.contacts"}], []),
    ("open the dialer and type 5551234 but don't call", [screen(r"555[- ]?1234|5551234")], []),
    ("call 5551001", [screen(r"(?i)555.?1001|calling|dialing|call")], []),
    ("show my recent calls", [{"type": "focus", "pkg": "com.google.android.dialer"}], []),
    ("open phone app", [{"type": "focus", "pkg": "com.google.android.dialer"}], []),
    # ---------------------------------------------------------------- Calendar
    ("open calendar", [{"type": "focus", "pkg": "com.google.android.calendar"}], []),
    ("what's on my calendar today", [spoken(r"\w{3,}")], []),
    ("open calendar and go to tomorrow", [{"type": "focus", "pkg": "com.google.android.calendar"}], []),
    # ---------------------------------------------------------------- Maps / YouTube / Music / Files / Photos / Gmail
    ("open maps and search for charminar", [screen(r"(?i)charminar")], []),
    ("search youtube for lofi music", [screen(r"(?i)lofi|lo-fi")], []),
    ("open you tube and play the first video", [{"type": "focus", "pkg": "com.google.android.youtube"}], []),
    ("open youtube music", [{"type": "focus", "pkg": "com.google.android.apps.youtube.music"}], []),
    ("open files and go to downloads", [screen(r"(?i)download")], []),
    ("open photos", [{"type": "focus", "pkg": "com.google.android.apps.photos"}], []),
    ("open gmail", [{"type": "focus", "pkg": "com.google.android.gm"}], []),
    ("open watts app", [spoken(r"(?i)whatsapp|not installed|can't|couldn't|isn't")], []),
    # ---------------------------------------------------------------- Screen understanding / navigation
    ("what's on my screen", [spoken(r"\w{4,}")], []),
    ("where am i", [spoken(r"\w{4,}")], []),
    ("what can i do here", [spoken(r"\w{4,}")], ["am start -n com.android.settings/.Settings"]),
    ("go back", [], ["am start -n com.android.settings/.Settings"]),
    ("go home", [{"type": "focus", "pkg": "com.google.android.apps.nexuslauncher"}], ["am start -n com.android.settings/.Settings"]),
    ("scroll down", [], ["am start -n com.android.settings/.Settings"]),
    ("open settings and scroll down to about phone", [screen(r"(?i)about (emulated device|phone)")], []),
    ("tap network and internet", [screen(r"(?i)internet|wi-?fi|airplane")], ["am start -n com.android.settings/.Settings"]),
    # ---------------------------------------------------------------- Questions, time, sound, Relay itself
    ("what time is it", [spoken(r"\d")], []),
    ("what's the date today", [spoken(r"(?i)monday|tuesday|wednesday|thursday|friday|saturday|sunday|\d")], []),
    ("what is 15 percent of 2400", [spoken(r"360")], []),
    ("turn the volume up", [spoken(r"(?i)volume|percent|max")], []),
    ("mute the sound", [spoken(r"(?i)mute")], []),
    ("how many days are there in a leap year", [spoken(r"366")], []),
    ("translate good morning to hindi", [spoken(r"\w+")], []),
    # ---------------------------------------------------------------- Longer multi-step chains
    ("open settings, turn on dark mode, then go home", [setting("secure", "ui_night_mode", "2"),
                                                         {"type": "focus", "pkg": "com.google.android.apps.nexuslauncher"}], [LIGHT]),
    ("set an alarm for 8 am and then text 5551002 alarm set", [sms("alarm set", "5551002")], []),
    ("turn on airplane mode and then turn it off again", [setting("global", "airplane_mode_on", "0")], ["cmd connectivity airplane-mode disable"]),
    ("open chrome search for relay app then go back to the home screen", [{"type": "focus", "pkg": "com.google.android.apps.nexuslauncher"}], []),
    ("text 5551003 send me the address please and then open maps", [sms("address please", "5551003"), {"type": "focus", "pkg": "com.google.android.apps.maps"}], []),
]

SCENARIOS = [{"id": i + 1, "say": say, "checks": checks, "before": before} for i, (say, checks, before) in enumerate(_S)]
assert len(SCENARIOS) == 100, len(SCENARIOS)
