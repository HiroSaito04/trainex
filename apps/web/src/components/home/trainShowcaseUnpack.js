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
