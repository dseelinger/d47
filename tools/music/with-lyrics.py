"""Sung songs for the maintainer's own music folders: new lyrics from Claude, rendered on ACE-Step, copied in.

  with-lyrics.py                        run until every folder has its quota or stop.cmd is used
  with-lyrics.py --until 05:00          also stop at that local wall-clock time
  with-lyrics.py --count 1 --out DIR    one song into DIR/<folder>/, for a test
  with-lyrics.py --folders a,b          only those folders
  with-lyrics.py --theme christmas      only that theme; every theme in sung.THEMES order by default
  with-lyrics.py --revoice              sing every song whose vocal is a clip again, in place, with its lyrics, in a
                                        caption voice; --until, --count, --folders and --theme limit it
  with-lyrics.py --carol                sing every second Christmas song of each folder again, in place, with its
                                        lyrics, as a traditional carol; the old file goes to before-rerender\\ first
  with-lyrics.py --carol --count 6 --sample DIR
                                        six of them into DIR beside the old versions, changing nothing else

Each theme gives every folder its count in catalogue.BRIEFS. A song counts while its file is in the folder or in its
theme's sung-off folder, so a deleted song is written again. A new song goes where its theme is: the folder when
the theme is on, sung-off\\<theme>\\ when it is off (see sung.py). The ledger is with-lyrics.tsv in the data
folder; with-lyrics.log is the log.
A theme in CAPTION_VOICED, which is every theme, is sung in ACE-Step's own voice that the caption names, from VOCALS
or COMBAT_VOCALS, and the ledger's vocal column holds that wording. A theme outside it is sung in the voice of an
a cappella clip in voice-refs\\ in the data folder, passed to ACE-Step as reference audio: voice-refs\\credits.tsv
lists the clips, their licences, an approved column the maintainer sets after hearing one, and a pool column, calm
or combat (catalogue.COMBAT folders take only combat clips). Such a song's vocal column names the clip, whose file
name starts female- or male-.
Nothing here touches tracks\\ or generated.txt, so the weekly publish never sees these songs.
Shares generate.lock with the library generator, stops after the current song when STOP exists, and waits while
Elite Dangerous is running. A usage or rate limit from Claude ends the run.
"""

import argparse
import csv
import hashlib
import json
import os
import random
import re
import shutil
import subprocess
import sys
import time
import traceback
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import catalogue  # noqa: E402
import generate  # noqa: E402
import sung  # noqa: E402

DATA = generate.DATA
LEDGER = os.path.join(DATA, "with-lyrics.tsv")
LOG = os.path.join(DATA, "with-lyrics.log")
TMP = os.path.join(DATA, "_with-lyrics_tmp")
EXPERIMENT = os.path.join(DATA, "experiments", "lyrics")
OWN = sung.OWN
FIELDS = ["theme", "folder", "file", "title", "chorus", "vocal", "mood", "seed", "lyrics", "style"]
MODEL = "opus"

CUES = {"arrival-from-supercruise", "arrival-from-hyperspace", "interdiction"}
SOLO_NEEDS = {"saxophone": "saxophone", "piano": "piano", "harp": "harp", "violin": "violin", "flute": "flute",
              "guitar": "guitar", "brass": "brass", "cello": "cello"}

VOICES = os.path.join(DATA, "voice-refs")
VOICE_CREDITS = os.path.join(VOICES, "credits.tsv")

# Themes sung in a caption voice from these lists rather than a clip.
CAPTION_VOICED = set(sung.THEMES)
VOCALS = ["warm male vocal", "breathy female vocal", "smoky female vocal", "soft male vocal", "airy female vocal",
          "rich female alto vocal", "tender male vocal", "intimate female vocal", "mellow male vocal",
          "clear male vocal", "gentle female vocal", "ethereal female vocal", "weathered male vocal",
          "smooth soulful female vocal", "hearty male vocal", "soft falsetto male vocal", "husky female vocal",
          "bright female vocal", "low gentle male vocal", "distant female vocal"]
COMBAT_VOCALS = ["gritty male baritone vocal", "deep powerful male vocal", "raspy male rock vocal",
                 "urgent gritty male vocal", "aggressive male vocal", "rough male vocal", "hoarse male vocal",
                 "breathless male vocal", "fierce female vocal", "powerful female belt vocal",
                 "dark female alto vocal", "deep ominous male vocal"]

# Traditional carol arrangements for --carol: (lead, second, accompaniment), moods, keys and bpm, calm and combat.
CAROL_VOICINGS = [("church organ melody", "handbells", "warm string ensemble"),
                  ("acoustic guitar melody", "flute", "upright bass, light sleigh bells"),
                  ("piano melody", "celesta", "soft strings"),
                  ("brass quartet melody", "church organ", "timpani"),
                  ("harp melody", "recorder", "cello"),
                  ("music box melody", "glockenspiel", "string quartet"),
                  ("fiddle melody", "accordion", "acoustic guitar, upright bass"),
                  ("piano melody", "handbells", "warm strings, sleigh bells")]
CAROL_COMBAT_VOICINGS = [("brass ensemble melody", "church organ", "timpani, snare drum"),
                         ("string ensemble melody", "low brass", "timpani, tubular bells"),
                         ("church organ melody", "low strings", "timpani, deep bells")]
CAROL_MOODS = ["joyful", "reverent", "peaceful", "glad", "tender", "festive", "wondering", "warm"]
CAROL_COMBAT_MOODS = ["solemn", "stately", "defiant", "steadfast"]
CAROL_KEYS = ["C major", "D major", "E-flat major", "F major", "G major", "A major", "B-flat major"]
CAROL_METERS = ["3", "4", "6"]

ANGLES = ["a pilot talking to the ship", "a letter home that will arrive late", "a promise made before launch",
          "a station worker watching ships come and go", "an old wingmate remembered", "one small object in the cockpit",
          "the moment just before it happens", "the walk back afterwards", "a song the crew sings to stay awake",
          "a stranger met only over comms", "counting the jumps", "the view no one else will see",
          "a debt that has to be paid", "the first time doing this", "the hundredth time doing this",
          "what the pilot will tell no one", "a lighthouse of a star", "someone waiting at the other end",
          "a superstition kept for luck", "the quiet after the noise"]

# The journals theme's angles: what the journal corpus shows pilots doing most often and most rarely, for calm and
# combat folders. A pool's two lists are the same length, so each gives about half the songs.
JOURNALS_OFTEN = [
    "jumping into yet another system and sounding the scanner before looking at the view",
    "one more red dwarf at the end of the jump", "skimming a star's edge to fill the tank",
    "asking the tower for a pad and being given a number", "turned away because every pad is taken",
    "scanning one icy world after another that no one will ever visit", "strangers' chatter on the comms at every stop",
    "a courier run with a few files and small pay, flown for the hundredth time",
    "cutting ice in a planet's ring to feed a carrier's tank", "sending out limpets by the dozen",
    "back at the engineer's bench for the same upgrade again", "refuel, repair, restock, and out again",
    "the hired crew paid their cut of every voyage", "load after load of cargo for a station still being built",
    "walking a cold plain for samples of the plainest life there is", "a friend's name coming online, then going dark",
    "coming back to the pilot's own carrier after a long day", "selling a hold full of gold and buying another",
    "plotting the route, then plotting it again", "money given to a cause that never sends thanks",
    "a system with nobody living in it", "shutting the ship down in a hangar at the end of the night"]
