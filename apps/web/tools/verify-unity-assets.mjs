import fs from "node:fs";
import path from "node:path";
import {fileURLToPath} from "node:url";
import {createHash} from "node:crypto";
import {spawnSync} from "node:child_process";

const web=path.resolve(path.dirname(fileURLToPath(import.meta.url)),"..");
const repo=path.resolve(web,"../..");
const publicDir=path.join(web,"public");
const keys=["loaderUrl","frameworkUrl","dataUrl","codeUrl"];
const mode=process.argv[2]||"--check";
if(!["--check","--repair","--dev"].includes(mode))throw new Error("Use --check, --repair or --dev.");
function hash(file){
  const h=createHash("sha256"),fd=fs.openSync(file,"r"),buf=Buffer.allocUnsafe(1024*1024);
  try{let n;while((n=fs.readSync(fd,buf,0,buf.length,null))>0)h.update(buf.subarray(0,n));}
  finally{fs.closeSync(fd);}
  return h.digest("hex");
}
function pointer(file){
  if(!fs.existsSync(file)||fs.statSync(file).size>512)return null;
  const s=fs.readFileSync(file,"utf8");
  const m=s.match(/^version https:\/\/git-lfs\.github\.com\/spec\/v1\r?\noid sha256:([a-f0-9]{64})\r?\nsize (\d+)\r?\n?$/);
  return m?{sha:m[1],size:Number(m[2])}:null;
}
function git(args){
  const r=spawnSync("git",args,{cwd:repo,stdio:"inherit",shell:false});
  if(r.error)console.warn(r.error.message);
  return r.status===0;
}
function main(){
  verifyVariant("trainex");
  const mobile=path.join(publicDir,"unity/trainex-mobile-manifest.json");
  if(fs.existsSync(mobile))verifyVariant("trainex-mobile");
  else if(fs.existsSync(path.join(publicDir,"unity/trainex-mobile")))throw new Error("Mobile build directory exists without manifest. Rebuild mobile.");
  else console.log("TRAINEX mobile build not created yet.");
}
function verifyVariant(variant){
  console.log("Checking "+variant);
  const manifest=JSON.parse(fs.readFileSync(path.join(publicDir,"unity",variant+"-manifest.json"),"utf8"));
  const items=keys.map(key=>{
    const url=manifest[key];
    if(typeof url!=="string" || !new RegExp("^/unity/"+variant+"/Build/[A-Za-z0-9_.-]+$").test(url) || /\/\.{1,2}$/.test(url))throw new Error("Unexpected manifest URL: "+key);
    const file=path.join(publicDir,url.slice(1));
    return {key,file,relative:path.relative(repo,file).split(path.sep).join("/"),expected:manifest.assetBytes?.[key],original:pointer(file)};
  });
  for(const i of items){
    if(i.original && mode!=="--check"){
      if(i.expected!==undefined && i.expected!==i.original.size)throw new Error("LFS pointer does not match manifest: "+i.relative);
      console.log("TRAINEX: restoring "+i.relative);
      git(["lfs","checkout",i.relative]);
      if(pointer(i.file)&&mode==="--repair"){
        if(!git(["lfs","pull","--include="+i.relative,"--exclude="]))throw new Error("Git LFS pull failed. Check authentication, quota, and remote availability.");
        git(["lfs","checkout",i.relative]);
      }
    }
  }
  let signature="";
  for(const i of items){
    const remaining=pointer(i.file);
    if(remaining)throw new Error("Git LFS pointer still present: "+i.relative+". Run npm run unity:repair --workspace=./apps/web");
    const size=fs.statSync(i.file).size;
    if(size<=512 || (i.expected!==undefined && size!==i.expected))throw new Error("Unexpected asset size "+size+" (expected "+i.expected+"): "+i.relative);
    const sha=hash(i.file);
    if(i.original&&(sha!==i.original.sha||size!==i.original.size))throw new Error("Hydrated binary differs from LFS pointer: "+i.relative);
    signature+=`${i.key}:${path.basename(i.file)}:${size}:${sha}\n`;
    console.log(`OK ${i.key}: ${size.toLocaleString("en-US")} bytes`);
  }
  if(manifest.buildId && createHash("sha256").update(signature).digest("hex")!==manifest.buildId)throw new Error("Unity files do not match the manifest buildId. Rebuild all four artifacts together; do not mix old dist and public files.");
  console.log("TRAINEX Unity startup assets verified"+(manifest.buildId?" (manifest SHA-256 matches).":". Legacy manifest has no buildId."));
}
try{main();}catch(e){console.error("TRAINEX Unity asset verification: "+e.message);if(mode==="--dev")console.warn("Vite may start for 2D development; repair the WebGL build before starting 3D.");else process.exitCode=1;}
