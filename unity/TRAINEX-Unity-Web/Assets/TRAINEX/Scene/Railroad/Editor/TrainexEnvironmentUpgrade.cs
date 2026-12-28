using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Collections.Generic;

public static class TrainexEnvironmentUpgrade
{
    const string Root = "Assets/TRAINEX/EnvironmentUpgrade";
    public static void Apply()
    {
        if (EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "TRAINEX_DriverCab")
        { EditorUtility.DisplayDialog("TRAiNEX", "Open TRAINEX_DriverCab outside Play Mode.", "OK"); return; }
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var skyShader = Shader.Find("Skybox/Panoramic");
        if (!lit || !skyShader) { Debug.LogError("TRAiNEX: required shaders missing."); return; }
        if (!EditorUtility.DisplayDialog("TRAiNEX", "Upgrade environment materials and sky only? Save a backup of the scene first.", "Apply", "Cancel")) return;
        var mats = new Dictionary<string,Material>();
        mats["Ground"] = Make("Ground",lit,"Ground",0,0.12f,Color.white);
        mats["Ballast"] = Make("Ballast",lit,"Ballast",0,0.18f,Color.white);
        mats["Concrete"] = Make("Concrete",lit,"Concrete",0,0.25f,Color.white);
        mats["Steel"] = Make("Steel",lit,null,0.8f,0.68f,new Color(.62f,.64f,.66f));
        mats["Web"] = Make("Web",lit,null,.45f,.27f,new Color(.28f,.22f,.18f));
        int changed=0, skipped=0;
        foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            string n=r.name;
            string k=null;
            if(n=="Ground") k="Ground";
            else if(n.StartsWith("ENV_TRACK_")) {
                if(n.Contains("Ballast_Bed")) k="Ballast";
                else if(n.Contains("Concrete_Sleepers")) k="Concrete";
                else if(n.Contains("Polished_Steel_Head")) k="Steel";
                else if(n.Contains("Rail_Web")) k="Web";
            } else if(n.StartsWith("ENV_VIADUCT_") && !n.Contains("CrashBarrier")) k="Concrete";
            if(k==null) continue;
            var mf=r.GetComponent<MeshFilter>();
            if(!mf || !mf.sharedMesh || r.sharedMaterials.Length!=1) { skipped++; continue; }
            if(k=="Ground" || k=="Ballast" || k=="Concrete") {
                var source=mf.sharedMesh;
                string path=Root+"/UV_"+n+".asset";
                var mesh=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(path);
                if(!mesh) {
                    if(!source.isReadable) { Debug.LogWarning("TRAiNEX: unreadable environment mesh "+n); skipped++; continue; }
                    mesh=Object.Instantiate(source);
                    var v=mesh.vertices; var normals=mesh.normals; var uv=new Vector2[v.Length];
                    float tile=k=="Ground"?3f:k=="Ballast"?1.5f:2f;
                    for(int i=0;i<v.Length;i++){
                        Vector3 p=r.transform.TransformPoint(v[i]);
                        Vector3 a=normals.Length==v.Length?r.transform.TransformDirection(normals[i]):Vector3.up;
                        a=new Vector3(Mathf.Abs(a.x),Mathf.Abs(a.y),Mathf.Abs(a.z));
                        uv[i]=(a.y>=a.x && a.y>=a.z?new Vector2(p.x,p.z):a.x>=a.z?new Vector2(p.z,p.y):new Vector2(p.x,p.y))/tile;
                    }
                    mesh.uv=uv; mesh.name="Environment UV "+n;
                    global::Trainex.Modular.MaterialLibrary.Create(mesh,path);
                }
                Undo.RecordObject(mf,"Environment UV"); mf.sharedMesh=mesh;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
            }
            Undo.RecordObject(r,"Environment material"); r.sharedMaterial=mats[k];
            PrefabUtility.RecordPrefabInstancePropertyModifications(r); changed++;
        }
        var sky=Make("CloudSky",skyShader,null,0,0,Color.white);
        sky.SetTexture("_MainTex",global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(Root+"/Sky.jpg"));
        sky.SetFloat("_Exposure",1f); sky.SetFloat("_Mapping",1f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox=sky;
        DynamicGI.UpdateEnvironment();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("TRAiNEX environment: "+changed+" renderers upgraded, "+skipped+" skipped. Save scene and test before building.");
    }
    static Material Make(string name,Shader shader,string texture,float metallic,float smooth,Color color)
    {
        string path=Root+"/"+name+".mat";
        var m=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);
        if(!m){m=new Material(shader);global::Trainex.Modular.MaterialLibrary.Create(m,path);}
        m.shader=shader;
        if(m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",color);
        if(m.HasProperty("_Metallic")) m.SetFloat("_Metallic",metallic);
        if(m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",smooth);
        if(texture!=null){
            string tp=Root+"/"+texture+".png";
            var imp=global::Trainex.Modular.MaterialLibrary.Importer(tp) as TextureImporter;
            if(imp!=null){imp.wrapMode=TextureWrapMode.Repeat;imp.anisoLevel=8;imp.mipmapEnabled=true;imp.SaveAndReimport();}
            m.SetTexture("_BaseMap",global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(tp));
        }
        EditorUtility.SetDirty(m);return m;
    }
}
