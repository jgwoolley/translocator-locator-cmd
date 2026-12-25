// The armored giants' plates (see reliquiarum-giant.mjs for how the sheets are laid out). Made with:
//   vsdev texture CreateImages/reliquiarum-giant.textures.mjs
import { SIZES, SHEET, offsetOf } from "./reliquiarum-giant.mjs";

const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
const shade = (c, f) => c.map((v) => Math.max(0, Math.min(255, v * f)));

// One finished panel, w x h texels. The middle stays quiet (a slow drift in tone, darker towards the bottom); the wear is where wear
// happens: the top edge catches the light, paint chips off edges and corners to the metal under it, and rust runs down from the chips.
function panel(w, h, m, random) {
  const px = [];
  const phase = random() * 6.28, slant = random() * 0.5;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const drift = Math.sin(phase + x * 0.21 + y * slant) * 0.02 + (random() - 0.5) * m.grain;
    px.push(shade(m.base, 1.05 - 0.13 * ((y + 0.5) / h) + drift));
  }
  const at = (x, y) => y * w + x;
  const paint = (x, y, c, t) => { if (x >= 0 && y >= 0 && x < w && y < h) px[at(x, y)] = mix(px[at(x, y)], c, t); };
  const small = Math.min(w, h) < 5;
  // Grime settled along the bottom, fading up.
  const grimeRows = Math.min(5, Math.floor(h / 4));
  for (let k = 0; k < grimeRows; k++) for (let x = 0; x < w; x++) paint(x, h - 1 - k, m.grime, m.dirt * (1 - k / grimeRows) * (0.6 + 0.4 * random()));
  // Every edge carries a thin light line, brightest along the top, with a line of shadow inside the lower one: what a painter does to
  // make a plate read as a plate.
  const line = small ? 0.55 : 1;
  if (h > 3) for (let x = 1; x < w - 1; x++) paint(x, h - 2, m.grime, 0.35 * line);
  if (h > 2) for (let x = 0; x < w; x++) { paint(x, 0, m.edge, 0.75 * line); paint(x, h - 1, m.edge, 0.3 * line); }
  if (w > 3) for (let y = 1; y < h - 1; y++) { paint(0, y, m.edge, 0.42 * line); paint(w - 1, y, m.edge, 0.42 * line); }
  if (small) return px;
  // Chips: short runs along the edges, more at the corners.
  const chips = Math.round(((w + h) / 14) * m.chips);
  for (let c = 0; c < chips; c++) {
    const corner = random() < 0.5, onTop = random() < 0.55;
    let x = onTop ? (corner ? (random() < 0.5 ? 0 : w - 2) : Math.floor(random() * w)) : (random() < 0.5 ? 0 : w - 1);
    let y = onTop ? 0 : Math.floor(random() * h);
    const run = 1 + Math.floor(random() * 3);
    for (let k = 0; k < run; k++) {
      paint(x, y, m.bare, 0.85);
      if (random() < 0.4) paint(x + (x === 0 ? 1 : x === w - 1 ? -1 : 0), y + (onTop ? 1 : 0), m.bare, 0.6);
      if (onTop) x++; else y++;
    }
    if (random() < m.rustRuns) {
      const length = 2 + Math.floor(random() * Math.min(7, h / 2));
      for (let k = 1; k <= length; k++) paint(x - (onTop ? 1 : 0), y + k, m.rust, 0.6 * (1 - k / (length + 1)));
    }
  }
  // Rust (or verdigris) eating in from the bottom edge: a ragged line, not blotches over the plate.
  if (m.creep) {
    let depth = 1 + random() * 2;
    for (let x = 0; x < w; x++) {
      if (random() < 0.45) depth = Math.max(0, Math.min(h * 0.28, depth + (random() - 0.5) * 3));
      const reach = Math.round(depth * m.creep);
      for (let k = 0; k < reach; k++) paint(x, h - 1 - k, k === 0 ? m.rustDark : m.rust, 0.7 * (1 - k / (reach + 1)) + 0.1 * random());
    }
  }
  // A faint scratch or two on the big plates, each a straight, shallow line.
  if (w > 12 && h > 9) for (let i = 0; i < m.scratches; i++) {
    const x = 2 + random() * (w - 10), y = 3 + random() * (h - 7), rise = random() - 0.5, length = 4 + random() * Math.min(9, w / 3);
    for (let k = 0; k < length; k++) paint(Math.round(x + k), Math.round(y + k * rise), m.edge, 0.15);
  }
  return px;
}

