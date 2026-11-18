// Makes icon.png (256x256): a 64x64 pixel-art picture scaled up 4x, nearest-neighbour.
// Same style as Adam's other mods: dithered dark-blue night sky, a few stars, bright pixel highlights.
// Run: node tools/icon/make_icon.js   (writes icon.png in the repo root)
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const N = 64, SCALE = 4;
const px = new Array(N * N).fill(null);
const hex = h => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
const set = (x, y, c) => { if (x >= 0 && y >= 0 && x < N && y < N) px[y * N + x] = typeof c === 'string' ? hex(c) : c; };
const get = (x, y) => px[y * N + x];
const bayer = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]];
const dither = (x, y, t) => t * 16 > bayer[y & 3][x & 3] + 0.5; // true = second colour

// Sky: three bands of navy, dithered between them.
const sky = ['#060a1c', '#0b1430', '#132044', '#1b2b57'];
for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
  const t = (y / (N - 1)) * (sky.length - 1);
  const i = Math.min(sky.length - 2, Math.floor(t));
  set(x, y, dither(x, y, t - i) ? sky[i + 1] : sky[i]);
}

// Stars.
const stars = [[5, 5], [13, 9], [27, 3], [40, 7], [57, 4], [50, 14], [9, 19], [60, 22], [34, 13], [3, 30], [58, 33]];
stars.forEach(([x, y], i) => set(x, y, i % 3 ? '#cdd6ff' : '#fff6cf'));
for (const [x, y] of [[57, 4], [13, 9]]) { set(x - 1, y, '#5a6aa8'); set(x + 1, y, '#5a6aa8'); set(x, y - 1, '#5a6aa8'); set(x, y + 1, '#5a6aa8'); }

// A soft glow (dithered) around a point.
function glow(cx, cy, r, inner, outer) {
  for (let y = cy - r; y <= cy + r; y++) for (let x = cx - r; x <= cx + r; x++) {
    const d = Math.hypot(x - cx, y - cy) / r;
    if (d > 1) continue;
    const t = 1 - d;
    if (dither(x, y, t * 0.9)) set(x, y, t > 0.55 ? inner : outer);
  }
}

// Floor.
for (let y = 56; y < N; y++) for (let x = 0; x < N; x++) set(x, y, dither(x, y, (y - 56) / 8) ? '#05070f' : '#0c1124');
for (let x = 0; x < N; x++) set(x, 56, '#1d2747');

// Glows first, so the figures draw over them.
glow(25, 18, 13, '#7a4a1e', '#3a2a2a');
glow(48, 31, 14, '#6e5420', '#2a2a3a');

// ---- The keeper ----
const coat = '#151826', coatHi = '#2b3252', coatLo = '#0b0d16';
// Coat: wide at the hem (y 55) narrowing to the shoulders (y 30).
for (let y = 30; y <= 55; y++) {
  const half = Math.round(5 + (y - 30) * 0.36);
  for (let x = 25 - half; x <= 25 + half; x++) set(x, y, coat);
  set(25 - half, y, coatHi);                       // rim light from the lantern
  if (y > 33) set(25 - half + 1, y, dither(25 - half + 1, y, 0.5) ? coatHi : coat);
  set(25 + half, y, coatLo);
}
for (let x = 18; x <= 32; x++) set(x, 30, coat);    // shoulders
for (let x = 19; x <= 31; x++) set(x, 29, coat);
for (let y = 34; y <= 54; y++) set(25, y, coatLo); // front seam
[37, 41, 45, 49].forEach(y => set(26, y, '#d6a54a')); // brass buttons
for (let x = 18; x <= 32; x++) if (x !== 25) set(x, 44, '#3a2414'); // belt
set(25, 44, '#f0c060');
// Scarf.
for (let x = 21; x <= 29; x++) set(x, 28, '#7a1410');
for (let y = 29; y <= 33; y++) set(28, y, '#7a1410');
set(27, 28, '#b8261c');
// Arms hanging down, pale fingers.
for (let y = 31; y <= 46; y++) { set(17, y, coat); set(16, y, y > 33 ? coatHi : coat); set(33, y, coat); set(34, y, coatLo); }
for (const x of [16, 17]) { set(x, 47, '#a9a59a'); set(x, 48, '#8c887e'); }
for (const x of [33, 34]) { set(x, 47, '#a9a59a'); set(x, 48, '#8c887e'); }
// Neck.
set(25, 27, '#3a3a44'); set(25, 26, '#3a3a44');

