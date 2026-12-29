// Fits the masks' standard head to a detected face. Pure maths, runs in Node.
// Head space (pipeline/build_masks.py): x right in the picture, y up, z to the
// viewer. Camera space: the same axes with the camera in the origin, looking
// along -z with a 45 degree field of view over the square picture.

const TAN = Math.tan((45 / 2) * Math.PI / 180);
const MAX_DEPTH = 3;

// Named points of the standard head -> index of the same point in the detected face.
export const HEAD_POINTS = {
  Eye_R_Right: 33, Eye_R_Left: 133, Eye_L_Right: 362, Eye_L_Left: 263,
  Eye_R_TopRight: 160, Eye_R_TopLeft: 158, Eye_R_BottomRight: 144, Eye_R_BottomLeft: 153,
  Eye_L_TopRight: 385, Eye_L_TopLeft: 387, Eye_L_BottomRight: 380, Eye_L_BottomLeft: 373,
  Eye_Brow_R_Inner: 55, Eye_Brow_R_Outer: 46, Eye_Brow_L_Inner: 285, Eye_Brow_L_Outer: 276,
  Nose_Tip: 4, Nose_Bottom: 2, Nose_Right: 98, Nose_Left: 327,
  Mouth_Right: 61, Mouth_Left: 291, Mouth_TopCenter: 0, Mouth_BottomCenter: 17,
  Mouth_TopRight: 39, Mouth_TopLeft: 269, Mouth_BottomRight: 181, Mouth_BottomLeft: 405,
  Jaw_0: 152, Jaw_Right_2: 176, Jaw_Left_2: 400, Jaw_Right_4: 172, Jaw_Left_4: 397,
  Jaw_Right_6: 58, Jaw_Left_6: 288, Jaw_Right_8: 234, Jaw_Left_8: 454,
};
// The points that hardly move when the face does: they decide where the head is.
const STEADY = ['Eye_R_Right', 'Eye_R_Left', 'Eye_L_Right', 'Eye_L_Left', 'Eye_Brow_R_Inner', 'Eye_Brow_L_Inner',
  'Eye_Brow_R_Outer', 'Eye_Brow_L_Outer', 'Nose_Tip', 'Nose_Bottom', 'Nose_Right', 'Nose_Left', 'Jaw_Right_8', 'Jaw_Left_8',
  'Jaw_Right_6', 'Jaw_Left_6', 'Mouth_TopCenter'];

const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const mean = (list) => list.reduce((s, p) => [s[0] + p[0] / list.length, s[1] + p[1] / list.length, s[2] + p[2] / list.length], [0, 0, 0]);
const rot = (r, p) => [r[0] * p[0] + r[1] * p[1] + r[2] * p[2], r[3] * p[0] + r[4] * p[1] + r[5] * p[2], r[6] * p[0] + r[7] * p[1] + r[8] * p[2]];
const unrot = (r, p) => [r[0] * p[0] + r[3] * p[1] + r[6] * p[2], r[1] * p[0] + r[4] * p[1] + r[7] * p[2], r[2] * p[0] + r[5] * p[1] + r[8] * p[2]];

// Turn, size and place that bring `from` onto `to` (least squares, Horn's quaternion method).
export function similarity(from, to) {
  const a0 = mean(from);
  const b0 = mean(to);
  const s = [0, 0, 0, 0, 0, 0, 0, 0, 0];
  let na = 0;
  let nb = 0;
  from.forEach((p, k) => {
    const a = sub(p, a0);
    const b = sub(to[k], b0);
    for (let i = 0; i < 3; i++) { for (let j = 0; j < 3; j++) s[i * 3 + j] += a[i] * b[j]; na += a[i] * a[i]; nb += b[i] * b[i]; }
  });
  const [xx, xy, xz, yx, yy, yz, zx, zy, zz] = s;
  const m = [
    [xx + yy + zz, yz - zy, zx - xz, xy - yx],
    [yz - zy, xx - yy - zz, xy + yx, zx + xz],
    [zx - xz, xy + yx, yy - xx - zz, yz + zy],
    [xy - yx, zx + xz, yz + zy, zz - xx - yy],
  ];
  const shift = Math.sqrt(na * nb) * 1.8 + 1e-9; // makes the wanted eigenvalue the largest one
  let q = [1, 0.01, 0.02, 0.03];
  for (let n = 0; n < 200; n++) {
    const r = m.map((row, i) => row.reduce((v, x, j) => v + x * q[j], shift * q[i]));
    const len = Math.hypot(...r);
    q = r.map((x) => x / len);
  }
  const [w, x, y, z] = q;
  const r = [
    1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
    2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
    2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y),
  ];
  const scale = Math.sqrt(nb / na);
  const t = sub(b0, rot(r, a0).map((v) => v * scale));
  return { r, scale, t };
}

