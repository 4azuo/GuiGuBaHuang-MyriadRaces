import React from "react";
import { AbsoluteFill, Audio, Easing, Img, interpolate, Sequence, staticFile, useCurrentFrame } from "remotion";
import { BRUSH, DISPLAY, SANS, SERIF } from "./fonts";
import { BrushStroke, InkDefs, Motes, Seal, SwordLight, Written, maskOf, rand, span, transitionFrame } from "./Ink";
import {
  BRONZE, BRONZE_TEXT, Badge, BronzeFrame, DUSK, Halo, Haze, IVORY, IVORY_SOFT, JADE, Moonlit, Night, RACE_COLORS, ROSE, Rising, Shade,
} from "./Dusk";
import {
  ACCENTS, BEAT, CHAPTERS, CREDIT, Chapter, DURATION, END_BEAT, FADE_BEAT, Kind, MUSIC, PAINTINGS, RACES, SHOTS, Shot,
  captionOf, chapterAt, fileOf, frameOf, framesOf, markOf,
} from "./timeline";

/**
 * The video of Myriad Races 1.0, in the dusk of its Workshop pictures (marketing/preview): a purple night over the
 * paintings of the game seen by moonlight, bronze and ivory, a seal of blood red, each race in its own color; the brush,
 * the seals and the ink of the immortals (Ink.tsx, from Taoist's 6.6.7 video). Each picture of the game is shown whole
 * in a bronze frame, then the camera closer on the part to look at; only a few are circled.
 */

const clamp = { extrapolateLeft: "clamp", extrapolateRight: "clamp" } as const;
const outCubic = Easing.out(Easing.cubic);
const inOutCubic = Easing.inOut(Easing.cubic);
const outBack = Easing.out(Easing.back(1.7));
const NUMERALS = ["I", "II", "III", "IV", "V"];

/** A small shake of the whole frame (a seal stamped) for a few frames after `at`. */
const shake = (frame: number, at: number, power = 10) => {
  const t = frame - at;
  if (t < 0 || t > 9) return "none";
  const k = power * (1 - t / 9);
  return `translate(${(rand(t, 1) - 0.5) * k}px, ${(rand(t, 2) - 0.5) * k}px)`;
};

/** The sky of a scene: the night, a painting of the game by moonlight, the haze, motes of bronze light. */
const Sky: React.FC<{ painting: string; t: number; seed: number; opacity?: number; blur?: number; motes?: number }> = (
  { painting, t, seed, opacity = 0.45, blur = 0, motes = 24 },
) => {
  const frame = useCurrentFrame();
  return (
    <>
      <Night frame={frame + seed * 7} />
      <Moonlit name={painting} t={t} opacity={opacity} blur={blur} />
      <Haze frame={frame + seed * 300} layer="b" speed={0.7} opacity={0.3} y={160} />
      <Motes frame={frame} count={motes} seed={seed} opacity={0.7} color="236,190,120" />
    </>
  );
};

// ---------------------------------------------------------------------------------------------------------------- intro

