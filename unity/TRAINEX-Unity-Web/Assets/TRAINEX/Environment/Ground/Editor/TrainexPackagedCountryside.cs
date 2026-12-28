using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class TrainexPackagedCountryside : EditorWindow
{
    public GameObject[] canopy = new GameObject[3], palms = new GameObject[2], understory = new GameObject[3];
    public Texture2D grass, soil, forest, grassNormal, soilNormal, forestNormal;
    public int treeBudget=260, shrubBudget=180;
    public float nearDistance=85, hillHeight=65;
    Vector2 scroll;
    public static void Open(){
        var w=GetWindow<TrainexPackagedCountryside>("Packaged countryside");
        w.LoadAssets();
    }
    const string src="Assets/TRAINEX/CountrysideAssets/";
    GameObject Model(string n){return global::Trainex.Modular.MaterialLibrary.Load<GameObject>(src+n+".glb");}
    Texture2D Tex(string n){return global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(src+n+".png");}
    void LoadAssets(){
        canopy=new[]{Model("Island"),Model("CanopyA"),Model("ShrubA")};
        palms=new[]{Model("Island"),Model("CanopyA")};
        understory=new[]{Model("ShrubA"),Model("ShrubB"),Model("RockA"),Model("RockB"),Model("Stump")};
        foreach(string n in new[]{"Grass003","Ground109"}){
            string p=src+n+"_1K-PNG_NormalGL.png";
            var imp=global::Trainex.Modular.MaterialLibrary.Importer(p) as TextureImporter;
            if(imp!=null && imp.textureType!=TextureImporterType.NormalMap){imp.textureType=TextureImporterType.NormalMap;imp.SaveAndReimport();}
        }
        grass=Tex("Grass003_1K-PNG_Color");soil=Tex("Ground109_1K-PNG_Color");forest=grass;
        grassNormal=Tex("Grass003_1K-PNG_NormalGL");soilNormal=Tex("Ground109_1K-PNG_NormalGL");forestNormal=grassNormal;
    }
    void OnGUI(){
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("Packaged textured models are assigned automatically. Palms slots are secondary broadleaf variants, not palms.",MessageType.Info);
        var so=new SerializedObject(this);so.Update();
        foreach(string n in new[]{"canopy","palms","understory","grass","soil","forest","grassNormal","soilNormal","forestNormal","treeBudget","shrubBudget","nearDistance","hillHeight"})
            EditorGUILayout.PropertyField(so.FindProperty(n),true);
        so.ApplyModifiedProperties();
        if(GUILayout.Button("Build countryside")) Build();
        EditorGUILayout.EndScrollView();
    }
    static float N(float x,float z,float s){return Mathf.PerlinNoise(x/s+37.3f,z/s+71.2f);}
    static float D(float x,float z,Bounds b){return Mathf.Sqrt(Mathf.Pow(Mathf.Max(0,b.min.x-x,x-b.max.x),2)+Mathf.Pow(Mathf.Max(0,b.min.z-z,z-b.max.z),2));}
    static bool Valid(GameObject[] a,bool lod){
        if(a==null||a.Length==0)return false;
        foreach(var p in a){
            if(!p||!EditorUtility.IsPersistent(p)||p.GetComponentsInChildren<Renderer>(true).Length==0)return false;
            if(lod && p.GetComponentsInChildren<LODGroup>(true).Length==0)return false;
        }return true;
    }
    static float R(System.Random r){return (float)r.NextDouble();}
    void Build(){
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlaying||scene.name!="TRAINEX_DriverCab"){Debug.LogError("Open TRAINEX_DriverCab in edit mode.");return;}
        if(!Valid(canopy,false)||!Valid(palms,false)||!Valid(understory,false)||!grass||!soil||!forest){
            Debug.LogError("Packaged assets failed to import. Check GLB import reports.");return;}
        MeshRenderer ground=null; Bounds track=new Bounds();bool found=false;
        foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
            if(r.gameObject.scene!=scene)continue;
            if(r.name=="Ground"){if(ground){Debug.LogError("Ambiguous Ground");return;}ground=r;}
            if(r.name.StartsWith("ENV_VIADUCT_")||r.name.StartsWith("ENV_TRACK_")){
                if(found)track.Encapsulate(r.bounds);else{track=r.bounds;found=true;}
            }
        }
        if(!ground||!found){Debug.LogError("Original Ground or railway bounds missing.");return;}
        if(!EditorUtility.DisplayDialog("TRAiNEX","Build new terrain and imported vegetation? Back up the scene first. Old landscape is retained inactive.","Build","Cancel"))return;
        const string folder="Assets/TRAINEX/PackagedCountryside";
        if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/TRAINEX","NaturalCountryside");
        var b=ground.bounds;float x0=Mathf.Min(b.min.x,track.min.x-500),z0=Mathf.Min(b.min.z,track.min.z-500);
        float sx=Mathf.Max(b.max.x,track.max.x+500)-x0,sz=Mathf.Max(b.max.z,track.max.z+500)-z0;
        float h=Mathf.Clamp(hillHeight,10,100);
        var data=new TerrainData();data.heightmapResolution=513;data.alphamapResolution=512;data.size=new Vector3(sx,h,sz);
        var heights=new float[513,513];
        for(int j=0;j<513;j++)for(int i=0;i<513;i++){
            float x=x0+sx*i/512,z=z0+sz*j/512;
            float d=D(x,z,track), blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,180,d));
            heights[j,i]=blend*Mathf.Clamp01(.12f*N(x,z,38)+.35f*N(x,z,110)+.53f*Mathf.Pow(N(x,z,280),2));
        }
        data.SetHeights(0,0,heights);
        var colors=new[]{grass,soil,forest};var normals=new[]{grassNormal,soilNormal,forestNormal};
        var layers=new TerrainLayer[3];
        for(int i=0;i<3;i++){
            var l=new TerrainLayer();l.diffuseTexture=colors[i];l.normalMapTexture=normals[i];l.tileSize=Vector2.one*(i==1?3:5);if(i==2)l.diffuseRemapMax=new Vector4(.58f,.68f,.48f,1);l.smoothness=.08f;
            global::Trainex.Modular.MaterialLibrary.Create(l,global::Trainex.Modular.MaterialLibrary.Unique(folder+"/GroundLayer"+i+".terrainlayer"));layers[i]=l;
        }
        data.terrainLayers=layers;
        var weights=new float[512,512,3];
        for(int j=0;j<512;j++)for(int i=0;i<512;i++){
            float x=x0+sx*i/511,z=z0+sz*j/511;
            float grove=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.43f,.65f,N(x,z,95)));
            float dirt=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.78f,N(x,z,23)))*.65f;
            weights[j,i,0]=(1-grove)*(1-dirt);weights[j,i,1]=dirt;weights[j,i,2]=grove*(1-dirt);
        }
        data.SetAlphamaps(0,0,weights);
        global::Trainex.Modular.MaterialLibrary.Create(data,global::Trainex.Modular.MaterialLibrary.Unique(folder+"/Terrain.asset"));
        var root=new GameObject("TRAINEX_PackagedCountryside");Undo.RegisterCreatedObjectUndo(root,"Natural countryside");
        var terrain=Terrain.CreateTerrainGameObject(data);terrain.transform.SetParent(root.transform);terrain.transform.position=new Vector3(x0,b.max.y,z0);
        var tr=terrain.GetComponent<Terrain>();tr.drawInstanced=true;tr.heightmapPixelError=8;
        var rng=new System.Random(9137);
        var occupied=new HashSet<Vector2Int>();
        int count=0,limit=Mathf.Clamp(treeBudget,100,2500);
        // Sample dense grove centers along the railway; leave clearings between groves.
        for(int g=0;g<limit*3 && count<limit;g++){
            float cx=Mathf.Lerp(track.min.x-100,track.max.x+100,R(rng)),cz=Mathf.Lerp(track.min.z-100,track.max.z+100,R(rng));
            if(D(cx,cz,track)<35||N(cx,cz,95)<.48f)continue;
            bool palm=R(rng)<.4f;
            for(int k=0;k<30&&count<limit;k++){
                float angle=R(rng)*Mathf.PI*2,rad=Mathf.Sqrt(R(rng))*18;
                float x=cx+Mathf.Cos(angle)*rad,z=cz+Mathf.Sin(angle)*rad;
                if(x<x0||x>x0+sx||z<z0||z>z0+sz||D(x,z,track)<25)continue;
                var cell=new Vector2Int(Mathf.FloorToInt(x/3),Mathf.FloorToInt(z/3));
                if(!occupied.Add(cell))continue;
                var list=palm?palms:canopy;
                Place(list[rng.Next(list.Length)],root.transform,tr,x,z,rng,2.4f,4.2f,D(x,z,track)>nearDistance);
                count++;
            }
        }
        int shrubs=0,sl=Mathf.Clamp(shrubBudget,0,1500);
        for(int k=0;k<sl*20&&shrubs<sl;k++){
            float x=Mathf.Lerp(track.min.x-100,track.max.x+100,R(rng)),z=Mathf.Lerp(track.min.z-100,track.max.z+100,R(rng));
            float d=D(x,z,track);
            if(d<12||d>nearDistance||x<x0||x>x0+sx||z<z0||z>z0+sz||N(x,z,22)<.48f)continue;
            Place(understory[rng.Next(understory.Length)],root.transform,tr,x,z,rng,.65f,1.4f,true);shrubs++;
        }
        foreach(var go in scene.GetRootGameObjects()){
            if(go!=root&&(go.name=="TRAINEX_Landscape3D"||go.name=="TRAINEX_NaturalCountryside"||go.name=="TRAINEX_PackagedCountryside")){
                Undo.RecordObject(go,"Disable old landscape");go.SetActive(false);
            }
        }
        Undo.RecordObject(ground,"Hide flat ground");ground.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(ground);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("TRAiNEX countryside: "+count+" imported trees, "+shrubs+" understory plants. Save and test.");
    }
    static void Place(GameObject prefab,Transform parent,Terrain terrain,float x,float z,System.Random rng,float lo,float hi,bool noShadow){
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent); if(!go)throw new System.Exception("Cannot instantiate "+prefab.name);
        go.transform.position=new Vector3(x,terrain.SampleHeight(new Vector3(x,0,z))+terrain.transform.position.y,z);
        go.transform.rotation=Quaternion.Euler(0,R(rng)*360,0);
        go.transform.localScale*=Mathf.Lerp(lo,hi,R(rng));
        var renderers=go.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length>0){
            var bounds=renderers[0].bounds;foreach(var rr in renderers)bounds.Encapsulate(rr.bounds);
            go.transform.position+=Vector3.up*(go.transform.position.y-bounds.min.y);
            var lod=go.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.012f,renderers)});lod.RecalculateBounds();
        }
        foreach(var r in go.GetComponentsInChildren<Renderer>(true)){
            if(noShadow)r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
