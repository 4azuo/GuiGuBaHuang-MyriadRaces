import assets from "./assets.generated.json";

/**
 * The video, beat by beat, on "Fantasy Adventure Quest" by Alex Morgan (public/alex-morgan-fantasy-adventure-quest-537478.mp3,
 * 3:29): 127.1 BPM, beat 0 at 1.98 s (onset analysis: the first low hit; the phrases start every 8 beats from there).
 * It is played up to its first silence (beat 232, 1:51), where the video ends:
 *   0-16    the first hit, then soft                 -> the game's name written in ink, the first line, three features
 *   16-36   strings, a big hit at 32                 -> the six races around an ensō, the title stamped on the hit
 *   36-72   the build, the theme                     -> chapter I: the six races (the choice, the six scrolls, the destinies)
 *   72-120  the theme, its strongest bars            -> chapter II: rivalry (the sects, the duels, the wars)
 *   120-148 the breakdown                            -> chapter III: the bloodlines
 *   148-176 the climax                               -> chapter IV: the three mods woven together, a cut on each beat
 *   176-204 quiet, a few stabs                       -> chapter V: the website (the game's window, the pages of fpage.site)
 *   204-233 the drums again (206), then a silence    -> the title again, the end card
 * The theme is the dusk of the Workshop pictures of Myriad Races (marketing/preview: dusk purple, bronze, the colors of
 * the races), drawn with the brush and the seals of the immortals (the ink of Taoist's 6.6.7 video, at night): each
 * picture of the game whole in a bronze frame, then closer on the part to look at; a few of them circled (RINGS).
 */
export const FPS = 30;
export const BPM = 127.1;
export const FIRST_BEAT = 1.978;
export const MUSIC = "alex-morgan-fantasy-adventure-quest-537478.mp3";
export const CREDIT = "Music: \"Fantasy Adventure Quest\" by Alex Morgan (Pixabay)";
/** The silence of the song: the video ends there. */
export const END_BEAT = 233;
/** The music fades out from this beat to END_BEAT (its last hit at 231, the silence from 232). */
export const FADE_BEAT = 231.5;
/** The big hits of the song: a stroke of sword light across the screen on each. */
export const ACCENTS = [32, 56, 88, 148, 206];

const BEAT_SEC = 60 / BPM;
/** Frame of a beat of the song (beat 0 = FIRST_BEAT seconds). */
export const frameOf = (beat: number) => Math.round((FIRST_BEAT + beat * BEAT_SEC) * FPS);
/** Frames of n beats starting at a beat. */
export const framesOf = (at: number, beats: number) => frameOf(at + beats) - frameOf(at);
export const BEAT = BEAT_SEC * FPS;
export const DURATION = frameOf(END_BEAT);

/**
 * How a scene comes in over the previous one: "ink" (drops of ink spreading), "brush" (great strokes of the brush),
 * "mist" (clouds rolling over), "smoke" (the old scene blown away as ink smoke), "sword" (a blade of light cuts the old
 * scene in two), "cut" (at once: the quick cuts).
 */
export type Kind = "ink" | "brush" | "mist" | "smoke" | "sword" | "cut";

/** A part of a picture, in % of it: left, top, right, bottom. */
export type Rect = [number, number, number, number];

/**
 * A scene: a picture of the promotion or of the website (its name), or a scene drawn here: "intro", "ring" (the six
 * races around the ensō; `relations`: the threads between them), "six" (the six hanging scrolls), "allies" (the three
 * mods), "card" (the chapter starting there), "finale" (the title again), "outro" (the end card).
 */
export type Shot = {
  at: number; beats: number; name: string; kind?: Kind; caption?: string | false;
  /** The part of the picture to look at (default RINGS, FOCUS); false: the whole picture only. `ring`: circle it. */
  mark?: Rect | false;
  ring?: boolean;
  relations?: boolean;
};

/**
 * The part to look at in a picture (% of it): the camera goes closer on it, the rest of the picture a little darker.
 * The pictures of the game are 1600 x 900 screens, their windows drawn small.
 */
export const FOCUS: Record<string, Rect> = {
  "race-choice": [21, 44, 79, 89],
  "race-chosen": [21, 43, 79, 58],
  "sect-mediate": [21, 43, 79, 76],
  "sect-rivals": [21, 43, 79, 92],
  inheritance: [17, 42, 80, 68],
  bloodline: [17, 15, 46, 40],
  essence: [49, 30, 70, 63],
  "sm-options": [14, 22, 70, 74],
  website: [33, 33, 66, 72],
  "web-character-journal": [4, 16, 52, 41],
};
/** The few things too small to find at once: circled (around them, never over them), then closer. */
export const RINGS: Record<string, Rect> = {
  "player-race": [84.5, 41, 90.5, 45],
  "npc-dragon": [83.5, 32.5, 89.5, 36.5],
  "npc-devil": [83.5, 32.5, 89.5, 36.5],
  sect: [2.5, 12.6, 28.5, 15.2],
  "sect-closed": [29.6, 12.6, 36.6, 15.2],
};

