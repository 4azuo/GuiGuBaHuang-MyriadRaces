import { AbsoluteFill, Img, staticFile } from "remotion";
import { BRUSH } from "./fonts";

/**
 * The ink-wash (水墨) theme of the video (from Taoist's 6.6.7 video, marketing/video-6.6.7 of its repository): rice paper, the game's own ink paintings brushed onto it, mist drifting
 * over the mountains, cranes, motes of spirit light, brush strokes and splashes of ink, vermilion seals. The textures
 * and the transition masks are made by scripts/make-ink.py (public/ink).
 */

export const PAPER = "#ece4d2";
export const PAPER_LIGHT = "#f4eee0";
export const INK = "#1c1a18";
export const INK_SOFT = "#4a4540";
export const VERMILION = "#b3262a";
export const GOLD = "#c79a3e";

const clamp01 = (x: number) => Math.max(0, Math.min(1, x));
/** A stable pseudo-random number 0..1. */
export const rand = (i: number, seed: number) => {
  const x = Math.sin(i * 127.1 + seed * 311.7) * 43758.5453;
  return x - Math.floor(x);
};
/** x from a to b as 0..1. */
export const span = (x: number, a: number, b: number) => clamp01((x - a) / (b - a));

/** CSS mask of an image (its alpha), stretched over the element. */
export const maskOf = (file: string, size = "100% 100%", position = "0 0"): React.CSSProperties => {
  const url = `url(${staticFile(file)})`;
  return { WebkitMaskImage: url, maskImage: url, WebkitMaskSize: size, maskSize: size, WebkitMaskPosition: position, maskPosition: position,
    WebkitMaskRepeat: "no-repeat", maskRepeat: "no-repeat" };
};
/** Frames of each transition made by make-ink.py. */
export const MASK_FRAMES = 48;
/** The mask and the rim of a transition at p (0..1). */
export const transitionFrame = (kind: string, p: number) => {
  const n = String(Math.round(clamp01(p) * (MASK_FRAMES - 1))).padStart(2, "0");
  return { mask: `ink/t-${kind}-${n}.png`, rim: `ink/r-${kind}-${n}.png` };
};

/** SVG filters used by CSS (filter: url(#...)): rough edges of brush ink, ink bleeding into the paper. */
export const InkDefs: React.FC = () => (
  <svg width={0} height={0} style={{ position: "absolute" }}>
    <defs>
      <filter id="ink-rough" x="-5%" y="-5%" width="110%" height="110%">
        <feTurbulence type="fractalNoise" baseFrequency="0.045" numOctaves={3} seed={3} />
        <feDisplacementMap in="SourceGraphic" scale={5} />
      </filter>
      <filter id="ink-bleed" x="-10%" y="-10%" width="120%" height="120%">
        <feTurbulence type="fractalNoise" baseFrequency="0.02" numOctaves={4} seed={8} result="n" />
        <feDisplacementMap in="SourceGraphic" in2="n" scale={9} result="d" />
        <feGaussianBlur in="d" stdDeviation={0.6} />
      </filter>
    </defs>
  </svg>
);

/** The sheet of rice paper. */
export const Paper: React.FC = () => (
  <Img src={staticFile("ink/paper.jpg")} style={{ position: "absolute", inset: 0, width: "100%", height: "100%" }} />
);

/**
 * A painting of the game brushed onto the paper (its ink multiplied into the sheet), its edges fading into the paper;
 * the camera moving slowly: zoom from -> to over t (0..1), drifting by dx, dy pixels.
 */
export const Painting: React.FC<{ name: string; t: number; from?: number; to?: number; dx?: number; dy?: number; dim?: number; blur?: number; opacity?: number; fade?: number }> = (
  { name, t, from = 1.08, to = 1.2, dx = 0, dy = 0, dim = 0, blur = 0, opacity = 1, fade = 1 },
) => {
  const z = from + (to - from) * t;
  return (
    <AbsoluteFill style={{ opacity }}>
      <AbsoluteFill style={{ mixBlendMode: "multiply" }}>
        <Img src={staticFile(`ink/bg/${name}.webp`)} style={{ position: "absolute", inset: 0, width: "100%", height: "100%", objectFit: "cover",
          transform: `translate(${dx * t}px, ${dy * t}px) scale(${z})`,
          filter: `grayscale(0.35) sepia(0.28) contrast(1.06) brightness(${1.04 - dim})${blur > 0 ? ` blur(${blur}px)` : ""}` }} />
      </AbsoluteFill>
      {/* the edges of the painting soaked into the paper */}
      <AbsoluteFill style={{ opacity: fade, background: `radial-gradient(ellipse 75% 70% at 50% 48%, rgba(236,228,210,0) 55%, rgba(236,228,210,0.55) 85%, rgba(236,228,210,0.85) 100%)` }} />
    </AbsoluteFill>
  );
};

