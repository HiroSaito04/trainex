TRAINEX homepage showcase — fast loading / concealed geometry removal
Apply from the TRAINEX root, over the previous showcase-overlap patch.
PowerShell:
  Expand-Archive -Path "$HOME\Downloads\trainex-showcase-fast-load-patch.zip" -DestinationPath "." -Force
  npm run dev

Changes:
- Removes 594 opaque leaf meshes below the cab glazing which passed a conservative
  multi-direction ray-occlusion test against retained opaque cab shell/dashboard geometry.
  Transparent glazing never acted as a blocker. All uncertain objects were retained.
- Retains the exterior, glazing, roof, underframe, cab shell, driver seat,
  passenger compartment and animated doors. Kept vertex/index/UV/normal/texture
  buffers were verified byte-for-byte. Equivalent material/mesh definitions share data.
- New TXB1 lossless packed gzip model is restored into standard GLB before loading.
  Packed transfer: 12,829,868 bytes vs 16,459,322 bytes previously.
  Source Blender and Unity assets are untouched.
- The HTML head starts the model request and streaming gzip decode immediately.
  React mounts the homepage underneath the existing first-visit splash and warms WebGL.
  The first splash can wait up to 12 seconds total for the showcase or a failure.
  Repeat visits do not force a splash, and use the browser asset cache.
- The previous overlap, camera, scroll and mobile behavior is retained.
- Older browsers or a failed packed request fall back to existing compact-v2 or original GLB.

Tests: exact SHA-256 round-trip using JavaScript decoder; preserved buffer checks;
JSX/JS syntax check. Ray sampling is conservative but not an exhaustive visibility proof.
Complete homepage/browser visual and cold-load timing tests have not been performed.
No Git commands or Unity rebuild required. Back up edited source files before replacement.