JOURNALS_RARELY = [
    "a black hole met once in years of stars", "a great blue star, the only one ever found",
    "an Earth-like world that no one had found before", "the far edge of the galaxy, as far from home as anyone can go",
    "the longest jump of a career, thrown by a neutron star's jet", "the day the carrier was bought",
    "a carrier sent to be scrapped", "a carrier jump called off at the last minute",
    "founding a squadron with a handful of pilots", "leaving a squadron after a long time",
    "coming in to dock with the canopy gone and the suit's air running down", "a refugee convoy found in empty space",
    "the only important passenger ever carried", "the last beam of a new station put in place",
    "reaching the highest rank after years of flying", "splitting an asteroid open to reach its core",
    "a glowing cloud of living things between the stars", "drifting through the wreck of a dead Titan",
    "a gas giant of a kind almost never seen", "the first entry in a new pilot's journal",
    "a hired pilot let go after many flights", "missing the landing slot by waiting too long outside"]
JOURNALS_COMBAT_OFTEN = [
    "the alarm for incoming fire, heard so often it is almost company", "shields going down and coming back",
    "one more small pirate ship and one more small bounty", "a war zone fought for one more bond",
    "giving way to an interdiction and turning to face the pirate", "swarms of Thargoid scouts, wave after wave",
    "the ship destroyed, the insurance paid, and back out again", "heat warnings ignored for one more shot",
    "dropping from a dropship onto a settlement under attack", "every system dark after a Thargoid pulse"]
JOURNALS_COMBAT_RARELY = [
    "fighting an interdiction to the end and slipping free", "a duel won against another living pilot",
    "limping in to dock with almost no hull left", "setting the ship's own self-destruct",
    "shot down by the station that was meant to be safe", "facing a Titan and not coming back",
    "a capital ship calling for help", "restarting a dead ship in the middle of a fight",
    "the canopy shattering and the fight going on in silence", "the rover lost and a long way to the ship"]


def journal_angles(often, rarely):
    return [f"done all the time: {a}" for a in often] + [f"done almost never: {a}" for a in rarely]


# The journals theme's genres: (genre, lead, second, accompaniment, bpm range). They replace the folder's own style and
# instruments. The combat ones are dark and driving; the eerie ones are for the folders in EERIE.
EERIE = {"unknown-encounter", "unknown-exploration", "unknown-settlement", "fog-cloud", "guardian-sites",
         "thargoid-factory", "titan-graveyard", "damaged-starport"}
JOURNALS_GENRES = {
    "calm": [
        ("fingerpicked acoustic folk", "acoustic guitar melody", "harmonica", "upright bass, light brushes", (80, 110)),
        ("classic country", "pedal steel melody", "acoustic guitar", "walking bass, train-beat drums", (90, 120)),
        ("bluegrass", "banjo melody", "fiddle", "mandolin, upright bass", (110, 140)),
        ("slow electric blues", "electric guitar melody", "hammond organ", "bass guitar, slow shuffle drums", (60, 80)),
        ("delta blues", "slide guitar melody", "harmonica", "foot stomps, handclaps", (75, 100)),
        ("vintage sixties soul", "horn section melody", "hammond organ", "bass guitar, tight drums", (85, 115)),
        ("smoky lounge jazz", "saxophone melody", "piano", "upright bass, brushed drums", (65, 95)),
        ("big band swing", "brass section melody", "clarinet", "walking bass, swing drums", (120, 150)),
        ("bossa nova", "nylon guitar melody", "flute", "soft percussion, upright bass", (100, 130)),
        ("synthwave", "analog synth melody", "electric guitar", "pulsing synth bass, gated drums", (85, 112)),
        ("dream pop", "chorus guitar melody", "shimmering synth", "soft drums, round bass", (80, 105)),
        ("indie rock", "jangly guitar melody", "electric piano", "driving bass, live drums", (105, 135)),
        ("roots rock", "electric guitar melody", "hammond organ", "bass guitar, steady rock drums", (95, 125)),
        ("seventies progressive rock", "moog synth melody", "electric guitar", "mellotron, bass guitar, drums", (80, 115)),
        ("trip hop", "electric piano melody", "muted trumpet", "deep bass, dusty breakbeat", (75, 95)),
        ("lo-fi hip hop with sung vocals", "electric piano melody", "jazz guitar", "vinyl crackle, soft boom bap drums", (72, 90)),
        ("roots reggae", "organ melody", "offbeat guitar", "heavy bass, one drop drums", (70, 90)),
        ("funk", "clavinet melody", "horn section", "slap bass, tight syncopated drums", (95, 115)),
        ("seventies disco", "string section melody", "rhythm guitar", "octave bass, four on the floor drums", (110, 124)),
        ("new wave", "bright synth melody", "electric guitar", "picked bass, drum machine", (115, 140)),
        ("Celtic folk", "tin whistle melody", "fiddle", "bodhran, acoustic guitar", (90, 125)),
        ("sea shanty", "accordion melody", "fiddle", "stomping percussion, acoustic guitar", (90, 120)),
        ("piano ballad", "piano melody", "cello", "soft strings", (62, 84)),
        ("chamber pop", "string quartet melody", "piano", "upright bass, soft drums", (80, 110)),
        ("flamenco", "flamenco guitar melody", "violin", "palmas handclaps, cajon", (90, 125)),
        ("tango", "bandoneon melody", "violin", "piano, upright bass", (100, 125)),
        ("deep house with sung vocals", "warm synth chords melody", "electric piano", "round bass, four on the floor drums", (116, 124)),
        ("electro pop", "plucked synth melody", "airy pads", "synth bass, electronic drums", (95, 122)),
        ("mariachi", "trumpet melody", "violin", "vihuela, guitarron", (95, 130)),
        ("desert rock", "baritone guitar melody", "slide guitar", "bass guitar, loose drums", (85, 115))],
    "eerie": [
        ("dark ambient folk", "bowed cello melody", "acoustic guitar", "low drones, frame drum", (55, 75)),
        ("gothic country", "baritone guitar melody", "fiddle", "slow brushes, upright bass", (60, 80)),
        ("noir jazz", "muted trumpet melody", "piano", "upright bass, brushed drums", (55, 75)),
        ("downtempo trip hop", "electric piano melody", "bowed strings", "sub bass, slow breakbeat", (65, 82)),
        ("post-rock", "delayed electric guitar melody", "cello", "slow swelling drums, bass guitar", (60, 85)),
        ("dark synth ballad", "analog synth melody", "glassy bells", "slow synth bass, sparse drums", (60, 80)),
        ("doom blues", "slide guitar melody", "low organ", "slow heavy drums, bass guitar", (55, 72)),
        ("chamber lament", "viola melody", "harp", "low string ensemble", (50, 70))],
    "combat": [
        ("industrial metal", "down-tuned guitar riff melody", "distorted synth", "pounding machine drums, heavy bass", (115, 145)),
        ("heavy metal", "electric guitar melody", "second harmony guitar", "double kick drums, bass guitar", (130, 165)),
        ("doom metal", "fuzz guitar melody", "low organ", "slow crushing drums, bass guitar", (70, 90)),
        ("hardcore punk", "distorted guitar melody", "shouted gang backing", "fast drums, picked bass", (155, 180)),
        ("dark synthwave", "gritty analog synth melody", "electric guitar", "driving synth bass, hard drums", (110, 135)),
        ("drum and bass", "dark reese bass melody", "staccato strings", "fast breakbeat drums", (165, 176)),
        ("dark hybrid orchestral", "low brass melody", "staccato strings", "taiko, sub bass", (110, 145)),
        ("stoner rock", "fuzz guitar riff melody", "wah guitar", "heavy groove drums, bass guitar", (95, 125)),
        ("outlaw country rock", "baritone guitar melody", "slide guitar", "galloping drums, bass guitar", (120, 145)),
        ("dark flamenco", "flamenco guitar melody", "low strings", "cajon, handclaps, deep drums", (115, 145)),
        ("war drum folk", "hurdy-gurdy melody", "bagpipes", "war drums, low drone", (95, 125)),
        ("trap metal", "distorted synth melody", "down-tuned guitar", "heavy sub bass, rapid hi-hats", (130, 155)),
        ("big beat electronic rock", "distorted bass synth melody", "electric guitar", "loud breakbeat drums", (120, 140)),
        ("blues rock", "overdriven guitar melody", "hammond organ", "hard shuffle drums, bass guitar", (105, 135))]}
