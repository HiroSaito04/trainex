import { createReadStream as txCreateReadStream } from "node:fs";
import { stat as txStat, rm as txRm } from "node:fs/promises";
import txPath from "node:path";
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

// TRAINEX_UNITY_FILE_ROUTE_V1: generated WebGL files may change while Vite is running.
// Resolve from disk rather than allowing the SPA fallback to answer asset requests.
function trainexUnityFiles() {
  function install(server, root) {
    server.middlewares.use(async (req, res, next) => {
      if (req.method !== "GET" && req.method !== "HEAD") return next();
      const pathname = (req.url || "").split("?")[0];
      if (pathname !== "/unity/trainex-manifest.json" && !pathname.startsWith("/unity/trainex/Build/")) return next();
      const fail = (status, message) => {
        res.statusCode = status;
        res.setHeader("Content-Type", "text/plain; charset=utf-8");
        res.setHeader("Cache-Control", "no-store");
        res.end(req.method === "HEAD" ? undefined : message);
      };
      if (!root || !/^\/unity\/(?:trainex-manifest\.json|trainex\/Build\/[A-Za-z0-9_.-]+)$/.test(pathname) || pathname.endsWith("/.") || pathname.endsWith("/..")) {
        return fail(404, "Invalid TRAINEX build file path.");
      }
      const file = txPath.join(root, pathname.slice(1));
      let info;
      try { info = await txStat(file); }
      catch (error) {
        console.warn("[TRAINEX Unity files]", pathname, error.code);
        return fail(error.code === "ENOENT" || error.code === "ENOTDIR" ? 404 : 500, "TRAINEX build file unavailable: " + pathname);
      }
      if (!info.isFile()) return fail(404, "TRAINEX build file not found: " + pathname);
      const type = pathname.endsWith(".json") ? "application/json" : pathname.endsWith(".js") ? "text/javascript" : pathname.endsWith(".wasm") ? "application/wasm" : "application/octet-stream";
      res.setHeader("Content-Type", type);
      res.setHeader("Content-Length", String(info.size));
      res.setHeader("Cache-Control", "no-store");
      res.statusCode = 200;
      if (req.method === "HEAD") return res.end();
      const stream = txCreateReadStream(file);
      stream.on("error", error => {
        console.error("[TRAINEX Unity files] Read failed", pathname, error);
        if (!res.headersSent) { res.removeHeader("Content-Length"); fail(500, "Could not read TRAINEX build file."); }
        else res.destroy(error);
      });
      res.on("close", () => stream.destroy());
      stream.pipe(res);
    });
  }
  return {
    name: "trainex-unity-file-route",
    configureServer(server) { install(server, server.config.publicDir); },
    configurePreviewServer(server) { install(server, txPath.resolve(server.config.root, server.config.build.outDir)); },
  };
}

function trainexPruneUnusedPublicCopies() {
  let out;
  return {
    name: "trainex-prune-unused-public-copies",
    apply: "build",
    configResolved(config) { out = txPath.resolve(config.root,config.build.outDir); },
    async closeBundle() {
      // Keep source backups and all live/fallback model URLs. These three
      // files had no runtime references in the uploaded source.
      for (const file of ["models/trainex-showcase-cut.glb",
          "models/trainex-showcase-7c7a34e77001.glb.gz","trainex-cabin-preview.png"])
        await txRm(txPath.join(out,file),{force:true});
    }
  };
}
export default defineConfig({
  plugins: [trainexUnityFiles(), trainexPruneUnusedPublicCopies(), react(), tailwindcss()],
});
