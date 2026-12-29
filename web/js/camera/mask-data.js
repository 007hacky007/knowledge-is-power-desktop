// Loads one character's mask (art/masks/<AVATAR>.json, its geometry and its
// pictures): { doc, bin, images }. The same object can be posted to another
// window (blobs instead of decoded pictures, see maskParts / decodeMask).

export async function maskParts(path, { fetch: get = globalThis.fetch.bind(globalThis) } = {}) {
  const load = async (p) => {
    const r = await get(p);
    if (!r.ok) throw new Error(`mask file ${p}: ${r.status}`);
    return r;
  };
  const doc = await (await load(path)).json();
  const paths = new Set([doc.lut, doc.vignette && doc.vignette.texture, ...doc.items.map((i) => i.texture)].filter(Boolean));
  const [bin, ...blobs] = await Promise.all([load(doc.bin).then((r) => r.arrayBuffer()), ...[...paths].map((p) => load(p).then((r) => r.blob()))]);
  return { doc, bin, pictures: [...paths].map((p, i) => [p, blobs[i]]) };
}

export async function decodeMask({ doc, bin, pictures }, { createImageBitmap: decode = globalThis.createImageBitmap.bind(globalThis) } = {}) {
  const images = new Map(await Promise.all(pictures.map(async ([p, blob]) =>
    [p, await decode(blob, { premultiplyAlpha: 'none', colorSpaceConversion: 'none' })])));
  return { doc, bin, images };
}
