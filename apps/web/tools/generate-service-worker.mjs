/**
 * TRAINEX PWA offline precache generator.
 * Runs after Vite has produced dist/ so the list includes the actual hashed JS,
 * CSS, SVG, GLB cabin, textures, local lesson assets, and app icons.
 * No extra dependencies or changes to the simulator architecture are needed.
 */
import { readdir, readFile, writeFile } from "node:fs/promises";
import { createHash } from "node:crypto";
import path from "node:path";
import { fileURLToPath } from "node:url";

const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const distDir = path.join(webDir, "dist");

async function walk(dir) {
  const entries = await readdir(dir, { withFileTypes: true });
  const files = [];
  for (const entry of entries) {
    const file = path.join(dir, entry.name);
    if (entry.isDirectory()) files.push(...(await walk(file)));
    else if (
      entry.isFile() &&
      !entry.name.startsWith(".") &&
      entry.name !== "sw.js" &&
      !entry.name.endsWith(".map")
    ) {
      files.push(file);
    }
  }
  return files;
}

const files = (await walk(distDir))
  .filter((file) => {
    const relative = path.relative(distDir, file).split(path.sep).join("/");
    // TRAINEX_CABIN_NO_DUPLICATE_PRECACHE_V1
    // Unity owns its large simulator data cache. Keep it out of the app-shell cache.
    return !relative.startsWith("unity/") && !/^models\/trainex-showcase[^/]*\.glb(?:\.gz)?$/i.test(relative);
  })
  .sort();
const cacheUrls = files.map(file => "/" + path.relative(distDir, file).split(path.sep).join("/"));
const assetHashes = Object.fromEntries(await Promise.all(files.map(async (file, index) =>
  [cacheUrls[index], createHash("sha256").update(await readFile(file)).digest("hex")])));

const fingerprint = createHash("sha256");
for (const file of files) {
  fingerprint.update(path.relative(distDir, file));
  fingerprint.update(assetHashes["/" + path.relative(distDir, file).split(path.sep).join("/")]);
}
const revision = fingerprint.digest("hex").slice(0, 16);

