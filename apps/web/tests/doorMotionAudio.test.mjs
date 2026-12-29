import test from "node:test";
import assert from "node:assert/strict";
import { audioService } from "../src/services/audioService.js";

test("mechanical door effects follow both door states independently of PA", async () => {
  const media = [];
  class FakeAudio {
    constructor(src) { this.src = src; this.paused = true; this.currentTime = 0; this.playbackRate = 1; this.preservesPitch = true; this.readyState = 4; this.listeners = {}; this.audiblePlays = 0; media.push(this); }
    addEventListener(type, fn) { this.listeners[type] = fn; }
    play() { this.paused = false; if (!this.muted) this.audiblePlays++; return Promise.resolve(); }
    pause() { this.paused = true; }
  }
  const oldAudio = globalThis.Audio, oldWindow = globalThis.window;
  globalThis.Audio = FakeAudio;
  globalThis.window = { addEventListener() {} };
  const flush = async () => { await Promise.resolve(); await Promise.resolve(); };
  const state = (left, right, lp=0, rp=0) => ({leftDoorState:left,rightDoorState:right,leftDoorProgress:lp,rightDoorProgress:rp,masterHandle:"N"});
  const sync = (s, status="RUNNING", id="a") => audioService.syncDoorAnnouncements(s,status,id);
  const d = () => audioService.getDiagnostics().effects;
  const assertWanted = (key,wanted) => assert.equal(d()[key]?.wanted,wanted,key);
  try {
    audioService.setCabinWelcomeEnabled(false);
    await audioService.enable(); await flush();
    sync(state("CLOSED","CLOSED"));
    sync(state("OPENING","CLOSED")); await flush();
    assertWanted("door-left-opening",true);
    assertWanted("voice-left-opening",true);
    const leftOpen = media.find(x=>x.src.endsWith("/cab-door-mechanical-opening.wav") && !x.paused);
    assert.ok(leftOpen);
    assert.ok(Math.abs(leftOpen.playbackRate - (1)) < 1e-8);
    const plays=leftOpen.audiblePlays;
    sync(state("OPENING","CLOSED",.3)); await flush();
    assert.equal(leftOpen.audiblePlays,plays);
    sync(state("OPENING","OPENING",.4,.1)); await flush();
    assertWanted("door-left-opening",true); assertWanted("door-right-opening",true);
    assert.equal(media.filter(x=>x.src.endsWith("/cab-door-mechanical-opening.wav")&&!x.paused).length,2);
    sync(state("OPEN","CLOSING",1,.8)); await flush();
    assertWanted("door-left-opening",false); assertWanted("door-right-opening",false);
    assertWanted("door-right-closing",true);
    sync(state("OPEN","CLOSING",1,.6),"PAUSED"); await flush();
    assertWanted("door-right-closing",false);
    sync(state("OPEN","CLOSING",1,.6)); await flush();
    assertWanted("door-right-closing",true);
    const closing=media.find(x=>x.src.endsWith("/cab-door-mechanical-closing.wav")&&!x.paused);
    assert.ok(Math.abs(closing.currentTime - .4*2.5)<1e-8);
    audioService.mute();
    assertWanted("door-right-closing",false);
    await audioService.enable(); await flush();
    assertWanted("door-right-closing",true);
    sync(state("OPEN","CLOSED",1,0)); await flush();
    assertWanted("door-right-closing",false);
    sync(state("CLOSING","CLOSED",.9,0)); await flush();
    assertWanted("door-left-closing",true);
    sync(state("CLOSED","CLOSED"),"ENDED"); await flush();
    assertWanted("door-left-closing",false);
    sync(state("OPENING","CLOSED",.2,0),"RUNNING","b"); await flush();
    assertWanted("door-left-opening",true);
    audioService.cancelCabinAudioV3();
    assertWanted("door-left-opening",false);
  } finally {
    audioService.mute();
    globalThis.Audio=oldAudio; globalThis.window=oldWindow;
  }
});
