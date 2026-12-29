import test from "node:test";
import assert from "node:assert/strict";
import { lookVector, createLookPad } from "../src/components/simulation/mobileLookPad.js";

test("joystick deadzone, gradual center and normalized edge", () => {
  assert.equal(lookVector(0.14,0,0,0,1).x,0);
  const mid=lookVector(.5,0,0,0,1).x;
  assert.ok(mid>.2 && mid<.3);
  const edge=lookVector(4,4,0,0,1);
  assert.ok(Math.abs(Math.hypot(edge.x,edge.y)-1)<1e-10);
  assert.deepEqual(lookVector(NaN,0,0,0,1),{x:0,y:0,dx:0,dy:0});
});

function simulate(hz) {
  let callback, id=0, total=0, messages=0;
  const pad=createLookPad({
    send: v=>{total+=v.x; messages++;},
    requestFrame: fn=>{callback=fn;return ++id;},
    cancelFrame: ()=>{callback=null;}
  });
  const rect={left:0,top:0,width:100,height:100};
  assert.equal(pad.start(1,83,50,rect),true);
  assert.equal(pad.start(2,83,50,rect),false);
  for(let i=0;i<=hz;i++)callback(i*1000/hz);
  assert.equal(pad.end(1),true);
  assert.equal(callback,null);
  assert.equal(pad.pointer,null);
  return {total,messages};
}
test("full deflection is 180 CSS pixels per second at 30, 60 and 120 Hz",()=>{
  for(const hz of [30,60,120]) {
    const {total,messages}=simulate(hz);
    assert.ok(Math.abs(total-180)<1e-7);
    assert.equal(messages,hz);
  }
});
test("frame stall capped, cancellation clears and restarts cleanly",()=>{
  let callback, sent=[];
  const pad=createLookPad({send:v=>sent.push(v),requestFrame:fn=>(callback=fn,1),cancelFrame:()=>{callback=null;}});
  const rect={left:0,top:0,width:100,height:100};
  pad.start(1,83,50,rect);callback(0);callback(1000);
  assert.ok(Math.abs(sent[0].x-9)<1e-8);
  pad.cancel();assert.equal(callback,null);
  pad.start(2,50,50,rect);callback(1100);callback(1200);
  assert.equal(sent.length,1);
  pad.cancel();
});
