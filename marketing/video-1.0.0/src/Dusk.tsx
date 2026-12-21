import React from "react";
import { AbsoluteFill, Img, staticFile } from "remotion";
import { BRUSH, DISPLAY } from "./fonts";
import { rand, span } from "./Ink";

/**
 * The look of Myriad Races: the dusk of its Workshop pictures (marketing/preview/preview.html), a purple night over the
 * mountains, bronze and ivory, a seal of blood red, each race in its own color; the paintings of the game seen by
 * moonlight (their ink turned to silver lines).
 */
export const DUSK = "#0d0814";
export const NIGHT = "#1c1029";
export const IVORY = "#f3ead6";
export const IVORY_SOFT = "#c9bcd2";
export const BRONZE = "#e2b46a";
export const ROSE = "#d9667a";
export const JADE = "#7fc08a";
export const BRONZE_TEXT: React.CSSProperties = {
  background: "linear-gradient(180deg, #fff1d2 0%, #e2b46a 55%, #a36f2c 100%)", WebkitBackgroundClip: "text", backgroundClip: "text",
  color: "transparent",
};
/** The colors of the races (as the preview pictures), by RACES order. */
export const RACE_COLORS = ["#d9a441", "#4f9a4a", "#b3263a", "#3f8fc9", "#c9862a", "#7a62b8"];

/** The night sky: purple at the heart, black at the edges, a few stars twinkling. */
export const Night: React.FC<{ frame: number; stars?: number }> = ({ frame, stars = 70 }) => (
  <AbsoluteFill style={{ background: "radial-gradient(ellipse at 50% 40%, #3b2150 0%, #1c1029 52%, #08050d 100%)" }}>
    {Array.from({ length: stars }, (_, i) => {
      const a = 0.25 + 0.75 * Math.abs(Math.sin(frame / (18 + rand(i, 7) * 30) + i));
      const r = 0.8 + rand(i, 8) * 1.6;
      return <div key={i} style={{ position: "absolute", left: rand(i, 5) * 1920, top: rand(i, 6) * 620, width: r * 2, height: r * 2, borderRadius: "50%",
        background: "#fff4dc", opacity: a * 0.7, boxShadow: `0 0 ${r * 4}px rgba(255,236,200,0.8)` }} />;
    })}
  </AbsoluteFill>
);

/**
 * A painting of the game by moonlight: its ink turned to pale violet lines on the night, the edges sinking into the dark;
 * the camera moving slowly (zoom from -> to over t 0..1, drifting by dx, dy).
 */
export const Moonlit: React.FC<{ name: string; t: number; from?: number; to?: number; dx?: number; dy?: number; opacity?: number; blur?: number }> = (
  { name, t, from = 1.08, to = 1.2, dx = 0, dy = 0, opacity = 0.55, blur = 0 },
) => (
  <AbsoluteFill style={{ opacity }}>
    <AbsoluteFill style={{ mixBlendMode: "screen" }}>
      <Img src={staticFile(`ink/bg/${name}.webp`)} style={{ position: "absolute", inset: 0, width: "100%", height: "100%", objectFit: "cover",
        transform: `translate(${dx * t}px, ${dy * t}px) scale(${from + (to - from) * t})`,
        filter: `grayscale(1) invert(1) contrast(1.35) brightness(0.62) sepia(0.7) hue-rotate(225deg) saturate(1.9)${blur ? ` blur(${blur}px)` : ""}` }} />
    </AbsoluteFill>
    <AbsoluteFill style={{ background: "radial-gradient(ellipse 72% 68% at 50% 46%, rgba(13,8,20,0) 45%, rgba(13,8,20,0.7) 82%, rgba(13,8,20,0.95) 100%)" }} />
  </AbsoluteFill>
);

/** A layer of mist glowing violet in the night, drifting sideways (speed: pixels a frame). */
export const Haze: React.FC<{ frame: number; layer?: "a" | "b"; speed?: number; opacity?: number; y?: number }> = (
  { frame, layer = "a", speed = 0.8, opacity = 0.35, y = 0 },
) => (
  <AbsoluteFill style={{ opacity, transform: `translateY(${y}px)`, pointerEvents: "none", mixBlendMode: "screen",
    filter: "invert(1) sepia(1) hue-rotate(230deg) saturate(2.2) brightness(0.85)",
    backgroundImage: `url(${staticFile(`ink/mist-${layer}.png`)})`, backgroundRepeat: "repeat-x",
    backgroundSize: "3840px 1080px", backgroundPosition: `${-(frame * speed) % 3840}px 0px` }} />
);

/** A soft pool of dark behind text (readable over the paintings). */
export const Shade: React.FC<{ x: number; y: number; w: number; h: number; o?: number }> = ({ x, y, w, h, o = 1 }) => (
  <div style={{ position: "absolute", left: x - w / 2, top: y - h / 2, width: w, height: h, opacity: o, pointerEvents: "none",
    background: "radial-gradient(ellipse at 50% 50%, rgba(10,6,16,0.82) 0%, rgba(10,6,16,0.55) 42%, rgba(10,6,16,0) 70%)" }} />
);

