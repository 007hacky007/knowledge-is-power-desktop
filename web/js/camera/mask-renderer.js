// Draws a character's selfie mask over a picture of a face (WebGL2): face
// paint that follows the face, hat, hair, glasses and beard as still 3D
// models, then the character's colour table and dark edge over everything.
// The data comes from the player's own app (pipeline/build_masks.py, format
// described there). Face points come from face-finder.js: 468+ points in the
// square picture, x and y 0..1 from the top left, z in the scale of x.

import { fitHead, paintOffsets, paintWeights } from './mask-fit.js';

const TAN = Math.tan((45 / 2) * Math.PI / 180); // the app's camera: 45 degrees
// Where the app attaches things on the standard head, and the face points that carry them along.
const ANCHORS = {
  head: { at: [0, 0, 0], points: [] },
  moustache: { at: [0, -0.4923, 0.0595], points: [2, 0, 164] },
  nose: { at: [0, -0.308, 0.153], points: [4, 1, 5] },
};
const BACKGROUND_Z = -5; // units in front of the camera

const VERT = `#version 300 es
layout(location=0) in vec3 aPos; layout(location=1) in vec3 aNormal; layout(location=2) in vec2 aUv;
uniform mat4 uModel; uniform vec3 uMove; uniform float uZoom;
out vec3 vNormal; out vec2 vUv; out vec3 vPos;
void main() {
  vec4 p = uModel * vec4(aPos + uMove, 1.0);
  vNormal = mat3(uModel) * aNormal; vUv = aUv; vPos = p.xyz;
  gl_Position = vec4(p.xy * uZoom, -p.z * 1.01005 - 0.20101, -p.z); // near 0.1, far 20
}`;
const FRAG = `#version 300 es
precision mediump float;
in vec3 vNormal; in vec2 vUv; in vec3 vPos;
uniform sampler2D uTex; uniform vec4 uColor; uniform vec4 uSpec; uniform vec3 uRim; uniform float uCutoff; uniform int uKind;
out vec4 color;
void main() {
  if (uKind == 0) { color = vec4(0.0); return; }
  vec4 c = texture(uTex, vUv) * uColor;
  if (uKind == 3) {
    if (uCutoff > 0.0 ? c.a < uCutoff : c.a < 0.01) discard;
    vec3 n = normalize(vNormal); vec3 v = normalize(-vPos);
    if (dot(n, v) < 0.0) n = -n;
    vec3 l = normalize(vec3(0.25, 0.55, 0.8));
    float s = pow(max(dot(n, normalize(l + v)), 0.0), 8.0 + uSpec.a * 120.0);
    c.rgb = c.rgb * (0.5 + 0.75 * max(dot(n, l), 0.0)) + uSpec.rgb * s * 0.18;
    if (uCutoff > 0.0) c.a = 1.0;
  }
  if (uKind == 4) { // coloured glass: brighter and denser towards the edge
    vec3 n = normalize(vNormal); vec3 v = normalize(-vPos);
    float f = pow(1.0 - abs(dot(n, v)), 2.0);
    float s = pow(max(dot(n, normalize(vec3(0.25, 0.55, 0.8) + v)), 0.0), 60.0);
    c = vec4(mix(uColor.rgb, uRim, f) + s * 0.25, texture(uTex, vUv).a * mix(0.68, 1.0, f));
  }
  color = c;
}`;
const FLAT_VERT = `#version 300 es
layout(location=0) in vec2 aPos; uniform vec4 uRect; uniform float uFlip; out vec2 vUv; out vec2 vScreen;
void main() {
  vScreen = aPos * 0.5 + 0.5;
  vec2 t = vec2(uFlip > 0.5 ? 1.0 - vScreen.x : vScreen.x, 1.0 - vScreen.y);
  vUv = uRect.xy + t * uRect.zw; gl_Position = vec4(aPos, 0.0, 1.0);
}`;
const COPY = `#version 300 es
precision mediump float; in vec2 vUv; in vec2 vScreen; uniform sampler2D uTex; out vec4 color;
void main() { color = vec4(texture(uTex, vUv).rgb, 1.0); }`;
const GRADE = `#version 300 es
precision highp float; in vec2 vUv; in vec2 vScreen;
uniform sampler2D uTex; uniform sampler2D uLut; uniform sampler2D uEdge; uniform vec4 uEdgeColor; uniform vec2 uHas; out vec4 color;
vec3 slice(float b, vec3 c) { return texture(uLut, vec2((b * 32.0 + 0.5 + c.r * 31.0) / 1024.0, (0.5 + (1.0 - c.g) * 31.0) / 32.0)).rgb; }
void main() {
  vec3 c = clamp(texture(uTex, vec2(vScreen.x, vScreen.y)).rgb, 0.0, 1.0);
  if (uHas.x > 0.5) { float b = c.b * 31.0; float f = floor(b); c = mix(slice(f, c), slice(min(f + 1.0, 31.0), c), b - f); }
  if (uHas.y > 0.5) c = mix(c, uEdgeColor.rgb, smoothstep(0.35, 1.25, 1.0 - texture(uEdge, 0.5 + (vec2(vScreen.x, 1.0 - vScreen.y) - 0.5) * 0.8).a) * uEdgeColor.a);
  color = vec4(c, 1.0);
}`;
const BACKDROP_SCALE = 1.5; // the painted backgrounds were made for a narrower picture