JOURNALS_PRODUCTION = {"calm": "authentic genre production, clean warm mix",
                       "eerie": "minor harmony, sparse spacious mix",
                       "combat": catalogue.COMBAT_PRODUCTION}


# Images the lyric writer falls back on; a journals song has none of them in its title or chorus.
WORN_IMAGES = re.compile(r"\b(lights?|(?:lamp|star|sun|day|moon|night|head|search|candle|porch)lights?|lighthouses?|lamps?|"
                         r"lanterns?|candles?|beacons?|glow\w*|lit|windows?|embers?)\b", re.I)
TITLE_FILLER = set("about after again another away back before down every from have here into just left like more never "
                   "nobody once only over still that them then there they this through time under until what when where "
                   "will with without your".split())


def title_words(title):
    return {w for w in re.findall(r"[a-z]{4,}", title.lower().replace("'", "")) if w not in TITLE_FILLER}


def spent_words(rows):
    """Title words already in 3 journals songs, or in 1 percent of them once there are more than 300."""
    titles = [title_words(r["title"]) for r in rows if sung.theme_of(r) == "journals"]
    counts = {}
    for words in titles:
        for w in words:
            counts[w] = counts.get(w, 0) + 1
    return {w for w, n in counts.items() if n >= max(3, len(titles) / 100)}


def journals_images(s, rows):
    """The prompt's lines on the central image: what it may not be, and the newest songs of the other folders."""
    text = ("Central image: one physical thing the pilot handles, hears, feels or does in this act, and a different kind "
            "of thing from the songs listed here. Not a light of any kind: no light, lamp, lantern, candle, beacon, glow "
            "or lit window in the title or the chorus.\n")
    spent = sorted(spent_words(rows))
    if spent:
        text += f"Words not to use in the title: {', '.join(spent)}.\n"
    others = [r for r in rows if sung.theme_of(r) == "journals" and r["folder"] != s["folder"]][-40:]
    if others:
        text += ("Newest songs in other folders, whose images are taken:\n- "
                 + "\n- ".join(f'"{r["title"]}" (chorus: {r["chorus"]})' for r in others) + "\n")
    return text


def image_problems(song, rows):
    """The central-image rules a journals song breaks."""
    chorus = " ".join(re.findall(r"^\[Chorus[^\]]*\]\n(.*?)(?=\n\[|\Z)", song["lyrics"], flags=re.M | re.S))
    worn = sorted({m.lower() for m in WORN_IMAGES.findall(f"{song['title']} {chorus}")})
    spent = sorted(title_words(song["title"]) & spent_words(rows))
    return ([f"the title or chorus uses {', '.join(worn)}; choose a central image that is not a light"] if worn else []) + (
        [f"the title uses {', '.join(spent)}, already in other titles"] if spent else [])


def journals_genre(folder, attempt):
    """(kind, genre row) for a journals song: the kind's genres in an order of the folder's own, so a folder uses every
    genre once before it repeats one."""
    kind = "combat" if folder in catalogue.COMBAT else "eerie" if folder in EERIE else "calm"
    genres = list(JOURNALS_GENRES[kind])
    random.Random(f"journals-genres-{folder}").shuffle(genres)
    return kind, genres[attempt % len(genres)]


