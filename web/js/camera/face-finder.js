// Finds the face points in a picture or in live video, on the phone itself
// (MediaPipe Face Landmarker, Apache-2.0, put into vendor/face/ by
// pipeline.build_web). Loaded only when a mask is wanted; nothing is uploaded.

const BASE = new URL('../../vendor/face/', import.meta.url).href;

export async function createFaceFinder({ base = BASE } = {}) {
  const { FaceLandmarker } = await import(`${base}vision_bundle.mjs`);
  const files = { wasmLoaderPath: `${base}vision_wasm_internal.js`, wasmBinaryPath: `${base}vision_wasm_internal.wasm` };
  const make = (delegate) => FaceLandmarker.createFromOptions(files, {
    baseOptions: { modelAssetPath: `${base}face_landmarker.task`, delegate }, numFaces: 1, runningMode: 'VIDEO',
  });
  let finder;
  try { finder = await make('GPU'); } catch { finder = await make('CPU'); }
  let last = 0;
  return {
    // 478 points { x, y, z }, x and y 0..1 from the top left; null without a face
    find(image) {
      last = Math.max(last + 1, Math.round(performance.now()));
      const r = finder.detectForVideo(image, last);
      return (r.faceLandmarks && r.faceLandmarks[0]) || null;
    },
    close() { finder.close(); },
  };
}