function program(gl, vs, fs) {
  const p = gl.createProgram();
  for (const [type, src] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) {
    const s = gl.createShader(type);
    gl.shaderSource(s, src);
    gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw new Error(`mask shader: ${gl.getShaderInfoLog(s)}`);
    gl.attachShader(p, s);
  }
  gl.linkProgram(p);
  if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(`mask shader: ${gl.getProgramInfoLog(p)}`);
  const at = {};
  const n = gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS);
  for (let i = 0; i < n; i++) { const u = gl.getActiveUniform(p, i).name; at[u] = gl.getUniformLocation(p, u); }
  return { p, at };
}

function texture(gl, image, clamp = false) {
  const t = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, t);
  if (image) gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, image);
  const wrap = clamp ? gl.CLAMP_TO_EDGE : gl.REPEAT;
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, wrap);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, wrap);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
  if (image && !clamp) gl.generateMipmap(gl.TEXTURE_2D);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, image && !clamp ? gl.LINEAR_MIPMAP_LINEAR : gl.LINEAR);
  return t;
}

const isWall = (item) => /Shell/.test(item.name); // the painted wall behind everything

// Drawing order: paint on the skin, then what hides things, solid parts, see-through parts, glass.
function layer(item) {
  if (item.kind === 'paint') return 0;
  if (item.kind === 'occluder') return 1;
  if (isWall(item)) return 1.5;
  if (item.kind === 'glass') return 4;
  if (item.anchor === 'background' || item.cutoff > 0 || /zwrite|scientist/.test(item.shader)) return 2;
  return 3;
}

