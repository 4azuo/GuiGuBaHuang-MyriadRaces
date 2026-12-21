// Pictures of the Fouru website (fpage.site) for the video: the pages of Myriad Races, taken by Edge headless driven over
// the DevTools protocol (the "About Verified" note closed first) -> public/web/<name>.png (not in git, as the pictures of
// the game). Run by prepare-assets.mjs when a picture is missing; `npm run capture-web` takes them again.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawn } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const out = path.join(root, "public", "web");
const SITE = "https://fpage.site";
/** name -> page of the site (the names are the shots of src/timeline.ts): its path, a tab of the page clicked
 *  (data-tab), how far it is scrolled down (pixels of the 1280 x 720 window). */
export const PAGES = {
  "web-overview": { url: "/tol/myriad-races" },
  "web-wiki": { url: "/tol/myriad-races/wiki?p=choosing-a-race" },
  "web-wiki-dragon": { url: "/tol/myriad-races/wiki?p=dragon" },
  "web-wiki-bloodline": { url: "/tol/myriad-races/wiki?p=bloodlines-and-race-fortune" },
  "web-characters": { url: "/tol/characters" },
  "web-character": { url: "/tol/characters/view?id=2" },
  "web-character-state": { url: "/tol/characters/view?id=2", scroll: 560 },
  "web-character-journal": { url: "/tol/characters/view?id=2", tab: "journal", scroll: 420 },
};

const edgePath = () =>
  [path.join(process.env["ProgramFiles(x86)"] ?? "", "Microsoft", "Edge", "Application", "msedge.exe"),
   path.join(process.env.ProgramFiles ?? "", "Microsoft", "Edge", "Application", "msedge.exe")].find((p) => fs.existsSync(p));

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

/** Takes the pictures of `names` (all by default). */
export async function captureWeb(names = Object.keys(PAGES)) {
  const edge = edgePath();
  if (!edge) throw new Error("Edge not found: no picture of the website");
  fs.mkdirSync(out, { recursive: true });
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), "mr-video-edge-"));
  const port = 9300 + Math.floor(Math.random() * 500);
  const proc = spawn(edge, ["--headless=new", "--disable-gpu", "--hide-scrollbars", `--remote-debugging-port=${port}`,
    `--user-data-dir=${profile}`, "--window-size=1920,1080", "--force-device-scale-factor=1", "about:blank"], { stdio: "ignore" });
  try {
    let target;
    for (let i = 0; i < 50 && !target; i++) {
      await sleep(200);
      try { target = (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find((t) => t.type === "page"); } catch { /* not up yet */ }
    }
    if (!target) throw new Error("Edge headless did not answer");
    const ws = new WebSocket(target.webSocketDebuggerUrl);
    await new Promise((r, j) => { ws.onopen = r; ws.onerror = j; });
    let id = 0;
    const waiting = new Map();
    ws.onmessage = (m) => { const d = JSON.parse(m.data); if (d.id && waiting.has(d.id)) { waiting.get(d.id)(d); waiting.delete(d.id); } };
    const send = (method, params = {}) => new Promise((r) => { const n = ++id; waiting.set(n, r); ws.send(JSON.stringify({ id: n, method, params })); });
    await send("Page.enable");
    // a 1280 x 720 window drawn at 1.5: the pictures are 1920 x 1080, the words of the site large enough for the video
    await send("Emulation.setDeviceMetricsOverride", { width: 1280, height: 720, deviceScaleFactor: 1.5, mobile: false });
    for (const name of names) {
      const page = PAGES[name];
      await send("Page.navigate", { url: SITE + page.url });
      await sleep(5000);
      // the note about Verified (its "Got it"): closed, as a visitor would
      await send("Runtime.evaluate", { expression:
        "[...document.querySelectorAll('button')].filter(b => /got it/i.test(b.textContent)).forEach(b => b.click())" });
      await sleep(800);
      if (page.tab) {
        await send("Runtime.evaluate", { expression: `document.querySelector('[data-tab="${page.tab}"]')?.click()` });
        await sleep(1500);
      }
      if (page.scroll) {
        await send("Runtime.evaluate", { expression: `window.scrollTo(0, ${page.scroll})` });
        await sleep(1200);
      }
      const shot = await send("Page.captureScreenshot", { format: "png" });
      if (!shot.result?.data) { console.warn(`web ${name}: no picture`); continue; }
      fs.writeFileSync(path.join(out, `${name}.png`), Buffer.from(shot.result.data, "base64"));
      console.log(`web: ${name} <- ${SITE}${page.url}`);
    }
    ws.close();
  } finally {
    proc.kill();
    await sleep(500);
    try { fs.rmSync(profile, { recursive: true, force: true }); } catch { /* Edge still closing */ }
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await captureWeb(process.argv.length > 2 ? process.argv.slice(2) : undefined);