// points: detected face, x/y 0..1 from the top left of the square picture. head: named points of the standard head.
export function fitHead(points, head, adjust = null) {
  const seen = (i) => { const p = points[i]; return [p.x * 2 - 1, 1 - p.y * 2, -p.z * 2]; };
  const names = STEADY.filter((n) => head[n] && points[HEAD_POINTS[n]]);
  if (names.length < 6) return null;
  const s = similarity(names.map((n) => head[n]), names.map((n) => seen(HEAD_POINTS[n])));
  if (!(s.scale > 0.01)) return null;
  // the face as seen has `scale` half pictures per unit: that size belongs to this distance
  const depth = 1 / (s.scale * TAN);
  const near = Math.min(1, MAX_DEPTH / depth); // a small face far away still belongs in front of the painted background
  const a = { x: 0, y: 0, scale: 1, turn: 0, ...adjust };
  const c = Math.cos(a.turn);
  const d = Math.sin(a.turn);
  const r = [
    c * s.r[0] - d * s.r[3], c * s.r[1] - d * s.r[4], c * s.r[2] - d * s.r[5],
    d * s.r[0] + c * s.r[3], d * s.r[1] + c * s.r[4], d * s.r[2] + c * s.r[5],
    s.r[6], s.r[7], s.r[8],
  ];
  const k = a.scale * near;
  const place = [(s.t[0] + a.x) * depth * TAN, (s.t[1] + a.y) * depth * TAN, -depth].map((v) => v * near);
  const matrix = [
    r[0] * k, r[3] * k, r[6] * k, 0, r[1] * k, r[4] * k, r[7] * k, 0, r[2] * k, r[5] * k, r[8] * k, 0, ...place, 1,
  ];
  // a detected point back in head space (as flat as the detector saw it)
  const local = (i) => unrot(s.r, sub(seen(i), s.t).map((v) => v / s.scale));
  const moved = {};
  for (const [name, i] of Object.entries(HEAD_POINTS)) {
    if (head[name] && points[i]) {
      const p = local(i);
      moved[name] = [p[0] - head[name][0], p[1] - head[name][1], 0];
    }
  }
  return {
    matrix,
    moved,
    // where an attachment sits on this face: its usual place, moved along with the face points around it
    anchor(at, ids) {
      if (!ids.length) return at;
      const names2 = Object.keys(HEAD_POINTS).filter((n) => moved[n] && ids.includes(HEAD_POINTS[n]));
      if (!names2.length) return at;
      const m = mean(names2.map((n) => moved[n]));
      return [at[0] + m[0], at[1] + m[1], at[2]];
    },
  };
}

// For every paint vertex the face points around it and how much each one pulls.
export function paintWeights(verts, head) {
  const names = Object.keys(HEAD_POINTS).filter((n) => head[n]);
  const out = [];
  for (let v = 0; v < verts.length; v += 8) {
    const near = names.map((n) => {
      const d = (head[n][0] - verts[v]) ** 2 + (head[n][1] - verts[v + 1]) ** 2;
      return [n, 1 / (d * d + 1e-6)];
    }).sort((a, b) => b[1] - a[1]).slice(0, 6);
    const sum = near.reduce((s, x) => s + x[1], 0);
    out.push(near.map(([n, w]) => [n, w / sum]));
  }
  return out;
}

export function paintOffsets(verts, weights, fit) {
  const out = new Float32Array(verts);
  weights.forEach((near, i) => {
    for (const [name, w] of near) {
      const m = fit.moved[name];
      if (m) { out[i * 8] += m[0] * w; out[i * 8 + 1] += m[1] * w; }
    }
  });
  return out;
}

// Stand-in for a detected face: the standard head, straight, in the middle of the picture.
export function defaultPoints(head, size = 0.72) {
  const points = Array.from({ length: 478 }, () => ({ x: 0.5, y: 0.5, z: 0 }));
  for (const [name, i] of Object.entries(HEAD_POINTS)) {
    const p = head[name];
    if (p) points[i] = { x: 0.5 + p[0] * size / 2, y: 0.42 - p[1] * size / 2, z: -p[2] * size / 2 };
  }
  return points;
}

// Finger movement on the photo -> adjust. Positions in picture halves (x right, y up). one: dragging, two: also size and turn.
export function moveAdjust(start, from, to) {
  const mid = (l) => [l.reduce((s, p) => s + p[0], 0) / l.length, l.reduce((s, p) => s + p[1], 0) / l.length];
  const a = mid(from);
  const b = mid(to);
  const next = { ...start, x: start.x + b[0] - a[0], y: start.y + b[1] - a[1] };
  if (from.length > 1 && to.length > 1) {
    const d0 = [from[1][0] - from[0][0], from[1][1] - from[0][1]];
    const d1 = [to[1][0] - to[0][0], to[1][1] - to[0][1]];
    const size = Math.hypot(...d0);
    if (size > 0.02) next.scale = Math.min(3, Math.max(0.3, start.scale * Math.hypot(...d1) / size));
    next.turn = start.turn + Math.atan2(d1[1], d1[0]) - Math.atan2(d0[1], d0[0]);
  }
  next.x = Math.min(1.5, Math.max(-1.5, next.x));
  next.y = Math.min(1.5, Math.max(-1.5, next.y));
  return next;
}
