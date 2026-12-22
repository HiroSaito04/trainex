// Homepage showcase transport. TXB1 is a lossless byte layout, not a
// simplified mesh: restore standard GLB bytes before passing to GLTFLoader.
const BASE = import.meta.env.BASE_URL;
const URL = BASE + "models/trainex-showcase-lossless-v3.glb.gz";
const CACHE = "trainex-showcase-v3";
let pending;

export function unpackTrainGLB(buffer) {
  const view = new DataView(buffer);
  if (buffer.byteLength < 28 || view.getUint32(4,true)!==2 ||
      view.getUint32(8,true)!==buffer.byteLength) throw new Error("Invalid showcase header");
  const magic=view.getUint32(0,true);
  if (magic===0x46546c67) return buffer;
  if (magic!==0x31425854) throw new Error("Unknown showcase format");
  const jsonLength=view.getUint32(12,true);
  const binStart=28+jsonLength;
  if(binStart>buffer.byteLength || view.getUint32(16,true)!==0x4e4f534a ||
     view.getUint32(24+jsonLength,true)!==0x004e4942 ||
     view.getUint32(20+jsonLength,true)!==buffer.byteLength-binStart)
    throw new Error("Invalid showcase chunks");
  const doc=JSON.parse(new TextDecoder().decode(new Uint8Array(buffer,20,jsonLength)));
  const lanes={SCALAR:1,VEC2:2,VEC3:3,VEC4:4};
  const seen=new Set();
  for (const a of doc.accessors) {
    const v=doc.bufferViews[a.bufferView];
    const width=a.componentType===5123?2:4;
    const stride=width*lanes[a.type], n=a.count;
    const len=n*stride, start=binStart+(v.byteOffset||0);
    if(!stride || ![5123,5125,5126].includes(a.componentType) ||
       v.buffer!==0 || v.byteStride || a.byteOffset || a.sparse ||
       seen.has(a.bufferView) || len>v.byteLength || start<binStart ||
       start+len>buffer.byteLength) throw new Error("Invalid showcase packing");
    seen.add(a.bufferView);
    const target=new Uint8Array(buffer,start,len);
    const packed=target.slice();
    for(let i=0;i<n;i++){
      const o=i*stride;
      for(let k=0;k<stride;k++)target[o+k]=packed[k*n+i];
    }
    if(a.componentType!==5126){
      let prev=0;
      if(width===2){
        for(let i=0;i<n;i++){
          const off=start+i*2; prev=(prev+view.getUint16(off,true))&65535;
          view.setUint16(off,prev,true);
        }
      }else{
        for(let i=0;i<n;i++){
          const off=start+i*4; prev=(prev+view.getUint32(off,true))>>>0;
          view.setUint32(off,prev,true);
        }
      }
    }
  }
  view.setUint32(0,0x46546c67,true);
  return buffer;
}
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
async function validated(url,cacheName,early){
  let result=early?await early:await request(url,cacheName);
  let bytes;
  try{bytes=unpackTrainGLB(result.bytes);}
  catch(error){
    result.copy?.body?.cancel().catch(()=>{});
    if(!result.hit)throw error;
    await result.store?.delete(url).catch(()=>{});
    result=await request(url,cacheName);
    try{bytes=unpackTrainGLB(result.bytes);}
    catch(e){result.copy?.body?.cancel().catch(()=>{});throw e;}
  }
  if(result.copy)result.store.put(url,result.copy).catch(()=>{});
  return {bytes,url};
}
export function loadPlainTrainAsset(){
  return validated(BASE+"models/trainex-showcase-7c7a34e77001.glb");
}
async function load(){
  const early=globalThis.__trainexEarlyAsset;
  if(early?.url===URL)delete globalThis.__trainexEarlyAsset;
  try {
    if(typeof DecompressionStream!=="function")return await loadPlainTrainAsset();
    // Reuse the transfer AND decompression that started in the HTML head.
    if(early?.url===URL){
      try{return await validated(URL,CACHE,early.task);}
      catch(error){console.warn("TRAINEX early model retry",error);}
    }
    return await validated(URL,CACHE);
  }catch(error){
    console.warn("TRAINEX packed model unavailable; using original-quality fallback",error);
    // Previous local replacement remains a valid offline fallback.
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