const serviceWorker = `/* Generated automatically by tools/generate-service-worker.mjs. */
const CACHE_NAME = "trainex-precache-${revision}-offline-v3";
const CACHE_PREFIX = "trainex-precache-";
const PRECACHE_URLS = ${JSON.stringify(cacheUrls, null, 2)};
const PRECACHE_PATHS = new Set(PRECACHE_URLS);
const ASSET_HASHES = ${JSON.stringify(assetHashes)};
const HASH_INDEX = "/__trainex_offline_hash_index__";

self.addEventListener("install", (event) => {
  event.waitUntil((async () => {
    const cache = await caches.open(CACHE_NAME);
    // Reuse unchanged bytes from the previous completed shell rather than
    // redownloading every image, audio clip and lesson after an app update.
    const previous = [];
    for (const key of await caches.keys()) {
      if (!key.startsWith(CACHE_PREFIX) || key === CACHE_NAME) continue;
      const old = await caches.open(key);
      const index = await old.match(HASH_INDEX);
      if (index) { try { previous.push({old, hashes:await index.json()}); } catch {} }
    }
    let cursor = 0;
    async function copyOrFetch() {
      while (cursor < PRECACHE_URLS.length) {
        const url = PRECACHE_URLS[cursor++];
        let response;
        for (const {old,hashes} of previous) {
          if (hashes[url] !== ASSET_HASHES[url]) continue;
          response = await old.match(url);
          if (response) break;
        }
        if (!response) response = await fetch(url, {cache:"reload"});
        if (!response.ok || (url !== "/index.html" && /text\\/html/i.test(response.headers.get("Content-Type") || "")))
          throw new Error("Offline asset unavailable: " + url);
        await cache.put(url,response);
      }
    }
    await Promise.all(Array.from({length:4},copyOrFetch));
    await cache.put(HASH_INDEX,new Response(JSON.stringify(ASSET_HASHES),{headers:{"Content-Type":"application/json"}}));
    // Let old tabs finish with their original shell; activate on normal worker lifecycle.
  })());
});

self.addEventListener("activate", (event) => {
  event.waitUntil((async () => {
    const keys = await caches.keys();
    await Promise.all(keys.filter((key) => key.startsWith(CACHE_PREFIX) && key !== CACHE_NAME)
      .map((key) => caches.delete(key)));
    await self.clients.claim();
  })());
});

self.addEventListener("message", (event) => {
  if (event.data === "TRAINEX_SAVED_ROUTE_CHECK")
    event.ports[0]?.postMessage("TRAINEX_SAVED_ROUTE_V1");
  if (event.data === "TRAINEX_SAVED_ROUTE_CHECK_V2")
    event.ports[0]?.postMessage("TRAINEX_SAVED_ROUTE_V2");
  if (event.data === "TRAINEX_OFFLINE_SHELL_CHECK_V1") {
    event.waitUntil((async () => {
      let ready = false;
      try {
        const cache = await caches.open(CACHE_NAME);
        const keys = new Set((await cache.keys()).map(request => new URL(request.url).pathname));
        ready = keys.has(HASH_INDEX) && PRECACHE_URLS.every(url => keys.has(new URL(url, self.location.origin).pathname));
      } catch {}
      event.ports[0]?.postMessage({type:"TRAINEX_OFFLINE_SHELL_V1", ready});
    })());
  }
});

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin || url.pathname === "/sw.js") return;
  // Versioned, explicitly opted-in reads of the user's existing download cache.
  // Never fall through to the network when a saved file has been evicted.
  if ((url.pathname.startsWith("/unity/trainex/Build/") || url.pathname.startsWith("/unity/trainex-mobile/Build/")) && url.searchParams.get("trainexSaved")==="1") {
    event.respondWith((async () => {
      const build = url.searchParams.get("trainexBuild");
      if (!/^[a-f0-9]{64}$/.test(build || "")) return new Response("Invalid saved build", {status:400});
      url.searchParams.delete("trainexSaved");
      const cache = await caches.open("trainex-unity-download-v1-"+build);
      const hit = await cache.match(url.href);
      return hit || new Response("Saved simulator file missing", {status:404});
    })());
    return;
  }
  // Bypass app-shell caching and SPA fallback for ordinary Unity requests.
  if (url.pathname.startsWith("/unity/") || url.pathname.startsWith("/models/trainex-showcase")) return;

  // Important: <object data="...svg"> may be requested as a document NAVIGATION.
  // An SVG asset must be served from its own cache entry, not replaced by the
  // index.html SPA fallback. Handle ALL known static resources first.
  if (PRECACHE_PATHS.has(url.pathname) && url.pathname !== "/" && url.pathname !== "/index.html") {
    event.respondWith((async () => {
      const cached = await (await caches.open(CACHE_NAME)).match(url.pathname);
      // Media elements can request byte ranges, including while offline.
      const range = request.headers.get("range");
      if (cached && range && url.pathname.startsWith("/audio/")) {
        const match = /^bytes=(\\d*)-(\\d*)$/i.exec(range);
        const bytes = await cached.arrayBuffer();
        const total = bytes.byteLength;
        let start = match && match[1] ? Number(match[1]) : 0;
        let end = match && match[2] ? Number(match[2]) : total - 1;
        if (match && !match[1] && match[2]) {
          start = Math.max(0, total - Number(match[2]));
          end = total - 1;
        }
        end = Math.min(end, total - 1);
        if (!match || (!match[1] && !match[2]) || start >= total || start > end) {
          return new Response(null, {status:416, headers:{"Content-Range":"bytes */"+total}});
        }
        return new Response(bytes.slice(start, end + 1), {
          status:206,
          headers:{
            "Content-Type":cached.headers.get("Content-Type") || "audio/wav",
            "Content-Range":"bytes "+start+"-"+end+"/"+total,
            "Content-Length":String(end-start+1),
            "Accept-Ranges":"bytes"
          }
        });
      }
      return cached || fetch(request);
    })());
    return;
  }

  if (request.mode === "navigate") {
    // TRAINEX_OFFLINE_SHELL_V3: serve a coherent app version, online or offline.
    // A newer worker installs independently; never mix a fresh index with old JS.
    event.respondWith((async () => {
      const cache = await caches.open(CACHE_NAME);
      const shell = await cache.match("/index.html");
      if (shell) return shell;
      try {
        return await fetch(request);
      } catch (error) {
        return new Response("TRAINEX is unavailable offline until its files have been saved. Reconnect and open the website once.",
          { status: 503, headers: { "Content-Type": "text/plain" } });
      }
    })());
    return;
  }

  if (url.pathname === "/index.html") {
    event.respondWith((async () => (await (await caches.open(CACHE_NAME)).match("/index.html")) || fetch(request))());
  }
});
`;

await writeFile(path.join(distDir, "sw.js"), serviceWorker, "utf8");
console.log(
  `TRAINEX offline service worker: ${cacheUrls.length} paths precached (${revision}).`,
);