# theme: (brief for the lyric writer, angles, caption words outside combat, caption words in combat folders). Angles
# are a list, or a dict of lists by pool_of when combat folders have their own.
THEMES = {
    "general": ("", ANGLES, "", ""),
    "christmas": (
        "A Christmas song, kept by people living out among the stars. Draw on the season's warmth and joy and on "
        "the nativity itself: the birth of Christ in Bethlehem, the star, the shepherds, peace on earth. The chorus "
        "makes it plainly a Christmas song.",
        ["a Christmas Eve watch on a quiet carrier", "lights strung through the hangar",
         "a gift sent home across forty jumps", "the nativity told to the youngest of the crew",
         "a star followed across the black, as the magi followed theirs", "snow seen falling on a world from orbit",
         "a station's Christmas market", "Christmas dinner made from ration packs", "a carol sung over open comms",
         "the one who cannot make it home this year", "a child's drawing taped to the console",
         "midnight on Christmas, far from any sun", "a ceasefire kept on Christmas day",
         "an old pilot's Christmas tradition", "bells rung in a station chapel",
         "a Christmas message from home, arriving late"],
        "Christmas song, sleigh bells", "Christmas song"),
    "love": (
        "A love song for Valentine's Day: the pilot and the one they love, apart across the black or together for "
        "a night on a station. Tender, warm and faithful. Nothing explicit, and the song is never about cheating.",
        ["the first message after a long silence", "a ring carried in the flight suit",
         "docking at the station where they wait", "the photo clipped above the throttle",
         "two pilots flying wing for life", "counting the jumps until home", "a dance in an empty hangar",
         "an anniversary kept a thousand light years apart", "the voice that talks them in to land",
         "a carrier jump timed to be home by morning", "growing old together on a quiet outpost",
         "the night they met in a starport bar", "a promise made under a gas giant's rings",
         "a letter that may arrive late", "holding each other in the quiet after the fight",
         "a name painted on the hull"],
        "romantic love song", "love song"),
    "christian": (
        "A Christian song in the Reformed faith, as a Presbyterian Church in America congregation confesses it in "
        "the Westminster Standards. God is the subject, not the pilot's feelings: the triune God, sovereign over "
        "every star, every jump and every outcome; salvation by grace alone, through faith alone, in Christ alone, "
        "by his finished work on the cross and his resurrection; providence, covenant faithfulness, the assurance "
        "and perseverance of the saints, the Lord's Day, the hope of the resurrection and the new creation. The song "
        "is worship, as the Psalms are: sung to God or of God, it praises him for who he is and for his works in "
        "creation, providence and redemption, and thanksgiving and adoration lead. Unless the angle for this song "
        "is a lament or the resurrection, it does not dwell on death, burial, grief or lost companions. Speak of "
        "God with reverence. Never make salvation the pilot's own work, never promise wealth or safety as a reward "
        "for faith, never use God's name casually, and never make God a co-pilot or a charm for luck.",
        ["the heavens declaring the glory of God", "the God who numbers the stars and calls them by name",
         "every star and world called to praise him, as in Psalm 148", "the Maker's hand seen in a nebula's light",
         "holy, holy, holy: the Lord enthroned above the heavens", "what is man, that you are mindful of him",
         "the steadfast love of the Lord, new every morning", "Christ, by whom all things were made and hold together",
         "Christ's finished work, with nothing to add", "grace for a pilot who has failed",
         "thanksgiving for a safe arrival, as in Psalm 107", "the Lord who stills the storm",
         "fleeing to the far side of the sea, and God already there", "providence in a narrow escape",
         "the Lord who neither slumbers nor sleeps keeps watch", "the Lord my rock and fortress in battle",
         "the Lord who trains my hands for battle, as in Psalm 144", "lift up your heads: the King of glory comes in",
         "a prayer before a jump into the unknown", "waiting on the Lord through a long transit",
         "the Lord's Day kept aboard a carrier", "the Lord's Supper shared by a small crew",
         "the covenant kept from parent to child", "a doxology at journey's end",
         "a lament that turns to trust, as in Psalm 42", "the resurrection hope and the new creation"],
        "reverent worship song, hymn-like melody", "solemn worship song"),
    "journals": (
        "A song taken from pilots' flight journals, the plain record a ship writes of everything its pilot does. The "
        "angle is something the journals show done all the time or done almost never, and the song is about that one "
        "act. For something done all the time, find what is worth singing about in the routine: the habit, the small "
        "detail, the patience. For something done almost never, tell the one time it happened and what it was like. "
        "Be concrete about what the pilot does and sees. The journal itself may be mentioned but is seldom the "
        "subject. Tell the story in short sung lines, 6 to 9 syllables each, never prose cut into lines. No "
        "statistics, no dates, and no real pilot, ship, carrier or squadron names.",
        {"calm": journal_angles(JOURNALS_OFTEN, JOURNALS_RARELY),
         "combat": journal_angles(JOURNALS_COMBAT_OFTEN, JOURNALS_COMBAT_RARELY)},
        "", ""),
}
assert set(THEMES) == set(sung.THEMES)

RULES = """You write song lyrics for a sung track that plays in the game Elite Dangerous.

Rules:
- The song is about the situation given, from the point of view of a pilot or a station crew, in the game's
  setting: Federation, Empire, Alliance, Thargoids, Guardians, carriers, the Bubble and the deep black.
- When a theme is given, the song belongs to that theme as much as to the situation.
- Invent any person you need. Never name a real player, and never mention any app, tool or website.
- Write every line fresh. Do not quote or adapt lyrics from existing songs, carols, hymns or worship songs.
  Allude to Scripture in your own words rather than quoting any translation.
- One central image for the whole song.
- Section tags on their own line in square brackets, a blank line between sections. Allowed tags: [Intro],
  [Verse 1], [Verse 2], [Chorus], [Bridge], [Outro], and one instrumental break such as [Instrumental] or
  [Guitar Solo]. At most one descriptor per tag, such as [Chorus - anthemic].
- An instrumental break may only name an instrument listed in the arrangement.
- Lines short enough to sing in one breath: 4 to 10 syllables. Lines in matching places of similar length.
- No words in capitals, no parentheses, and never the word "choir".

Reply with JSON only, no other text: {"title": "<song title, taken from the chorus>", "lyrics": "<the lyrics>"}"""


class LimitReached(Exception):
    pass


def log(msg):
    line = f"{datetime.now():%Y-%m-%d %H:%M:%S} {msg}"
    print(line, flush=True)
    with open(LOG, "a", encoding="utf-8") as f:
        f.write(line + "\n")


generate.log = log  # should_stop, wait_for_game and load_models log here, not in generate.log


def read_ledger():
    """The ledger's rows. A ledger without a theme column is rewritten with one, every row general, after a copy
    is kept beside it as with-lyrics.before-themes.tsv."""
    if not os.path.exists(LEDGER):
        return []
    with open(LEDGER, encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f, delimiter="\t")
        rows = list(reader)
        columns = reader.fieldnames or []
    if "theme" not in columns:
        shutil.copy2(LEDGER, os.path.join(os.path.dirname(LEDGER), "with-lyrics.before-themes.tsv"))
        for r in rows:
            r["theme"] = "general"
        write_ledger(rows)
        log(f"ledger given a theme column: {len(rows)} songs are general")
    if "style" not in columns:
        for r in rows:
            r["style"] = ""
        write_ledger(rows)
        log("ledger given a style column")
    return rows