/** A layer of mist drifting sideways (speed: pixels a frame), tiled. */
export const Mist: React.FC<{ frame: number; layer?: "a" | "b"; speed?: number; opacity?: number; y?: number; scale?: number }> = (
  { frame, layer = "a", speed = 0.8, opacity = 0.6, y = 0, scale = 1 },
) => (
  <AbsoluteFill style={{ opacity, transform: `translateY(${y}px)`, pointerEvents: "none",
    backgroundImage: `url(${staticFile(`ink/mist-${layer}.png`)})`, backgroundRepeat: "repeat-x",
    backgroundSize: `${3840 * scale}px ${1080 * scale}px`, backgroundPosition: `${-(frame * speed) % (3840 * scale)}px ${1080 - 1080 * scale}px` }} />
);

/** Cranes flying across the sky (frame 0 = the first one at the left edge). */
export const Cranes: React.FC<{ frame: number; count?: number; y?: number; size?: number; speed?: number; seed?: number; opacity?: number; dir?: 1 | -1 }> = (
  { frame, count = 5, y = 220, size = 1, speed = 2.4, seed = 1, opacity = 0.85, dir = 1 },
) => (
  <svg width={1920} height={1080} style={{ position: "absolute", inset: 0, pointerEvents: "none", opacity }}>
    {Array.from({ length: count }, (_, i) => {
      // a loose V: each bird behind and above or below the leader
      const lag = i * 70 + rand(i, seed) * 40;
      const x0 = -120 + (frame * speed - lag);
      const x = dir > 0 ? x0 : 1920 - x0;
      const yy = y + (i % 2 ? 1 : -1) * Math.ceil(i / 2) * 34 + Math.sin(frame / 40 + i) * 8;
      const s = size * (0.75 + rand(i, seed + 3) * 0.4);
      const f = Math.sin(frame * 0.22 + i * 1.7); // wing beat
      return (
        <g key={i} transform={`translate(${x} ${yy}) scale(${s * dir} ${s})`} fill={INK} stroke={INK} strokeLinecap="round">
          {/* neck and head forward, legs trailing */}
          <path d="M 0 0 L 26 -6" strokeWidth={2.4} fill="none" />
          <circle cx={27} cy={-6} r={2.6} />
          <path d="M 26 -6 L 34 -4" strokeWidth={1.6} fill="none" />
          <path d="M -2 1 L -30 4" strokeWidth={1.4} fill="none" />
          <ellipse cx={-2} cy={0} rx={12} ry={4} />
          {/* the wings, up and down */}
          <path d={`M 4 -1 Q -4 ${-22 * f} -26 ${-30 * f - 4} Q -12 ${-12 * f} -10 1 Z`} />
          <path d={`M 2 -1 Q -8 ${-16 * f} -22 ${-22 * f - 2} Q -12 ${-8 * f} -8 1 Z`} opacity={0.55} />
        </g>
      );
    })}
  </svg>
);

/** Motes of spirit light rising slowly (in front of the paintings). */
export const Motes: React.FC<{ frame: number; count?: number; seed?: number; opacity?: number; color?: string }> = (
  { frame, count = 40, seed = 1, opacity = 1, color = "255,244,214" },
) => (
  <AbsoluteFill style={{ pointerEvents: "none", opacity }}>
    {Array.from({ length: count }, (_, i) => {
      const period = 360 + rand(i, seed) * 360;
      const t = ((frame + rand(i, seed + 1) * period) % period) / period;
      const x = rand(i, seed + 2) * 1920 + Math.sin(t * 6 + i) * 30;
      const y = 1120 - t * 1240;
      const r = 2 + rand(i, seed + 3) * 4;
      const a = Math.sin(t * Math.PI) * (0.4 + 0.6 * rand(i, seed + 4));
      return <div key={i} style={{ position: "absolute", left: x - r, top: y - r, width: r * 2, height: r * 2, borderRadius: "50%", opacity: a,
        background: `radial-gradient(circle, rgba(${color},1) 0%, rgba(${color},0.5) 40%, rgba(${color},0) 72%)`, boxShadow: `0 0 ${r * 4}px rgba(${color},0.6)` }} />;
    })}
  </AbsoluteFill>
);