const sheet = (seed, material) => {
  const m = Object.fromEntries(Object.entries(material).map(([k, v]) => [k, typeof v === "string" ? rgb(v) : v]));
  return { size: SHEET, seed, layers: [{ type: "custom", draw: (ctx) => {
    SIZES.forEach((h, j) => SIZES.forEach((w, i) => {
      panel(w, h, m, () => ctx.random()).forEach((c, n) => ctx.set(offsetOf(i) + (n % w), offsetOf(j) + Math.floor(n / w), c));
    }));
  } }] };
};

const BLUE = { base: "#24559c", edge: "#7fb0e6", bare: "#a9afb4", grime: "#10264d", rust: "#6b3d22", rustDark: "#3c2213", grain: 0.025, dirt: 0.45, chips: 0.45, rustRuns: 0.35, creep: 0, scratches: 0 };
// A lens, seen from the front: red glass in a dark rim, lit along the top, its outer corner brightest. 12 x 6.
const lens = (seed, glass, glint) => ({ size: [12, 6], seed, layers: [{ type: "custom", draw: (ctx) => {
  for (let y = 0; y < 6; y++) for (let x = 0; x < 12; x++) {
    const rim = x === 0 || y === 0 || x === 11 || y === 5;
    const lit = Math.max(0, 1 - Math.hypot((x - 7.5) / 5, (y - 1.8) / 3));
    ctx.set(x, y, rim ? shade(rgb(glass), 0.3) : mix(shade(rgb(glass), 0.75 + 0.1 * ctx.random()), rgb(glint), lit * 0.8));
  }
} }] });

export default {
  out: "../ReliquiarumMod/assets/nf3treliquiarum/textures/block",
  textures: {
    // Armor that kept its paint.
    "giant-plate-blue": sheet(301, BLUE),
    "giant-plate-black": sheet(302, { ...BLUE, base: "#2a2c30", edge: "#6a6e76", grime: "#121315" }),
    // Armor stripped to grey metal by time, rust creeping in from the lower edges.
    "giant-plate-worn": sheet(303, { base: "#65625b", edge: "#a19c90", bare: "#b3aea2", grime: "#37322a", rust: "#8a4726", rustDark: "#4f2b1b", grain: 0.05, dirt: 0.6, chips: 0.6, rustRuns: 1, creep: 1.4, scratches: 1 }),
    // Brass trim, polished by hands; and the same gone dull, verdigris in its corners.
    "giant-trim-brass": sheet(304, { base: "#a98a3f", edge: "#ead28a", bare: "#f0dfa6", grime: "#54401a", rust: "#5e4a1e", rustDark: "#5e4a1e", grain: 0.04, dirt: 0.45, chips: 0.5, rustRuns: 0, creep: 0, scratches: 0 }),
    "giant-trim-worn": sheet(305, { base: "#6b5935", edge: "#a48c56", bare: "#b59c62", grime: "#2f2717", rust: "#557a66", rustDark: "#3f5c4d", grain: 0.05, dirt: 0.5, chips: 0.6, rustRuns: 0.4, creep: 0.8, scratches: 0 }),
    // The ribbed hose fittings on the helmet.
    "giant-hose": { size: 8, seed: 308, layers: [{ type: "custom", draw: (ctx) => {
      for (let y = 0; y < 8; y++) for (let x = 0; x < 8; x++) ctx.set(x, y, shade(rgb(x % 2 ? "#5a5b58" : "#979690"), 0.92 + 0.12 * ctx.random()));
    } }] },
    // One lens still faintly red, the other dark.
    "giant-lens": lens(306, "#9c1c14", "#ff7a52"),
    "giant-lens-dead": lens(307, "#3a1512", "#8d5a50"),
  },
};
