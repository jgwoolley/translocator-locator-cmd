// The armored giant: one builder and one set of plate textures for every giant (the fallen giant in reliquiarum-relics.shapes.mjs;
// the prone one and the last clash in reliquiarum-grimdark.shapes.mjs). Textures: reliquiarum-giant.textures.mjs.
//
// Plates are not cut from a repeating metal tile: a tile has no edges, so every box looked like the same lump of noise. Instead each
// texture is a sheet of finished panels, one for every pair of sizes in SIZES, each painted with its own lit top edge, chipped
// corners and grime along the bottom. `panelUv` picks the panel nearest a face's real size, PX_PER_UNIT texels to a unit.
export const PX_PER_UNIT = 4;
export const SIZES = [2, 3, 4, 5, 6, 8, 10, 12, 14, 17, 20, 24, 28, 32, 39];
export const SHEET = SIZES.reduce((a, b) => a + b, 0); // 224
/** Where the panel of size index `i` starts, across or down the sheet. */
export const offsetOf = (i) => SIZES.slice(0, i).reduce((a, b) => a + b, 0);
const nearest = (units) => {
  const px = Math.abs(units) * PX_PER_UNIT;
  let best = 0;
  SIZES.forEach((s, i) => { if (Math.abs(Math.log(s / px)) < Math.abs(Math.log(SIZES[best] / px))) best = i; });
  return best;
};
const r4 = (v) => Math.round(v * 1e4) / 1e4;
const panelUv = (w, h) => {
  const i = nearest(w), j = nearest(h), k = 16 / SHEET;
  return [offsetOf(i) * k, offsetOf(j) * k, (offsetOf(i) + SIZES[i]) * k, (offsetOf(j) + SIZES[j]) * k].map(r4);
};
// Bare plate without an edge: a piece from the middle of the biggest panel, for faces that several boxes make up together.
const flatUv = (w, h) => {
  const last = offsetOf(SIZES.length - 1), k = 16 / SHEET, fit = (v) => Math.min(27, Math.max(1, v * PX_PER_UNIT));
  return [(last + 5) * k, (last + 5) * k, (last + 5 + fit(w)) * k, (last + 5 + fit(h)) * k].map(r4);
};

/** A box whose faces each show the panel of their own size; the sides named in `flat` show plain plate. */
export const panelBox = (box) => (name, f, t, tex = "plate", { flat = [], ...o } = {}) => {
  const from = f.map((v, i) => Math.min(v, t[i])), to = f.map((v, i) => Math.max(v, t[i]));
  const [w, h, d] = to.map((v, i) => v - from[i]);
  const uv = { north: [w, h], south: [w, h], east: [d, h], west: [d, h], up: [w, d], down: [w, d] };
  const faces = Object.fromEntries(Object.entries(uv).map(([side, s]) => [side, { texture: tex, uv: (flat.includes(side) ? flatUv : panelUv)(...s) }]));
  return box(from, to, tex, { name, ...(tex === "plate" || tex === "trim" ? { faces } : {}), ...o });
};

/**
 * The giant's parts. Texture keys: plate, trim (both panel sheets), joint, hose, lens, lensdead, wax, parchment. Pelvis at the origin, facing south;
 * legs hang from it, the torso rises from it; about 33 units tall standing (use vsdev's `scaled` for a bigger one).
 */
