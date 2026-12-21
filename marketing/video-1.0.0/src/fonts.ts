import { continueRender, delayRender, staticFile } from "remotion";

/** Brush characters (LXGW WenKai TC: the traditional characters of the races, 萬 龍 靈) and the titles (Cinzel), both
 *  from Google Fonts (OFL), downloaded to public/fonts by scripts/prepare-assets.mjs. */
export const BRUSH = "'LXGW WenKai TC', 'KaiTi', 'STKaiti', 'SimSun', serif";
export const DISPLAY = "'Cinzel', Georgia, serif";
export const SERIF = "Georgia, 'Times New Roman', serif";
export const SANS = "'Segoe UI', 'Helvetica Neue', Arial, sans-serif";

const handle = delayRender("Loading the fonts");
Promise.all([
  new FontFace("LXGW WenKai TC", `url(${staticFile("fonts/LXGWWenKaiTC-Bold.ttf")})`).load(),
  new FontFace("Cinzel", `url(${staticFile("fonts/Cinzel.ttf")})`, { weight: "400 900" }).load(),
])
  .then((faces) => faces.forEach((f) => document.fonts.add(f)))
  .catch((e) => console.error("Fonts not loaded (run npm run prepare-assets)", e))
  .finally(() => continueRender(handle));