// Lantern head: iron frame, warm flame, two dark eyes.
const iron = '#3b3b46', ironHi = '#6a6a78';
for (let y = 13; y <= 25; y++) for (let x = 19; x <= 31; x++) {
  const edge = x === 19 || x === 31 || y === 13 || y === 25;
  if (edge) set(x, y, iron);
  else {
    const d = Math.hypot(x - 25, y - 19.5) / 6.5;
    set(x, y, d < 0.35 ? '#fff4c2' : d < 0.65 ? '#ffc35a' : d < 0.95 ? '#e08a2a' : '#a8561c');
  }
}
for (let y = 14; y <= 24; y++) { set(22, y, iron); set(28, y, iron); } // window bars
for (let x = 18; x <= 32; x++) { set(x, 12, iron); set(x, 26, iron); }
for (let x = 18; x <= 32; x++) set(x, 12, x < 25 ? ironHi : iron);
// Roof and ring.
for (let r = 0; r < 4; r++) for (let x = 20 + r * 1; x <= 30 - r * 1; x++) set(x, 11 - r, r === 0 ? ironHi : iron);
set(25, 7, '#d6a54a'); set(24, 6, iron); set(26, 6, iron); set(24, 5, iron); set(26, 5, iron); set(25, 4, iron);
// Eyes.
set(24, 19, '#120804'); set(24, 20, '#120804'); set(26, 19, '#120804'); set(26, 20, '#120804');
set(25, 22, '#fff9e0'); // a bright highlight in the flame

// ---- The crucifix, glowing ----
const gold = '#ffc84a', goldHi = '#fff2b0', goldLo = '#a8701c', wood = '#4a2a14', woodHi = '#6b3e1e';
for (let y = 20; y <= 44; y++) for (let x = 46; x <= 50; x++) set(x, y, x === 46 ? woodHi : wood);
for (let y = 26; y <= 30; y++) for (let x = 40; x <= 56; x++) set(x, y, y === 26 ? woodHi : wood);
// Gold caps and inlay.
for (let x = 45; x <= 51; x++) { set(x, 19, goldHi); set(x, 20, gold); set(x, 44, gold); set(x, 45, goldLo); }
for (let y = 25; y <= 31; y++) { set(39, y, gold); set(40, y, y === 25 ? goldHi : gold); set(56, y, gold); set(57, y, goldLo); }
for (let y = 22; y <= 42; y++) set(48, y, y % 4 === 0 ? goldHi : gold);
for (let x = 42; x <= 54; x++) set(x, 28, x % 4 === 0 ? goldHi : gold);
// The stone in the middle.
set(48, 28, '#ffffff'); set(47, 28, goldHi); set(49, 28, goldHi); set(48, 27, goldHi); set(48, 29, goldHi);
// Sparkles.
for (const [x, y] of [[42, 18], [55, 40], [37, 35], [58, 21]]) { set(x, y, goldHi); set(x - 1, y, goldLo); set(x + 1, y, goldLo); set(x, y - 1, goldLo); set(x, y + 1, goldLo); }

// ---- Write the PNG ----
const W = N * SCALE;
const raw = Buffer.alloc((W * 4 + 1) * W);
for (let y = 0; y < W; y++) {
  raw[y * (W * 4 + 1)] = 0;
  for (let x = 0; x < W; x++) {
    const c = get(Math.floor(x / SCALE), Math.floor(y / SCALE)) || [0, 0, 0];
    const o = y * (W * 4 + 1) + 1 + x * 4;
    raw[o] = c[0]; raw[o + 1] = c[1]; raw[o + 2] = c[2]; raw[o + 3] = 255;
  }
}
const crcTable = Array.from({ length: 256 }, (_, n) => { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; return c >>> 0; });
const crc = b => { let c = 0xffffffff; for (const v of b) c = crcTable[(c ^ v) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
const chunk = (type, data) => {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type), data]);
  const c = Buffer.alloc(4); c.writeUInt32BE(crc(td));
  return Buffer.concat([len, td, c]);
};
const ihdr = Buffer.alloc(13);
ihdr.writeUInt32BE(W, 0); ihdr.writeUInt32BE(W, 4); ihdr[8] = 8; ihdr[9] = 6; ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
const png = Buffer.concat([
  Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
  chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0)),
]);
const out = path.join(__dirname, '..', '..', 'icon.png');
fs.writeFileSync(out, png);
console.log('wrote ' + out + ' (' + png.length + ' bytes)');
