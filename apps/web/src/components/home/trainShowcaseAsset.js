// Homepage-only, versioned train asset. Share an in-flight request across
// the splash screen, route mount, and React StrictMode effect replay.
const URL = import.meta.env.BASE_URL + "models/trainex-showcase-7c7a34e77001.glb.gz";
const CACHE = "trainex-showcase-v1";
let pending;

function validateGLB(bytes) {
  if (bytes.byteLength < 20) throw new Error("Truncated train model");
  const header = new DataView(bytes);
  if (header.getUint32(0, true) !== 0x46546c67 ||
      header.getUint32(4, true) !== 2 ||
      header.getUint32(8, true) !== bytes.byteLength) {
    throw new Error("Invalid GLB response");
  }
  return bytes;
}

async function decode(raw, compressed) {
  const magic = new Uint8Array(raw, 0, Math.min(2, raw.byteLength));
  if (compressed && magic[0] === 31 && magic[1] === 139) {
    if (typeof DecompressionStream !== "function") throw new Error("Gzip unavailable");
    return validateGLB(await new Response(
      new Blob([raw]).stream().pipeThrough(new DecompressionStream("gzip"))
    ).arrayBuffer());
  }
  return validateGLB(raw);
}

// Decode as the transfer arrives, rather than waiting for the entire gzip
// download before beginning decompression. Accept already-decoded GLB too.
async function decodeResponse(response, compressed) {
  if (!compressed || !response.body || typeof DecompressionStream !== "function") {
    const raw = await response.arrayBuffer();
    const magic = new Uint8Array(raw, 0, Math.min(2, raw.byteLength));
    return { bytes: await decode(raw, compressed), gzipped: magic[0] === 31 && magic[1] === 139 };
  }
  const reader = response.body.getReader();
  const chunks = [];
  let count = 0;
  while (count < 2) {
    const { value, done } = await reader.read();
    if (done) break;
    chunks.push(value); count += value.byteLength;
  }
  const prefix = new Uint8Array(count);
  let offset = 0;
  for (const chunk of chunks) { prefix.set(chunk, offset); offset += chunk.byteLength; }
  const gzipped = prefix[0] === 31 && prefix[1] === 139;
  const stream = new ReadableStream({
    start(controller) { controller.enqueue(prefix); },
    async pull(controller) {
      try {
        const { value, done } = await reader.read();
        if (done) controller.close(); else controller.enqueue(value);
      } catch (error) { controller.error(error); }
    },
    cancel(reason) { return reader.cancel(reason); }
  });
  const decoded = gzipped ? stream.pipeThrough(new DecompressionStream("gzip")) : stream;
  return { bytes: validateGLB(await new Response(decoded).arrayBuffer()), gzipped };
}

async function fetchAsset(url, compressed) {
  let store;
  // Persist the compact transfer, not a second 94 MB uncompressed copy.
  if (compressed && globalThis.caches) {
    try {
      store = await caches.open(CACHE);
      const hit = await store.match(url);
      if (hit) {
        try { return { bytes: (await decodeResponse(hit, true)).bytes, url }; }
        catch { await store.delete(url); }
      }
    } catch { /* private mode/quota: HTTP cache is still available */ }
  }
  const response = await fetch(url, { cache: "force-cache", priority: "high" });
  if (!response.ok) throw new Error(`Train model HTTP ${response.status}`);
  const copy = store && compressed ? response.clone() : null;
  let decoded;
  try { decoded = await decodeResponse(response, compressed); }
  catch (error) { copy?.body?.cancel().catch(() => {}); throw error; }
  const { bytes, gzipped } = decoded;
  if (copy && gzipped) {
    // Cache only a successfully decoded, validated transfer.
    store.put(url, copy).catch(() => {});
  } else if (copy) { copy.body?.cancel().catch(() => {}); }
  return { bytes, url };
}

export function loadPlainTrainAsset() {
  return fetchAsset(URL.replace(/\.gz$/, ""), false);
}

export function preloadTrainAsset() {
  if (!pending) {
    const task = typeof DecompressionStream === "function"
      ? fetchAsset(URL, true).catch(error => {
          console.warn("Compressed train asset unavailable; using GLB", error);
          return loadPlainTrainAsset();
        })
      : loadPlainTrainAsset();
    pending = task;
    // A prefetch can run before the homepage mounts; avoid an unhandled
    // rejection and let a later mount retry a failed request.
    task.catch(() => { if (pending === task) pending = undefined; });
  }
  return pending;
}

export function releaseTrainAsset(task) {
  // Drop the decoded byte buffer after the live consumer has parsed it.
  // The browser's compressed cache persists across visits.
  if (pending === task) pending = undefined;
}

// HomePage is statically imported by App, even while the first splash shows.
// Never warm the large train asset on simulator/learning-only entry routes.
if (typeof window !== "undefined") {
  const base = import.meta.env.BASE_URL;
  if (location.pathname === base || location.pathname === base.replace(/\/$/, "")) {
    preloadTrainAsset();
  }
}
