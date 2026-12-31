using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainex.Modular {
    // Project housekeeping only. No scene objects, runtime code or build assets are modified.
    internal static class ProjectMaintenance {
        static readonly string[] EmptyFolders = {
            "Assets/TRAINEX/Editor",
            "Assets/TRAINEX/NaturalCountryside 1",
            "Assets/TRAINEX/NaturalCountryside 2",
            "Assets/TRAINEX/NaturalCountryside 3",
            "Assets/TRAINEX/Scene/Cabin/Generated/AntiGlareV4",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Control",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/DarkPanel",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Desk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Floor",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Generic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Maps/Generic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Maps/MetalTrim",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Maps/Nameplate",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Maps/ScreenCover",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Maps/Wall",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/MetalTrim",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Nameplate",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/ScreenCover",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Seat",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Shell",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV21/Wall",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Glass",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Maps",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Brushed",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Ceiling",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Desk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/DeskV23",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Diffuser",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Fabric",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Floor",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Plastic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Polished",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Powder",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Rubber",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Blind",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Brushed",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Ceiling",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_DeskBody",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_DeskPanel",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_DeskTop",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_DeskTrim",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Diffuser",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Fabric",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Floor",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Plastic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Polished",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Powder",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Rubber",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_SeatPlastic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Vinyl",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V24_Wall",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Blind",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Brushed",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Ceiling",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_DeskBody",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_DeskPanel",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_DeskSide",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_DeskTop",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_DeskTrim",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Diffuser",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Fabric",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Floor",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Plastic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Polished",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Powder",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Rubber",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_SeatPlastic",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Vinyl",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V25_Wall",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V26_DeskBody",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V26_DeskPanel",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V26_DeskSide",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V26_DeskTop",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V26_DeskTrim",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V27_Desk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V29_SharedDesk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V30_SharedDesk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V31_Footrest",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V31_SharedDesk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/V32_SharedDesk",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Vinyl",
            "Assets/TRAINEX/Scene/Cabin/Generated/InteriorUpgradeV22/Materials/Wall",
            "Assets/TRAINEX/Scene/Cabin/Generated/WallShadowRepairV4",
            "Assets/TRAINEX/Scene/Railroad/Generated/Ballast",
            "Assets/TRAINEX/Scene/Railroad/Generated/Concrete",
            "Assets/TRAINEX/Scene/Railroad/Generated/Steel",
            "Assets/TRAINEX/Scene/Railroad/Generated/Web",
            "Assets/TRAINEX/VisualRepairMaterials"
        };
        static readonly string[] OldScenes = {
            "Assets/TRAINEX/SceneBackups/DriverCab_20261224_020530.unity",
            "Assets/TRAINEX/SceneBackups/DriverCab_20261224_175900.unity",
            "Assets/TRAINEX/SceneBackups/DriverCab_20261226_014523.unity",
            "Assets/TRAINEX/SceneBackups/DriverCab_20261226_014538.unity",
            "Assets/_Recovery/0 (1).unity",
            "Assets/_Recovery/0 (2).unity",
            "Assets/_Recovery/0 (3).unity",
            "Assets/_Recovery/0 (4).unity",
            "Assets/_Recovery/0.unity"
        };
        static readonly string[] LocalFiles = {
            "Library.zip",
            "Tools/__pycache__/export_current_blend.cpython-313.pyc",
            "Tools/__pycache__/sync_camera_pose.cpython-313.pyc"
        };
        [Serializable] sealed class SavedFile { public string path, sha256; public long bytes; }
        [Serializable] sealed class ArchiveManifest { public string project; public string[] folders; public SavedFile[] files; }
        sealed class Plan {
            public readonly List<string> folders = new List<string>();
            public readonly List<string> files = new List<string>();
            public readonly List<string> report = new List<string>();
        }
        static string Project => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static string Abs(string p) => Path.Combine(Project,p);
        static bool Ready() {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
               EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer ||
               SceneManager.sceneCount!=1 || !SceneManager.GetActiveScene().isLoaded ||
               SceneManager.GetActiveScene().isDirty ||
               SceneManager.GetActiveScene().path!="Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity") {
                EditorUtility.DisplayDialog("TRAINEX maintenance","Open only TRAINEX_DriverCab, save it, and finish any import/build before maintenance.","OK");
                return false;
            }
            return true;
        }
        static void CheckPath(string p) {
            var full=Path.GetFullPath(Abs(p));
            if(!full.StartsWith(Project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Path outside Unity project: "+p);
            string cur=full;
            while(!string.Equals(cur,Project,StringComparison.OrdinalIgnoreCase)) {
                if((File.Exists(cur)||Directory.Exists(cur)) && (File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Linked path is protected: "+p);
                cur=Path.GetDirectoryName(cur);
                if(string.IsNullOrEmpty(cur))throw new IOException("Invalid path "+p);
            }
        }
        static string Hash(string path) {
            using(var h=SHA256.Create())using(var f=File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
        }
        static string NewArchive(string kind) {
            string baseDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TRAINEX","Backups");
            if(string.IsNullOrEmpty(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)))
                throw new IOException("No external backup location.");
            string dest=Path.GetFullPath(Path.Combine(baseDir,"UnityMaintenance-"+kind+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)));
            if(dest.StartsWith(Project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Backup must be outside the Unity project.");
            Directory.CreateDirectory(dest);return dest;
        }
        static void IncludeFile(Plan p,string f) {
            CheckPath(f);
            if(!File.Exists(Abs(f)))throw new IOException("Expected file missing: "+f);
            if(!p.files.Contains(f))p.files.Add(f);
        }
        static Plan MakePlan() {
            var p=new Plan();
            var all=AssetDatabase.GetAllAssetPaths().Where(x=>x.StartsWith("Assets/",StringComparison.Ordinal)&&!AssetDatabase.IsValidFolder(x)).ToArray();
            var candidates=new HashSet<string>(StringComparer.Ordinal);
            foreach(string f in EmptyFolders) {
                CheckPath(f);
                if(!Directory.Exists(Abs(f)))continue;
                if(Directory.EnumerateFileSystemEntries(Abs(f)).Any()){p.report.Add("KEEP nonempty: "+f);continue;}
                if(!File.Exists(Abs(f+".meta"))){p.report.Add("KEEP missing folder metadata: "+f);continue;}
                candidates.Add(f);
            }
            foreach(string f in OldScenes) {
                CheckPath(f);
                if(!File.Exists(Abs(f)))continue;
                if(!File.Exists(Abs(f+".meta"))){p.report.Add("KEEP missing scene metadata: "+f);continue;}
                candidates.Add(f);
            }
            var used=new HashSet<string>(StringComparer.Ordinal);
            // Check every imported asset, not just the active scene. Exclude proposed archive roots.
            var roots=all.Where(x=>!candidates.Contains(x)).ToArray();
            for(int i=0;i<roots.Length;i+=128) {
                EditorUtility.DisplayProgressBar("TRAINEX project maintenance","Checking Unity asset dependencies",roots.Length==0?0f:(float)i/roots.Length);
                used.UnionWith(AssetDatabase.GetDependencies(roots.Skip(i).Take(128).ToArray(),true));
            }
            foreach(var b in EditorBuildSettings.scenes)used.Add(b.path); // includes disabled scenes
            // Protect paths/GUIDs mentioned by scripts and project configuration. Exclude this allowlist.
            var textFiles=all.Where(x=>x.EndsWith(".cs",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".asmdef",StringComparison.OrdinalIgnoreCase)
                ||x.EndsWith(".json",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".tsv",StringComparison.OrdinalIgnoreCase))
                .Where(x=>!x.EndsWith("/TrainexProjectMaintenance.cs",StringComparison.Ordinal))
                .ToList();
            foreach(string d in new[]{"ProjectSettings","Packages","Tools"}) {
                if(Directory.Exists(Abs(d)))textFiles.AddRange(Directory.GetFiles(Abs(d),"*",SearchOption.TopDirectoryOnly)
                    .Where(x=>new[]{".asset",".json",".txt",".py",".ps1"}.Contains(Path.GetExtension(x).ToLowerInvariant())));
            }
            var sourceText=new List<string>();
            var pathText=new List<string>();
            foreach(string f in textFiles) {
                string a=Path.IsPathRooted(f)?f:Abs(f);
                if(File.Exists(a)){
                    string text=File.ReadAllText(a);sourceText.Add(text);
                    // The migration catalog deliberately records removed historical locations.
                    // Its GUIDs are still checked, but old path aliases are not live folder references.
                    if(Path.GetFileName(a)!="MaterialPlan.json" && Path.GetFileName(a)!="MaterialAliases.tsv")pathText.Add(text);
                }
            }
            foreach(string f in candidates) {
                string guid=AssetDatabase.AssetPathToGUID(f);
                if(string.IsNullOrEmpty(guid)||sourceText.Any(t=>t.IndexOf(guid,StringComparison.OrdinalIgnoreCase)>=0)||pathText.Any(t=>t.Contains("\""+f+"\"")||t.Contains("\""+f+"/")||t.Contains("'"+f+"'")||t.Contains("'"+f+"/")))
                    used.Add(f);
            }
            // A retained candidate scene may itself depend on another candidate.
            var kept=candidates.Where(used.Contains).Where(x=>x.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)).ToArray();
            if(kept.Length>0)used.UnionWith(AssetDatabase.GetDependencies(kept,true));
            foreach(string f in candidates.OrderBy(x=>x,StringComparer.Ordinal)) {
                if(used.Contains(f)){p.report.Add("KEEP dependency or source reference: "+f);continue;}
                if(Directory.Exists(Abs(f)))p.folders.Add(f);else IncludeFile(p,f);
                IncludeFile(p,f+".meta");p.report.Add("ARCHIVE: "+f);
            }
            foreach(string f in LocalFiles)if(File.Exists(Abs(f))) {
                IncludeFile(p,f);p.report.Add("ARCHIVE local archive/cache: "+f);
            }
            p.report.Add("PROTECTED: live Library, Temp, Logs, UserSettings, Data, Packages, ProjectSettings, active scene, Resources, all models, scripts, materials, textures and compiled WebGL output.");
            return p;
        }
        static string WriteReport(Plan p) {
            string d=NewArchive("Audit");
            string report=Path.Combine(d,"Audit.txt");
            long bytes=p.files.Sum(f=>new FileInfo(Abs(f)).Length);
            File.WriteAllLines(report,new[]{"TRAINEX Unity maintenance audit","Empty folders: "+p.folders.Count,"Files including metadata: "+p.files.Count,"Bytes: "+bytes,""} .Concat(p.report),new UTF8Encoding(true));
            Debug.Log("TRAINEX maintenance: "+p.folders.Count+" empty folders; "+p.files.Count+" files ("+bytes+" bytes) eligible. Report: "+report);
            return report;
        }
        static void Run(bool archive) {
            if(!Ready())return;
            try {
                Plan p=MakePlan();EditorUtility.ClearProgressBar();
                string report=WriteReport(p);
                if(!archive||p.files.Count==0) {
                    EditorUtility.DisplayDialog("TRAINEX maintenance","Audit complete. "+p.folders.Count+" empty folders and "+p.files.Count+" files (including metadata) eligible.\n"+report,"OK");
                    return;
                }
                if(!EditorUtility.DisplayDialog("TRAINEX maintenance","Archive "+p.folders.Count+" verified empty folders and "+p.files.Count+" files (including metadata) outside the project? Previous scene copies are retained in the archive. No live materials or models are removed.\nReport: "+report,"Archive","Cancel"))return;
                string dest=NewArchive("Archive");
                var records=new List<SavedFile>();
                // Revalidate the full plan before touching any original.
                foreach(string f in p.folders){CheckPath(f);if(!Directory.Exists(Abs(f))||Directory.EnumerateFileSystemEntries(Abs(f)).Any())throw new IOException("Folder changed: "+f);}
                foreach(string f in p.files) {
                    CheckPath(f);
                    string src=Abs(f),dst=Path.Combine(dest,"original",f);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    string h=Hash(src);File.Copy(src,dst,false);
                    if(Hash(dst)!=h||Hash(src)!=h)throw new IOException("Backup verification failed: "+f);
                    records.Add(new SavedFile{path=f,sha256=h,bytes=new FileInfo(src).Length});
                }
                var manifest=new ArchiveManifest{project=Project,folders=p.folders.ToArray(),files=records.ToArray()};
                File.WriteAllText(Path.Combine(dest,"archive.json"),JsonUtility.ToJson(manifest,true),new UTF8Encoding(false));
                File.Copy(report,Path.Combine(dest,"Audit.txt"),false);
                foreach(var r in records)if(Hash(Abs(r.path))!=r.sha256)throw new IOException("File changed: "+r.path);
                var removed=new List<SavedFile>();
                var removedDirs=new List<string>();
                AssetDatabase.DisallowAutoRefresh();
                try {
                    foreach(string f in p.folders){if(Directory.EnumerateFileSystemEntries(Abs(f)).Any())throw new IOException("Folder no longer empty: "+f);Directory.Delete(Abs(f),false);removedDirs.Add(f);}
                    foreach(var r in records){File.Delete(Abs(r.path));removed.Add(r);}
                } catch {
                    foreach(string f in removedDirs)Directory.CreateDirectory(Abs(f));
                    foreach(var r in removed)if(!File.Exists(Abs(r.path))){Directory.CreateDirectory(Path.GetDirectoryName(Abs(r.path)));File.Copy(Path.Combine(dest,"original",r.path),Abs(r.path),false);}
                    throw;
                } finally {AssetDatabase.AllowAutoRefresh();AssetDatabase.Refresh();}
                Debug.Log("TRAINEX maintenance complete. Archive: "+dest+" (restore with supplied Restore-TrainexUnityMaintenance-R1.mjs, Unity closed).");
                EditorUtility.DisplayDialog("TRAINEX maintenance","Archived safely. Active scene and WebGL builds unchanged.\n"+dest,"OK");
            } catch(Exception e) {Debug.LogException(e);EditorUtility.DisplayDialog("TRAINEX maintenance","Maintenance stopped: "+e.Message+"\nSee Console and external backups.","OK");}
            finally {EditorUtility.ClearProgressBar();}
        }
        internal static void Audit()=>EditorApplication.delayCall+=()=>Run(false);
        internal static void Archive()=>EditorApplication.delayCall+=()=>Run(true);
    }
}
