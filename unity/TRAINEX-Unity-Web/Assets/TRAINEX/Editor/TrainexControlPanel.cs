using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Linq;

public class TrainexControlPanel : EditorWindow {
    Vector2 scroll;
    bool advanced, diagnostics;
    bool cleanWebBuild=true;
    const string Tropical="TRAINEX_Landscape3D", Natural="TRAINEX_NaturalCountryside", Packaged="TRAINEX_PackagedCountryside";
    [MenuItem("TRAINEX/Control Panel")]
    public static void Open(){GetWindow<TrainexControlPanel>("TRAiNEX");}
    static bool IsLandscape(GameObject g){return g.name==Tropical||g.name==Natural||g.name==Packaged;}
    static GameObject[] Roots(){return SceneManager.GetActiveScene().GetRootGameObjects().Where(IsLandscape).ToArray();}
    static bool Ready(){return !EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetActiveScene().name=="TRAINEX_DriverCab";}
    static bool Backup(){
        var scene=SceneManager.GetActiveScene();
        if(!Ready()||string.IsNullOrEmpty(scene.path))return false;
        if(!AssetDatabase.IsValidFolder("Assets/TRAINEX/SceneBackups"))AssetDatabase.CreateFolder("Assets/TRAINEX","SceneBackups");
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/TRAINEX/SceneBackups/DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".unity");
        if(!EditorSceneManager.SaveScene(scene,path,true)){Debug.LogError("TRAiNEX backup failed.");return false;}
        Debug.Log("TRAiNEX scene backup: "+path);return true;
    }
    static void Switch(GameObject target){
        if(!Ready()||!target)return;
        var grounds=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.name=="Ground").ToArray();
        if(grounds.Length!=1){EditorUtility.DisplayDialog("TRAiNEX","Expected one original Ground renderer. No changes made.","OK");return;}
        Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Switch TRAiNEX environment");
        foreach(var g in Roots()){Undo.RecordObject(g,"Switch environment");g.SetActive(g==target);}
        Undo.RecordObject(grounds[0],"Hide original ground");grounds[0].enabled=false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(grounds[0]);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());Undo.CollapseUndoOperations(group);
    }
    static void ActionButton(string label,Action action){if(GUILayout.Button(label))action();}
    static void InvokeOptional(Type type,string name){
        var method=type.GetMethod(name,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic,null,Type.EmptyTypes,null);
        if(method==null){
            EditorUtility.DisplayDialog("TRAiNEX",name+" is unavailable in the installed editor scripts.","OK");
            return;
        }
        try{method.Invoke(null,null);}
        catch(System.Reflection.TargetInvocationException ex){Debug.LogException(ex.InnerException??ex);}
    }
    void OnGUI(){
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("TRAiNEX Control Panel",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Existing scene is not changed when this panel opens. Save after testing. Environment switches retain both landscapes.",MessageType.Info);
        using(new EditorGUI.DisabledScope(!Ready())){
            EditorGUILayout.LabelField("Daily workflow",EditorStyles.boldLabel);
            ActionButton("Save scene",()=>EditorSceneManager.SaveScene(SceneManager.GetActiveScene()));
            cleanWebBuild=EditorGUILayout.ToggleLeft("Clean build (full rebuild)",cleanWebBuild);
            EditorGUILayout.HelpBox("One WebGL build. Installed optimization callbacks run automatically. Uncheck clean build for faster incremental builds.",MessageType.None);
            ActionButton("Build website",()=>{
                string message=cleanWebBuild?"Clean and rebuild the current WebGL simulator?":"Build the current WebGL simulator incrementally?";
                if(EditorUtility.DisplayDialog("TRAiNEX",message,"Build","Cancel"))TrainexSceneInstaller.BuildWebWithOptions(cleanWebBuild);
            });
            EditorGUILayout.Space();
            // TRAINEX_CENTRAL_ACTIONS_V1
            EditorGUILayout.LabelField("Cabin and WebGL",EditorStyles.boldLabel);
            ActionButton("Apply complete cabin panel fix",Trainex.EditorTools.TrainexCabPanelCompleteFix.Apply);
            if(typeof(TrainexControlPanel).Assembly.GetType("Trainex.TrainexDistantSceneryBuild")==null)
                EditorGUILayout.HelpBox("Optional distant-scenery optimization is not installed.",MessageType.Warning);
            var fidelity=typeof(TrainexControlPanel).Assembly.GetType("Trainex.TrainexWebCacheBuildSettings");
            using(new EditorGUI.DisabledScope(fidelity==null))
                ActionButton("Apply high fidelity rendering",()=>InvokeOptional(fidelity,"ApplyEditorAndWeb"));
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Environment",EditorStyles.boldLabel);
            foreach(var g in Roots()){
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(g.name+(g.activeSelf?" (active)":" (inactive)"));
                using(new EditorGUI.DisabledScope(g.activeSelf))ActionButton("Activate",()=>Switch(g));
                EditorGUILayout.EndHorizontal();
            }
            ActionButton("Create scene backup",()=>Backup());
            ActionButton("Preview packaged countryside",()=>{
                if(!Roots().Any(g=>g.name==Tropical)){EditorUtility.DisplayDialog("TRAiNEX","No tropical root found. Preview cancelled to protect current scene.","OK");return;}
                if(Backup())TrainexPackagedCountryside.Open();
            });
            EditorGUILayout.HelpBox("After building a preview, activate TRAINEX_Landscape3D above to restore the tropical environment. Backups are scene copies, not copies of shared assets.",MessageType.None);
            advanced=EditorGUILayout.Foldout(advanced,"Advanced setup and rendering");
            if(advanced){
                ActionButton("Apply cabin setup",()=>{if(Backup())TrainexWebRepairTools.RepairCurrentScene();});
                ActionButton("Restore baked materials and audit",TrainexBakedMaterialTools.Apply);
                ActionButton("Apply Blender-inspired lighting",TrainexRenderingCalibration.Apply);
                ActionButton("Upgrade railway environment",TrainexEnvironmentUpgrade.Apply);
                using(new EditorGUI.DisabledScope(Roots().Any(g=>g.name==Tropical)))ActionButton("Build tropical landscape (only if absent)",()=>{if(Backup())TrainexLandscape.Build();});
                ActionButton("Custom asset countryside",()=>{if(Backup())TrainexNaturalLandscape.Open();});
                ActionButton("Recreate cabin scene (destructive)",()=>{if(EditorUtility.DisplayDialog("TRAiNEX","Recreate the cabin? Existing scene objects may be replaced.","Recreate","Cancel")&&Backup())TrainexSceneInstaller.CreateCabin();});
                ActionButton("Sync camera from Blender",()=>InvokeOptional(typeof(TrainexSceneInstaller),"SyncFromBlender"));
                ActionButton("Restore saved camera",()=>InvokeOptional(typeof(TrainexSceneInstaller),"RestoreFromSavedPose"));
            }
            diagnostics=EditorGUILayout.Foldout(diagnostics,"Diagnostics");
            if(diagnostics){
                ActionButton("Check URP pipeline",TrainexSceneInstaller.ReportUrp);
                ActionButton("Verify imported meshes",TrainexSceneInstaller.VerifyMeshes);
                ActionButton("Audit camera, cutters and glass",TrainexSceneInstaller.AuditVisibility);
                ActionButton("Inspect selected materials",()=>InvokeOptional(typeof(TrainexWebRepairTools),"InspectMaterials"));
                ActionButton("Audit scene materials",()=>InvokeOptional(typeof(TrainexWebRepairTools),"Audit"));
                ActionButton("Audit imported GLB materials",()=>InvokeOptional(typeof(TrainexWebRepairTools),"AuditMaterials"));
            }
        }
        if(!Ready())EditorGUILayout.HelpBox("Open TRAINEX_DriverCab outside Play Mode.",MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }
}

// TRAINEX_CENTRAL_CABIN_V1
namespace Trainex.EditorTools
{
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

    public static class TrainexCabPanelCompleteFix
    {
        const string ScenePath = "Assets/TRAINEX/Scenes/TRAINEX_DriverCab.unity";
        const string Folder = "Assets/TRAINEX/CabPanelCompleteV3";
        const string Marker = "TRAINEX_CabinPanelCompleteFix_V3";
        static readonly string[] PreviousRoots = { "TRAINEX_AudioPanelUpgrade", "TRAINEX_AudioPanelUpgrade_V2", "TRAINEX_CabinPanelCompleteFix", "TRAINEX_CabinNoticeSign", "TRAINEX_CabinDesignPatch_RecessFix", Marker };
        sealed class Shape
        {
            public Vector3[] points;
            public int[] triangles;
        }

        static string Key(string name) { return new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray()); }

        static Transform Find(Transform root, string name)
        {
            var matches = root.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == name).ToArray();
            if (matches.Length == 0) matches = root.GetComponentsInChildren<Transform>(true).Where(t => Key(t.name)==Key(name)).ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException("Expected one '" + name + "' under " + root.name + ", found " + matches.Length + ".");
            return matches[0];
        }

        static Transform ChildPrefix(Transform root, string prefix)
        {
            var matches = root.GetComponentsInChildren<Transform>(true)
                .Where(t => Key(t.name).StartsWith(Key(prefix), StringComparison.Ordinal)).ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException("Expected one '" + prefix + "' under " + root.name + ", found " + matches.Length + ".");
            return matches[0];
        }

        static Shape Read(Transform t)
        {
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                throw new InvalidOperationException("No mesh at " + t.name);
            var mesh = mf.sharedMesh;
            // In editor edit mode Unity permits source mesh data access.
            var points = mesh.vertices;
            for (int i = 0; i < points.Length; i++) points[i] = t.TransformPoint(points[i]);
            if (points.Length == 0) throw new InvalidOperationException("Empty mesh " + t.name);
            return new Shape { points = points, triangles = mesh.triangles };
        }

        static Vector2 Span(Shape s, Vector3 axis)
        {
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            foreach (var p in s.points) { float x = Vector3.Dot(p, axis); lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
            return new Vector2(lo, hi);
        }

        static float Mid(Vector2 s) { return (s.x + s.y) * .5f; }

        static Vector3 Center(Shape s, Vector3 r, Vector3 u, Vector3 n)
        {
            return r * Mid(Span(s,r)) + u * Mid(Span(s,u)) + n * Mid(Span(s,n));
        }

        // Two-sided ray/triangle test. Only the actual dashboard mesh is sampled.
        static bool Surface(Shape board, Vector3 origin, Vector3 dir, out Vector3 hit, out Vector3 normal)
        {
            hit = normal = Vector3.zero;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i + 2 < board.triangles.Length; i += 3)
            {
                Vector3 a = board.points[board.triangles[i]];
                Vector3 e1 = board.points[board.triangles[i+1]] - a;
                Vector3 e2 = board.points[board.triangles[i+2]] - a;
                Vector3 p = Vector3.Cross(dir,e2);
                float det = Vector3.Dot(e1,p);
                if (Mathf.Abs(det) < 1e-10f) continue;
                Vector3 s = origin-a;
                float u = Vector3.Dot(s,p)/det;
                if (u < -0.00001f || u > 1.00001f) continue;
                Vector3 q = Vector3.Cross(s,e1);
                float v = Vector3.Dot(dir,q)/det;
                if (v < -0.00001f || u+v > 1.00001f) continue;
                float d = Vector3.Dot(e2,q)/det;
                if (d < 0f || d >= nearest) continue;
                nearest = d;
                hit = origin+dir*d;
                normal = Vector3.Cross(e1,e2).normalized;
                if (Vector3.Dot(normal,dir)>0) normal=-normal;
            }
            return !float.IsInfinity(nearest);
        }

        static Vector3 OnBoard(Shape board, Vector3 target, Vector3 normal, float scale)
        {
            Vector3 hit, n;
            if (!Surface(board,target+normal*(.45f*scale),-normal,out hit,out n) ||
                Vector3.Dot(n,normal)<.9f || Mathf.Abs(Vector3.Dot(hit-target,normal))>.20f*scale)
                throw new InvalidOperationException("Could not verify a nearby flat dashboard surface. No guessed placement will be saved.");
            return hit;
        }


        static void CheckFootprint(Shape board, Vector3 center, Vector3 r, Vector3 u, Vector3 n, float w, float h, float scale)
        {
            foreach (float x in new[]{-.5f,.5f}) foreach(float y in new[]{-.5f,.5f})
            {
                Vector3 corner=center+r*(x*w)+u*(y*h);
                Vector3 hit=OnBoard(board,corner,n,scale);
                if (Vector3.Distance(hit,corner)>.003f*scale)
                    throw new InvalidOperationException("Panel footprint crosses a non-flat surface. No scene changes made.");
            }
        }
        static Vector3 LabelPosition(Shape board, Shape face, Shape previous, Vector3 r, Vector3 u, Vector3 n,
            float w,float h,float scale,bool above)
        {
            Vector2 vertical=Span(face,u);
            float y=above?vertical.y+h*.5f+.005f*scale:vertical.x-h*.5f-.005f*scale;
            Vector3 target=r*Mid(Span(face,r))+u*y+n*Mid(Span(previous,n));
            Vector3 point=OnBoard(board,target,n,scale);
            if(Vector3.Distance(point,Center(previous,r,u,n))>.12f*scale)
                throw new InvalidOperationException("Replacement label is too far from its original position.");
            CheckFootprint(board,point,r,u,n,w,h,scale);
            return point;
        }
        static Material NewMaterial(string name, Color color, float metal, float smooth, Texture2D texture, List<string> created)
        {
            Shader shader=Shader.Find(texture!=null?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
            if(shader==null) shader=Shader.Find(texture!=null?"Unlit/Texture":"Standard");
            if(shader==null) throw new InvalidOperationException("No compatible panel shader.");
            Material m=new Material(shader){name=name};
            if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
            if(m.HasProperty("_Color")) m.SetColor("_Color",color);
            if(m.HasProperty("_Metallic")) m.SetFloat("_Metallic",metal);
            if(m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",smooth);
            if(m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness",smooth);
            if(texture!=null)
            {
                if(m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap",texture);
                if(m.HasProperty("_MainTex")) m.SetTexture("_MainTex",texture);
            }
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+name+".mat");
            AssetDatabase.CreateAsset(m,path);created.Add(path);return m;
        }
        static MeshRenderer AddMesh(Transform root,string name,List<Vector3> vertices,List<int>[] triangles,List<Vector2> uv,
            Material[] materials,List<string> created)
        {
            var go=new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go,"Create "+name);
            go.transform.SetParent(root,false);
            var mesh=new Mesh{name=name};
            mesh.SetVertices(vertices.Select(p=>root.InverseTransformPoint(p)).ToList());
            if(uv!=null) mesh.SetUVs(0,uv);
            mesh.subMeshCount=triangles.Length;
            for(int i=0;i<triangles.Length;i++) mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+name+".asset");
            AssetDatabase.CreateAsset(mesh,path);created.Add(path);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=materials;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }
        static void AddTri(List<int> t,int a,int b,int c,bool flip)
        { t.Add(a); t.Add(flip?c:b); t.Add(flip?b:c); }
        static void Plate(Transform root,string name,Vector3 point,Vector3 r,Vector3 u,Vector3 n,float w,float h,float scale,
            Material face,Material edge,List<string> created)
        {
            // Square in the measured dashboard plane; UVs run in the driver's left-to-right direction.
            Vector3 front=point+n*.0021f*scale,back=point+n*.0004f*scale;
            var v=new List<Vector3>();var uv=new List<Vector2>();
            foreach(Vector3 center in new[]{front,back})
            {
                v.Add(center-r*w*.5f-u*h*.5f);v.Add(center+r*w*.5f-u*h*.5f);
                v.Add(center+r*w*.5f+u*h*.5f);v.Add(center-r*w*.5f+u*h*.5f);
                uv.AddRange(new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)});
            }
            bool flip=Vector3.Dot(Vector3.Cross(r,u),n)<0;
            var f=new List<int>();var e=new List<int>();
            AddTri(f,0,1,2,flip);AddTri(f,0,2,3,flip);
            for(int i=0;i<4;i++){int j=(i+1)%4;AddTri(e,i,i+4,j+4,flip);AddTri(e,i,j+4,j,flip);}
            AddMesh(root,name,v,new[]{f,e},uv,new[]{face,edge},created);
        }
        static void Speaker(Transform root,Vector3 point,Vector3 r,Vector3 u,Vector3 n,float scale,
            Material dark,Material rim,List<string> created)
        {
            // No rectangular enclosure. Two rows of circular dark recess marks with thin rims.
            const int cols=7, rows=2, segments=20;
            float pitch=.009f*scale, radius=.0025f*scale, outer=.0031f*scale;
            bool flip=Vector3.Dot(Vector3.Cross(r,u),n)<0;
            var v=new List<Vector3>();var t=new List<int>();var e=new List<int>();
            for(int y=0;y<rows;y++) for(int x=0;x<cols;x++)
            {
                Vector3 p=point+r*((x-(cols-1)*.5f)*pitch)+u*((y-(rows-1)*.5f)*pitch);
                int c=v.Count;v.Add(p+n*.0006f*scale);
                for(int j=0;j<segments;j++)
                {
                    float a=j*2*Mathf.PI/segments;Vector3 d=r*Mathf.Cos(a)+u*Mathf.Sin(a);
                    v.Add(p+d*radius+n*.0006f*scale);v.Add(p+d*outer+n*.0011f*scale);
                }
                for(int j=0;j<segments;j++)
                {
                    int a=c+1+2*j,b=c+1+2*((j+1)%segments);
                    AddTri(t,c,a,b,flip);AddTri(e,a,a+1,b+1,flip);AddTri(e,a,b+1,b,flip);
                }
            }
            AddMesh(root,"Speaker_14_Round_Recess_Details",v,new[]{t,e},null,new[]{dark,rim},created);
        }
        // TRAINEX_CENTRAL_CABIN_DETAILS_V2 -- all authored cabin design details live here.
        sealed class CabinDetailsLayout
        {
            public Vector3 cabinet, right, up, normal;
            public Transform cabinetSource;
            public Vector3 notice, noticeRight, noticeUp, noticeNormal;
            public Texture2D noticeTexture, selectorTexture;
        }

        static CabinDetailsLayout PrepareCabinDetails(Transform model, Vector3 dashboardNormal, float scale)
        {
            // The actual blank right-hand cabinet, beside the two telephone handsets.
            Transform cabinetSource=Find(model,"Right_Table_Desk_Part_01.002");
            Shape cabinet = Read(cabinetSource);
            Shape telephone = Read(ChildPrefix(Find(model,"Driver_Intercom_Telephone"),"HANDSET_LIFTABLE | sculpted grey telephone handset"));
            Shape rearDoor = Read(Find(model,"RearDoor"));
            Shape rearWall = Read(Find(model,"Cab_Shell_B"));
            Vector3 longitudinal=Vector3.ProjectOnPlane(dashboardNormal,Vector3.up).normalized;
            if(longitudinal.sqrMagnitude<.9f) throw new InvalidOperationException("Cabin front direction is invalid.");
            Vector3 across=Vector3.Cross(Vector3.up,longitudinal).normalized;
            Vector3 target=across*Mid(Span(cabinet,across))+Vector3.up*Mid(Span(cabinet,Vector3.up))+
                longitudinal*(Span(cabinet,longitudinal).y+.18f*scale);
            Vector3 hit,normal;
            if(!Surface(cabinet,target,-longitudinal,out hit,out normal)||Vector3.Dot(normal,longitudinal)<.97f)
                throw new InvalidOperationException("Could not locate the cabinet face beside the telephones.");
            Vector3 up=Vector3.ProjectOnPlane(Vector3.up,normal).normalized;
            Vector3 right=Vector3.Cross(up,normal).normalized;
            // Confirm the cabinet is beside the phone, not on its occupied face.
            float phoneOffset=Vector3.Dot(hit-Center(telephone,right,up,normal),right);
            if(Mathf.Abs(phoneOffset)<.24f*scale || Mathf.Abs(phoneOffset)>.85f*scale)
                throw new InvalidOperationException("Cabinet is not beside the expected intercom telephone.");
            CheckFootprint(cabinet,hit,right,up,normal,.425f*scale,.610f*scale,scale);

            // Place the notice on the rear bulkhead, to the cabinet side of the rear door.
            Vector3 backNormal=-longitudinal;
            Vector3 backRight=Vector3.Cross(Vector3.up,backNormal).normalized;
            float doorX=Mid(Span(rearDoor,backRight));
            float side=Mathf.Sign(Vector3.Dot(hit,backRight)-doorX);
            float y=Span(rearDoor,Vector3.up).y-.45f*scale;
            Vector3 guess=backRight*(doorX+side*.75f*scale)+Vector3.up*y+
                backNormal*Mid(Span(rearDoor,backNormal));
            Vector3 wall, wallNormal;
            if(!Surface(rearWall,guess+backNormal*.45f*scale,-backNormal,out wall,out wallNormal)||
               Vector3.Dot(wallNormal,backNormal)<.97f||Vector3.Distance(wall,guess)>.20f*scale)
                throw new InvalidOperationException("Could not verify the rear bulkhead surface.");
            backNormal=wallNormal;
            backRight=Vector3.Cross(Vector3.up,backNormal).normalized;
            Vector3 backUp=Vector3.ProjectOnPlane(Vector3.up,backNormal).normalized;
            CheckFootprint(rearWall,wall,backRight,backUp,backNormal,.44f*scale,.145f*scale,scale);
            // Do not put the sign over the rear door or window.
            Vector2 doorSpan=Span(rearDoor,backRight);
            float sx=Vector3.Dot(wall,backRight);
            if(sx+.22f*scale>doorSpan.x && sx-.22f*scale<doorSpan.y)
                throw new InvalidOperationException("Notice would overlap the rear door.");
            var notice=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/CabinWallNotice.png");
            var selector=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/EtcsSelectorFace.png");
            if(notice==null||selector==null) throw new InvalidOperationException("Cabin details textures missing. Reinstall the complete design patch.");
            return new CabinDetailsLayout{cabinet=hit,right=right,up=up,normal=normal,cabinetSource=cabinetSource,
                notice=wall,noticeRight=Vector3.Cross(backNormal,backUp).normalized,noticeUp=backUp,noticeNormal=backNormal,
                noticeTexture=notice,selectorTexture=selector};
        }

        // One shared mesh builder groups the small decorative pieces by material.
        // Coordinates are metres relative to the sampled mounting plane, +Z toward the cab.
        sealed class CabinDetailMesh
        {
            readonly Vector3 p,r,u,n;
            readonly float scale;
            readonly List<Vector3> verts=new List<Vector3>();
            readonly List<List<int>> tris=new List<List<int>>();
            readonly List<Material> mats=new List<Material>();
            public CabinDetailMesh(Vector3 point,Vector3 right,Vector3 up,Vector3 normal,float s)
            {p=point;r=right;u=up;n=normal;scale=s;}
            Vector3 W(Vector3 v){return p+(r*v.x+u*v.y+n*v.z)*scale;}
            List<int> Indices(Material m)
            {int i=mats.IndexOf(m);if(i<0){i=mats.Count;mats.Add(m);tris.Add(new List<int>());}return tris[i];}
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Material m)
            {
                var t=Indices(m);int i=verts.Count;
                verts.Add(W(a));verts.Add(W(b));verts.Add(W(c));verts.Add(W(d));
                bool flip=Vector3.Dot(Vector3.Cross(r,u),n)<0;
                AddTri(t,i,i+1,i+2,flip);AddTri(t,i,i+2,i+3,flip);
            }
            void Tri(Vector3 a,Vector3 b,Vector3 c,Material m)
            {
                var t=Indices(m);int i=verts.Count;
                verts.Add(W(a));verts.Add(W(b));verts.Add(W(c));
                AddTri(t,i,i+1,i+2,Vector3.Dot(Vector3.Cross(r,u),n)<0);
            }
            public void Box(float x,float y,float z,float w,float h,float depth,Material m)
            {
                float l=x-w*.5f,rr=x+w*.5f,b=y-h*.5f,t=y+h*.5f,f=z+depth*.5f,k=z-depth*.5f;
                Vector3 a=new Vector3(l,b,f),bb=new Vector3(rr,b,f),c=new Vector3(rr,t,f),d=new Vector3(l,t,f);
                Vector3 e=new Vector3(l,b,k),ff=new Vector3(rr,b,k),g=new Vector3(rr,t,k),hh=new Vector3(l,t,k);
                Quad(a,bb,c,d,m);Quad(ff,e,hh,g,m);Quad(e,a,d,hh,m);Quad(bb,ff,g,c,m);Quad(d,c,g,hh,m);Quad(e,ff,bb,a,m);
            }
            public void Rounded(float x,float y,float z,float w,float h,float depth,float rad,Material m)
            {
                rad=Mathf.Min(rad,Mathf.Min(w,h)*.499f);
                var ring=new List<Vector2>();
                for(int corner=0;corner<4;corner++)
                {
                    float cx=(corner==0||corner==3)?w*.5f-rad:-w*.5f+rad;
                    float cy=corner<2?h*.5f-rad:-h*.5f+rad;
                    for(int j=0;j<=6;j++){
                        float a=(corner*90+j*15)*Mathf.Deg2Rad;
                        ring.Add(new Vector2(x+cx+rad*Mathf.Cos(a),y+cy+rad*Mathf.Sin(a)));
                    }
                }
                float f=z+depth*.5f,k=z-depth*.5f;
                for(int i=0;i<ring.Count;i++){
                    Vector2 a=ring[i],b=ring[(i+1)%ring.Count];
                    Vector3 A=new Vector3(a.x,a.y,f),B=new Vector3(b.x,b.y,f),C=new Vector3(b.x,b.y,k),D=new Vector3(a.x,a.y,k);
                    Tri(new Vector3(x,y,f),A,B,m);
                    Quad(A,D,C,B,m);
                }
            }
            public void Screw(float x,float y,float z,Material metal,Material dark,float radius=.0032f)
            {
                Rounded(x,y,z,radius*2,radius*2,.002f,radius,metal);
                Box(x,y,z+.0012f,radius*1.2f,.00065f,.0005f,dark);
                Box(x,y,z+.0012f,.00065f,radius*1.2f,.0005f,dark);
            }
            public void Build(Transform root,string name,List<string> created)
            {AddMesh(root,name,verts,tris.ToArray(),null,mats.ToArray(),created);}
        }

        static Material ClearCabinetGlass(List<string> created)
        {
            // Use URP's transparent render state, not an opaque material with alpha alone.
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null) throw new InvalidOperationException("URP Lit shader is required for the clear protective cover.");
            var mat=new Material(shader){name="ETCS_Clear_Protective_Glass"};
            // Two physical pane faces: combined alpha ~.144, matching the previous single face.
            mat.SetColor("_BaseColor",new Color(.74f,.85f,.92f,.075f));
            mat.SetFloat("_Surface",1f);mat.SetFloat("_Blend",0f);
            mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite",0f);mat.SetFloat("_Cull",0f);mat.SetFloat("_Metallic",0f);mat.SetFloat("_Smoothness",.9f);
            if(mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            if(mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            mat.SetOverrideTag("RenderType","Transparent");mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue=(int)RenderQueue.Transparent;mat.SetShaderPassEnabled("ShadowCaster",false);
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/ETCS_Clear_Protective_Glass.mat");
            AssetDatabase.CreateAsset(mat,path);created.Add(path);return mat;
        }

        static void RoundedNotice(Transform root,CabinDetailsLayout d,float scale,Material face,Material edge,List<string> created)
        {
            const float w=.44f,h=.145f,rad=.009f;
            var v=new List<Vector3>();var uv=new List<Vector2>();var f=new List<int>();var e=new List<int>();
            var ring=new List<Vector2>();
            for(int corner=0;corner<4;corner++)
            {
                float cx=(corner==0||corner==3)?w*.5f-rad:-w*.5f+rad;
                float cy=corner<2?h*.5f-rad:-h*.5f+rad;
                for(int j=0;j<=8;j++){
                    float a=(corner*90+j*11.25f)*Mathf.Deg2Rad;
                    ring.Add(new Vector2(cx+rad*Mathf.Cos(a),cy+rad*Mathf.Sin(a)));
                }
            }
            v.Add(d.notice+d.noticeNormal*.0021f*scale);uv.Add(new Vector2(.5f,.5f));
            foreach(float z in new[]{.0021f,.0005f}) foreach(Vector2 q in ring){
                v.Add(d.notice+(d.noticeRight*q.x+d.noticeUp*q.y+d.noticeNormal*z)*scale);
                uv.Add(new Vector2(q.x/w+.5f,q.y/h+.5f));
            }
            bool flip=Vector3.Dot(Vector3.Cross(d.noticeRight,d.noticeUp),d.noticeNormal)<0;
            int count=ring.Count;
            for(int i=0;i<count;i++){
                int a=1+i,b=1+(i+1)%count;AddTri(f,0,a,b,flip);
                AddTri(e,a,a+count,b+count,flip);AddTri(e,a,b+count,b,flip);
            }
            AddMesh(root,"Rear_Wall_Bilingual_Simulator_Notice",v,new[]{f,e},uv,new[]{face,edge},created);
        }

        // Two apertures in the measured cabinet face. Coordinates in metres, before scene scale.
        static readonly Rect[] CabinetApertures = {
            new Rect(-.105f-.076f,.171f-.091f,.152f,.182f),
            new Rect(.105f-.076f,.170f-.071f,.152f,.142f)
        };
        const string CutMeshName="TRAINEX_Cabinet_Cut_Face";
        struct CutVertex
        {
            public Vector3 p,n;
            public Vector4 tangent;
            public Vector2 uv,uv2;
            public Color color;
            public static CutVertex Lerp(CutVertex a,CutVertex b,float t)
            {return new CutVertex{p=Vector3.Lerp(a.p,b.p,t),n=Vector3.Lerp(a.n,b.n,t).normalized,
                tangent=Vector4.Lerp(a.tangent,b.tangent,t),uv=Vector2.Lerp(a.uv,b.uv,t),
                uv2=Vector2.Lerp(a.uv2,b.uv2,t),color=Color.Lerp(a.color,b.color,t)};}
        }
        static Vector3 CabinetCoordinates(CabinDetailsLayout d,Vector3 world,float scale)
        {
            Vector3 q=world-d.cabinet;
            return new Vector3(Vector3.Dot(q,d.right),Vector3.Dot(q,d.up),Vector3.Dot(q,d.normal))/scale;
        }
        static float CutDistance(CutVertex v,Transform source,CabinDetailsLayout d,float scale,int side,Rect hole)
        {
            Vector3 q=CabinetCoordinates(d,source.TransformPoint(v.p),scale);
            switch(side){case 0:return q.x-hole.xMin;case 1:return hole.xMax-q.x;
                case 2:return q.y-hole.yMin;default:return hole.yMax-q.y;}
        }
        static List<CutVertex> ClipHalf(List<CutVertex> input,Transform source,CabinDetailsLayout d,float scale,int side,Rect hole,bool inside)
        {
            var output=new List<CutVertex>();if(input.Count==0)return output;
            CutVertex a=input[input.Count-1];float da=CutDistance(a,source,d,scale,side,hole);
            foreach(CutVertex b in input){float db=CutDistance(b,source,d,scale,side,hole);
                bool ia=inside?da>=0:da<=0,ib=inside?db>=0:db<=0;
                if(ia!=ib)output.Add(CutVertex.Lerp(a,b,da/(da-db)));
                if(ib)output.Add(b);a=b;da=db;}
            return output;
        }
        static List<List<CutVertex>> SubtractHole(List<CutVertex> poly,Transform source,CabinDetailsLayout d,float scale,Rect hole,out float removed)
        {
            var result=new List<List<CutVertex>>();var remaining=poly;
            for(int side=0;side<4&&remaining.Count>=3;side++){
                var outside=ClipHalf(remaining,source,d,scale,side,hole,false);
                if(outside.Count>=3)result.Add(outside);
                remaining=ClipHalf(remaining,source,d,scale,side,hole,true);
            }
            removed=0;
            for(int i=1;i+1<remaining.Count;i++){
                Vector3 a=CabinetCoordinates(d,source.TransformPoint(remaining[0].p),scale);
                Vector3 b=CabinetCoordinates(d,source.TransformPoint(remaining[i].p),scale);
                Vector3 c=CabinetCoordinates(d,source.TransformPoint(remaining[i+1].p),scale);
                removed+=Vector3.Cross(b-a,c-a).magnitude*.5f;
            }
            return result;
        }
        static void CutCabinetFace(CabinDetailsLayout d,float scale,List<string> created)
        {
            Transform source=d.cabinetSource;
            var mf=source.GetComponent<MeshFilter>();var mr=source.GetComponent<MeshRenderer>();
            if(mf==null||mr==null||mf.sharedMesh==null)throw new InvalidOperationException("Cabinet mesh missing.");
            Mesh old=mf.sharedMesh;
            if(old.subMeshCount!=1||old.vertexCount>3000||old.GetTopology(0)!=MeshTopology.Triangles)
                throw new InvalidOperationException("Cabinet mesh topology changed. No destructive cut attempted.");
            var p=old.vertices;var n=old.normals;var uv=old.uv;var uv2=old.uv2;var tan=old.tangents;var col=old.colors;
            if(n.Length!=p.Length)throw new InvalidOperationException("Cabinet normals missing.");
            var output=new List<CutVertex>();var indices=new List<int>();float[] area=new float[CabinetApertures.Length];
            var src=new CutVertex[p.Length];
            for(int i=0;i<p.Length;i++)src[i]=new CutVertex{p=p[i],n=n[i],uv=uv.Length==p.Length?uv[i]:Vector2.zero,
                uv2=uv2.Length==p.Length?uv2[i]:Vector2.zero,tangent=tan.Length==p.Length?tan[i]:Vector4.zero,color=col.Length==p.Length?col[i]:Color.white};
            // Only triangles on the verified front plane are cut. All bevels, back and sides retain their geometry.
            var oldIndices=old.GetTriangles(0);
            for(int i=0;i<oldIndices.Length;i+=3){
                var poly=new List<CutVertex>{src[oldIndices[i]],src[oldIndices[i+1]],src[oldIndices[i+2]]};
                var pieces=new List<List<CutVertex>>{poly};
                if(poly.All(v=>Mathf.Abs(CabinetCoordinates(d,source.TransformPoint(v.p),scale).z)<.0015f)){
                    for(int h=0;h<CabinetApertures.Length;h++){
                        var next=new List<List<CutVertex>>();
                        foreach(var piece in pieces){float removed;next.AddRange(SubtractHole(piece,source,d,scale,CabinetApertures[h],out removed));area[h]+=removed;}
                        pieces=next;
                    }
                }
                foreach(var piece in pieces)for(int j=1;j+1<piece.Count;j++){
                    if(Vector3.Cross(piece[j].p-piece[0].p,piece[j+1].p-piece[0].p).sqrMagnitude<1e-18f)continue;
                    foreach(var v in new[]{piece[0],piece[j],piece[j+1]}){indices.Add(output.Count);output.Add(v);}
                }
            }
            for(int h=0;h<area.Length;h++)if(Mathf.Abs(area[h]-CabinetApertures[h].width*CabinetApertures[h].height)>.0005f)
                throw new InvalidOperationException("Cabinet opening was not fully verified against the source front face. No scene changes saved.");
            // The original imported MeshFilter is untouched; only its renderer is hidden.
            var mesh=new Mesh{name=CutMeshName};mesh.SetVertices(output.Select(v=>v.p).ToList());mesh.SetNormals(output.Select(v=>v.n).ToList());
            if(uv.Length==p.Length)mesh.SetUVs(0,output.Select(v=>v.uv).ToList());
            if(uv2.Length==p.Length)mesh.SetUVs(1,output.Select(v=>v.uv2).ToList());
            if(tan.Length==p.Length)mesh.SetTangents(output.Select(v=>v.tangent).ToList());
            if(col.Length==p.Length)mesh.SetColors(output.Select(v=>v.color).ToList());
            mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
            string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/"+CutMeshName+".asset");AssetDatabase.CreateAsset(mesh,path);created.Add(path);
            var previous=source.Find(CutMeshName);if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);
            var go=new GameObject(CutMeshName);Undo.RegisterCreatedObjectUndo(go,"Create cabinet cut face");go.transform.SetParent(source,false);go.layer=source.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=mr.sharedMaterials;
            renderer.shadowCastingMode=mr.shadowCastingMode;renderer.receiveShadows=mr.receiveShadows;
            renderer.lightProbeUsage=mr.lightProbeUsage;renderer.reflectionProbeUsage=mr.reflectionProbeUsage;
            Undo.RecordObject(mr,"Hide original solid cabinet face");mr.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
        }
        static void CoverWithOpenings(CabinDetailMesh b,float w,float h,float z,float thickness,Material material)
        {
            var xs=new List<float>{-w*.5f,w*.5f};var ys=new List<float>{-h*.5f,h*.5f};
            foreach(var hole in CabinetApertures){xs.Add(hole.xMin);xs.Add(hole.xMax);ys.Add(hole.yMin);ys.Add(hole.yMax);}
            xs.Sort();ys.Sort();
            for(int x=0;x+1<xs.Count;x++)for(int y=0;y+1<ys.Count;y++){
                float cx=(xs[x]+xs[x+1])*.5f,cy=(ys[y]+ys[y+1])*.5f;
                if(CabinetApertures.Any(hole=>hole.Contains(new Vector2(cx,cy))))continue;
                b.Box(cx,cy,z,xs[x+1]-xs[x],ys[y+1]-ys[y],thickness,material);
            }
        }
        static void Pocket(CabinDetailMesh b,Rect h,float depth,Material trim,Material black)
        {
            const float lip=.002f;
            float x=h.center.x,y=h.center.y;
            b.Box(x,y,-depth,h.width,h.height,.002f,black);
            b.Box(h.xMin+lip*.5f,y,-depth*.5f,lip,h.height,depth,trim);
            b.Box(h.xMax-lip*.5f,y,-depth*.5f,lip,h.height,depth,trim);
            b.Box(x,h.yMin+lip*.5f,-depth*.5f,h.width,lip,depth,trim);
            b.Box(x,h.yMax-lip*.5f,-depth*.5f,h.width,lip,depth,trim);
        }

        // TRAINEX_ETCS_FINGER_GUARD_V1: watertight thin pane with a genuine circular through-hole.
        // The radial sectors meet the rectangle at its exact corners, avoiding a jagged outline.
        static void BuildEtcsFingerGuard(Transform root,CabinDetailsLayout d,float scale,float ex,float ey,
            Material glass,List<string> created)
        {
            const float hw=.068f,hh=.083f,radius=.015f,front=.0038f,back=.0022f;
            Vector2 center=new Vector2(0f,-.052f);
            var angles=new List<float>();
            for(int i=0;i<64;i++)angles.Add(i*2f*Mathf.PI/64f);
            foreach(float x in new[]{-hw,hw})foreach(float y in new[]{-hh,hh})
            {
                float a=Mathf.Atan2(y-center.y,x-center.x);
                if(a<0f)a+=2f*Mathf.PI;
                angles.Add(a);
            }
            angles.Sort();
            var unique=new List<float>();
            foreach(float a in angles)if(unique.Count==0||a-unique[unique.Count-1]>.00001f)unique.Add(a);
            var inner=new List<Vector2>();var outer=new List<Vector2>();
            foreach(float a in unique)
            {
                Vector2 ray=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                float tx=Mathf.Abs(ray.x)<.000001f?float.PositiveInfinity:((ray.x>0f?hw:-hw)-center.x)/ray.x;
                float ty=Mathf.Abs(ray.y)<.000001f?float.PositiveInfinity:((ray.y>0f?hh:-hh)-center.y)/ray.y;
                inner.Add(center+ray*radius);
                outer.Add(center+ray*Mathf.Min(tx,ty));
            }
            var v=new List<Vector3>();var t=new List<int>();
            bool flip=Vector3.Dot(Vector3.Cross(d.right,d.up),d.normal)<0f;
            Vector3 P(Vector2 q,float z){return d.cabinet+(d.right*(ex+q.x)+d.up*(ey+q.y)+d.normal*z)*scale;}
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 e)
            {
                int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(e);
                AddTri(t,i,i+1,i+2,flip);AddTri(t,i,i+2,i+3,flip);
            }
            for(int i=0;i<inner.Count;i++)
            {
                int j=(i+1)%inner.Count;
                Vector2 a=inner[i],b=inner[j],c=outer[i],e=outer[j];
                Quad(P(a,front),P(c,front),P(e,front),P(b,front)); // front face
                Quad(P(b,back),P(e,back),P(c,back),P(a,back)); // rear face
                Quad(P(a,front),P(b,front),P(b,back),P(a,back)); // hole wall
                Quad(P(c,front),P(c,back),P(e,back),P(e,front)); // outer edge
            }
            var renderer=AddMesh(root,"ETCS_Hinged_Clear_Guard",v,new[]{t},null,new[]{glass},created);
            renderer.receiveShadows=false;
        }

        static void BuildCabinDetails(Transform root,CabinDetailsLayout d,float scale,List<string> created)
        {
            Material panel=NewMaterial("Cabinet_Graphite",new Color(.19f,.21f,.23f),.18f,.35f,null,created);
            Material trim=NewMaterial("Cabinet_Dark_Trim",new Color(.055f,.064f,.075f),.15f,.36f,null,created);
            Material black=NewMaterial("Cabinet_Recess",new Color(.014f,.018f,.021f),0,.3f,null,created);
            Material steel=NewMaterial("Cabinet_Satin_Steel",new Color(.60f,.63f,.65f),.6f,.42f,null,created);
            Material rubber=NewMaterial("Selector_Black_Handle",new Color(.048f,.052f,.057f),.05f,.4f,null,created);
            Material mark=NewMaterial("Selector_Index_Mark",new Color(.91f,.92f,.91f),0,.4f,null,created);
            Material face=NewMaterial("ETCS_Selector_Engraving",Color.white,0,.35f,d.selectorTexture,created);
            Material notice=NewMaterial("Rear_Wall_Notice_Print",Color.white,0,.35f,d.noticeTexture,created);
            Material redEdge=NewMaterial("Rear_Wall_Notice_Edge",new Color(.66f,.015f,.025f),0,.4f,null,created);
            Material glass=ClearCabinetGlass(created);
            var b=new CabinDetailMesh(d.cabinet,d.right,d.up,d.normal,scale);
            // Service door cover, perimeter seam, hinges and latches.
            CutCabinetFace(d,scale,created);
            CoverWithOpenings(b,.425f,.610f,.0035f,.006f,trim);
            CoverWithOpenings(b,.414f,.599f,.007f,.005f,panel);
            foreach(var aperture in CabinetApertures)Pocket(b,aperture,.071f,trim,black);
            // TRAINEX: omit the protruding oblong side-hinge decorations.
            // The ETCS top hinge and opposite cabinet latches are retained.
            foreach(float y in new[]{.278f,-.278f}){
                b.Rounded(.179f,y,.013f,.035f,.026f,.008f,.009f,steel);
                b.Rounded(.179f,y,.019f,.025f,.013f,.004f,.006f,trim);
            }
            // Two pressed-louvre banks with a dark slot beneath each raised metal lip.
            foreach(float y in new[]{-.063f,-.213f}){
                b.Rounded(0,y,.011f,.32f,.111f,.003f,.005f,trim);
                b.Rounded(0,y,.013f,.314f,.105f,.002f,.005f,panel);
                foreach(float x in new[]{-.077f,.077f}) for(int k=0;k<3;k++){
                    float yy=y+.027f-k*.027f;
                    b.Rounded(x,yy-.005f,.015f,.116f,.010f,.0015f,.005f,black);
                    b.Rounded(x,yy+.001f,.021f,.120f,.014f,.012f,.0065f,panel);
                }
                foreach(float x in new[]{-.147f,.147f})foreach(float dy in new[]{-.043f,.043f})
                    b.Screw(x,y+dy,.015f,steel,black,.0025f); // seat on louvre face (z=.014)
            }
            // Audio module and selector are physically behind the original cabinet face (z=0).
            b.Rounded(.105f,.17f,-.060f,.137f,.127f,.003f,.003f,trim);
            for(int row=0;row<7;row++)for(int col=0;col<3;col++)
                b.Rounded(.066f+col*.021f,.21f-row*.013f,-.058f,.017f,.0045f,.001f,.0015f,black);
            b.Rounded(.151f,.17f,-.053f,.037f,.037f,.010f,.018f,black);
            b.Rounded(.151f,.17f,-.043f,.029f,.029f,.016f,.014f,steel);
            b.Box(.151f,.178f,-.034f,.002f,.010f,.001f,black);
            float ex=-.105f,ey=.171f;
            b.Rounded(ex,ey,-.064f,.136f,.165f,.006f,.006f,trim);
            // Mount selector below the cabinet opening. Handle retains its existing decorative position.
            b.Rounded(ex-.012f,ey-.012f,-.050f,.047f,.047f,.018f,.023f,steel);
            b.Rounded(ex-.012f,ey-.012f,-.036f,.038f,.038f,.018f,.018f,rubber);
            b.Rounded(ex-.012f,ey-.049f,-.036f,.024f,.073f,.018f,.010f,rubber);
            b.Rounded(ex-.012f,ey-.001f,-.026f,.006f,.006f,.001f,.0028f,mark);
            // Center all four heads inside the printed plate corners, seated on its front plane.
            foreach(float x in new[]{-.046f,.046f})foreach(float y in new[]{-.061f,.061f})
                b.Screw(ex+x,ey+y,-.0569f,steel,black,.0025f);
            // Hinged transparent guard sits nearly flush at the opening, with no tall surface-mounted rails.
            foreach(float x in new[]{-.072f,.072f})b.Box(ex+x,ey,.001f,.0035f,.177f,.005f,trim);
            b.Box(ex,ey-.088f,.002f,.148f,.004f,.005f,steel);
            b.Rounded(ex,ey+.087f,.006f,.125f,.013f,.011f,.006f,steel);
            // A real mounting leaf joins the hinge barrel; screw heads sit on this leaf,
            // not suspended below the barrel or outside its edges.
            b.Rounded(ex,ey+.0715f,.0065f,.120f,.020f,.003f,.002f,steel);
            foreach(float x in new[]{-.043f,0f,.043f})b.Screw(ex+x,ey+.072f,.009f,steel,black,.0026f);
            b.Build(root,"Right_Cabinet_Service_Cover_and_ETCS_Details",created);
            // Face print is behind the selector. Clear pane remains in front of the entire handle.
            Vector3 label=d.cabinet+(d.right*ex+d.up*ey+d.normal*(-.060f))*scale;
            Plate(root,"ETCS_CUT_Selector_Face",label,Vector3.Cross(d.normal,d.up).normalized,d.up,d.normal,.112f*scale,.144f*scale,scale,face,steel,created);
            BuildEtcsFingerGuard(root,d,scale,ex,ey,glass,created);
            RoundedNotice(root,d,scale,notice,redEdge,created);
        }

        static void HideLabel(Transform label)
        {
            // Only the explicitly identified imported label objects. Never disable a control or collider.
            foreach(var renderer in label.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(renderer,"Hide superseded nameplate");renderer.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }
        static GameObject ExactSceneObject(Scene scene,string name)
        {
            var matches=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                .Where(t=>t.name==name).ToArray();
            if(matches.Length!=1) throw new InvalidOperationException("Expected one scene object named "+name+", found "+matches.Length+".");
            return matches[0].gameObject;
        }
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){EditorUtility.DisplayDialog("TRAINEX","Exit Play mode first.","OK");return;}
            Scene scene=EditorSceneManager.GetActiveScene();
            if(scene.path!=ScenePath){EditorUtility.DisplayDialog("TRAINEX","Open the TRAINEX_DriverCab scene first. No scene was changed.","OK");return;}
            if(scene.isDirty){EditorUtility.DisplayDialog("TRAINEX","Save your existing scene changes with Ctrl+S first.","OK");return;}
            int undo=-1;var created=new List<string>();
            try
            {
                Transform model=ExactSceneObject(scene,"TRAINEX_Cabin_Source_GLTF").transform;
                Transform camera=ExactSceneObject(scene,"TRAINEX_Driver_Camera").transform;
                // TRAINEX_SIM_MOVING_DETAILS_V1: attach generated parts to the actual moving hierarchy.
                var cabinRuntime=ExactSceneObject(scene,"TRAINEX_Bridge").GetComponent<global::Trainex.TrainexCabinRuntime>();
                Transform motionRoot=cabinRuntime!=null?cabinRuntime.sourceModelRoot:null;
                if(motionRoot==null || !(motionRoot==model || motionRoot.IsChildOf(model) || model.IsChildOf(motionRoot)))
                    throw new InvalidOperationException("Cabin runtime movement root could not be verified. No panel changes made.");
                Shape board=Read(Find(model,"Front_Display_Board"));
                Transform door=Find(model,"All_Doors_Closed_Indicator");
                Shape d=Read(ChildPrefix(door,"Front | front-facing graphite overlay"));
                Transform brake=Find(model,"EMERGENCY_Brake_SButton");
                Shape b=Read(Find(brake,"E_STOP_Mounting_Plate_70x70mm"));
                Transform voice=Find(model,"Voice_Level_Indicator");
                Transform voiceFace=Find(voice,"02_Front_Face_Plate");Shape v=Read(voiceFace);
                Renderer vr=voiceFace.GetComponent<Renderer>();
                if(vr==null||vr.sharedMaterials.Length==0) throw new InvalidOperationException("Voice face renderer is missing.");
                for(int i=1;i<=10;i++) Find(voice,"Voice_Level_LED_"+i.ToString("00")+"_OFF");
                Transform dl=Find(model,"label_ALL_DOORS_INDICATOR"),bl=Find(model,"label_EMERGENCY_BRAKE_BUTTON_02.001");
                Shape dp=Read(ChildPrefix(dl,"Plate_Outer_Raised_Border")),bp=Read(ChildPrefix(bl,"Plate_Outer_Raised_Border"));
                Read(ChildPrefix(dl,"Text_ALL_DOORS_INDICATOR"));Read(ChildPrefix(bl,"Text_EMERGENCY_BRAKE_BUTTON_02"));
                Vector3 approx=d.points.Aggregate(Vector3.zero,(sum,p)=>sum+p)/d.points.Length;
                Vector3 toward=(camera.position-approx).normalized;
                Vector3 hit,n;
                if(!Surface(board,approx+toward*.5f,-toward,out hit,out n)) throw new InvalidOperationException("Cannot locate the dashboard surface.");
                Vector3 u=Vector3.ProjectOnPlane(Vector3.up,n).normalized;
                if(u.sqrMagnitude<.9f) throw new InvalidOperationException("Unexpected dashboard orientation.");
                Vector3 r=Vector3.Cross(u,n).normalized;
                if(Vector3.Dot(r,camera.right)<0)r=-r;
                Vector2 dw=Span(d,r);float scale=(dw.y-dw.x)/.126f;
                if(scale<.25f||scale>4f) throw new InvalidOperationException("Unexpected cabin scale.");
                float doorW=.094f*scale,doorH=.029f*scale,brakeW=.082f*scale,brakeH=.032f*scale;
                Vector3 doorP=LabelPosition(board,d,dp,r,u,n,doorW,doorH,scale,true);
                Vector3 brakeP=LabelPosition(board,b,bp,r,u,n,brakeW,brakeH,scale,false);
                Vector3 speakerP=OnBoard(board,r*Mid(Span(v,r))+u*(Span(v,u).y+.040f*scale)+n*Mid(Span(v,n)),n,scale);
                float sw=.062f*scale,sh=.018f*scale;
                float voiceW=.075f*scale,voiceH=.026f*scale;
                Vector3 voiceP=OnBoard(board,r*Mid(Span(v,r))+u*(Span(v,u).x-voiceH*.5f-.007f*scale)+n*Mid(Span(v,n)),n,scale);
                CheckFootprint(board,voiceP,r,u,n,voiceW,voiceH,scale);
                foreach(Shape face in new[]{d,b,v})
                {
                    Vector2 a=Span(face,r),h=Span(face,u);float x=Vector3.Dot(voiceP,r),y=Vector3.Dot(voiceP,u);
                    if(x+voiceW*.5f>a.x&&x-voiceW*.5f<a.y&&y+voiceH*.5f>h.x&&y-voiceH*.5f<h.y)
                        throw new InvalidOperationException("Voice nameplate would overlap an existing control.");
                }
                CheckFootprint(board,speakerP,r,u,n,sw,sh,scale);
                foreach(Shape face in new[]{d,b,v})
                {
                    Vector2 a=Span(face,r),h=Span(face,u);float x=Vector3.Dot(speakerP,r),y=Vector3.Dot(speakerP,u);
                    if(x+sw*.5f>a.x&&x-sw*.5f<a.y&&y+sh*.5f>h.x&&y-sh*.5f<h.y)
                        throw new InvalidOperationException("Speaker detail would overlap an existing control.");
                }
                CabinDetailsLayout details=PrepareCabinDetails(model,n,scale);
                Texture2D dt=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/DoorLabel.png"),bt=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/BrakeLabel.png");
                Texture2D vt=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/VoiceLabel.png");
                if(dt==null||bt==null||vt==null)throw new InvalidOperationException("Label textures are missing. Extract the complete ZIP again.");
                if(!EditorUtility.DisplayDialog("TRAINEX complete panel fix","Verified exact cabin mesh names. Align the door and brake plates, raise the speaker holes, and add the voice-level nameplate? This also creates real cabinet recess openings, a decorative ETCS selector with a finger opening in its flush glass guard, and a lower readable rear-wall notice. Inspect before saving.","Apply","Cancel"))return;
                string backupDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TRAINEX Backups","CabPanelCompleteV3");
                Directory.CreateDirectory(backupDir);string backup=Path.Combine(backupDir,"DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".unity");
                File.Copy(Path.GetFullPath(ScenePath),backup,false);
                Undo.IncrementCurrentGroup();undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("TRAINEX complete cabin panel fix");
                // Remove only previous generated patch roots, not source cabin objects.
                var roots=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>PreviousRoots.Contains(t.name)).ToArray();
                // Exact generated-root names only; also remove earlier copies already inside the model.
                foreach(var previous in roots)if(previous!=null&&previous!=model&&previous!=motionRoot&&!model.IsChildOf(previous)&&!motionRoot.IsChildOf(previous))Undo.DestroyObjectImmediate(previous.gameObject);
                var root=new GameObject(Marker);Undo.RegisterCreatedObjectUndo(root,"Create panel fix");
                Undo.SetTransformParent(root.transform,motionRoot,"Attach cabin design to moving train");
                Debug.Log("TRAINEX cabin design attached to moving root: "+motionRoot.name);
                Material doorMat=NewMaterial("DoorNameplate",Color.white,0,.25f,dt,created);
                Material brakeMat=NewMaterial("BrakeNameplate",Color.white,0,.25f,bt,created);
                Material voiceMat=NewMaterial("VoiceNameplate",Color.white,0,.25f,vt,created);
                Material edge=NewMaterial("NameplateEdge",new Color(.15f,.17f,.19f),.25f,.4f,null,created);
                Material silver=NewMaterial("VoiceFaceSilver",new Color(.73f,.76f,.79f),.32f,.42f,null,created);
                Material dark=NewMaterial("SpeakerDark",new Color(.018f,.021f,.025f),0,.2f,null,created);
                Material rim=NewMaterial("SpeakerRim",new Color(.22f,.24f,.27f),.25f,.32f,null,created);
                Plate(root.transform,"Aligned_Doors_Closed_Plate",doorP,r,u,n,doorW,doorH,scale,doorMat,edge,created);
                Plate(root.transform,"Aligned_Emergency_Brake_Plate",brakeP,r,u,n,brakeW,brakeH,scale,brakeMat,edge,created);
                Plate(root.transform,"Aligned_Voice_Level_Plate",voiceP,r,u,n,voiceW,voiceH,scale,voiceMat,edge,created);
                Speaker(root.transform,speakerP,r,u,n,scale,dark,rim,created);
                BuildCabinDetails(root.transform,details,scale,created);
                HideLabel(dl);HideLabel(bl);
                Undo.RecordObject(vr,"Silver faceplate");vr.sharedMaterials=Enumerable.Repeat(silver,vr.sharedMaterials.Length).ToArray();PrefabUtility.RecordPrefabInstancePropertyModifications(vr);
                EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(undo);
                Debug.Log("TRAINEX complete panel applied. Scene backup: "+backup);
                EditorUtility.DisplayDialog("TRAINEX","Inspect the cabin in Game view. The scene has NOT been saved. Use Ctrl+S if correct, or Ctrl+Z to undo. Backup: "+backup,"OK");
            }
            catch(Exception ex)
            {
                if(undo>=0)Undo.RevertAllDownToGroup(undo);
                foreach(string path in created)AssetDatabase.DeleteAsset(path);
                Debug.LogError("TRAINEX complete cabin panel: "+ex);
                EditorUtility.DisplayDialog("TRAINEX",ex.Message+"\nNo scene save was performed. See Console for details.","OK");
            }
        }
    }
}

namespace Trainex.EditorTools
{
    // Legacy API alias; no duplicate menu or implementation.
    public static class TrainexCabPanelAudioUpgrade
    {
        public static void ApplyFromMenu() { TrainexCabPanelCompleteFix.Apply(); }
    }
}