/** Captions of the pictures of the website (the pictures of the game have theirs in scenarios.json). */
const WEB: Record<string, string> = {
  website: "One button in the game syncs your character to fpage.site",
  "web-overview": "fpage.site: the home of Myriad Races",
  "web-wiki": "A full wiki of the mod, in English, Vietnamese and Chinese",
  "web-wiki-dragon": "Every race explained, number by number",
  "web-wiki-bloodline": "Bloodlines, fortunes, relations: all written down",
  "web-characters": "The characters of every player, race by race",
  "web-character": "Your character's own page, checked from its birth",
  "web-character-state": "Its stats, aptitudes and destinies, as the game shows them",
  "web-character-journal": "A journal written as your character grows",
};

export const SHOTS: Shot[] = [
  // ---- the opening: the game's name in ink, the first line, three features
  { at: 0, beats: 10, name: "intro" },
  { at: 10, beats: 2, name: "race-dragon", kind: "ink", caption: false, mark: false },
  { at: 12, beats: 2, name: "sect-mediate", kind: "cut", caption: false, mark: false },
  { at: 14, beats: 2, name: "ambush", kind: "cut", caption: false, mark: false },
  // ---- the six races around the ensō, the title stamped on the hit of beat 32
  { at: 16, beats: 20, name: "ring", kind: "mist" },

  // ---- I. the six races
  { at: 36, beats: 4, name: "card", kind: "brush" },
  { at: 40, beats: 4, name: "race-choice", kind: "smoke" },
  { at: 44, beats: 12, name: "six", kind: "mist" },
  { at: 56, beats: 4, name: "race-chosen", kind: "sword" },
  { at: 60, beats: 4, name: "player-race", kind: "ink", caption: "Your race is a destiny of your character" },
  { at: 64, beats: 4, name: "npc-dragon", kind: "brush" },
  { at: 68, beats: 4, name: "npc-devil", kind: "smoke" },

  // ---- II. rivalry
  { at: 72, beats: 4, name: "card", kind: "ink" },
  { at: 76, beats: 4, name: "sect", kind: "mist" },
  { at: 80, beats: 4, name: "sect-mediate", kind: "brush" },
  { at: 84, beats: 4, name: "sect-rivals", kind: "smoke" },
  { at: 88, beats: 4, name: "sect-closed", kind: "sword", caption: "As its master, close the sect: only your own race may join" },
  { at: 92, beats: 4, name: "duel-challenged", kind: "ink" },
  { at: 96, beats: 4, name: "duel-spare", kind: "brush" },
  { at: 100, beats: 4, name: "ambush", kind: "smoke" },
  { at: 104, beats: 16, name: "ring", relations: true, kind: "mist",
    caption: "Every year the races weigh each other: alliances, feuds, wars" },

  // ---- III. bloodlines
  { at: 120, beats: 4, name: "card", kind: "brush" },
  { at: 124, beats: 4, name: "bloodline", kind: "ink" },
  { at: 128, beats: 4, name: "bloodline", kind: "cut", mark: [46.5, 23.5, 81.5, 38], ring: true,
    caption: "Devour the blood of other races: their strengths, and the impurity" },
  { at: 132, beats: 4, name: "essence", kind: "smoke" },
  { at: 136, beats: 6, name: "inheritance", kind: "mist" },
  { at: 142, beats: 6, name: "bloodline", kind: "brush", mark: [18, 29.5, 45.5, 39.5], ring: true,
    caption: "Each level of the bloodline opens a trait of your race" },

  // ---- IV. the three mods woven together, the achievements, a cut on each beat
  { at: 148, beats: 4, name: "card", kind: "sword" },
  { at: 152, beats: 12, name: "allies", kind: "ink" },
  { at: 164, beats: 4, name: "achievements", kind: "smoke", caption: "26 achievements of the races" },
  ...(["sm-options", "race-devil", "sect-closed", "ambush", "race-demon", "essence", "npc-devil", "sect-mediate"] as const).map(
    (name, i): Shot => ({ at: 168 + i, beats: 1, name, kind: i === 0 ? "ink" : "cut", caption: false, mark: false })),

  // ---- V. the website
  { at: 176, beats: 3, name: "card", kind: "mist" },
  { at: 179, beats: 3, name: "website", kind: "ink" },
  { at: 182, beats: 3, name: "web-overview", kind: "brush" },
  { at: 185, beats: 3, name: "web-wiki", kind: "smoke" },
  { at: 188, beats: 3, name: "web-wiki-dragon", kind: "cut" },
  { at: 191, beats: 3, name: "web-characters", kind: "ink" },
  { at: 194, beats: 3, name: "web-character", kind: "brush" },
  { at: 197, beats: 3, name: "web-character-state", kind: "cut" },
  { at: 200, beats: 4, name: "web-character-journal", kind: "smoke" },

  // ---- the title on the drums (206), the end card to the silence
  { at: 204, beats: 8, name: "finale", kind: "ink" },
  { at: 212, beats: END_BEAT - 212, name: "outro", kind: "mist" },
];

