import { unpackTrainGLB } from "./trainShowcaseUnpack.js";
export { unpackTrainGLB };
// Homepage showcase transport. TXB1 is a lossless byte layout, not a
// simplified mesh: restore standard GLB bytes before passing to GLTFLoader.
const BASE = import.meta.env.BASE_URL;
const PACKED_URL = BASE + "models/trainex-showcase-lossless-v3.glb.gz";
const CACHE = "trainex-showcase-v3";
let pending;
const READY_CACHE="trainex-showcase-decoded-v3";
const READY_URL=PACKED_URL+"?decoded=1";
const compactStorage = () => /Android|iPhone|iPad|iPod/i.test(navigator.userAgent) ||
  (navigator.platform==="MacIntel" && navigator.maxTouchPoints>1) ||
  (navigator.deviceMemory && navigator.deviceMemory<=4);

async function decodeResponse(response) {
  if(!response.ok)throw new Error(`Train model HTTP ${response.status}`);
  if(!response.body || typeof DecompressionStream!=="function"){
    const raw=await response.arrayBuffer();
    const magic=new Uint8Array(raw,0,Math.min(2,raw.byteLength));
    if(magic[0]===31 && magic[1]===139)throw new Error("Gzip stream unavailable");
    return raw;
  }
  const reader=response.body.getReader();
  const chunks=[];
  let count=0;
  while(count<2){
    const {value,done}=await reader.read();
    if(done)break;
    chunks.push(value);count+=value.byteLength;
  }
  const prefix=new Uint8Array(count);
  let offset=0;
  for(const chunk of chunks){prefix.set(chunk,offset);offset+=chunk.byteLength;}
  const stream=new ReadableStream({
    start(controller){controller.enqueue(prefix);},
    async pull(controller){
      try{
        const {value,done}=await reader.read();
        if(done)controller.close();else controller.enqueue(value);
      }catch(error){controller.error(error);}
    },
    cancel(reason){return reader.cancel(reason);}
  });
  const decoded=prefix[0]===31&&prefix[1]===139
    ?stream.pipeThrough(new DecompressionStream("gzip")):stream;
  return new Response(decoded).arrayBuffer();
}
async function request(url,cacheName) {
  let store;
  if(cacheName && globalThis.caches){
    try {
      store=await caches.open(cacheName);
      const response=await store.match(url);
      if(response)return {store,hit:true,bytes:await decodeResponse(response)};
    }catch{try{await store?.delete(url);}catch{}}
  }
  const response=await fetch(url,{cache:"default",priority:"high"});
  const copy=store&&response.ok?response.clone():null;
  try{return {store,hit:false,copy,bytes:await decodeResponse(response)};}
  catch(error){copy?.body?.cancel().catch(()=>{});throw error;}
}
// A decoded cache hit must be a standard GLB, not the TXB1 transport.
function validateReady(bytes) {
  if (bytes.byteLength < 28 || new DataView(bytes).getUint32(0,true)!==0x46546c67)
    throw new Error("Invalid decoded train cache");
  return unpackTrainGLB(bytes);
}
let workerDisabled = false;
async function unpackAsync(bytes) {
  if (bytes.byteLength < 4 || new DataView(bytes).getUint32(0,true)!==0x31425854 ||
      workerDisabled || typeof Worker!=="function") return unpackTrainGLB(bytes);
  let worker;
  try { worker=new Worker(new URL("./trainShowcaseDecode.worker.js",import.meta.url),{type:"module"}); }
  catch { workerDisabled=true; return unpackTrainGLB(bytes); }
  return new Promise((resolve,reject)=>{
    let timer;
    const finish=(error,result)=>{
      clearTimeout(timer);worker.terminate();
      if(error)reject(error);else resolve(result);
    };
    worker.onmessage=({data})=>{
      if(data.error)finish(new Error(data.error));
      else { try { finish(null,validateReady(data.bytes)); } catch(error){finish(error);} }
    };
    worker.onerror=()=>{workerDisabled=true;finish(new Error("Showcase worker unavailable"));};
    worker.onmessageerror=()=>{workerDisabled=true;finish(new Error("Showcase worker message failed"));};
    timer=setTimeout(()=>{workerDisabled=true;finish(new Error("Showcase worker timed out"));},15000);
    try { worker.postMessage(bytes,[bytes]); }
    catch(error){workerDisabled=true;finish(error);}
  });
}
async function validated(url,cacheName,early){
  let result=early?await early:await request(url,cacheName);
  // Do not rewrite a 53 MB decoded cache entry on every page load.
  if(result.readyHit) {
    try{return {bytes:validateReady(result.bytes),url,readyHit:true};}
    catch {
      try{await (await caches.open(READY_CACHE)).delete(READY_URL);}catch{}
      result=await request(url,cacheName);
    }
  }
  let bytes;
  try{bytes=await unpackAsync(result.bytes);}
  catch(error){
    result.copy?.body?.cancel().catch(()=>{});
    if(!result.hit&&!workerDisabled)throw error;
    if(result.hit&&!workerDisabled)await result.store?.delete(url).catch(()=>{});
    result=await request(url,cacheName);
    // A worker that cannot start must never prevent normal loading.
    try{bytes=unpackTrainGLB(result.bytes);}
    catch(e){result.copy?.body?.cancel().catch(()=>{});throw e;}
  }
  // Save the original response before releasing the download promise. Cache quota
  // failures are nonfatal, but are reported; never clear valid resources on unmount.
  if(result.copy) {
    try { await result.store.put(url,result.copy); }
    catch(error) { console.warn("TRAINEX showcase source cache write failed", error); }
  }
  return {bytes,url,readyHit:false};
}
export function loadPlainTrainAsset(){
  return validated(BASE+"models/trainex-showcase-7c7a34e77001.glb",CACHE);
}
async function load(){
  const early=globalThis.__trainexEarlyAsset;
  if(early?.url===PACKED_URL)delete globalThis.__trainexEarlyAsset;
  else {
    // In-app navigation also benefits from the decoded cache.
    try {
      const store=await globalThis.caches?.open(READY_CACHE);
      const hit=await store?.match(READY_URL);
      if(hit){
        try{return {bytes:validateReady(await hit.arrayBuffer()),url:PACKED_URL,readyHit:true};}
        catch{await store.delete(READY_URL);}
      }
    }catch{}
  }
  const result=await loadPacked(early);
  if(!result.readyHit && result.url===PACKED_URL && globalThis.caches && !compactStorage()){
    // Await the first cache write; never rewrite a valid decoded cache hit.
    try { const store=await caches.open(READY_CACHE); await store.put(READY_URL,new Response(result.bytes,{headers:{"Content-Type":"model/gltf-binary"}})); }
    catch(error) { console.warn("TRAINEX decoded showcase cache write failed",error); }
  }
  if (result.url===PACKED_URL && !result.readyHit && globalThis.caches) {
    try {
      const source=await caches.open(CACHE);
      const hit=await source.match(PACKED_URL);
      if(hit) {
        if(hit.body) void hit.body.cancel().catch(()=>{});
        // Retire known older showcase cache only after current model is decoded successfully.
        await caches.delete("trainex-showcase-v1");
        if(compactStorage()) await caches.delete(READY_CACHE);
      }
    } catch(error) { console.warn("TRAINEX showcase housekeeping",error); }
  }
  return result;
}
async function loadPacked(early){
  try {
    if(early?.url===PACKED_URL){
      try{return await validated(PACKED_URL,CACHE,early.task);}
      catch(error){console.warn("TRAINEX early model retry",error);}
    }
    if(typeof DecompressionStream!=="function")return await loadPlainTrainAsset();
    return await validated(PACKED_URL,CACHE);
  }catch(error){
    console.warn("TRAINEX packed model unavailable; using original-quality fallback",error);
    if(typeof DecompressionStream==="function"){
      try{return await validated(BASE+"models/trainex-showcase-compact-v2.glb.gz","trainex-showcase-v1");}
      catch{}
    }
    return loadPlainTrainAsset();
  }
}
export function preloadTrainAsset(){
  if(!pending){
    const task=load();pending=task;
    task.catch(()=>{if(pending===task)pending=undefined;});
  }
  return pending;
}
export function releaseTrainAsset(task){
  if(pending===task)pending=undefined;
}
if(typeof window!=="undefined" && (location.pathname===BASE || location.pathname===BASE.replace(/\/$/,"")))preloadTrainAsset();