/**
 * A vermilion seal stamped (p 0 -> 1: pressed down from above, the ink of it a little uneven): one character, or two
 * to four in columns from the right.
 */
export const Seal: React.FC<{ text: string; size: number; p?: number; style?: React.CSSProperties; round?: boolean }> = ({ text, size, p = 1, style, round }) => {
  const chars = [...text];
  const cols = chars.length <= 1 ? 1 : chars.length <= 3 ? (chars.length === 3 ? 1 : 2) : 2;
  const rows = Math.ceil(chars.length / cols);
  const fs = (size * 0.78) / Math.max(rows, cols);
  const q = clamp01(p);
  return (
    <div style={{ position: "relative", width: size, height: size, flex: "none", opacity: q > 0 ? Math.min(1, q * 3) : 0,
      transform: `scale(${1.7 - 0.7 * q}) rotate(${-6 + 3 * q}deg)`, ...style }}>
      <div style={{ position: "absolute", inset: 0, ...maskOf("ink/edge.png"), borderRadius: round ? "50%" : size * 0.06,
        background: `radial-gradient(circle at 35% 30%, #c8383a, ${VERMILION} 60%, #8e1c20)`, display: "flex", flexDirection: "row-reverse",
        justifyContent: "center", alignItems: "center", gap: size * 0.02, filter: "url(#ink-rough)" }}>
        {Array.from({ length: cols }, (_, c) => (
          <div key={c} style={{ display: "flex", flexDirection: "column", alignItems: "center", lineHeight: 1 }}>
            {chars.slice(c * rows, c * rows + rows).map((ch, i) => (
              <span key={i} style={{ fontFamily: BRUSH, fontSize: fs, color: "#f6e6d0", lineHeight: 1.02 }}>{ch}</span>
            ))}
          </div>
        ))}
      </div>
    </div>
  );
};

/** A splash of ink thrown onto the paper (p: 0 -> 1 lands and spreads). */
export const Splash: React.FC<{ x: number; y: number; size: number; p: number; rotate?: number; opacity?: number; color?: string }> = (
  { x, y, size, p, rotate = 0, opacity = 1, color = INK },
) => {
  const q = 1 - Math.pow(1 - clamp01(p), 3);
  if (q <= 0) return null;
  return (
    <div style={{ position: "absolute", left: x - size / 2, top: y - size / 2, width: size, height: size, opacity: opacity * Math.min(1, q * 4),
      transform: `rotate(${rotate}deg) scale(${0.35 + 0.65 * q})`, background: color, ...maskOf("ink/splash.png"), pointerEvents: "none" }} />
  );
};

/** A stroke of a loaded brush drawn from left to right (p 0 -> 1) over the box. */
export const BrushStroke: React.FC<{ p: number; style: React.CSSProperties; color?: string; flip?: boolean }> = ({ p, style, color = INK, flip }) => {
  const q = clamp01(p);
  if (q <= 0) return null;
  const head = q * 112;
  const reveal = `linear-gradient(90deg, #000 ${head - 12}%, transparent ${head}%)`;
  return (
    <div style={{ position: "absolute", pointerEvents: "none", transform: flip ? "scaleX(-1)" : undefined, ...style }}>
      <div style={{ position: "absolute", inset: 0, WebkitMaskImage: reveal, maskImage: reveal }}>
        <div style={{ position: "absolute", inset: 0, background: color, ...maskOf("ink/stroke.png") }} />
      </div>
    </div>
  );
};

/** Text written with the brush (p 0 -> 1): revealed along the stroke, the ink bleeding from blurred to sharp. */
export const Written: React.FC<{ p: number; children: React.ReactNode; style?: React.CSSProperties; dir?: "down" | "right" }> = ({ p, children, style, dir = "right" }) => {
  const q = clamp01(p);
  const a = dir === "right" ? "100deg" : "180deg";
  const m = `linear-gradient(${a}, #000 ${q * 130 - 30}%, transparent ${q * 130}%)`;
  return (
    <div style={{ WebkitMaskImage: m, maskImage: m, filter: `url(#ink-bleed) blur(${(1 - q) * 5}px)`, opacity: q > 0 ? 1 : 0, ...style }}>{children}</div>
  );
};

