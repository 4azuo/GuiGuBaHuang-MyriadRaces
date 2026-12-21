// Assets of the marketing video (none of them in git), as the video of Dao of Creation 1.0
// (GuiGuBaHuang-DaoOfCreation/marketing/video-1.0.0):
// - the pictures of 3849553033/ModProject/SteamImg/promo-<version> -> public/steam (served by Remotion);
// - the video clips of the promotion run, if any (logs/promo-clips/promo-<version>/*.mp4, collect-promo.ps1) -> public/clips;
// - the pictures of the Fouru website (fpage.site, scripts/capture-web.mjs) -> public/web, taken once;
// - the ink-wash theme: the paintings of the game (src/timeline.ts) -> public/ink/bg, the textures (scripts/make-ink.py);
// - the fonts (Google Fonts, OFL: LXGW WenKai TC brush characters, traditional; Cinzel titles) -> public/fonts, downloaded once;
// - src/assets.generated.json: the captions of the "promo" entries of 3849553033/tests/scenarios.json and which pictures
//   and clips are there (a shot whose clip is missing shows its picture instead, src/timeline.ts).
// The music (public/<music file>) is played from its start to its first silence (src/timeline.ts).
import fs from "node:fs";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { PAGES, captureWeb } from "./capture-web.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "..");
const repo = path.resolve(root, "..", "..");
const VERSION = "1.0.0";
const SCENARIOS = ["TT-01", "TR-01", "TR-02"];
const steamImg = path.join(repo, "3849553033", "ModProject", "SteamImg", `promo-${VERSION}`);
const clipsDir = path.join(repo, "logs", "promo-clips", `promo-${VERSION}`);
const scenariosFile = path.join(repo, "3849553033", "tests", "scenarios.json");
const pub = path.join(root, "public");

const copyAll = (from, to, test) => {
  fs.rmSync(to, { recursive: true, force: true });
  fs.mkdirSync(to, { recursive: true });
  if (!fs.existsSync(from)) return [];
  const files = fs.readdirSync(from).filter(test);
  for (const f of files) fs.copyFileSync(path.join(from, f), path.join(to, f));
  return files;
};
const pictures = copyAll(steamImg, path.join(pub, "steam"), (f) => /\.(png|jpe?g)$/i.test(f));
const clips = copyAll(clipsDir, path.join(pub, "clips"), (f) => /\.mp4$/i.test(f));
if (pictures.length === 0) throw new Error(`No picture in ${steamImg} (GuiGuBaHuang-ModLib/scripts/game/run-promo.ps1 -Version ${VERSION})`);

// captions by promo name: "bloodline" (picture) and "clip-bloodline" (clip)
const scenarios = JSON.parse(fs.readFileSync(scenariosFile, "utf8").replace(/^\uFEFF/, "")).scenarios ?? [];
const captions = {};
const files = {};
for (const s of scenarios.filter((x) => SCENARIOS.includes(x.id))) {
  for (const p of s.promo ?? []) {
    const file = `promo_${s.id}_${p.name}.${p.clip ? "mp4" : "jpg"}`;
    if (!(p.clip ? clips : pictures).includes(file)) continue;
    captions[p.name] = p.caption ?? "";
    files[p.name] = `${p.clip ? "clips" : "steam"}/${file}`;
  }
}
// the pictures of the website (scripts/capture-web.mjs: taken once, `npm run capture-web` again)
const missing = Object.keys(PAGES).filter((n) => !fs.existsSync(path.join(pub, "web", `${n}.png`)));
if (missing.length > 0) {
  try { await captureWeb(missing); } catch (e) { console.warn(`website pictures: ${e.message}`); }
}
for (const n of Object.keys(PAGES)) if (fs.existsSync(path.join(pub, "web", `${n}.png`))) files[n] = `web/${n}.png`;

// length of each clip (seconds): a shot longer than what is left of its clip plays it slower (src/Video.tsx)
const ffprobe = path.join(root, "node_modules", "@remotion", "compositor-win32-x64-msvc", "ffprobe.exe");
const lengths = {};
for (const f of clips) {
  try {
    const out = execFileSync(ffprobe, ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path.join(pub, "clips", f)], { encoding: "utf8" });
    lengths[`clips/${f}`] = parseFloat(out);
  } catch (e) { console.warn(`ffprobe ${f}: ${e.message}`); }
}
fs.writeFileSync(path.join(root, "src", "assets.generated.json"), JSON.stringify({ version: VERSION, files, captions, lengths }, null, 2) + "\n");
console.log(`assets: ${pictures.length} picture(s), ${clips.length} clip(s)${clips.length === 0 ? " (the pictures only)" : ""}`);

// the ink-wash theme (as Taoist's 6.6.7 video): the paintings of the game named in src/timeline.ts (drama backgrounds
// extracted to ModLib's docs) -> public/ink/bg; the textures and the transitions made once by scripts/make-ink.py
// (delete public/ink to make them again)
const timeline = fs.readFileSync(path.join(root, "src", "timeline.ts"), "utf8");
const paintings = new Set([...timeline.matchAll(/(?:backdrop|intro|ring|outro): "([\w-]+)"/g)].map((m) => m[1]));
const bgSource = path.join(repo, "GuiGuBaHuang-ModLib", "docs", "GameAssets", "DramaBackgrounds");
const bgDir = path.join(pub, "ink", "bg");
fs.mkdirSync(bgDir, { recursive: true });
for (const name of paintings) {
  const src = path.join(bgSource, `${name}.webp`);
  if (!fs.existsSync(src)) throw new Error(`Ink painting not found: ${src}`);
  fs.copyFileSync(src, path.join(bgDir, `${name}.webp`));
}
if (!fs.existsSync(path.join(pub, "ink", "t-smoke-47.png")))
  process.stdout.write(execFileSync("python", [path.join(here, "make-ink.py"), path.join(pub, "ink")], { encoding: "utf8" }));

const fonts = {
  "LXGWWenKaiTC-Bold.ttf": "https://raw.githubusercontent.com/google/fonts/main/ofl/lxgwwenkaitc/LXGWWenKaiTC-Bold.ttf",
  "Cinzel.ttf": "https://raw.githubusercontent.com/google/fonts/main/ofl/cinzel/Cinzel%5Bwght%5D.ttf",
};
fs.mkdirSync(path.join(pub, "fonts"), { recursive: true });
for (const [name, url] of Object.entries(fonts)) {
  const file = path.join(pub, "fonts", name);
  if (fs.existsSync(file)) continue;
  const res = await fetch(url);
  if (!res.ok) throw new Error(`Font ${name}: HTTP ${res.status} (${url})`);
  fs.writeFileSync(file, Buffer.from(await res.arrayBuffer()));
  console.log(`font: ${name}`);
}