/**
 * The badge of a race (as the preview pictures): its character on a disc of its color, an ivory rim, its light around it;
 * p 0 -> 1: it lights up and settles.
 */
export const Badge: React.FC<{ glyph: string; color: string; size: number; p?: number; style?: React.CSSProperties }> = ({ glyph, color, size, p = 1, style }) => {
  const q = Math.min(1, Math.max(0, p));
  const e = 1 - Math.pow(1 - q, 3);
  return (
    <div style={{ position: "absolute", width: size, height: size, borderRadius: "50%", opacity: q > 0 ? Math.min(1, q * 2.5) : 0,
      transform: `scale(${0.6 + 0.4 * e})`, border: `${Math.max(2, size * 0.022)}px solid rgba(243,234,214,0.9)`,
      boxShadow: `0 0 ${size * 0.3 * (0.6 + 0.8 * (1 - e))}px ${color}, inset 0 0 ${size * 0.12}px rgba(0,0,0,0.5)`,
      background: `radial-gradient(circle at 35% 30%, ${color} 0%, #140a1c 120%)`, display: "flex", justifyContent: "center", alignItems: "center", ...style }}>
      <span style={{ fontFamily: BRUSH, fontSize: size * 0.58, color: "#fff8ea", lineHeight: 1, textShadow: "0 2px 6px rgba(0,0,0,0.5)" }}>{glyph}</span>
    </div>
  );
};

/** A ring of bronze turning slowly, a dashed ring of rose inside it (around a badge or a sigil). */
export const Halo: React.FC<{ size: number; frame: number; p?: number; style?: React.CSSProperties }> = ({ size, frame, p = 1, style }) => {
  const r = size / 2 - 3;
  const len = 2 * Math.PI * r;
  return (
    <svg width={size} height={size} style={{ position: "absolute", overflow: "visible", ...style }}>
      <circle cx={size / 2} cy={size / 2} r={r} fill="none" stroke={BRONZE} strokeWidth={2} opacity={0.75}
        strokeDasharray={`${len * Math.min(1, p)} ${len}`} transform={`rotate(${-90 + frame * 0.3} ${size / 2} ${size / 2})`} />
      <circle cx={size / 2} cy={size / 2} r={r * 0.88} fill="none" stroke={ROSE} strokeWidth={1.5} opacity={0.55 * Math.min(1, p)}
        strokeDasharray="4 9" transform={`rotate(${-frame * 0.5} ${size / 2} ${size / 2})`} />
    </svg>
  );
};

/** A bronze frame around a picture: two fine lines, a diamond at each corner, the dusk glowing behind it. */
export const BronzeFrame: React.FC<{ style: React.CSSProperties; children: React.ReactNode }> = ({ style, children }) => (
  <div style={{ position: "absolute", ...style }}>
    <div style={{ position: "absolute", inset: -14, border: "1.5px solid rgba(226,180,106,0.55)", boxShadow: "0 0 60px rgba(122,98,184,0.35)" }} />
    <div style={{ position: "absolute", inset: -6, border: "2px solid #c89a55", boxShadow: "0 18px 40px rgba(0,0,0,0.6)" }} />
    {[[-14, -14], [1, -14], [-14, 1], [1, 1]].map(([x, y], i) => (
      <div key={i} style={{ position: "absolute", width: 16, height: 16, transform: "rotate(45deg)", background: BRONZE, boxShadow: "0 0 10px rgba(226,180,106,0.8)",
        ...(x < 0 ? { left: -22 } : { right: -22 }), ...(y < 0 ? { top: -22 } : { bottom: -22 }) }} />
    ))}
    <div style={{ position: "absolute", inset: 0, overflow: "hidden", background: DUSK }}>{children}</div>
  </div>
);

/** Letters of bronze rising one after another (p 0 -> 1). */
export const Rising: React.FC<{ text: string; p: number; size: number; spacing?: number; style?: React.CSSProperties }> = ({ text, p, size, spacing = 0.08, style }) => {
  const chars = [...text];
  return (
    <div style={{ display: "flex", justifyContent: "center", whiteSpace: "nowrap", fontFamily: DISPLAY, fontWeight: 900, fontSize: size,
      letterSpacing: size * spacing, filter: "drop-shadow(0 0 18px rgba(226,180,106,0.45)) drop-shadow(0 4px 6px rgba(0,0,0,0.6))", ...style }}>
      {chars.map((c, i) => {
        const q = span(p, (i / chars.length) * 0.6, (i / chars.length) * 0.6 + 0.4);
        const e = 1 - Math.pow(1 - q, 3);
        return <span key={i} style={{ display: "inline-block", opacity: q, transform: `translateY(${(1 - e) * size * 0.4}px)`, filter: `blur(${(1 - q) * 6}px)`,
          minWidth: c === " " ? size * 0.35 : undefined, ...BRONZE_TEXT }}>{c}</span>;
      })}
    </div>
  );
};