// mask: { doc, bin (ArrayBuffer), images: Map(path -> image) } from mask-data.js
export function createMaskRenderer({ canvas, size = 512 }) {
  canvas.width = size;
  canvas.height = size;
  const gl = canvas.getContext('webgl2', { alpha: false, antialias: false, preserveDrawingBuffer: true, premultipliedAlpha: false });
  if (!gl) throw new Error('no WebGL2');
  const scene = program(gl, VERT, FRAG);
  const copy = program(gl, FLAT_VERT, COPY);
  const grade = program(gl, FLAT_VERT, GRADE);
  const quad = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, quad);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), gl.STATIC_DRAW);
  const flat = gl.createVertexArray();
  gl.bindVertexArray(flat);
  gl.enableVertexAttribArray(0);
  gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
  const source = texture(gl, null, true);
  // the scene is drawn smooth (4 samples), then resolved into a texture for the colour table
  const smooth = gl.createFramebuffer();
  gl.bindFramebuffer(gl.FRAMEBUFFER, smooth);
  const samples = Math.min(4, gl.getParameter(gl.MAX_SAMPLES));
  for (const [format, at] of [[gl.RGBA8, gl.COLOR_ATTACHMENT0], [gl.DEPTH_COMPONENT24, gl.DEPTH_ATTACHMENT]]) {
    const rb = gl.createRenderbuffer();
    gl.bindRenderbuffer(gl.RENDERBUFFER, rb);
    gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, format, size, size);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, at, gl.RENDERBUFFER, rb);
  }
  const resolved = gl.createFramebuffer();
  const picture = texture(gl, null, true);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, size, size, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
  gl.bindFramebuffer(gl.FRAMEBUFFER, resolved);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, picture, 0);

  let current = null;

  function drop() {
    if (!current) return;
    for (const t of current.textures.values()) gl.deleteTexture(t);
    for (const i of current.items) { gl.deleteVertexArray(i.vao); for (const b of i.buffers) gl.deleteBuffer(b); }
    current = null;
  }

  function setMask(mask) {
    drop();
    if (!mask) return;
    const { doc, bin, images } = mask;
    const textures = new Map();
    const plain = texture(gl, new ImageData(new Uint8ClampedArray([255, 255, 255, 255]), 1, 1), true);
    textures.set('', plain);
    const tex = (path, clamp) => {
      if (!path || !images.get(path)) return null;
      if (!textures.has(path)) textures.set(path, texture(gl, images.get(path), clamp));
      return textures.get(path);
    };
    const items = doc.items.map((item) => {
      const verts = new Float32Array(bin.slice(item.vertices[0], item.vertices[0] + item.vertices[1] * 32));
      const idx = new Uint32Array(bin.slice(item.indices[0], item.indices[0] + item.indices[1] * 4));
      const vao = gl.createVertexArray();
      gl.bindVertexArray(vao);
      const vb = gl.createBuffer();
      gl.bindBuffer(gl.ARRAY_BUFFER, vb);
      gl.bufferData(gl.ARRAY_BUFFER, verts, item.kind === 'paint' ? gl.DYNAMIC_DRAW : gl.STATIC_DRAW);
      [[0, 3, 0], [1, 3, 12], [2, 2, 24]].forEach(([loc, n, off]) => {
        gl.enableVertexAttribArray(loc);
        gl.vertexAttribPointer(loc, n, gl.FLOAT, false, 32, off);
      });
      const ib = gl.createBuffer();
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib);
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, idx, gl.STATIC_DRAW);
      return {
        ...item, vao, buffers: [vb, ib], count: idx.length, layer: layer(item), tex: tex(item.texture) || plain,
        verts, weights: item.kind === 'paint' ? paintWeights(verts, doc.points) : null,
      };
    }).sort((a, b) => a.layer - b.layer);
    current = { doc, items, textures, lut: tex(doc.lut, true), edge: doc.vignette ? tex(doc.vignette.texture, true) : null };
  }

  function drawItems(fit) {
    gl.useProgram(scene.p);
    gl.uniform1f(scene.at.uZoom, 1 / TAN);
    gl.uniform1i(scene.at.uTex, 0);
    gl.activeTexture(gl.TEXTURE0);
    gl.enable(gl.DEPTH_TEST);
    for (const item of current.items) {
      const back = item.anchor === 'background';
      const anchor = ANCHORS[item.anchor];
      const zoom = isWall(item) ? BACKDROP_SCALE : 1;
      const move = back ? [0, 0, 0] : fit.anchor(anchor.at, anchor.points);
      gl.uniformMatrix4fv(scene.at.uModel, false, back ? [zoom, 0, 0, 0, 0, zoom, 0, 0, 0, 0, 1, 0, 0, 0, BACKGROUND_Z, 1] : fit.matrix);
      gl.uniform3fv(scene.at.uMove, move);
      gl.bindVertexArray(item.vao);
      if (item.weights) {
        gl.bindBuffer(gl.ARRAY_BUFFER, item.buffers[0]);
        gl.bufferSubData(gl.ARRAY_BUFFER, 0, paintOffsets(item.verts, item.weights, fit));
      }
      const hides = item.kind === 'occluder';
      gl.colorMask(!hides, !hides, !hides, !hides);
      gl.depthMask(item.layer >= 1 && item.layer !== 3);
      gl.depthFunc(item.layer === 0 ? gl.ALWAYS : gl.LEQUAL);
      if (item.layer === 0) { gl.enable(gl.CULL_FACE); gl.cullFace(gl.BACK); } else gl.disable(gl.CULL_FACE);
      if (hides) gl.disable(gl.BLEND); else gl.enable(gl.BLEND);
      gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
      gl.bindTexture(gl.TEXTURE_2D, item.tex);
      gl.uniform4fv(scene.at.uColor, item.color.length === 4 ? item.color : [1, 1, 1, 1]);
      gl.uniform4f(scene.at.uSpec, ...(item.spec || [0, 0, 0]), item.shine || 0);
      gl.uniform1f(scene.at.uCutoff, item.cutoff || 0);
      gl.uniform1i(scene.at.uKind, hides ? 0 : item.kind === 'lit' ? 3 : item.kind === 'glass' ? 4 : 1);
      if (item.rim) gl.uniform3fv(scene.at.uRim, item.rim);
      gl.drawElements(gl.TRIANGLES, item.count, gl.UNSIGNED_INT, 0);
    }
    gl.colorMask(true, true, true, true);
    gl.depthMask(true);
    gl.disable(gl.CULL_FACE);
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
  }

  // image: video, picture or canvas; rect: { sx, sy, sw, sh, mirror } in its pixels; points: face points or null.
  // adjust: { x, y, scale, turn } moves the mask by hand. Returns whether the mask sits on a face.
  function draw(image, rect, points, adjust = null) {
    const w = image.videoWidth || image.naturalWidth || image.width;
    const h = image.videoHeight || image.naturalHeight || image.height;
    const fit = current && points && points.length >= 468 ? fitHead(points, current.doc.points, adjust) : null;
    gl.viewport(0, 0, size, size);
    gl.bindFramebuffer(gl.FRAMEBUFFER, smooth);
    gl.clearColor(0, 0, 0, 1);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, source);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, image);
    gl.useProgram(copy.p);
    gl.uniform1i(copy.at.uTex, 0);
    gl.uniform4f(copy.at.uRect, rect.sx / w, rect.sy / h, rect.sw / w, rect.sh / h);
    gl.uniform1f(copy.at.uFlip, rect.mirror ? 1 : 0);
    gl.bindVertexArray(flat);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    if (fit) drawItems(fit); // without a face only the colours change
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, smooth);
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, resolved);
    gl.blitFramebuffer(0, 0, size, size, 0, 0, size, size, gl.COLOR_BUFFER_BIT, gl.NEAREST);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.useProgram(grade.p);
    const v = (current && current.doc.vignette) || null;
    [['uTex', picture], ['uLut', current && current.lut], ['uEdge', current && current.edge]].forEach(([name, t], i) => {
      gl.activeTexture(gl.TEXTURE0 + i);
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.uniform1i(grade.at[name], i);
    });
    gl.uniform2f(grade.at.uHas, current && current.lut ? 1 : 0, current && current.edge ? 1 : 0);
    gl.uniform4f(grade.at.uEdgeColor, ...(v ? v.color.slice(0, 3) : [0, 0, 0]), v ? v.intensity : 0);
    gl.bindVertexArray(flat);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    return !!fit;
  }

  return { canvas, setMask, draw, destroy() { drop(); gl.getExtension('WEBGL_lose_context')?.loseContext(); } };
}
