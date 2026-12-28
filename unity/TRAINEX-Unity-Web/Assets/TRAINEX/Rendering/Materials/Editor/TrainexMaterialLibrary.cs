using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Trainex.Modular {
 // Physical material organization with compatibility aliases for existing generator ownership tests.
 // No runtime code, scenes, prefabs, mesh assets, GUIDs or source model are rewritten.
 internal static class MaterialLibrary {
  internal const string Root="Assets/TRAINEX/Materials/";
  const string Data="Assets/TRAINEX/Rendering/Materials/Editor/MaterialPlan.json";
  const string Extra="Assets/TRAINEX/Rendering/Materials/Editor/MaterialAliases.tsv";
  [Serializable] internal sealed class Entry { public string oldPath,newPath,guid,category,kind,sha,metaSha;public bool candidate;public long bytes; }
  [Serializable] sealed class Plan {public Entry[] rows;}
  static Entry[] rows;
  static readonly Dictionary<string,string> forward=new Dictionary<string,string>(StringComparer.Ordinal), reverse=new Dictionary<string,string>(StringComparer.Ordinal);
  static void Add(string a,string b){if(forward.TryGetValue(a,out var x)&&x!=b||reverse.TryGetValue(b,out var y)&&y!=a)throw new InvalidOperationException("Conflicting material alias: "+a);forward[a]=b;reverse[b]=a;}
  static void Init(){if(rows!=null)return;var p=JsonUtility.FromJson<Plan>(File.ReadAllText(Data));if(p==null||p.rows==null||p.rows.Length==0)throw new InvalidOperationException("Missing material migration plan");foreach(var e in p.rows)Add(e.oldPath,e.newPath);if(File.Exists(Extra))foreach(var line in File.ReadAllLines(Extra)){if(string.IsNullOrWhiteSpace(line))continue;var t=line.Split('\t');if(t.Length!=2)throw new InvalidOperationException("Invalid material alias row");Add(t[0],t[1]);}rows=p.rows;}
  static string Hash(string s){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").ToLowerInvariant();}
  static string HashFile(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
  static bool Contains(string s,params string[] names)=>names.Any(s.Contains);
  static string Category(string p){
   string s=p.ToLowerInvariant(),f=Path.GetFileNameWithoutExtension(s);
   if(s.Contains("railwayfacilities/"))return "Railway Facilities/"+(s.Contains("billboard")?"Billboard":Contains(s,"philippinessign","depotsign")?"Signage":s.Contains("station")?"Station":"Shared");
   if(s.Contains("scene/railroad/")||s.Contains("environmentupgrade/")&&Contains(f,"ballast","concrete","steel","rail","sleeper","track"))return "Railroad/"+(s.Contains("ballast")?"Ballast":s.Contains("sleeper")?"Sleepers":s.Contains("steel")||f.Contains("rail")?"Rails":Contains(s,"concrete","viaduct")?"Viaduct":"Shared");
   if(Contains(s,"settings/trainex_exterior_","settings/trainex_paint_red"))return "Train Exterior/"+(Contains(f,"glass","seal","wiper")?"Windows":Contains(f,"bogie","wheel","brake_disc","spring","damper","underframe","track_clearer")?"Bogies":"Body");
   if(Contains(s,"environment/","landscape3d/","countrysideassets/","environmentupgrade/")||f.Contains("sky"))return "Environment/"+(s.Contains("sky")?"Sky":Contains(s,"volcano","mayon")?"Mountains":s.Contains("rock")||f.Contains("stone")?"Rocks":Contains(s,"foliage","grass","tuft","groundcover")?"Vegetation":Contains(s,"trees/","bark","leaf","leaves","trunk","silhouette")?"Trees":Contains(s,"atmosphere/","particles/")?"Atmosphere":"Ground");
   if(Contains(s,"studio_reflection","lighting/shadows/"))return "Cabin/Lighting";
   if(Contains(s,"cabpanelcomplete","cabaudiopanel"))return "Cabin/"+(f.Contains("glass")?"Glass":Contains(f,"label","nameplate","notice","selectorface")?"Labels":f.Contains("cabinet_satin")?"Desk":Contains(f,"metal","steel","silver","screw","hinge","chrome")?"Metal":"Controls");
   if(Contains(s,"cabin/","/materials/","glass_visibility","tms")){
    string q=s;int i=s.IndexOf("interiorupgradev22/materials/",StringComparison.Ordinal);if(i>=0)q=s.Substring(i+"interiorupgradev22/materials/".Length).Split('/')[0];else if((i=s.IndexOf("/maps/",StringComparison.Ordinal))>=0)q=s.Substring(i+6);else if((i=s.IndexOf("interiorupgradev21/",StringComparison.Ordinal))>=0)q=s.Substring(i+"interiorupgradev21/".Length);
    return "Cabin/"+(Contains(q,"footrest","floor","tread")?"Flooring":q.Contains("desk")?"Desk":Contains(q,"screen","display","tms")?"Displays":q.Contains("glass")?"Glass":Contains(q,"ceiling","diffuser")?"Ceiling":Contains(q,"wall","shell","blind")?"Walls":Contains(q,"seat","fabric","vinyl","leather")?"Upholstery":q.Contains("rubber")?"Rubber":Contains(q,"label","nameplate")?"Labels":Contains(q,"brushed","polished","metaltrim","steel")?"Metal":Contains(q,"plastic","control","powder","darkpanel")?"Controls":"Other");
   }return "Shared/"+(Contains(f,"metal","steel","chrome")?"Common Metals":f.Contains("plastic")?"Common Plastics":"Other");
  }
  static bool RouteEligible(string p,bool texture){if(!p.StartsWith("Assets/TRAINEX/",StringComparison.Ordinal)||p.Contains("/Resources/")||p.Contains("/TMS/")||p.Contains("/Models/"))return false;if(p.StartsWith(Root,StringComparison.Ordinal)&&p.Substring(Root.Length).Contains("/"))return false;return p.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)||texture&&(p.Contains("/Generated")||p.Contains("/InteriorUpgrade")||p.Contains("/Landscape3D/")||p.Contains("/EnvironmentUpgrade/")||p.Contains("/CabPanelCompleteV3/"));}
  static string Predicted(string p,bool texture){var stem=Path.GetFileNameWithoutExtension(p);if(stem.Length>50)stem=stem.Substring(0,50);return Root+Category(p)+(texture?"/Maps":"")+"/"+stem+"_"+Hash(p).Substring(0,16)+Path.GetExtension(p);}
  // Existing logical path checks stay meaningful; actual AssetDatabase operations use physical paths.
  internal static string Resolve(string p){if(string.IsNullOrEmpty(p)||!p.StartsWith("Assets/TRAINEX/",StringComparison.Ordinal))return p;Init();return forward.TryGetValue(p,out var dst)&&!File.Exists(p)?dst:p;}
  static string Register(string p,bool texture){if(string.IsNullOrEmpty(p)||!p.StartsWith("Assets/TRAINEX/",StringComparison.Ordinal))return p;Init();if(forward.ContainsKey(p))return Resolve(p);if(reverse.ContainsKey(p)||File.Exists(p)||!RouteEligible(p,texture))return p;string d=Predicted(p,texture);if(reverse.ContainsKey(d)||File.Exists(d)||File.Exists(d+".meta"))throw new InvalidOperationException("Material destination already exists: "+d);Add(p,d);File.AppendAllText(Extra,p+"\t"+d+"\n",new UTF8Encoding(false));return d;}
  internal static string Logical(UnityEngine.Object o){string p=AssetDatabase.GetAssetPath(o);if(string.IsNullOrEmpty(p)||!p.StartsWith(Root,StringComparison.Ordinal))return p;Init();return reverse.TryGetValue(p,out var old)?old:p;}
  internal static T Load<T>(string p) where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(Resolve(p));
  internal static UnityEngine.Object LoadMain(string p)=>AssetDatabase.LoadMainAssetAtPath(Resolve(p));
  internal static UnityEngine.Object[] LoadAll(string p)=>AssetDatabase.LoadAllAssetsAtPath(Resolve(p));
  internal static AssetImporter Importer(string p)=>AssetImporter.GetAtPath(Resolve(p));
  internal static bool Exists(string p)=>File.Exists(Resolve(p));
  internal static string GuidAt(string p)=>AssetDatabase.AssetPathToGUID(Resolve(p));
  internal static Hash128 DependencyHash(string p)=>AssetDatabase.GetAssetDependencyHash(Resolve(p));
  internal static void Import(string p,ImportAssetOptions options=ImportAssetOptions.Default)=>AssetDatabase.ImportAsset(Resolve(p),options);
  internal static bool Delete(string p)=>AssetDatabase.DeleteAsset(Resolve(p));
  internal static void Create(UnityEngine.Object o,string p){string d=o is Material||o is Texture?Register(p,o is Texture):p;if(File.Exists(d)||AssetDatabase.LoadMainAssetAtPath(d))throw new InvalidOperationException("Asset already exists: "+d);VisualCore.Folder(Path.GetDirectoryName(d).Replace('\\','/'));AssetDatabase.CreateAsset(o,d);}
  internal static void WriteBytes(string p,byte[] bytes){string d=Register(p,true);VisualCore.Folder(Path.GetDirectoryName(d).Replace('\\','/'));File.WriteAllBytes(d,bytes);}
  internal static string Unique(string p){if(!p.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))return AssetDatabase.GenerateUniqueAssetPath(p);Init();string dir=Path.GetDirectoryName(p).Replace('\\','/'),stem=Path.GetFileNameWithoutExtension(p);for(int i=0;i<10000;i++){string a=dir+"/"+stem+(i==0?"":" "+i)+".mat";string d=forward.ContainsKey(a)?Resolve(a):Predicted(a,false);if(!File.Exists(a)&&!File.Exists(a+".meta")&&!File.Exists(d)&&!File.Exists(d+".meta"))return a;}throw new InvalidOperationException("No free material filename");}
  static string Backup(string suffix){string d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TRAINEX Backups","MaterialLibrary-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+"-"+suffix);Directory.CreateDirectory(d);return d;}
  static long Size(IEnumerable<string> paths)=>paths.Where(File.Exists).Sum(p=>new FileInfo(p).Length);
  static bool IsMaterialOrTexture(string p){var t=AssetDatabase.GetMainAssetTypeAtPath(p);return t!=null&&(typeof(Material).IsAssignableFrom(t)||typeof(Texture).IsAssignableFrom(t));}
  static bool CurrentGuid(Entry e)=>AssetDatabase.AssetPathToGUID(e.newPath)==e.guid;
  static string CSV(string s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
  // Only explicitly obsolete candidates from the supplied snapshot; unchanged hashes and live dependencies are required.
  static Entry[] AuditCore(out string report){
   Init();var all=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal)&&!AssetDatabase.IsValidFolder(p)).ToArray();
   var candidates=rows.Where(e=>e.candidate&&File.Exists(e.newPath)&&CurrentGuid(e)&&IsMaterialOrTexture(e.newPath)&&HashFile(e.newPath)==e.sha&&File.Exists(e.newPath+".meta")&&HashFile(e.newPath+".meta")==e.metaSha).ToArray();
   var cand=new HashSet<string>(candidates.Select(e=>e.newPath),StringComparer.Ordinal);var roots=all.Where(p=>!cand.Contains(p)).ToArray();var used=new HashSet<string>(StringComparer.Ordinal);
   // Unity resolves binary/imported asset dependencies as well as every saved scene, prefab and recovery scene.
   for(int i=0;i<roots.Length;i+=200)used.UnionWith(AssetDatabase.GetDependencies(roots.Skip(i).Take(200).ToArray(),true));
   // Keep loaded assignments and property-block textures conservatively through loaded Material references.
   foreach(var r in Resources.FindObjectsOfTypeAll<Renderer>())if(r)foreach(var m in r.sharedMaterials)if(m){used.Add(AssetDatabase.GetAssetPath(m));foreach(var k in m.GetTexturePropertyNames()){var t=m.GetTexture(k);if(t)used.Add(AssetDatabase.GetAssetPath(t));}}
   // Protect source-code and data GUID/path mentions, including derived asset filename keys.
   var text=all.Where(p=>p.EndsWith(".cs")||p.EndsWith(".json")||p.EndsWith(".shader")||p.EndsWith(".txt")||p.EndsWith(".tsv")).Where(p=>p!=Data&&p!=Extra).Select(p=>File.Exists(p)?File.ReadAllText(p):"").ToArray();
   foreach(var e in candidates)if(text.Any(s=>s.Contains(e.guid)||s.Contains(e.oldPath)||s.Contains(e.newPath))||all.Any(p=>p!=e.newPath&&Path.GetFileName(p).Contains(e.guid)))used.Add(e.newPath);
   var keep=candidates.Where(e=>used.Contains(e.newPath)).Select(e=>e.newPath).ToArray();if(keep.Length>0)used.UnionWith(AssetDatabase.GetDependencies(keep,true));
   var remove=candidates.Where(e=>!used.Contains(e.newPath)).ToArray();
   var current=all.Where(IsMaterialOrTexture).ToArray();var scenes=all.Where(p=>p.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)).ToArray();var sceneDeps=new HashSet<string>(AssetDatabase.GetDependencies(scenes,true),StringComparer.Ordinal);var activeDeps=new HashSet<string>(AssetDatabase.GetDependencies(VisualCore.ScenePath,true),StringComparer.Ordinal);
   var lines=new List<string>{"Asset,Type,Bytes,CurrentSceneDependency,AnySavedSceneDependency,ArchiveEligible"};var eligible=new HashSet<string>(remove.Select(e=>e.newPath),StringComparer.Ordinal);
   foreach(var p in current)lines.Add(CSV(p)+","+AssetDatabase.GetMainAssetTypeAtPath(p).Name+","+(File.Exists(p)?new FileInfo(p).Length:0)+","+activeDeps.Contains(p)+","+sceneDeps.Contains(p)+","+eligible.Contains(p));
   string d=Backup("Audit");report=Path.Combine(d,"LiveMaterialAudit.csv");File.WriteAllLines(report,lines,new UTF8Encoding(true));
   Debug.Log("TRAINEX material library: "+current.Count(p=>p.EndsWith(".mat"))+" standalone materials, "+current.Length+" material/texture files, "+Size(current)+" bytes; "+remove.Length+" verified archive candidates, "+Size(remove.Select(e=>e.newPath))+" bytes. Report: "+report);return remove;
  }
  static bool CleanScene(){if(!VisualCore.Ready()||VisualCore.Scene.isDirty){Debug.LogWarning("TRAINEX: save the driver scene and close other scenes before material archive/audit.");return false;}return true;}
  internal static void Audit(){EditorApplication.delayCall+=()=>{if(!CleanScene())return;try{AuditCore(out _);}catch(Exception ex){Debug.LogException(ex);}};}
  internal static void Archive(){EditorApplication.delayCall+=()=>{if(!CleanScene())return;try{
   var entries=AuditCore(out var report);if(entries.Length==0){EditorUtility.DisplayDialog("TRAINEX materials","No verified unused obsolete assets. See Console report.","OK");return;}
   if(!EditorUtility.DisplayDialog("TRAINEX archive unused materials","Archive "+entries.Length+" verified unused obsolete files and their .meta files outside the project? All saved scenes and other asset dependencies were checked. This does not merge referenced materials or delete original GLB assets. Report: "+report,"Archive","Cancel"))return;
   string d=Backup("Archive");var list=new List<string>();foreach(var e in entries){if(!CurrentGuid(e)||HashFile(e.newPath)!=e.sha||HashFile(e.newPath+".meta")!=e.metaSha)throw new InvalidOperationException("Candidate changed during audit: "+e.newPath);string dst=Path.Combine(d,e.newPath);Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(e.newPath,dst);File.Copy(e.newPath+".meta",dst+".meta");list.Add(e.newPath);}
   File.WriteAllLines(Path.Combine(d,"archive-paths.txt"),list,new UTF8Encoding(false));long bytes=Size(list);try{foreach(var p in list)if(!AssetDatabase.DeleteAsset(p))throw new IOException("Archive removal failed: "+p);}catch{foreach(var p in list){string src=Path.Combine(d,p);if(!File.Exists(p))File.Copy(src,p);if(!File.Exists(p+".meta"))File.Copy(src+".meta",p+".meta");}AssetDatabase.Refresh();throw;}
   Debug.Log("TRAINEX archived "+list.Count+" obsolete material/map files ("+bytes+" bytes), no scene assignment changed. Restore archive: "+d);AuditCore(out _);
  }catch(Exception ex){Debug.LogException(ex);}};}
 }
}