/** An ensō: a circle drawn in one stroke of the brush (p 0 -> 1). */
export const Enso: React.FC<{ size: number; p: number; width?: number; style?: React.CSSProperties }> = ({ size, p, width = 18, style }) => {
  const r = size / 2 - width;
  const len = 2 * Math.PI * r;
  return (
    <svg width={size} height={size} style={{ position: "absolute", overflow: "visible", filter: "url(#ink-bleed)", ...style }}>
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke={INK} strokeWidth={width} strokeLinecap="round"
        strokeDasharray={`${len * 0.93 * clamp01(p)} ${len}`} transform={`rotate(-70 ${size / 2} ${size / 2})`} opacity={0.92} />
      <circle cx={size / 2} cy={size / 2} r={r - width * 0.35} fill="none" stroke={INK} strokeWidth={width * 0.35} strokeLinecap="round"
        strokeDasharray={`${len * 0.8 * clamp01(p * 1.1 - 0.1)} ${len}`} transform={`rotate(-62 ${size / 2} ${size / 2})`} opacity={0.35} />
    </svg>
  );
};

/** A roller of a hanging scroll: dark rosewood with jade caps (horizontal, length in pixels). */
export const Roller: React.FC<{ length: number; style?: React.CSSProperties; vertical?: boolean }> = ({ length, style, vertical }) => {
  const thick = 30;
  const wood = vertical ? "linear-gradient(90deg, #2a1a12, #6b4630 40%, #3a2418 70%, #1c110b)" : "linear-gradient(180deg, #2a1a12, #6b4630 40%, #3a2418 70%, #1c110b)";
  const cap = "radial-gradient(circle at 40% 35%, #b9d3c2, #5d8a74 60%, #2f5244)";
  return (
    <div style={{ position: "absolute", width: vertical ? thick : length, height: vertical ? length : thick, ...style }}>
      <div style={{ position: "absolute", inset: vertical ? "18px 0" : "0 18px", borderRadius: 6, background: wood, boxShadow: "0 8px 18px rgba(0,0,0,0.45)" }} />
      {[0, 1].map((i) => (
        <div key={i} style={{ position: "absolute", width: vertical ? thick + 6 : 26, height: vertical ? 26 : thick + 6, borderRadius: 8, background: cap,
          ...(vertical ? { left: -3, top: i ? length - 26 : 0 } : { top: -3, left: i ? length - 26 : 0 }) }} />
      ))}
    </div>
  );
};

/** A flash of sword light across the screen (p 0 -> 1): a blade of light drawn along the line, then fading. */
export const SwordLight: React.FC<{ p: number; x1: number; y1: number; x2: number; y2: number; width?: number }> = ({ p, x1, y1, x2, y2, width = 10 }) => {
  const q = clamp01(p);
  if (q <= 0 || q >= 1) return null;
  const draw = clamp01(q / 0.35);
  const fade = 1 - span(q, 0.35, 1);
  const len = Math.hypot(x2 - x1, y2 - y1);
  const ang = (Math.atan2(y2 - y1, x2 - x1) * 180) / Math.PI;
  const tail = Math.max(0, draw - 0.45);
  return (
    <div style={{ position: "absolute", left: x1, top: y1, width: len, height: 0, transformOrigin: "0 0", transform: `rotate(${ang}deg)`, pointerEvents: "none", opacity: fade }}>
      <div style={{ position: "absolute", left: len * tail, width: len * (draw - tail), top: -width * 3, height: width * 6, borderRadius: width * 3,
        background: "linear-gradient(90deg, rgba(255,240,200,0), rgba(255,236,190,0.55) 60%, rgba(255,250,235,0.9))", filter: `blur(${width * 0.8}px)` }} />
      <div style={{ position: "absolute", left: len * tail, width: len * (draw - tail), top: -width / 2, height: width, borderRadius: width,
        background: "linear-gradient(90deg, rgba(255,255,255,0), #fffdf6 70%, #ffffff)", boxShadow: `0 0 ${width * 3}px rgba(255,236,180,0.9)` }} />
    </div>
  );
};