/** A chapter: from its card to the next one. `backdrop`: its painting of the game (DramaBackgrounds of ModLib's docs). */
export type Chapter = { at: number; glyph: string; number: string; title: string; subtitle: string; backdrop: string };

export const CHAPTERS: Chapter[] = [
  { at: 36, glyph: "族", number: "第一章", title: "Six Races", subtitle: "Choose your blood once: it never changes", backdrop: "huyaohuanshu35" },
  { at: 72, glyph: "爭", number: "第二章", title: "Rivalry", subtitle: "Sects, duels and wars between the races", backdrop: "dazhanshenshou1" },
  { at: 120, glyph: "血", number: "第三章", title: "Bloodlines", subtitle: "Awaken the blood of your race", backdrop: "tiaoxiyunhua1" },
  { at: 148, glyph: "盟", number: "第四章", title: "Allied Mods", subtitle: "Woven into Taoist and Dao of Creation", backdrop: "yaolingsanqu1" },
  { at: 176, glyph: "網", number: "第五章", title: "The Website", subtitle: "Your character online, on fpage.site", backdrop: "Jinhua-Xuenv-xuezhihua28" },
];
/** The paintings of the scenes that are not of a chapter. */
export const PAINTINGS = { intro: "Jinhua-Shuxian-shuzhihua51", ring: "huyaohuanshu35", outro: "xuedibishuqiyu" };
/** Every painting the video shows (copied by scripts/prepare-assets.mjs). */
export const ALL_PAINTINGS = [...Object.values(PAINTINGS), ...CHAPTERS.map((c) => c.backdrop)];
/** The chapter of a beat (null before the first). */
export const chapterAt = (at: number) => [...CHAPTERS].reverse().find((c) => c.at <= at) ?? null;

/** The six races: name, glyph, what they are, their strengths and weaknesses (race_localText.json of the mod). */
export const RACES = [
  { id: "human", name: "Human", glyph: "人", lore: "Quick of mind: any art, any Dao", taoist: "cooldowns −5%",
    plus: ["Insight +15", "EXP +10%", "Luck +10"], minus: ["Max HP −5%", "ATK −5%"] },
  { id: "demon", name: "Demon Beast", glyph: "妖", lore: "A body of iron, a longer life", taoist: "block up, evasion down",
    plus: ["Max HP +20%", "DEF +15%", "HP recovery +20%"], minus: ["Insight −15", "Max MP −10%"] },
  { id: "devil", name: "Devil", glyph: "魔", lore: "Power bought with their own blood", taoist: "life steal, super crit",
    plus: ["ATK +15%", "Crit +15%", "Crit DMG +20"], minus: ["DEF −15%", "hated faster"] },
  { id: "spirit", name: "Spirit", glyph: "靈", lore: "Masters of spells, thin as mist", taoist: "a mana shield",
    plus: ["Max MP +25%", "spell bases +10%", "MP recovery +20%"], minus: ["Max HP −15%", "DEF −10%"] },
  { id: "dragon", name: "Dragon", glyph: "龍", lore: "Strong in everything, slow to rise", taoist: "scales nullify first hits",
    plus: ["ATK, DEF, HP +10%", "RES +15%", "lifespan +30%"], minus: ["EXP −30%", "Insight −10"] },
  { id: "ghost", name: "Ghost", glyph: "鬼", lore: "Unseen and swift, a fading life", taoist: "evasion, super crit",
    plus: ["Speed +25%", "Poison, Bleed RES 50%"], minus: ["Max HP −10%", "lifespan −15%"] },
];

const files = assets.files as Record<string, string>;
const captions = assets.captions as Record<string, string>;

/** The file of a picture (public/...), or null. */
export const fileOf = (name: string): string | null => files[name] ?? null;
/** The part of the picture of a shot to look at (circled or not), or null. */
export const markOf = (s: Shot): { rect: Rect; ring: boolean } | null => {
  if (s.mark === false) return null;
  if (s.mark) return { rect: s.mark, ring: !!s.ring };
  if (RINGS[s.name]) return { rect: RINGS[s.name], ring: true };
  return FOCUS[s.name] ? { rect: FOCUS[s.name], ring: false } : null;
};
/** Caption of a shot: given, else the website's, else the one of scenarios.json. */
export const captionOf = (s: Shot) => (s.caption === false ? "" : s.caption ?? WEB[s.name] ?? captions[s.name] ?? "");