/** A drop of ink opens the night over the mountains; the game's name written in ivory; the first line. */
const Intro: React.FC<{ beats: number }> = ({ beats }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const ink = transitionFrame("ink", frame / (B * 1.8));
  const name = 1 - span(frame, B * 5.2, B * 6);
  const line = span(frame, B * 6, B * 8.5);
  return (
    <AbsoluteFill style={{ backgroundColor: DUSK }}>
      <AbsoluteFill style={frame < B * 1.8 ? maskOf(ink.mask) : undefined}>
        <Night frame={frame} />
        <Moonlit name={PAINTINGS.intro} t={frame / (beats * B)} from={1.12} to={1.3} dx={-60} dy={20} opacity={0.75} />
        <Haze frame={frame} layer="b" speed={1.1} opacity={0.45} />
        <Haze frame={frame + 900} layer="a" speed={0.6} opacity={0.3} y={-140} />
      </AbsoluteFill>
      <Motes frame={frame} count={34} seed={4} opacity={0.8} color="236,190,120" />
      <AbsoluteFill style={{ justifyContent: "center", alignItems: "center", opacity: name }}>
        <Shade x={960} y={470} w={1500} h={560} o={span(frame, B * 0.8, B * 2)} />
        <div style={{ display: "flex", gap: 22, marginTop: -110, filter: "drop-shadow(0 0 22px rgba(226,180,106,0.5))" }}>
          {[..."鬼谷八荒"].map((c, i) => (
            <Written key={i} p={span(frame, B * (1.2 + i * 0.45), B * (1.9 + i * 0.45))} dir="down">
              <span style={{ fontFamily: BRUSH, fontSize: 176, color: IVORY, lineHeight: 1 }}>{c}</span>
            </Written>
          ))}
        </div>
        <div style={{ position: "absolute", top: 610, fontFamily: DISPLAY, fontSize: 40, letterSpacing: 26 - 10 * span(frame, B * 3.2, B * 5),
          opacity: span(frame, B * 3.2, B * 4), ...BRONZE_TEXT }}>TALE OF IMMORTAL</div>
      </AbsoluteFill>
      <AbsoluteFill style={{ justifyContent: "center", alignItems: "center" }}>
        <Shade x={960} y={540} w={1600} h={360} o={line} />
        <Written p={line}><div style={{ fontFamily: SERIF, fontStyle: "italic", fontSize: 78, color: IVORY }}>Every cultivator under heaven…</div></Written>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

// ---------------------------------------------------------------------------------------------------------------- the ring

/** The six races on a ring of bronze (Human at the top, then clockwise), as the preview pictures. */
const RING = { cx: 960, cy: 545, rx: 700, ry: 345 };
const raceAt = (i: number) => {
  const a = -Math.PI / 2 + (i * Math.PI) / 3;
  return [RING.cx + RING.rx * Math.cos(a), RING.cy + RING.ry * Math.sin(a)];
};
/** The relations between the races (index pairs): feuds (rose), alliances (bronze). */
const FEUDS = [[0, 2], [3, 5], [1, 4], [2, 3]];
const ALLIANCES = [[0, 3], [4, 0], [5, 2], [1, 5]];

/** A race on the ring: its badge, its name. */
const RaceOnRing: React.FC<{ i: number; p: number }> = ({ i, p }) => {
  const [x, y] = raceAt(i);
  return (
    <div style={{ position: "absolute", left: x - 70, top: y - 70, width: 140, height: 140 }}>
      <Shade x={70} y={90} w={320} h={260} o={span(p, 0, 0.5)} />
      <Badge glyph={RACES[i].glyph} color={RACE_COLORS[i]} size={140} p={p} style={{ left: 0, top: 0 }} />
      <div style={{ position: "absolute", top: 150, left: -80, width: 300, textAlign: "center", fontFamily: DISPLAY, fontWeight: 700, fontSize: 24,
        letterSpacing: 4, color: IVORY, opacity: span(p, 0.5, 1), textShadow: "0 2px 6px rgba(0,0,0,0.8)" }}>{RACES[i].name.toUpperCase()}</div>
    </div>
  );
};

/** The ring itself: bronze, a dashed ring of rose inside, faint threads between every two races. */
const RingLines: React.FC<{ p: number; web: number }> = ({ p, web }) => {
  const frame = useCurrentFrame();
  const len = Math.PI * (3 * (RING.rx + RING.ry) - Math.sqrt((3 * RING.rx + RING.ry) * (RING.rx + 3 * RING.ry)));
  return (
    <svg width={1920} height={1080} style={{ position: "absolute", inset: 0 }}>
      <ellipse cx={RING.cx} cy={RING.cy} rx={RING.rx} ry={RING.ry} fill="none" stroke={BRONZE} strokeWidth={2.5} opacity={0.6}
        strokeDasharray={`${len * p} ${len}`} style={{ filter: "drop-shadow(0 0 8px rgba(226,180,106,0.7))" }} />
      <ellipse cx={RING.cx} cy={RING.cy} rx={RING.rx * 0.86} ry={RING.ry * 0.86} fill="none" stroke={ROSE} strokeWidth={1.5} opacity={0.45 * p}
        strokeDasharray="4 10" strokeDashoffset={-frame * 0.6} />
      {RACES.flatMap((_, a) => RACES.slice(a + 1).map((__, k) => {
        const b = a + 1 + k;
        const [x1, y1] = raceAt(a);
        const [x2, y2] = raceAt(b);
        return <line key={`${a}-${b}`} x1={x1} y1={y1} x2={x2} y2={y2} stroke={(a + b) % 2 ? ROSE : BRONZE} strokeWidth={1} opacity={0.18 * web} />;
      }))}
    </svg>
  );
};

/** The title: MYRIAD RACES in bronze letters, its seal stamped, the tagline. `land`: the frame of the hit. */
const Title: React.FC<{ land: number; tagline?: string }> = ({ land, tagline }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const sealAt = land + B * 1.2;
  const tag = span(frame, land + B * 2, land + B * 3);
  return (
    <AbsoluteFill style={{ justifyContent: "center", alignItems: "center" }}>
      <Shade x={960} y={RING.cy} w={1600} h={560} o={span(frame, land - B, land)} />
      <div style={{ display: "flex", alignItems: "center", gap: 34, marginTop: RING.cy * 2 - 1080 }}>
        <Rising text="MYRIAD RACES" p={span(frame, land - B * 0.4, land + B)} size={104} />
        <Seal text="萬族" size={116} p={outBack(span(frame, sealAt - 6, sealAt))} style={{ position: "relative", visibility: frame >= sealAt - 6 ? "visible" : "hidden" }} />
      </div>
      {tagline ? (
        <div style={{ position: "absolute", top: RING.cy + 100, fontFamily: SERIF, fontStyle: "italic", fontSize: 50, color: IVORY, opacity: tag,
          transform: `translateY(${(1 - tag) * 20}px)` }}>{tagline}</div>
      ) : null}
    </AbsoluteFill>
  );
};

/** The ring of the races: drawn, a race lit on every other beat (at once with the relations), the title on the hit. */
const Ring: React.FC<{ shot: Shot; dur: number }> = ({ shot, dur }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const first = !shot.relations;
  const caption = captionOf(shot);
  const thread = (pairs: number[][], color: string, k: number) => pairs.map(([a, b], i) => {
    const [x1, y1] = raceAt(a);
    const [x2, y2] = raceAt(b);
    const len = Math.hypot(x2 - x1, y2 - y1);
    const d = span(frame, B * (1 + i * 0.5 + k * 0.25), B * (2.5 + i * 0.5 + k * 0.25));
    return <line key={`${color}-${i}`} x1={x1} y1={y1} x2={x2} y2={y2} stroke={color} strokeWidth={k ? 5 : 4} strokeLinecap="round"
      strokeDasharray={k ? `${len}` : "16 12"} strokeDashoffset={k ? len * (1 - d) : -frame} opacity={0.85 * d}
      style={{ filter: `drop-shadow(0 0 6px ${color})` }} />;
  });
  return (
    <AbsoluteFill style={{ transform: first ? shake(frame, framesOf(16, 16) + B * 1.2, 10) : undefined }}>
      <Sky painting={PAINTINGS.ring} t={frame / dur} seed={first ? 11 : 12} opacity={0.4} motes={30} />
      <AbsoluteFill style={first ? undefined : { transform: "translateY(-70px) scale(0.84)", transformOrigin: "50% 40%" }}>
        <RingLines p={first ? span(frame, B * 0.5, B * 3) : 1} web={first ? span(frame, B * 14, B * 16) : 0.4} />
        <div style={{ position: "absolute", left: RING.cx - 250, top: RING.cy - 260, width: 500, textAlign: "center", opacity: first ? 0.2 : 0.12 }}>
          <Written p={first ? span(frame, B * 2, B * 5) : 1} dir="down"><span style={{ fontFamily: BRUSH, fontSize: 480, lineHeight: 1, ...BRONZE_TEXT }}>萬</span></Written>
        </div>
        {shot.relations ? (
          <svg width={1920} height={1080} style={{ position: "absolute", inset: 0 }}>{thread(ALLIANCES, BRONZE, 0)}{thread(FEUDS, ROSE, 1)}</svg>
        ) : null}
        {RACES.map((_, i) => <RaceOnRing key={i} i={i} p={first ? span(frame, B * (3 + i * 2), B * (4 + i * 2)) : 1} />)}
      </AbsoluteFill>
      {first ? <Title land={framesOf(16, 16)} tagline="…is born of a race" /> : null}
      {caption ? <Caption text={caption} label="Race relations" inFrames={B} /> : null}
    </AbsoluteFill>
  );
};

/** The title again on the drums: the ring, MYRIAD RACES stamped. */
const Finale: React.FC<{ dur: number }> = ({ dur }) => {
  const frame = useCurrentFrame();
  return (
    <AbsoluteFill style={{ transform: shake(frame, framesOf(204, 2) + BEAT * 1.2, 10) }}>
      <Sky painting={PAINTINGS.ring} t={frame / dur} seed={17} opacity={0.4} motes={40} />
      <RingLines p={span(frame, 0, BEAT * 1.5)} web={span(frame, BEAT, BEAT * 2)} />
      {RACES.map((_, i) => <RaceOnRing key={i} i={i} p={span(frame, BEAT * i * 0.25, BEAT * (1 + i * 0.25))} />)}
      <Title land={framesOf(204, 2)} />
    </AbsoluteFill>
  );
};

// -------------------------------------------------------------------------------------------------------- chapter card

/** A chapter: its painting by moonlight; at the left its character in a ring of bronze; its number, title and seal. */
const ChapterCard: React.FC<{ c: Chapter; dur: number }> = ({ c, dur }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const n = CHAPTERS.indexOf(c);
  const title = outCubic(span(frame, B * 0.6, B * 1.3));
  const sub = span(frame, B * 1.4, B * 2.1);
  const sealAt = B * 1.8;
  return (
    <AbsoluteFill style={{ transform: shake(frame, sealAt, 8) }}>
      <Night frame={frame} />
      <Moonlit name={c.backdrop} t={frame / dur} from={1.08} to={1.2} dx={50} opacity={0.7} />
      <Haze frame={frame + n * 400} layer="b" speed={1.2} opacity={0.4} />
      <Haze frame={frame + n * 900} layer="a" speed={0.7} opacity={0.25} y={-160} />
      <Motes frame={frame} count={30} seed={30 + n} opacity={0.8} color="236,190,120" />
      <Shade x={470} y={540} w={1000} h={1000} />
      <Shade x={1240} y={560} w={1500} h={760} o={0.9} />
      <div style={{ position: "absolute", left: 180, top: 250, width: 580, height: 580 }}>
        <Halo size={580} frame={frame} p={span(frame, 0, B * 1.2)} style={{ left: 0, top: 0 }} />
        <div style={{ position: "absolute", inset: 0, display: "flex", justifyContent: "center", alignItems: "center",
          filter: "drop-shadow(0 0 30px rgba(226,180,106,0.55))" }}>
          <Written p={span(frame, B * 0.3, B * 1.3)} dir="down"><span style={{ fontFamily: BRUSH, fontSize: 360, lineHeight: 1, ...BRONZE_TEXT }}>{c.glyph}</span></Written>
        </div>
      </div>
      <div style={{ position: "absolute", left: 860, top: 330, width: 960 }}>
        <div style={{ display: "flex", alignItems: "center", gap: 24, opacity: span(frame, B * 0.5, B * 0.9) }}>
          <span style={{ fontFamily: DISPLAY, fontSize: 32, letterSpacing: 16, color: ROSE, fontWeight: 700 }}>CHAPTER {NUMERALS[n]}</span>
          <span style={{ fontFamily: BRUSH, fontSize: 40, color: IVORY_SOFT, letterSpacing: 8 }}>{c.number}</span>
        </div>
        <div style={{ fontFamily: DISPLAY, fontWeight: 900, fontSize: 112, lineHeight: 1.05, color: IVORY, marginTop: 14, textShadow: "0 4px 18px rgba(0,0,0,0.7)",
          opacity: title, transform: `translateX(${(1 - title) * -50}px)`, letterSpacing: `${0.01 + (1 - title) * 0.15}em` }}>{c.title}</div>
        <div style={{ position: "relative", height: 60, marginTop: 6 }}>
          <BrushStroke p={span(frame, B * 0.9, B * 1.6)} style={{ left: -20, top: 0, width: 700, height: 54, opacity: 0.85 }} color={ROSE} />
        </div>
        <div style={{ fontFamily: SERIF, fontStyle: "italic", fontSize: 44, color: IVORY_SOFT, marginTop: 12, opacity: sub, transform: `translateY(${(1 - sub) * 16}px)` }}>
          {c.subtitle}
        </div>
      </div>
      <Seal text={c.glyph} size={96} p={outBack(span(frame, sealAt - 6, sealAt))}
        style={{ position: "absolute", left: 1700, top: 640, visibility: frame >= sealAt - 6 ? "visible" : "hidden" }} />
    </AbsoluteFill>
  );
};

// ------------------------------------------------------------------------------------------------------------- pictures

/** The picture in its bronze frame; the chapter at the left of it, the caption below. */
const CARD = { left: 330, top: 50, width: 1536, height: 864 };

/** The caption under the picture: the chapter in rose, the words in ivory. */
const Caption: React.FC<{ text: string; label: string; inFrames: number }> = ({ text, label, inFrames }) => {
  const frame = useCurrentFrame();
  const a = span(frame, inFrames * 0.6, inFrames * 0.6 + BEAT * 0.8);
  const size = Math.min(40, Math.floor(1536 / Math.max(1, text.length * 0.52)));
  return (
    <div style={{ position: "absolute", left: CARD.left, width: CARD.width, top: CARD.top + CARD.height + 26, opacity: a }}>
      <div style={{ fontFamily: DISPLAY, fontSize: 20, letterSpacing: 7, color: ROSE, fontWeight: 700 }}>{label.toUpperCase()}</div>
      <div style={{ fontFamily: SERIF, fontSize: size, fontWeight: 700, color: IVORY, whiteSpace: "nowrap", marginTop: 4,
        transform: `translateY(${(1 - a) * 10}px)` }}>{text}</div>
    </div>
  );
};

/**
 * A picture of the game (or of the website), whole first; with a mark the camera goes closer on it and the rest grows a
 * little darker; a ring mark is circled around (never over it) before.
 */
const Picture: React.FC<{ file: string; mark: { rect: [number, number, number, number]; ring: boolean } | null; dur: number }> = ({ file, mark, dur }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const W = CARD.width, H = CARD.height;
  let z = 1 + 0.05 * (frame / dur), tx = -(z - 1) * W / 2, ty = -(z - 1) * H / 2;
  let ring = 0, dim = 0, cx = 0, cy = 0, rx = 0, ry = 0;
  if (mark) {
    const [l, t, r, b] = mark.rect;
    const hw = ((r - l) / 200) * W, hh = ((b - t) / 200) * H;
    cx = ((l + r) / 200) * W; cy = ((t + b) / 200) * H;
    const long = dur >= B * 3.5;
    if (mark.ring) {
      // an ellipse around the box (through points beyond its corners)
      rx = hw * 1.12 + 18;
      ry = hh / Math.sqrt(1 - (hw / rx) ** 2) + 10;
      ring = span(frame, B * 0.3, B * (long ? 1.0 : 0.8));
    } else {
      rx = hw * 1.25 + 40;
      ry = hh * 1.35 + 40;
    }
    const zMax = mark.ring
      ? Math.max(1, Math.min(2.4, (0.6 * W) / (2 * rx), (0.6 * H) / (2 * ry)))
      : Math.max(1, Math.min(1.8, (0.94 * W) / (2 * hw), (0.9 * H) / (2 * hh)));
    const zoomFrom = mark.ring ? (long ? 1.1 : 0.9) : 0.5;
    const e = inOutCubic(span(frame, B * zoomFrom, B * (zoomFrom + (long ? 1.1 : 0.9))));
    dim = mark.ring ? span(frame, B * 0.4, B * 1.0) : e;
    z = 1 + (zMax - 1) * e;
    tx = Math.min(0, Math.max(W - W * z, W / 2 - cx * z));
    ty = Math.min(0, Math.max(H - H * z, H / 2 - cy * z));
  }
  const len = Math.PI * (3 * (rx + ry) - Math.sqrt((3 * rx + ry) * (rx + 3 * ry)));
  const soft = mark && !mark.ring;
  return (
    <BronzeFrame style={CARD}>
      <div style={{ position: "absolute", left: 0, top: 0, width: W, height: H, transformOrigin: "0 0", transform: `translate(${tx}px, ${ty}px) scale(${z})` }}>
        <Img src={staticFile(file)} style={{ width: "100%", height: "100%", objectFit: "cover" }} />
        {mark ? (
          <svg width={W} height={H} style={{ position: "absolute", left: 0, top: 0, overflow: "visible" }}>
            <defs><filter id="dim-soft" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation={soft ? 24 : 2} /></filter></defs>
            <path filter="url(#dim-soft)" fillRule="evenodd" fill={`rgba(8,5,13,${0.45 * dim})`}
              d={`M -400 -400 H ${W + 400} V ${H + 400} H -400 Z M ${cx - rx} ${cy} a ${rx} ${ry} 0 1 0 ${2 * rx} 0 a ${rx} ${ry} 0 1 0 ${-2 * rx} 0 Z`} />
          </svg>
        ) : null}
        {mark?.ring ? (
          <svg width={W} height={H} style={{ position: "absolute", left: 0, top: 0, overflow: "visible" }}>
            {[[14, 0.18], [7, 0.35], [3, 1]].map(([w, o], k) => (
              <ellipse key={k} cx={cx} cy={cy} rx={rx} ry={ry} fill="none" stroke={k === 2 ? "#ffb0bc" : ROSE} strokeWidth={w / z} strokeLinecap="round"
                opacity={o} strokeDasharray={`${len * 1.02 * ring} ${len * 2}`} />
            ))}
          </svg>
        ) : null}
      </div>
    </BronzeFrame>
  );
};

/** A scene of one picture: the sky of its chapter, the chapter at the left, the picture, the caption. */
const PictureScene: React.FC<{ shot: Shot; dur: number; inFrames: number }> = ({ shot, dur, inFrames }) => {
  const frame = useCurrentFrame();
  const file = fileOf(shot.name);
  const chapter = chapterAt(shot.at);
  const caption = captionOf(shot);
  return (
    <AbsoluteFill>
      <Sky painting={chapter?.backdrop ?? PAINTINGS.intro} t={frame / dur} seed={shot.at} opacity={0.32} blur={2} motes={16} />
      <div style={{ position: "absolute", left: 55, top: 60, width: 220, height: 220 }}>
        <Halo size={220} frame={frame} p={span(frame, inFrames * 0.3, inFrames * 0.3 + BEAT)} style={{ left: 0, top: 0 }} />
        <div style={{ position: "absolute", inset: 0, display: "flex", justifyContent: "center", alignItems: "center",
          filter: "drop-shadow(0 0 14px rgba(226,180,106,0.5))" }}>
          <span style={{ fontFamily: BRUSH, fontSize: 128, lineHeight: 1, ...BRONZE_TEXT }}>{chapter?.glyph ?? "萬"}</span>
        </div>
      </div>
      <div style={{ position: "absolute", left: 140, top: 320, writingMode: "vertical-rl", fontFamily: BRUSH, fontSize: 46, color: IVORY_SOFT, letterSpacing: 8 }}>
        {chapter?.number ?? "萬族"}
      </div>
      <Seal text="萬族" size={84} style={{ position: "absolute", left: 123, top: 800 }} />
      {file ? <Picture file={file} mark={markOf(shot)} dur={dur} /> : null}
      {caption ? <Caption text={caption} label={chapter?.title ?? "Myriad Races"} inFrames={inFrames} /> : null}
    </AbsoluteFill>
  );
};

// --------------------------------------------------------------------------------------------------------- six tablets

/** The six races at once: six tablets of dark lacquer rising one on each beat, each lit by the color of its race. */
const SixTablets: React.FC<{ dur: number }> = ({ dur }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const Wd = 284, GAP = 22, X0 = (1920 - 6 * Wd - 5 * GAP) / 2, TOP = 80, Ht = 900;
  return (
    <AbsoluteFill>
      <Sky painting={CHAPTERS[0].backdrop} t={frame / dur} seed={44} opacity={0.35} />
      {RACES.map((r, i) => {
        const at = B * (0.3 + i);
        const u = outCubic(span(frame, at, at + B * 0.8));
        const c = (a: number, b: number) => span(frame, at + B * a, at + B * b);
        const color = RACE_COLORS[i];
        return (
          <div key={r.id} style={{ position: "absolute", left: X0 + i * (Wd + GAP), top: TOP + (1 - u) * 120, width: Wd, height: Ht, opacity: u,
            background: `linear-gradient(180deg, ${color}66 0%, #1c1029 34%, #120a1a 100%)`, border: "1.5px solid rgba(226,180,106,0.6)",
            boxShadow: `0 0 34px ${color}44, 0 24px 40px rgba(0,0,0,0.6)` }}>
            <div style={{ position: "absolute", inset: 8, border: "1px solid rgba(226,180,106,0.25)" }} />
            <Badge glyph={r.glyph} color={color} size={150} p={c(0.3, 1.0)} style={{ left: (Wd - 150) / 2, top: 34 }} />
            <div style={{ position: "absolute", top: 206, width: "100%", textAlign: "center", opacity: c(0.6, 1.1) }}>
              <div style={{ fontFamily: DISPLAY, fontWeight: 900, fontSize: r.name.length > 8 ? 26 : 32, letterSpacing: 3, ...BRONZE_TEXT }}>{r.name.toUpperCase()}</div>
              <div style={{ fontFamily: SERIF, fontStyle: "italic", fontSize: 23, color: IVORY_SOFT, lineHeight: 1.25, padding: "10px 18px 0" }}>{r.lore}</div>
            </div>
            <div style={{ position: "absolute", top: 372, left: 30, right: 30, height: 1, background: `linear-gradient(90deg, transparent, ${BRONZE}, transparent)`,
              opacity: c(0.8, 1.3) }} />
            <div style={{ position: "absolute", top: 400, left: 26, right: 16, fontFamily: SANS, fontSize: 21, lineHeight: 1.65, opacity: c(0.9, 1.5) }}>
              {r.plus.map((t) => <div key={t} style={{ color: IVORY }}><span style={{ color: JADE }}>▲</span> {t}</div>)}
              {r.minus.map((t) => <div key={t} style={{ color: ROSE }}>▼ {t}</div>)}
            </div>
            <div style={{ position: "absolute", bottom: 30, left: 14, right: 14, textAlign: "center", opacity: c(1.1, 1.7) }}>
              <div style={{ fontFamily: DISPLAY, fontSize: 15, letterSpacing: 4, color: ROSE, fontWeight: 700 }}>WITH TAOIST</div>
              <div style={{ fontFamily: SERIF, fontStyle: "italic", fontSize: 21, color: IVORY, marginTop: 4 }}>{r.taoist}</div>
            </div>
          </div>
        );
      })}
    </AbsoluteFill>
  );
};

// --------------------------------------------------------------------------------------------------------------- allies

/** The three mods woven together, ModLib under them: a badge each, a thread of bronze between each two with what goes through it. */
const MODS = [
  { name: "Myriad Races", glyph: "萬", color: "#b3263a", x: 960, y: 250 },
  { name: "Taoist", glyph: "道", color: "#3f9a8a", x: 430, y: 760 },
  { name: "Dao of Creation", glyph: "創", color: "#3f6fc9", x: 1490, y: 760 },
];
const LINKS: { a: number; b: number; text: string[]; x: number; y: number }[] = [
  { a: 0, b: 1, text: ["Special stats of each race", "births · town prices · storylines"], x: 500, y: 470 },
  { a: 0, b: 2, text: ["Forged arts inherited", "status resistances of the races"], x: 1420, y: 470 },
  { a: 1, b: 2, text: ["S&M Configs of all three", "forged arts in the storylines"], x: 960, y: 930 },
];
const Allies: React.FC<{ dur: number }> = ({ dur }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const core = { x: 960, y: 600 };
  return (
    <AbsoluteFill>
      <Sky painting={CHAPTERS[3].backdrop} t={frame / dur} seed={152} opacity={0.35} motes={28} />
      <svg width={1920} height={1080} style={{ position: "absolute", inset: 0 }}>
        {MODS.map((m, i) => (
          <line key={`core-${i}`} x1={core.x} y1={core.y} x2={m.x} y2={m.y} stroke={IVORY_SOFT} strokeWidth={2} opacity={0.35 * span(frame, B * 4.5, B * 5.5)} strokeDasharray="5 12" />
        ))}
        {LINKS.map((l, i) => {
          const A = MODS[l.a], C = MODS[l.b];
          const len = Math.hypot(C.x - A.x, C.y - A.y);
          const d = inOutCubic(span(frame, B * (3 + i * 0.5), B * (4 + i * 0.5)));
          return <line key={`link-${i}`} x1={A.x} y1={A.y} x2={C.x} y2={C.y} stroke={BRONZE} strokeWidth={4} strokeLinecap="round"
            strokeDasharray={len} strokeDashoffset={len * (1 - d)} opacity={0.85} style={{ filter: "drop-shadow(0 0 8px rgba(226,180,106,0.8))" }} />;
        })}
      </svg>
      <div style={{ position: "absolute", left: core.x - 60, top: core.y - 60, width: 120, textAlign: "center" }}>
        <Seal text="基" size={84} round p={outBack(span(frame, B * 4.6, B * 5.2))} style={{ margin: "0 auto", visibility: frame >= B * 4.6 ? "visible" : "hidden" }} />
        <div style={{ marginTop: 8, fontFamily: DISPLAY, fontWeight: 700, fontSize: 22, letterSpacing: 5, color: IVORY_SOFT, opacity: span(frame, B * 5, B * 5.6) }}>MODLIB</div>
      </div>
      {LINKS.map((l, i) => {
        const at = B * (3.6 + i * 0.5);
        const a = span(frame, at, at + 10);
        return (
          <div key={`text-${i}`} style={{ position: "absolute", left: l.x, top: l.y, transform: `translate(-50%, -50%) translateY(${(1 - a) * 12}px)`, opacity: a,
            textAlign: "center", whiteSpace: "nowrap" }}>
            <Shade x={230} y={45} w={680} h={220} />
            <div style={{ position: "relative", fontFamily: SERIF, fontStyle: "italic", fontWeight: 700, fontSize: 34, color: IVORY }}>{l.text[0]}</div>
            <div style={{ position: "relative", fontFamily: SANS, fontSize: 24, color: BRONZE, marginTop: 4 }}>{l.text[1]}</div>
          </div>
        );
      })}
      {MODS.map((m, i) => {
        const at = B * i;
        return (
          <div key={m.name} style={{ position: "absolute", left: m.x - 100, top: m.y - 100, width: 200, height: 200 }}>
            <Shade x={100} y={130} w={480} h={380} o={span(frame, at, at + 8)} />
            <Halo size={240} frame={frame} p={span(frame, at, at + B)} style={{ left: -20, top: -20 }} />
            <Badge glyph={m.glyph} color={m.color} size={200} p={span(frame, at, at + B * 0.8)} style={{ left: 0, top: 0 }} />
            <div style={{ position: "absolute", top: 228, left: -150, width: 500, textAlign: "center", fontFamily: DISPLAY, fontWeight: 900, fontSize: 34,
              letterSpacing: 4, opacity: span(frame, at + B * 0.5, at + B), ...BRONZE_TEXT }}>{m.name.toUpperCase()}</div>
          </div>
        );
      })}
    </AbsoluteFill>
  );
};

// ---------------------------------------------------------------------------------------------------------------- outro

/** End card to the silence: the snowy peaks by moonlight, MYRIAD RACES, the seal, where to get it, the links. */
const Outro: React.FC<{ dur: number }> = ({ dur }) => {
  const frame = useCurrentFrame();
  const B = BEAT;
  const a = outCubic(span(frame, B * 0.3, B * 1.4));
  const line = (k: number) => span(frame, B * (2.4 + k * 0.7), B * (3.2 + k * 0.7));
  const sealAt = B * 2;
  const fade = 1 - span(frame, dur - B * 1.6, dur);
  const small: React.CSSProperties = { fontFamily: SANS, fontSize: 28, color: IVORY_SOFT, marginTop: 12 };
  return (
    <AbsoluteFill style={{ backgroundColor: DUSK, transform: shake(frame, sealAt, 10) }}>
      <AbsoluteFill style={{ opacity: fade }}>
        <Night frame={frame} />
        <Moonlit name={PAINTINGS.outro} t={frame / dur} from={1.08} to={1.24} dy={-40} opacity={0.6} />
        <Haze frame={frame} layer="b" speed={0.9} opacity={0.4} />
        <Motes frame={frame} count={40} seed={61} color="236,190,120" />
        <Shade x={960} y={540} w={1900} h={900} o={a} />
        <AbsoluteFill style={{ justifyContent: "center", alignItems: "center", textAlign: "center" }}>
          <div style={{ fontFamily: DISPLAY, fontSize: 30, fontWeight: 700, letterSpacing: 12, color: ROSE, opacity: a }}>A TALE OF IMMORTAL MOD · 鬼谷八荒</div>
          <div style={{ display: "flex", alignItems: "center", gap: 36, margin: "18px 0 14px" }}>
            <Rising text="MYRIAD RACES" p={span(frame, B * 0.5, B * 1.9)} size={110} />
            <Seal text="萬族" size={120} p={outBack(span(frame, sealAt - 6, sealAt))} style={{ position: "relative", visibility: frame >= sealAt - 6 ? "visible" : "hidden" }} />
          </div>
          <div style={{ fontFamily: SERIF, fontSize: 52, color: IVORY, opacity: line(0) }}>Free on the Steam Workshop</div>
          <div style={{ fontFamily: SERIF, fontStyle: "italic", fontSize: 32, color: BRONZE, opacity: line(1), marginTop: 8 }}>
            Requires Fouru's ModLib, Dao of Creation and Taoist
          </div>
          <div style={{ ...small, opacity: line(2) }}>Your character online: <b style={{ color: IVORY }}>fpage.site</b> · Discord: discord.gg/42Qw4jH8Ru</div>
          <div style={{ ...small, opacity: line(3) }}>Free for everyone · support the work: ko-fi.com/fouru · patreon.com/Fouru</div>
        </AbsoluteFill>
        <div style={{ position: "absolute", bottom: 30, width: "100%", textAlign: "center", fontFamily: SERIF, fontSize: 24, color: IVORY_SOFT, opacity: line(4) * 0.9 }}>
          {CREDIT}
        </div>
      </AbsoluteFill>
    </AbsoluteFill>
  );
};

// ---------------------------------------------------------------------------------------------------------- transitions

const MASKED: Kind[] = ["ink", "brush", "mist", "smoke"];
/** Frames of a transition into a scene of `own` frames. */
const transOf = (kind: Kind, own: number) => (kind === "cut" ? 0 : Math.min(Math.round(BEAT * 1.6), Math.floor(own * 0.6)));
/** The cut of a sword transition. */
const SLASH = { x1: -100, y1: 860, x2: 2020, y2: 220 };
const slashY = (x: number) => SLASH.y1 + ((SLASH.y2 - SLASH.y1) * (x - SLASH.x1)) / (SLASH.x2 - SLASH.x1);

/** A scene coming in (its first `trans` frames): through the shapes of the ink, its rims burning bronze in the night. */
const Enter: React.FC<{ kind: Kind; trans: number; children: React.ReactNode }> = ({ kind, trans, children }) => {
  const frame = useCurrentFrame();
  const p = trans > 0 ? Math.min(1, frame / trans) : 1;
  if (p >= 1) return <AbsoluteFill>{children}</AbsoluteFill>;
  const e = inOutCubic(p);
  if (MASKED.includes(kind)) {
    const tf = transitionFrame(kind, p);
    return (
      <>
        <AbsoluteFill style={maskOf(tf.mask)}>
          <AbsoluteFill style={{ transform: `scale(${1.06 - 0.06 * e})` }}>{children}</AbsoluteFill>
        </AbsoluteFill>
        <Img src={staticFile(tf.rim)} style={{ position: "absolute", inset: 0, width: "100%", height: "100%", mixBlendMode: "screen",
          opacity: kind === "smoke" ? 0.6 : 0.9,
          filter: kind === "mist" ? "invert(1) blur(10px) sepia(1) hue-rotate(230deg) saturate(2)" : "invert(1) sepia(1) saturate(3.5) hue-rotate(-12deg) brightness(0.95)" }} />
      </>
    );
  }
  return <AbsoluteFill style={{ transform: `scale(${1.08 - 0.08 * e})`, filter: `brightness(${1.3 - 0.3 * e})` }}>{children}</AbsoluteFill>;
};

/** A scene leaving while the next one comes in its way (frames start .. start + dur of the scene). */
const Exit: React.FC<{ kind: Kind; start: number; dur: number; children: React.ReactNode }> = ({ kind, start, dur, children }) => {
  const frame = useCurrentFrame();
  const q = dur > 0 ? Math.max(0, Math.min(1, (frame - start) / dur)) : 0;
  if (q <= 0) return <AbsoluteFill>{children}</AbsoluteFill>;
  if (kind === "sword") {
    const s = inOutCubic(span(q, 0.28, 1));
    const fade = 1 - span(q, 0.55, 1);
    const top = `polygon(0 0, 1920px 0, 1920px ${slashY(1920)}px, 0 ${slashY(0)}px)`;
    const bottom = `polygon(0 ${slashY(0)}px, 1920px ${slashY(1920)}px, 1920px 1080px, 0 1080px)`;
    return (
      <AbsoluteFill style={{ zIndex: 5 }}>
        <AbsoluteFill style={{ clipPath: top, transform: `translate(${-380 * s}px, ${-560 * s}px) rotate(${-3 * s}deg)`, opacity: fade }}>{children}</AbsoluteFill>
        <AbsoluteFill style={{ clipPath: bottom, transform: `translate(${380 * s}px, ${560 * s}px) rotate(${3 * s}deg)`, opacity: fade }}>{children}</AbsoluteFill>
        <SwordLight p={span(q, 0, 0.55)} {...SLASH} width={14} />
        <AbsoluteFill style={{ backgroundColor: "#ffe8f0", opacity: q > 0.25 ? 0.4 * Math.exp(-(q - 0.25) * 12) : 0 }} />
      </AbsoluteFill>
    );
  }
  const e = inOutCubic(q);
  return <AbsoluteFill style={{ transform: `scale(${1 + 0.05 * e})`, filter: `brightness(${1 - 0.3 * e})` }}>{children}</AbsoluteFill>;
};

/** A blade of light across the top or the bottom of the screen, a faint flash (the big hits of the song). */
const Strike: React.FC<{ i: number }> = ({ i }) => {
  const frame = useCurrentFrame();
  const p = frame / (BEAT * 1.2);
  const up = i % 2 === 0;
  const y1 = up ? 60 + rand(i, 1) * 120 : 900 + rand(i, 2) * 120;
  const y2 = up ? 260 + rand(i, 3) * 120 : 760 + rand(i, 4) * 100;
  return (
    <AbsoluteFill>
      <SwordLight p={p} x1={i % 3 === 0 ? 2020 : -100} y1={y1} x2={i % 3 === 0 ? -100 : 2020} y2={y2} width={9} />
      <AbsoluteFill style={{ backgroundColor: "#ffe2c0", opacity: 0.14 * Math.exp(-frame / 5) }} />
    </AbsoluteFill>
  );
};

// ---------------------------------------------------------------------------------------------------------------- video

/** The scene of a shot. */
const sceneOf = (s: Shot, own: number, trans: number): React.ReactNode => {
  switch (s.name) {
    case "intro": return <Intro beats={s.beats} />;
    case "ring": return <Ring shot={s} dur={own} />;
    case "six": return <SixTablets dur={own} />;
    case "allies": return <Allies dur={own} />;
    case "finale": return <Finale dur={own} />;
    case "outro": return <Outro dur={own} />;
    case "card": return <ChapterCard c={CHAPTERS.find((c) => c.at === s.at)!} dur={own} />;
    default: return <PictureScene shot={s} dur={own} inFrames={Math.max(trans, 6)} />;
  }
};

export const MyriadRacesVideo: React.FC = () => {
  const frame = useCurrentFrame();
  const scenes = SHOTS.map((s, i) => {
    const from = s.at === 0 ? 0 : frameOf(s.at);
    const own = (i + 1 < SHOTS.length ? frameOf(SHOTS[i + 1].at) : DURATION) - from;
    const kind = s.kind ?? "ink";
    const next = SHOTS[i + 1];
    const nextKind: Kind = next?.kind ?? "ink";
    const nextTrans = next ? transOf(nextKind, framesOf(next.at, next.beats)) : 0;
    const trans = i === 0 ? 0 : transOf(kind, own);
    return (
      <Sequence key={i} from={from} durationInFrames={own + nextTrans} name={`${s.at} ${s.name}`}>
        <Exit kind={nextKind} start={own} dur={nextTrans}>
          <Enter kind={kind} trans={trans}>{sceneOf(s, own, trans)}</Enter>
        </Exit>
      </Sequence>
    );
  });
  return (
    <AbsoluteFill style={{ backgroundColor: DUSK }}>
      <InkDefs />
      <Audio src={staticFile(MUSIC)} volume={(fr) => interpolate(fr, [frameOf(FADE_BEAT), frameOf(END_BEAT)], [1, 0], { easing: Easing.in(Easing.quad), ...clamp })} />
      {scenes}
      <AbsoluteFill style={{ zIndex: 10, pointerEvents: "none" }}>
        {ACCENTS.map((a, i) => (
          <Sequence key={`s${i}`} from={frameOf(a)} durationInFrames={Math.round(BEAT * 1.2)}><Strike i={i} /></Sequence>
        ))}
      </AbsoluteFill>
      <AbsoluteFill style={{ zIndex: 11, backgroundColor: "#000", pointerEvents: "none", opacity: interpolate(frame, [DURATION - 20, DURATION], [0, 1], clamp) }} />
    </AbsoluteFill>
  );
};
