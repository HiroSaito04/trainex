TRAINEX homepage showcase – overlap and faster loading
Apply in the local trainex project root:
  Expand-Archive -Path "$HOME\Downloads\trainex-showcase-overlap-patch.zip" -DestinationPath "." -Force
Then restart npm run dev and refresh the browser.

Files replaced: apps/web/index.html, apps/web/src/components/home/TrainShowcase.jsx,
TrainShowcase.css, trainShowcaseAsset.js.
New asset: apps/web/public/models/trainex-showcase-compact-v2.glb.gz.
Keep the old plain GLB: it is the compatibility fallback if gzip streaming fails.
No Git or Unity rebuild needed.

Changes:
- Fixed camera perspective, opaque angled departures with geometric frustum exit;
  short end fade retained only within 10 degrees of head-on.
- Sticky canvas can overlap the next section; the background and text are clipped
  at the next section's top and the canvas stops intercepting clicks while overlapping.
- Train hidden by the end of the runway and when the next section reaches the header.
- Desktop overlap: 58% of showcase height; mobile: 43%.
- Lossless compaction of identical geometry buffers and already-hidden meshes:
  compressed asset 24,990,474 -> 16,459,322 bytes.
- Render pixel ratio capped at 2 desktop, 1.5 mobile.
- Existing forward return behavior and model interaction preserved.

The patch is based on the previous PowerShell replacement and uploaded web source.
Keep a backup of the replaced files if you have made local changes.
