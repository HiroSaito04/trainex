import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {DETENT_Y,DETENT_ROW_HEIGHT,DISPLAY_DETENTS,PART_BY_ID} from '../src/config/consoleParts.js';
import {masterDetentFromY} from '../src/core/cabGeometry.js';
const read=p=>readFileSync(new URL(p,import.meta.url),'utf8');
test('original grip and reverser groups retain stable IDs; 13 non-overlapping notch rows',()=>{
 const svg=read('../src/assets/TRAINEX-Driver-Cab-2D.svg');
 for(const id of ['master-original-base','master-handle-grip','reverser-original-art','original-control-art-261','original-control-art-382'])assert.ok(svg.includes(`id="${id}"`));
 for(let i=0;i<13;i++){assert.equal(masterDetentFromY(DETENT_Y[i]),DISPLAY_DETENTS[i]);if(i)assert.ok(Math.abs(DETENT_Y[i]-DETENT_Y[i-1]-DETENT_ROW_HEIGHT)<1e-9);}
 assert.equal(PART_BY_ID.reverser.command,null);
});
test('2D shared HUD is outside the scrollable scene and has its own safe-area positioning',()=>{
 const jsx=read('../src/components/CabViewer.jsx'),css=read('../src/styles/organizedCab.css');
 assert.match(jsx,/SessionOverlay mode="2d"/);
 assert.match(jsx,/height=\{DETENT_ROW_HEIGHT\}/);
 assert.match(css,/\.t2d-shared-stage\{\s*--hud-top:/);
 assert.match(css,/\.t2d-shared-stage>\.t3d-game-menu\{[\s\S]*?z-index:40/);
 assert.match(css,/\.t3d-menu-toggle\{[\s\S]*?pointer-events:auto/);
});
