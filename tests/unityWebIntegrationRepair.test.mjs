import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import {validateCommand} from '../packages/contracts/src/commands/commandSchema.js';
const read = name=>fs.readFileSync(new URL('../'+name, import.meta.url),'utf8');

test('Unity commands use the existing supported 3d source',()=>{
  const s=read('apps/web/src/components/simulation/UnityCabViewer.jsx');
  assert.match(s,/source:'3d'/);
  assert.doesNotMatch(s,/source:'unity-web(-ui)?'/);
  assert.equal(validateCommand({type:'MASTER_HANDLE_SET',value:'P2',source:'3d',sessionId:'trainex-test-session'}).valid,true);
});
test('Web viewer uses bounded Unity update rate and DPI',()=>{
  const s=read('apps/web/src/components/simulation/UnityCabViewer.jsx');
  assert.match(s,/devicePixelRatio:1/);
  assert.match(s,/setInterval\(flush,125\)/);
  assert.match(s,/id="trainex-unity-canvas"/);
});
test('Unity TMS retains original screen art and updates tiny textures',()=>{
  const s=read('unity/TRAINEX-Unity-Web/Assets/TRAINEX/Scene/Cabin/Runtime/TrainexTmsDisplay.cs');
  assert.match(s,/originalArt/);
  assert.match(s,/AddPatch/);
  assert.match(s,/unlitTemplate/);
  assert.doesNotMatch(s,/originalArt\.GetPixels32/);
});
test('Existing scene repair enables TMS without refreshing cabin or camera',()=>{
  const s=read('unity/TRAINEX-Unity-Web/Assets/TRAINEX/Model/Preservation/Editor/TrainexWebRepairTools.cs');
  assert.match(s,/screen\.createOverlay=true/);
  assert.match(s,/TMS_PANEL_Screen_01/);
  assert.match(s,/TMS_PANEL_Screen_02/);
  assert.doesNotMatch(s,/EditorSceneManager\.NewScene/);
  assert.doesNotMatch(s,/SetPositionAndRotation/);
});
test('Model optimization culls only distant environment renderers',()=>{
  const s=read('unity/TRAINEX-Unity-Web/Assets/TRAINEX/Optimization/Culling/Runtime/TrainexWebEnvironmentCuller.cs');
  assert.match(s,/StartsWith\("CUT_"/);
  assert.match(s,/StartsWith\("ENV_"/);
  assert.match(s,/maxObjectDimension/);
});