export function giantBuilder({ box, joint }) {
  const P = panelBox(box);
  // An eight-sided disc or drum along an axis, as four crossed bars (each a hair shorter than the last, so no faces share a plane).
  const drum = (name, [x, y, z], r, len, tex, axis = "x") => {
    const h = r * Math.tan(Math.PI / 8);
    return [0, 1, 2, 3].map((k) => {
      const l = len / 2 - 0.012 * k;
      const [a, b] = axis === "x" ? [[l, r, h], [45 * k, 0, 0]] : axis === "z" ? [[r, h, l], [0, 0, 45 * k]] : [[r, l, h], [0, 45 * k, 0]];
      return P(`${name}${k}`, [x - a[0], y - a[1], z - a[2]], [x + a[0], y + a[1], z + a[2]], tex, { flat: { x: ["east", "west"], y: ["up", "down"], z: ["north", "south"] }[axis], ...(k ? { rot: b, origin: [x, y, z] } : {}) });
    });
  };

  // A faceted ball: three bars along the axes, six turned halfway between them, and four thin ones filling the eight corners left over.
  const ball = (name, at, r, tex = "plate") => {
    const h = r * Math.tan(Math.PI / 8), all = ["north", "south", "east", "west", "up", "down"];
    const bar = (n, half, rot) => P(name + n, at.map((v, i) => v - half[i]), at.map((v, i) => v + half[i]), tex, { flat: all, ...(rot ? { rot, origin: at } : {}) });
    return [bar(0, [r, h, h]), bar(1, [h, r, h]), bar(2, [h, h, r]),
      ...[45, -45].flatMap((t, i) => [bar(3 + 3 * i, [h, r, h], [t, 0, 0]), bar(4 + 3 * i, [r, h, h], [0, t, 0]), bar(5 + 3 * i, [h, r, h], [0, 0, t])]),
      ...[45, -45].map((turn, i) => joint(at, { name: `${name}corner`, rot: [0, turn, 0], children: [54.7356, -54.7356].map((t, k) =>
        P(name + (9 + 2 * i + k), [-0.52 * h, -2.4 * h, -0.52 * h], [0.52 * h, 2.4 * h, 0.52 * h], tex, { flat: all, rot: [t, 0, 0], origin: [0, 0, 0] })) }))];
  };

  // ---- The helmet, after pictures of the armor this one is a homage to: a tall round dome for half its height, whose lower edge is
  // the brow, cut in a V; narrow slanted lenses close together in the faceplate itself; a narrow muzzle with a dark slotted grille;
  // two pale hose fittings on each cheek; receivers over the ears in the armor's own colour. Neck at the origin.
  const helmet = () => [
    ...ball("dome", [0, 3.05, -0.3], 2.2),
    P("crest", [-0.55, 4.7, -1.5], [0.55, 5.4, 0.85]),
    ...drum("nape", [0, 1.55, -0.4], 1.9, 2.9, "plate", "y"),
    P("jaw", [-1.45, 0.05, -0.6], [1.45, 1.6, 1.3], "plate", { flat: ["south", "up"] }),
    P("faceplate", [-1.6, 1.1, 0.8], [1.6, 3.3, 2.1], "plate", { flat: ["south"] }),
    ...[-1, 1].flatMap((s) => [
      joint([0, 2.85, 1.2], { name: "brow", rot: [0, s * 12, s * 15], children: [P("brow", [s * -0.12, 0, -0.5], [s * 1.8, 0.48, 1.08])] }),
      joint([0, 2.2, 2.05], { name: "eye", rot: [0, 0, s * 15], children: [
        P("eyerim", [s * 0.3, -0.06, -0.3], [s * 1.6, 0.6, 0.06], "joint"),
        P("lens", [s * 0.4, 0.03, 0], [s * 1.5, 0.52, 0.12], s < 0 ? "lens" : "lensdead", { faces: { south: { texture: s < 0 ? "lens" : "lensdead", uv: s < 0 ? [16, 0, 0, 16] : "full" } } }),
      ] }),
      // The cheek sweeps back from the muzzle; the hose fittings sit in front of it.
      joint([s * 0.8, 0.05, 2.4], { name: "cheek", rot: [0, s * 42, 0], children: [P("cheek", [s * -0.5, 0, -2.2], [s * 0.1, 1.75, 0])] }),
      joint([s * 0.75, 0, 2.3], { name: "hoses", rot: [0, s * 30, 0], children: [0.45, 1.08].flatMap((y, i) => drum(`hose${i}`, [s * 0.4, y, 0.05], 0.29, 1, "hose", "x")) }),
      ...drum("ear", [s * 2.05, 2.1, -0.5], 0.95, 0.6, "plate"),
      ...drum("earhub", [s * 2.2, 2.1, -0.5], 0.42, 0.6, "hose"),
    ]),
    P("nose", [-0.32, 1.6, 1.9], [0.32, 2.9, 2.35]),
    P("muzzle", [-0.9, 0, 1.2], [0.9, 1.5, 2.8]),
    P("muzzletop", [-0.6, 1.4, 1.4], [0.6, 1.85, 2.65]),
    P("grille", [-0.6, 0.2, 2.7], [0.6, 1.2, 2.84], "joint"),
    P("grilletop", [-0.38, 1.1, 2.6], [0.38, 1.4, 2.83], "joint"),
    ...[-0.24, 0.24].map((x) => P("slat", [x - 0.08, 0.15, 2.7], [x + 0.08, 1.25, 2.93])),
  ];

  // ---- The shoulder plate: half a drum over the shoulder, its axis front to back, with a raised rim round its open edge. `s` is the
  // side (-1 west, 1 east); the plate curves from the outer edge up and over towards the neck.
  const pauldron = (s, seal) => {
    const r = 3.6, half = 3.5, h = r * Math.tan(Math.PI / 8);
    const sector = (name, k, r0, r1, z0, z1, tex, low = -h, high = h) => P(name, [s * r0, low, z0], [s * r1, high, z1], tex, { flat: ["north", "south"], ...(k ? { rot: [0, 0, s * 45 * k], origin: [0, 0, 0] } : {}) });
    return [
      ...[0, 1, 2, 3].map((k) => sector(`pad${k}`, k, 0.4, r, -half + 0.012 * k, half - 0.012 * k, "plate", k ? -h : -h - 1.6)),
      // The rim: along the front and back curve, and the lower edge.
      ...[-1, 1].flatMap((f) => [0, 1, 2, 3].map((k) => sector(`rim${k}`, k, r - 0.4, r + 0.18, f * (half - 0.3 + 0.012 * k), f * (half + 0.25 - 0.012 * k), "trim", k ? -h - 0.08 : -h - 1.66, k ? h + 0.05 : h))),
      P("rimlow", [s * 0.3, -h - 2.1, -half - 0.24], [s * (r + 0.2), -h - 1.65, half + 0.24], "trim"),
      ...(seal ? [
        ...drum("sealwax", [s * 1.6, 0.6, half + 0.2], 0.95, 0.7, "wax", "z"),
        ...[-0.75, -0.1, 0.5].map((x, i) => P("sealstrip", [s * 1.6 + x, -3.4 + [0.4, -0.5, 0][i], half + 0.33 + 0.05 * i], [s * 1.6 + x + 0.5, 0.3, half + 0.37 + 0.05 * i], "parchment", { rot: [0, 0, (i - 1) * 6], origin: [s * 1.6 + x + 0.25, 0.3, half + 0.35] })),
      ] : []),
    ];
  };

  const arm = (s, a) => joint([s * 6.4, 8, 0], { name: "arm", rot: a.sh, children: [
    P("upperarm", [-1.4, -4.8, -1.4], [1.4, 0, 1.4], "joint"),
    P("rerebrace", [-1.65, -4.4, -1.65], [1.65, -0.6, 1.65]),
    ...drum("elbow", [0, -5.6, 0], 1.55, 3.1, "joint"),
    P("elbowguard", [-1.2, -6.5, -2.1], [1.2, -4.7, -1]),
    joint([0, -5.6, 0], { name: "forearmjoint", rot: a.el, children: [
      P("forearm", [-1.45, -5.1, -1.45], [1.45, 0, 1.45]),
      P("vambrace", [-1.8, -5, -1.8], [1.8, -1.5, 1.8]),
      P("cuff", [-1.95, -5.4, -1.95], [1.95, -4.8, 1.95]),
      P("fist", [-1.45, -7.7, -1.5], [1.45, -5.4, 1.5], "joint"),
      P("handplate", [s * 1.3, -7.2, -1.55], [s * 1.8, -5.4, 1.55]),
      ...[-1.12, -0.38, 0.36, 1.1].map((z) => P("finger", [s * -1.65, -7.95, z - 0.31], [s * 1.6, -7, z + 0.31])),
      ...(a.hold ?? []),
    ] }),
  ] });

  const leg = (s, l) => joint([s * 2.2, -0.6, 0], { name: "leg", rot: l.hip, children: [
    P("thighcore", [-1.5, -7, -1.6], [1.5, 0, 1.6], "joint"),
    P("thigh", [-1.85, -5.6, -1.95], [1.85, -0.2, 1.95]),
    joint([0, -7, 0], { name: "knee", rot: l.knee, children: [
      ...drum("kneejoint", [0, 0, 0], 1.8, 3.2, "joint"),
      P("kneepad", [-1.6, -1.3, 1.2], [1.6, 1.5, 2.6]),
      P("kneerim", [-1.85, -1.75, 1], [1.85, -1.1, 2.75]),
      P("shin", [-1.7, -7, -1.75], [1.7, -0.9, 1.75]),
      P("greave", [-2.05, -6.6, -2.1], [2.05, -3.2, 2.1]),
      P("shinridge", [-0.5, -6.4, 2], [0.5, -1.5, 2.45]),
      joint([0, -7, 0], { name: "ankle", rot: l.foot ?? [0, 0, 0], children: [
        P("boot", [-1.8, -1.7, -2.1], [1.8, 0.3, 1.7]),
        P("toecap", [-1.95, -1.7, 1.4], [1.95, -0.3, 3.9]),
        P("instep", [-1.3, -0.5, 1.2], [1.3, 0.1, 2.7]),
        P("sole", [-2.1, -2.2, -2.4], [2.1, -1.6, 4.1], "joint"),
      ] }),
    ] }),
  ] });

  // The chest emblem, the mod's own: a cut stone between two stepped wings.
  const emblem = () => [
    P("emblemstone", [-0.6, -0.6, 0], [0.6, 0.6, 0.5], "trim", { rot: [0, 0, 45] }),
    ...[-1, 1].flatMap((s) => [[0.55, 3.4, 0.35], [0, 2.7, 0.27], [-0.55, 1.9, 0.19]].map(([y, w, z]) => P("emblemwing", [s * 0.5, y - 0.22, 0], [s * w, y + 0.22, z], "trim"))),
  ];

  const torso = (pose) => joint([0, 1.2, 0], { name: "torso", rot: pose.torso, children: [
    P("abdomen", [-3.3, 0, -2.4], [3.3, 3.4, 2.4], "joint"),
    ...[0.5, 1.5, 2.5].map((y) => P("rib", [-2.6, y, 2.2], [2.6, y + 0.65, 2.75])),
    P("chestlow", [-3.9, 2.9, -2.9], [3.9, 5, 2.9]),
    P("chest", [-4.6, 4.8, -3.1], [4.6, 9, 3.1]),
    ...[-1, 1].map((s) => joint([0, 4.9, 3.2], { name: "breastplate", rot: [-7, s * 7, 0], children: [P("breastplate", [s * 0.12, 0, -0.6], [s * 4.3, 3.9, 0.6])] })),
    joint([0, 7, 3.4], { name: "emblem", rot: [-7, 0, 0], children: emblem() }),
    // The wound that killed it: a ragged hole through the lower chest plate.
    ...(pose.wound ? [[-1, -0.35, 1, 0.4, 14, 0], [-0.5, -0.7, 0.45, 0.75, -20, 0.02], [0.1, -0.3, 1.3, 0.15, -38, 0.04]].map(([x0, y0, x1, y1, turn, dz]) =>
      P("wound", [2.2 + x0, 3.95 + y0, 2.5], [2.2 + x1, 3.95 + y1, 2.96 + dz], "joint", { rot: [0, 0, turn] })) : []),
    // The gorget: a raised ring the helmet sits down into.
    P("collar", [-2.9, 8.7, -2.6], [2.9, 9.5, 2.5]),
    P("gorgetfront", [-2.5, 9.2, 2], [2.5, 9.75, 2.75]),
    ...[-1, 1].map((s) => P("gorget", [s * 2.4, 9.3, -2.5], [s * 3.05, 10.1, 2.4])),
    P("gorgetback", [-2.8, 9.3, -2.9], [2.8, 10.8, -2.3]),
    // The power pack: a block, a cowl across its top with dark workings showing, and a round exhaust at each end of the cowl.
    P("pack", [-3.2, 3.4, -6.4], [3.2, 9.4, -3]),
    P("packspine", [-1.2, 2.9, -6.9], [1.2, 8.6, -6]),
    ...[-1, 1].map((s) => P("packvent", [s * 1.6, 4.4, -6.55], [s * 2.8, 7.6, -6.3], "joint")),
    ...drum("packworks", [0, 11.1, -5.1], 1.35, 6.4, "joint"),
    P("packcowl", [-2.2, 11.5, -6.7], [2.2, 13, -3.6]),
    ...[-1.75, 1.75].map((x) => P("packclamp", [x - 0.45, 9.2, -6.8], [x + 0.45, 12, -3.5])),
    ...[-1, 1].flatMap((s) => [...drum("exhaustneck", [s * 3, 11.1, -5.1], 1.55, 0.8, "plate"), ...ball("exhaust", [s * 4.7, 11.1, -5.1], 1.75, "plate")]),
    joint([0, 9.3, 0.4], { name: "head", rot: pose.head, children: helmet() }),
    ...[[1, pose.armE], [-1, pose.armW]].flatMap(([s, a]) => [
      joint([s * 6.1, 8.4, 0], { name: "pauldron", rot: a.pad ?? [0, 0, s * 8], children: pauldron(s, s < 0 && pose.seal) }), arm(s, a)]),
  ] });

  /** Pose: { torso, head, armE, armW: { sh, el, hold, pad }, legE, legW: { hip, knee, foot }, seal, wound }, turns in degrees. `hold` is
   * a list of elements in the hand's frame (the hand is at 0, -7, 0 of the forearm, which points along -y); `pad` turns the shoulder plate. */
  return (pose) => [
    P("pelvis", [-3.6, -1, -2.5], [3.6, 0.6, 2.5], "joint"),
    P("belt", [-3.8, 0.4, -2.7], [3.8, 1.5, 2.7]),
    P("buckle", [-0.9, 0.2, 2.6], [0.9, 1.7, 3.1], "trim"),
    P("codpiece", [-1.2, -1.8, 1.5], [1.2, 0.4, 2.9]),
    ...[-1, 1].map((s) => P("hipplate", [s * 3.5, -1.8, -1.7], [s * 4.15, 0.9, 1.7])),
    torso(pose), leg(1, pose.legE), leg(-1, pose.legW),
  ];
}