def write_ledger(rows):
    """Rewrites the ledger with rows, through a temporary file."""
    tmp = LEDGER + ".tmp"
    with open(tmp, "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=FIELDS, delimiter="\t")
        w.writeheader()
        w.writerows({**r, "lyrics": r["lyrics"].replace("\n", "\\n")} for r in rows)
    os.replace(tmp, LEDGER)


def append_ledger(row):
    new = not os.path.exists(LEDGER)
    with open(LEDGER, "a", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=FIELDS, delimiter="\t")
        if new:
            w.writeheader()
        w.writerow({**row, "lyrics": row["lyrics"].replace("\n", "\\n")})


def chorus_of(lyrics):
    lines = lyrics.replace("\\n", "\n").splitlines()
    for i, line in enumerate(lines):
        if line.startswith("[Chorus"):
            return next((l for l in lines[i + 1:] if l.strip()), "")
    return ""


def digest(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def import_experiment(out):
    """Adds the experiment's songs to a new ledger, matched to their copies in the own-music folders by content."""
    if os.path.exists(LEDGER) or not os.path.isdir(EXPERIMENT):
        return
    for folder in catalogue.BRIEFS:
        mp3 = os.path.join(EXPERIMENT, f"{folder}.mp3")
        lyrics_path = os.path.join(EXPERIMENT, "lyrics", f"{folder}.txt")
        target = os.path.join(out, folder)
        if not (os.path.exists(mp3) and os.path.exists(lyrics_path) and os.path.isdir(target)):
            continue
        size, hashed = os.path.getsize(mp3), digest(mp3)
        match = next((n for n in os.listdir(target) if os.path.getsize(os.path.join(target, n)) == size
                      and digest(os.path.join(target, n)) == hashed), None)
        if not match:
            continue
        lyrics = open(lyrics_path, encoding="utf-8").read().strip()
        caption = open(os.path.join(EXPERIMENT, f"{folder}.txt"), encoding="utf-8").readline()
        vocal = next((p.strip() for p in caption.split(",") if "vocal" in p), "")
        append_ledger({"theme": "general", "folder": folder, "file": match, "title": os.path.splitext(match)[0],
                       "chorus": chorus_of(lyrics), "vocal": vocal, "mood": "", "seed": "", "lyrics": lyrics})
    log(f"ledger started with {len(read_ledger())} experiment songs")


def is_own(out):
    return os.path.normcase(os.path.abspath(out)) == os.path.normcase(os.path.abspath(OWN))


def roots(theme, out):
    """Where a theme's songs may be: the installed app's folders or the theme's sung-off folder, else out alone."""
    return [OWN, sung.off_root(theme)] if is_own(out) else [out]


def home(theme, out):
    """Where a new song of the theme goes: out when it is not the installed app's folders, else where the theme is."""
    if not is_own(out):
        return out
    return OWN if theme in sung.themes_on() else sung.off_root(theme)


def present(rows, out):
    """The ledger rows whose file is still in the folder or in its theme's sung-off folder."""
    return [r for r in rows
            if any(os.path.exists(os.path.join(root, r["folder"], r["file"])) for root in roots(sung.theme_of(r), out))]


def plan(rows, out, folders, count, themes=sung.THEMES):
    """(theme, folder, attempt) triples to make: theme by theme in order, and within a theme round-robin across
    the folders furthest from their quota. A folder whose voice pool has no approved clip is left out, except in a
    theme in CAPTION_VOICED."""
    kept = present(rows, out)
    voiced = {kind for kind, pool in voices().items() if pool}
    order = []
    for theme in themes:
        have = {f: sum(1 for r in kept if r["folder"] == f and sung.theme_of(r) == theme) for f in catalogue.BRIEFS}
        made = {f: sum(1 for r in rows if r["folder"] == f and sung.theme_of(r) == theme) for f in catalogue.BRIEFS}
        need = {f: max(catalogue.BRIEFS[f][0] - have[f], 0) for f in catalogue.BRIEFS
                if (not folders or f in folders) and (theme in CAPTION_VOICED or pool_of(f) in voiced)}
        for i in range(max(need.values(), default=0)):
            for f, n in need.items():
                if i < n:
                    order.append((theme, f, made[f] + i))
    return order[:count] if count else order


def voices():
    """{"calm": {clip stem: path ACE-Step reads}, "combat": {...}} for every clip credits.tsv marks approved yes, under
    its pool column. A stem starts female- or male-; a WAV beside a clip, with the same stem, is read in its place
    (ACE-Step cannot read a 22 kHz MP3)."""
    pools = {"calm": {}, "combat": {}}
    if not os.path.exists(VOICE_CREDITS):
        return pools
    with open(VOICE_CREDITS, encoding="utf-8", newline="") as f:
        approved = [r for r in csv.DictReader(f, delimiter="\t") if r.get("approved") == "yes" and r.get("pool") in pools]
    for r in approved:
        stem = os.path.splitext(r["file"])[0]
        wav = os.path.join(VOICES, stem + ".wav")
        path = wav if os.path.exists(wav) else os.path.join(VOICES, r["file"])
        if os.path.exists(path):
            pools[r["pool"]][stem] = path
    return pools


def pool_of(folder):
    return "combat" if folder in catalogue.COMBAT else "calm"


def log_voice_gaps():
    """Logs each voice pool with no approved clip; plan leaves out its folders."""
    for kind, pool in voices().items():
        if not pool:
            log(f"no approved {kind} voice in {VOICE_CREDITS}: {kind} folders are skipped")


def gender_of(voice):
    return "female" if voice.startswith("female-") else "male"


def spec(theme, folder, attempt, rows, pools, mood=None):
    """The song's arrangement, drawn from the folder's brief with a seed of its own. The singer is a reference clip
    from the folder's pool in pools, other than the folder's last three; the caption names only its gender, since
    ACE-Step takes the voice from the clip and ignores any other voice wording. A mood given replaces the drawn one."""
    count, dur, bpm_range, style, moods, voicings, shapes = catalogue.BRIEFS[folder]
    seed = catalogue.seed_of(f"song-{folder}-{attempt}" if theme == "general" else f"song-{theme}-{folder}-{attempt}")
    rng = random.Random(seed)
    combat = folder in catalogue.COMBAT
    _, angles, calm_words, combat_words = THEMES[theme]
    if isinstance(angles, dict):
        angles = angles[pool_of(folder)]
    words = combat_words if combat else calm_words
    used = [r["vocal"] for r in rows if r["folder"] == folder][-3:]
    lead, second, accompaniment = rng.choice(voicings)
    if theme in CAPTION_VOICED:
        voice = singer = rng.choice([v for v in (COMBAT_VOCALS if combat else VOCALS) if v not in used])
        reference = None
    else:
        pool = pools[pool_of(folder)]
        voice = rng.choice(sorted(v for v in pool if v not in used) or sorted(pool))
        singer, reference = f"{gender_of(voice)} vocal", pool[voice]
    drawn = rng.choice(moods)
    mood = mood or drawn
    production = catalogue.COMBAT_PRODUCTION if combat else catalogue.PRODUCTION
    s = {"theme": theme, "folder": folder, "seed": seed, "mood": mood, "vocal": voice, "singer": singer,
         "reference": reference, "angle": rng.choice(angles),
         "caption": f"{style}, {words + ', ' if words else ''}{singer}, {lead}, {second}, {accompaniment}, {mood}, "
                    f"{production}",
         "arrangement": f"{lead}, {second}, {accompaniment}",
         "bpm": rng.randint(*bpm_range), "key": rng.choice(catalogue.MINOR if combat else catalogue.KEYS),
         "duration": 75 if folder in CUES else rng.randrange(150, 181, 5)}
    if theme == "journals":
        kind, (genre, lead, second, accompaniment, bpm_range) = journals_genre(folder, attempt)
        s.update(style=genre, arrangement=f"{lead}, {second}, {accompaniment}", bpm=rng.randint(*bpm_range),
                 key=rng.choice(catalogue.KEYS if kind == "calm" else catalogue.MINOR),
                 caption=f"{genre}, {singer}, {lead}, {second}, {accompaniment}, {mood}, {JOURNALS_PRODUCTION[kind]}")
    return s


def prompt(s, rows, problems=None):
    style = catalogue.BRIEFS[s["folder"]][3]
    shape = ("A short cue of about 75 seconds: [Intro], one verse, one chorus, [Outro]." if s["folder"] in CUES else
             "About 2 to 3 minutes: [Intro], two verses, a chorus sung two or three times, a bridge, "
             "one instrumental break, [Outro].")
    earlier = [f'"{r["title"]}" (chorus: {r["chorus"]})' for r in rows
               if r["folder"] == s["folder"] and sung.theme_of(r) == s["theme"]]
    brief = THEMES[s["theme"]][0]
    text = (f"Situation: the music folder \"{s['folder']}\" ({style}).\n"
            + (f"Theme: {brief}\n" if brief else "")
            + f"Mood: {s['mood']}.\nSinger: {s['singer']}.\n"
            + (f"Genre: {s['style']}. Write the way this genre sings.\n" if s.get("style") else "")
            + f"Arrangement: {s['arrangement']}.\n"
            f"Angle for this song: {s['angle']}.\nShape: {shape}\n")
    if s["theme"] == "journals":
        text += journals_images(s, rows)
    if earlier:
        text += ("\nSongs already written for this folder. Use a different title, central image and chorus from "
                 "every one of them:\n- " + "\n- ".join(earlier) + "\n")
    if problems:
        text += "\nYour last attempt broke these rules; fix them:\n- " + "\n- ".join(problems) + "\n"
    return text


def ask_claude(text):
    """Claude's reply text, from a headless call that loads no project, user settings, tools or MCP servers."""
    env = {k: v for k, v in os.environ.items() if k != "CLAUDECODE" and not k.startswith("CLAUDE_CODE_")}
    cmd = [shutil.which("claude") or "claude", "-p", "--model", MODEL, "--output-format", "json", "--no-session-persistence",
           "--disable-slash-commands", "--strict-mcp-config", "--tools", "", "--setting-sources", "",
           "--append-system-prompt", RULES]
    done = subprocess.run(cmd, input=text, capture_output=True, text=True, encoding="utf-8", env=env,
                          cwd=os.environ.get("TEMP", DATA), timeout=300)
    try:
        reply = json.loads(done.stdout)
    except json.JSONDecodeError:
        raise RuntimeError(f"claude exited {done.returncode}: {(done.stderr or done.stdout).strip()[:300]}")
    if reply.get("is_error"):
        message = str(reply.get("result", ""))
        if re.search(r"limit|quota|credit", message, re.I):
            raise LimitReached(message[:300])
        raise RuntimeError(message[:300])
    return reply.get("result", "")


def syllables(line):
    n = 0
    for w in re.findall(r"[a-z']+", line.lower()):
        w = w.replace("'", "")
        groups = len(re.findall(r"[aeiouy]+", w))
        if w.endswith("e") and not w.endswith(("le", "ee")) and groups > 1:
            groups -= 1
        n += max(groups, 1)
    return n


def lint(s, lyrics):
    """The rules a song breaks, as render.py checked them for the experiment."""
    problems = []
    caption = s["caption"].lower()
    if "choir" in lyrics.lower():
        problems.append("the word 'choir' is used")
    if "(" in lyrics:
        problems.append("parentheses are used")
    for tag in re.findall(r"^\[([^\]]+)\]", lyrics, flags=re.M):
        if tag.count(" - ") > 1:
            problems.append(f"tag [{tag}] has more than one descriptor")
        for word, need in SOLO_NEEDS.items():
            if word in tag.lower() and need not in caption:
                problems.append(f"[{tag}] names an instrument the arrangement lacks")
    section = ""
    for line in lyrics.splitlines():
        if line.startswith("["):
            section = line
        elif line.strip():
            n = syllables(line)
            if not 3 <= n <= 11 and not section.startswith("[Outro"):
                problems.append(f"{n} syllables, too {'long' if n > 11 else 'short'}: {line}")
            if re.search(r"\b[A-Z]{2,}\b", line):
                problems.append(f"capitals: {line}")
    sections = re.findall(r"^\[(Verse|Chorus|Bridge)", lyrics, flags=re.M)
    if s["folder"] in CUES:
        if sections.count("Verse") != 1 or sections.count("Chorus") != 1:
            problems.append("a short cue takes one verse and one chorus")
    elif sections.count("Verse") != 2 or sections.count("Chorus") not in (2, 3) or "Bridge" not in sections:
        problems.append(f"sections are {sections}; the song needs two verses, two or three choruses and a bridge")
    return problems


def write(s, rows):
    """{"title", "lyrics"} that pass the lint, or None after two tries."""
    problems = None
    for _ in range(2):
        reply = ask_claude(prompt(s, rows, problems))
        match = re.search(r"\{.*\}", reply, re.S)
        try:
            song = json.loads(match.group(0)) if match else None
        except json.JSONDecodeError:
            song = None
        if not song or not song.get("title") or not song.get("lyrics"):
            problems = ["the reply was not the JSON object asked for"]
            continue
        song["lyrics"] = song["lyrics"].strip()
        problems = lint(s, song["lyrics"]) + (image_problems(song, rows) if s["theme"] == "journals" else [])
        if not problems:
            return song
    log(f"{s['folder']} lyrics rejected: {'; '.join(problems)}")
    return None


def file_name(title, folder_path, taken):
    """A file name free in folder_path and not in taken, the names the ledger already uses in this folder for any
    theme, so a theme turned on never collides with another."""
    base = re.sub(r'[<>:"/\\|?*\x00-\x1f]', "", title).strip(" .") or "Untitled"
    name, n = f"{base}.mp3", 2
    while name.lower() in taken or os.path.exists(os.path.join(folder_path, name)):
        name, n = f"{base} {n}.mp3", n + 1
    return name


def render(dit, s, lyrics):
    """The rendered mp3's path in TMP, or None."""
    from acestep.inference import GenerationParams, GenerationConfig, generate_music

    params = GenerationParams(
        task_type="text2music", thinking=False, caption=s["caption"], lyrics=lyrics, instrumental=False,
        vocal_language="en", bpm=s["bpm"], keyscale=s["key"], timesignature=s.get("meter", ""), duration=s["duration"],
        use_cot_caption=False, use_cot_metas=False, use_cot_language=False, reference_audio=s["reference"],
        inference_steps=50, guidance_scale=7.0, shift=3.0, seed=s["seed"])
    config = GenerationConfig(batch_size=1, audio_format="mp3", use_random_seed=False, seeds=[s["seed"]])
    shutil.rmtree(TMP, ignore_errors=True)
    os.makedirs(TMP)
    try:
        result = generate_music(dit, None, params=params, config=config, save_dir=TMP)
    except Exception as e:  # one bad song must not end the night
        log(f"{s['folder']} render FAILED: {e!r}")
        return None
    if not result.success or not result.audios:
        log(f"{s['folder']} render FAILED: {result.status_message}")
        return None
    return result.audios[0]["path"]


def place(dit, s, song, out, rows):
    """Renders a written song, moves it into its folder where its theme is and adds it to the ledger. True on
    success."""
    t0 = time.time()
    path = render(dit, s, song["lyrics"])
    if path is None:
        return False
    target = os.path.join(home(s["theme"], out), s["folder"])
    os.makedirs(target, exist_ok=True)
    name = file_name(song["title"], target, {r["file"].lower() for r in rows if r["folder"] == s["folder"]})
    shutil.move(path, os.path.join(TMP, name))
    os.replace(os.path.join(TMP, name), os.path.join(target, name))
    row = {"theme": s["theme"], "folder": s["folder"], "file": name, "title": song["title"].strip(),
           "chorus": chorus_of(song["lyrics"]), "vocal": s["vocal"], "mood": s["mood"],
           "seed": s["seed"], "lyrics": song["lyrics"], "style": s.get("style", "")}
    append_ledger(row)
    rows.append(row)
    log(f"{s['theme']} {s['folder']}: {name} {s['duration']}s in {time.time() - t0:.0f}s")
    return True


def next_spec(theme, folder, rows, out):
    """The next song's arrangement for a theme's folder, or None when the folder has the theme's quota."""
    have = sum(1 for r in present(rows, out) if r["folder"] == folder and sung.theme_of(r) == theme)
    if have >= catalogue.BRIEFS[folder][0]:
        return None
    pools = voices()
    if theme not in CAPTION_VOICED and not pools[pool_of(folder)]:
        raise RuntimeError(f"no approved {pool_of(folder)} voice in {VOICE_CREDITS}")
    return spec(theme, folder, sum(1 for r in rows if r["folder"] == folder and sung.theme_of(r) == theme), rows, pools)


def is_clip(vocal):
    return vocal.startswith(("female-", "male-"))


def revoice_todo(rows, out, folders, themes, pools):
    """(ledger index, attempt) for each song still in its folder or sung-off folder whose vocal is a clip, in ledger
    order, for the themes and folders given (every folder when none)."""
    kept = {id(r) for r in present(rows, out)}
    seen, todo = {}, []
    for i, r in enumerate(rows):
        key = (sung.theme_of(r), r["folder"])
        attempt = seen[key] = seen.get(key, -1) + 1
        if (id(r) in kept and is_clip(r["vocal"]) and key[0] in themes and r["folder"] in catalogue.BRIEFS
                and (not folders or r["folder"] in folders)):
            todo.append((i, attempt))
    return todo


def caption_voice(r, rows, i, seed):
    """A caption voice for ledger song i, of the gender its vocal names, other than its folder's last three. Drawn
    apart from the song's seed, because the old vocal, and so its gender, came from that seed's draw."""
    female = "female" in r["vocal"]
    voices_ = [v for v in (COMBAT_VOCALS if r["folder"] in catalogue.COMBAT else VOCALS) if ("female" in v) == female]
    used = [x["vocal"] for x in rows[:i] if x["folder"] == r["folder"]][-3:]
    return random.Random(f"revoice-{seed}").choice([v for v in voices_ if v not in used] or voices_)


def revoice_spec(rows, i, attempt, pools):
    """The arrangement to sing ledger song i again in a caption voice of the gender its old vocal named; the ledger's
    seed and mood are kept, the rest is drawn as for a new song."""
    r = rows[i]
    s = spec(sung.theme_of(r), r["folder"], attempt, rows[:i], pools, mood=r["mood"] or None)
    voice = caption_voice(r, rows, i, s["seed"])
    s.update(vocal=voice, singer=voice, caption=s["caption"].replace(f", {s['singer']}, ", f", {voice}, ", 1))
    if r["seed"]:
        s["seed"] = int(r["seed"])
    return s


BEFORE = os.path.join(DATA, "before-rerender")


def keep_old(r, target):
    """Copies a song's file to BEFORE\\<theme>\\<folder>\\ before it is sung again, unless a copy is already there."""
    backup = os.path.join(BEFORE, sung.theme_of(r), r["folder"], r["file"])
    if not os.path.exists(backup):
        os.makedirs(os.path.dirname(backup), exist_ok=True)
        shutil.copy2(target, backup)


def revoice(rows, out, folders, themes, count, deadline):
    """Sings each clip-voiced song in the ledger again in a caption voice with its own lyrics, over its own file, and
    records the voice in the ledger's vocal column. A song --carol will sing again is left to it. A file that cannot be
    replaced, as when it is playing, is kept and tried again next run."""
    pools = voices()
    carols = {i for i, _ in carol_todo(rows, out, folders)}
    todo = [(i, a) for i, a in revoice_todo(rows, out, folders, themes, pools) if i not in carols]
    if count:
        todo = todo[:count]
    log(f"revoice: {len(todo)} songs to sing again" + (f", until {deadline:%Y-%m-%d %H:%M}" if deadline else ""))
    if not todo or generate.should_stop(deadline) or not generate.wait_for_game(deadline):
        return
    dit = generate.load_models()
    if dit is None:
        return
    done = 0
    for i, attempt in todo:
        if generate.should_stop(deadline) or not generate.wait_for_game(deadline):
            break
        r, t0 = rows[i], time.time()
        s = revoice_spec(rows, i, attempt, pools)
        path = render(dit, s, r["lyrics"].replace("\\n", "\n"))
        if path is None:
            continue
        target = next((os.path.join(root, r["folder"], r["file"]) for root in roots(sung.theme_of(r), out)
                       if os.path.exists(os.path.join(root, r["folder"], r["file"]))), None)
        try:
            if target is None:
                raise FileNotFoundError(r["file"])
            keep_old(r, target)
            os.replace(path, target)
        except OSError as e:
            log(f"{r['folder']}: {r['file']} not replaced: {e}")
            continue
        r["vocal"] = s["vocal"]
        write_ledger(rows)
        done += 1
        log(f"{sung.theme_of(r)} {r['folder']}: {r['file']} sung again by {s['vocal']} in {time.time() - t0:.0f}s")
    log(f"revoice finished: {done} songs this run")


SECTIONS = re.compile(r"(Intro|Verse \d|Chorus|Bridge|Outro|Instrumental)$")


def carol_todo(rows, out, folders):
    """(ledger index, attempt) for every second Christmas song of each folder, in ledger order, that is still present
    and not yet a carol."""
    kept = {id(r) for r in present(rows, out)}
    seen, todo = {}, []
    for i, r in enumerate(rows):
        if sung.theme_of(r) != "christmas":
            continue
        attempt = seen[r["folder"]] = seen.get(r["folder"], -1) + 1
        if (attempt % 2 == 1 and id(r) in kept and r.get("style") != "carol" and r["folder"] in catalogue.BRIEFS
                and (not folders or r["folder"] in folders)):
            todo.append((i, attempt))
    return todo


def carol_spec(rows, i, attempt, pools):
    """The arrangement to sing ledger song i again as a traditional carol: its seed and duration are kept, a clip
    vocal becomes a caption voice of the same gender, and the folder's style, instruments, key and mood are replaced
    with a carol's."""
    r = rows[i]
    s = spec("christmas", r["folder"], attempt, rows[:i], pools)
    combat = r["folder"] in catalogue.COMBAT
    voice = caption_voice(r, rows, i, s["seed"]) if is_clip(r["vocal"]) else r["vocal"] or s["vocal"]
    s.update(vocal=voice, singer=voice, reference=None)
    if r["seed"]:
        s["seed"] = int(r["seed"])
    rng = random.Random(f"carol-{s['seed']}")
    lead, second, accompaniment = rng.choice(CAROL_COMBAT_VOICINGS if combat else CAROL_VOICINGS)
    mood = rng.choice(CAROL_COMBAT_MOODS if combat else CAROL_MOODS)
    kind = "minor-key Christmas carol, hymn-like melody" if combat else "traditional Christmas carol, hymn-like melody"
    s.update(mood=mood, arrangement=f"{lead}, {second}, {accompaniment}",
             key=rng.choice(catalogue.MINOR if combat else CAROL_KEYS), meter=rng.choice(CAROL_METERS),
             bpm=rng.randint(70, 96) if combat else rng.randint(76, 112),
             caption=f"{kind}, {s['singer']}, {lead}, {second}, {accompaniment}, {mood}, acoustic instruments, "
                     f"warm church reverb, natural recording")
    return s


def carol_lyrics(lyrics):
    """The lyrics with each section tag's descriptor dropped and any other break tag made [Instrumental], so no tag
    names an instrument the carol lacks."""
    def tag(m):
        name = m.group(1).split(" - ")[0].strip()
        return f"[{name}]" if SECTIONS.match(name) else "[Instrumental]"
    return re.sub(r"^\[([^\]]+)\]", tag, lyrics, flags=re.M)


def carol(rows, out, folders, count, deadline, sample=None):
    """Sings every second Christmas song again as a traditional carol with its own lyrics, over its own file, after
    copying the old file to BEFORE, and marks it carol in the ledger. With sample, a directory, the new and old
    versions go there instead and nothing in the music folders or the ledger changes."""
    pools = voices()
    todo = carol_todo(rows, out, folders)
    if count:
        todo = todo[:count]
    log(f"carol: {len(todo)} Christmas songs to sing again as carols" + (f" into {sample}" if sample else "")
        + (f", until {deadline:%Y-%m-%d %H:%M}" if deadline else ""))
    if not todo or generate.should_stop(deadline) or not generate.wait_for_game(deadline):
        return
    dit = generate.load_models()
    if dit is None:
        return
    done = 0
    for i, attempt in todo:
        if generate.should_stop(deadline) or not generate.wait_for_game(deadline):
            break
        r, t0 = rows[i], time.time()
        s = carol_spec(rows, i, attempt, pools)
        target = next((os.path.join(root, r["folder"], r["file"]) for root in roots("christmas", out)
                       if os.path.exists(os.path.join(root, r["folder"], r["file"]))), None)
        if target is None:
            continue
        path = render(dit, s, carol_lyrics(r["lyrics"].replace("\\n", "\n")))
        if path is None:
            continue
        if sample:
            stem = f"{r['folder']} - {os.path.splitext(r['file'])[0]}"
            os.makedirs(sample, exist_ok=True)
            shutil.copy2(target, os.path.join(sample, f"{stem} (old).mp3"))
            shutil.move(path, os.path.join(sample, f"{stem} (carol).mp3"))
            with open(os.path.join(sample, "captions.txt"), "a", encoding="utf-8") as f:
                meter = {"3": "3/4", "4": "4/4", "6": "6/8"}[s["meter"]]
                f.write(f"{stem}\n  {s['caption']}, {s['key']}, {meter}, {s['bpm']} bpm\n\n")
        else:
            try:
                keep_old(r, target)
                os.replace(path, target)
            except OSError as e:
                log(f"{r['folder']}: {r['file']} not replaced: {e}")
                continue
            r["style"], r["vocal"] = "carol", s["vocal"]
            write_ledger(rows)
        done += 1
        log(f"christmas {r['folder']}: {r['file']} sung again as a carol in {time.time() - t0:.0f}s")
    log(f"carol finished: {done} songs this run")


def theme_arg(value):
    """The themes a --theme value names, in sung.THEMES order."""
    if value == "all":
        return sung.THEMES
    if value not in sung.THEMES:
        raise argparse.ArgumentTypeError(f"not a theme: {value}; themes are {', '.join(sung.THEMES)} or all")
    return (value,)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--until")
    ap.add_argument("--count", type=int, default=0)
    ap.add_argument("--folders", default="")
    ap.add_argument("--theme", type=theme_arg, default=sung.THEMES)
    ap.add_argument("--out", default=OWN, help="the music folders to fill; the installed app's by default")
    ap.add_argument("--after-library", action="store_true",
                    help="run.cmd's call: keep a STOP the library generator's run left, rather than clearing it")
    ap.add_argument("--revoice", action="store_true",
                    help="sing the ledger's clip-voiced songs again in caption voices, with their own lyrics, in place")
    ap.add_argument("--carol", action="store_true",
                    help="sing every second Christmas song again as a traditional carol, with its own lyrics, in place")
    ap.add_argument("--sample", help="with --carol, put new and old versions in this folder and change nothing else")
    args, _ = ap.parse_known_args()
    if args.carol and not is_own(args.out):
        ap.error("--carol replaces the songs in the installed app's folders and takes no --out")
    if args.revoice and not is_own(args.out):
        ap.error("--revoice replaces the songs in the installed app's folders and takes no --out")
    if not is_own(args.out):
        global LEDGER
        LEDGER = os.path.join(args.out, "with-lyrics.tsv")

    if not generate.take_lock():
        print("The library generator or another song run holds the lock.")
        return
    try:
        if not args.after_library and os.path.exists(generate.STOP):
            os.remove(generate.STOP)
        deadline = generate.deadline_of(args.until)
        import_experiment(args.out)
        rows = read_ledger()
        log_voice_gaps()
        if args.carol:
            carol(rows, args.out, set(filter(None, args.folders.split(","))), args.count, deadline, args.sample)
            return
        if args.revoice:
            revoice(rows, args.out, set(filter(None, args.folders.split(","))), args.theme, args.count, deadline)
            return
        todo = plan(rows, args.out, set(filter(None, args.folders.split(","))), args.count, args.theme)
        log(f"start: {len(todo)} songs to make ({', '.join(args.theme)})"
            + (f", until {deadline:%Y-%m-%d %H:%M}" if deadline else ""))
        if not todo or generate.should_stop(deadline) or not generate.wait_for_game(deadline):
            return
        voice_pools = voices()

        dit = generate.load_models()
        if dit is None:
            return

        done = 0
        with ThreadPoolExecutor(max_workers=1) as pool:
            specs = []
            for t, f, a in todo:  # each spec sees the voices given earlier in this run
                specs.append(spec(t, f, a, rows + [{"folder": s["folder"], "vocal": s["vocal"]} for s in specs],
                                  voice_pools))
            pending = pool.submit(write, specs[0], rows)
            for i, s in enumerate(specs):
                try:
                    song = pending.result()
                except LimitReached as e:
                    log(f"Claude usage limit reached; stopping: {e}")
                    break
                except Exception as e:
                    log(f"{s['folder']} lyrics FAILED: {e}")
                    song = None
                if i + 1 < len(specs):
                    pending = pool.submit(write, specs[i + 1], rows)
                if song is None:
                    continue
                if generate.should_stop(deadline) or not generate.wait_for_game(deadline):
                    break
                done += place(dit, s, song, args.out, rows)
            pending.cancel()
        log(f"finished: {done} songs this run")
    finally:
        shutil.rmtree(TMP, ignore_errors=True)
        if os.path.exists(generate.LOCK):
            os.remove(generate.LOCK)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        log("crashed:\n" + traceback.format_exc().rstrip())
        raise
