using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public static class TrainexLandscape
{
    const string Folder="Assets/TRAINEX/Landscape3D";
    const string RootName="TRAINEX_Landscape3D";
    static float Noise(float x,float z,float s) => Mathf.PerlinNoise(x/s+31.7f,z/s+83.1f);
    static float DistanceRect(float x,float z,Bounds b) {
        float dx=Mathf.Max(b.min.x-x,0,x-b.max.x), dz=Mathf.Max(b.min.z-z,0,z-b.max.z);
        return Mathf.Sqrt(dx*dx+dz*dz);
    }
    static float Height(float x,float z,Bounds track) {
        float d=DistanceRect(x,z,track);
        float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,150,d));
        return blend*(3+12*Noise(x,z,95)+42*Mathf.Pow(Noise(x,z,290),3)+4*Noise(x,z,27));
    }
    public static void Build() {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlaying || scene.name!="TRAINEX_DriverCab"){EditorUtility.DisplayDialog("TRAiNEX","Open TRAINEX_DriverCab outside Play Mode.","OK");return;}
        MeshRenderer ground=null; Bounds track=new Bounds(); bool found=false;
        foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
            if(r.gameObject.scene!=scene) continue;
            if(r.name=="Ground"){if(ground){Debug.LogError("Multiple Ground objects; landscape cancelled.");return;}ground=r;}
            if(r.name.StartsWith("ENV_VIADUCT_")||r.name.StartsWith("ENV_TRACK_")){
                if(!found){track=r.bounds;found=true;}else track.Encapsulate(r.bounds);
            }
        }
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(!ground||!found||!shader){Debug.LogError("TRAiNEX landscape: ground, railway or URP Lit missing.");return;}
        if(!EditorUtility.DisplayDialog("TRAiNEX","Replace the visible flat ground with generated 3D hills, fields and textured tropical vegetation? Original ground is retained but hidden. Save a backup first.","Build","Cancel"))return;
        if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/TRAINEX","Landscape3D");
        var old=GameObject.Find(RootName); if(old)Undo.DestroyObjectImmediate(old);
        var root=new GameObject(RootName);Undo.RegisterCreatedObjectUndo(root,"Landscape");
        Bounds b=ground.bounds; float y=b.max.y;
        float minX=Mathf.Min(b.min.x,track.min.x-500),maxX=Mathf.Max(b.max.x,track.max.x+500);
        float minZ=Mathf.Min(b.min.z,track.min.z-500),maxZ=Mathf.Max(b.max.z,track.max.z+500);
        // World-space terrain; the entire railway footprint stays at the original ground elevation.
        int nx=Mathf.Clamp(Mathf.CeilToInt((maxX-minX)/8),64,350),nz=Mathf.Clamp(Mathf.CeilToInt((maxZ-minZ)/8),64,350);
        var v=new Vector3[(nx+1)*(nz+1)];var uv=new Vector2[v.Length];var tris=new List<int>();
        for(int j=0;j<=nz;j++)for(int i=0;i<=nx;i++){
            int k=j*(nx+1)+i;float u=(float)i/nx,w=(float)j/nz;
            float x=Mathf.Lerp(minX,maxX,u),z=Mathf.Lerp(minZ,maxZ,w);
            v[k]=new Vector3(x,y+Height(x,z,track),z);uv[k]=new Vector2(u,w);
            if(i<nx&&j<nz){tris.Add(k);tris.Add(k+nx+1);tris.Add(k+1);tris.Add(k+1);tris.Add(k+nx+1);tris.Add(k+nx+2);}
        }
        var tex=new Texture2D(1024,1024,TextureFormat.RGB24,true);
        var pixels=new Color32[1024*1024];
        for(int j=0;j<1024;j++)for(int i=0;i<1024;i++){
            float x=Mathf.Lerp(minX,maxX,i/1023f),z=Mathf.Lerp(minZ,maxZ,j/1023f);
            float a=Noise(x,z,65),fine=Noise(x,z,3),macro=Noise(x,z,240);
            Color c=Color.Lerp(new Color(.25f,.34f,.15f),new Color(.48f,.52f,.25f),a);
            // Irregular agricultural parcels, with narrow earthen boundaries.
            float fx=Mathf.Repeat(x+8*Noise(x,z,70),58),fz=Mathf.Repeat(z+7*Noise(x,z,90),82);
            if(DistanceRect(x,z,track)<170 && macro>.42f){
                float parcel=Noise(Mathf.Floor(x/58)*58,Mathf.Floor(z/82)*82,130);
                c=Color.Lerp(new Color(.29f,.42f,.16f),new Color(.57f,.55f,.30f),parcel);
                if(fx<1.8f||fz<1.8f)c=new Color(.43f,.37f,.24f);
                else c*=.94f+.06f*Mathf.Sin(x*1.5f);
            }
            c*=.78f+.35f*fine; c.a=1;pixels[j*1024+i]=c;
        }
        tex.SetPixels32(pixels);tex.Apply(true);tex.anisoLevel=8;tex.wrapMode=TextureWrapMode.Clamp;
        string tp=Folder+"/LandscapeColor.asset";var existing=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(tp);
        if(existing){EditorUtility.CopySerialized(tex,existing);Object.DestroyImmediate(tex);tex=existing;}else global::Trainex.Modular.MaterialLibrary.Create(tex,tp);
        var soil=Mat("Landscape",shader,Color.white);soil.SetTexture("_BaseMap",tex);
        var detail=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>("Assets/TRAINEX/EnvironmentUpgrade/Ground.png");
        if(detail&&soil.HasProperty("_DetailAlbedoMap")){soil.SetTexture("_DetailAlbedoMap",detail);soil.SetTextureScale("_DetailAlbedoMap",new Vector2((maxX-minX)/12,(maxZ-minZ)/12));soil.SetFloat("_DetailAlbedoMapScale",.3f);soil.EnableKeyword("_DETAIL_SCALED");}
        MeshObject(root.transform,"Terrain",v,uv,tris,soil);
        var bark=Mat("TropicalBark",shader,Color.white);
        bark.SetTexture("_BaseMap",MakeTexture("BarkTexture",false));
        var leaf=Mat("TropicalLeaves",shader,Color.white);
        leaf.SetTexture("_BaseMap",MakeTexture("LeafTexture",true));
        leaf.SetFloat("_AlphaClip",1);leaf.SetFloat("_Cutoff",.42f);
        leaf.SetFloat("_Cull",0);leaf.EnableKeyword("_ALPHATEST_ON");
        leaf.renderQueue=2450;leaf.SetOverrideTag("RenderType","TransparentCutout");
        var rng=new System.Random(1729);
        int trees=0;
        for(int tz=0;tz<8;tz++)for(int tx=0;tx<8;tx++){
            var wood=new PlantMesh();var foliage=new PlantMesh();
            for(int k=0;k<64;k++){
                float x=Mathf.Lerp(minX,maxX,(tx+R(rng))/8),z=Mathf.Lerp(minZ,maxZ,(tz+R(rng))/8);
                if(DistanceRect(x,z,track)<24 || Noise(x,z,85)<.48f)continue;
                float h=4+7*R(rng);
                Vector3 p=new Vector3(x,y+Height(x,z,track)-.15f,z);
                bool palm=R(rng)<.36f;
                if(palm){
                    Vector3 top=p+new Vector3(h*.10f,h,0);
                    Vector3 mid=p+new Vector3(h*.025f,h*.5f,0);
                    Tube(wood,p,mid,h*.025f,h*.019f);Tube(wood,mid,top,h*.019f,h*.012f);
                    for(int f=0;f<9;f++){
                        float a=f*2.39996f+R(rng)*.3f;
                        Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        Vector3 side=Vector3.Cross(Vector3.up,d);
                        float len=h*(.30f+.09f*R(rng));
                        for(int j=0;j<9;j++){
                            float t=(j+.5f)/9;
                            Vector3 c=top+d*len*t+Vector3.up*len*(.45f*Mathf.Sin(t*Mathf.PI)-.25f*t);
                            float l=len*.24f*Mathf.Sin(t*Mathf.PI);
                            for(int s=-1;s<=1;s+=2)
                                Blade(foliage,c,c+side*s*l+d*len*.12f-Vector3.up*l*.25f,d,len*.075f);
                        }
                    }
                }else{
                    Vector3 fork=p+Vector3.up*h*.57f;
                    Tube(wood,p,fork,h*.045f,h*.023f);
                    for(int bidx=0;bidx<5;bidx++){
                        float a=bidx*2.39996f+R(rng);
                        Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        Vector3 tip=fork+d*h*(.16f+.10f*R(rng))+Vector3.up*h*(.20f+.15f*R(rng));
                        Tube(wood,fork,tip,h*.017f,h*.004f);
                        for(int j=0;j<18;j++){
                            Vector3 offset=new Vector3(R(rng)-.5f,R(rng)-.5f,R(rng)-.5f)*h*.38f;
                            Vector3 c=tip+offset;
                            float angle=R(rng)*6.28318f;
                            Vector3 axis=new Vector3(Mathf.Cos(angle),.3f+R(rng)*.6f,Mathf.Sin(angle)).normalized;
                            Vector3 side=Vector3.Cross(axis,Vector3.up).normalized;
                            Blade(foliage,c-axis*h*.10f,c+axis*h*.10f,side,h*.095f);
                        }
                    }
                }
                trees++;
            }
            if(wood.v.Count>0)MeshObject(root.transform,"Grove_"+tx+"_"+tz+"_Wood",wood.v.ToArray(),wood.uv.ToArray(),wood.t,bark);
            if(foliage.v.Count>0)MeshObject(root.transform,"Grove_"+tx+"_"+tz+"_Leaves",foliage.v.ToArray(),foliage.uv.ToArray(),foliage.t,leaf);
        }
        Undo.RecordObject(ground,"Hide original ground");ground.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(ground);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("TRAiNEX landscape built: "+trees+" trees, terrain "+nx+" x "+nz+". Save and test.");
    }
    static Material Mat(string n,Shader s,Color c){
        string p=Folder+"/"+n+".mat";var m=global::Trainex.Modular.MaterialLibrary.Load<Material>(p);
        if(!m){m=new Material(s);global::Trainex.Modular.MaterialLibrary.Create(m,p);}m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.12f);EditorUtility.SetDirty(m);return m;
    }
    static void MeshObject(Transform root,string n,Vector3[] v,Vector2[] uv,List<int> t,Material mat){
        var mesh=new Mesh();mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.vertices=v;if(uv!=null)mesh.uv=uv;mesh.SetTriangles(t,0);mesh.RecalculateNormals();if(uv!=null)mesh.RecalculateTangents();mesh.RecalculateBounds();
        string p=Folder+"/"+n+".asset";var old=global::Trainex.Modular.MaterialLibrary.Load<Mesh>(p);
        if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;}else global::Trainex.Modular.MaterialLibrary.Create(mesh,p);
        var go=new GameObject(n);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
        if(n.StartsWith("Grove"))r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    class PlantMesh {
        public List<Vector3> v=new List<Vector3>();
        public List<Vector2> uv=new List<Vector2>();
        public List<int> t=new List<int>();
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
            int k=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
            uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);uv.Add(Vector2.one);
            t.Add(k);t.Add(k+2);t.Add(k+1);t.Add(k+1);t.Add(k+2);t.Add(k+3);
        }
    }
    static float R(System.Random r)=>(float)r.NextDouble();
    static void Blade(PlantMesh m,Vector3 a,Vector3 b,Vector3 side,float w){
        side=side.normalized*w;
        m.Quad(a-side,a+side,b-side,b+side);
    }
    static void Tube(PlantMesh m,Vector3 a,Vector3 b,float r1,float r2){
        Vector3 axis=(b-a).normalized;
        Vector3 u=Vector3.Cross(axis,Vector3.forward).normalized;
        if(u.sqrMagnitude<.1f)u=Vector3.Cross(axis,Vector3.right).normalized;
        Vector3 v=Vector3.Cross(axis,u);
        for(int i=0;i<6;i++){
            float p=i*Mathf.PI/3,q=(i+1)*Mathf.PI/3;
            Vector3 d=u*Mathf.Cos(p)+v*Mathf.Sin(p),e=u*Mathf.Cos(q)+v*Mathf.Sin(q);
            m.Quad(a+e*r1,a+d*r1,b+e*r2,b+d*r2);
        }
    }
    static Texture2D MakeTexture(string name,bool leaf){
        const int n=256;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
        var px=new Color32[n*n];
        for(int j=0;j<n;j++)for(int i=0;i<n;i++){
            float u=(i+.5f)/n,v=(j+.5f)/n;
            float noise=Mathf.PerlinNoise(u*28+13,v*28+5);
            Color c;
            if(leaf){
                // A cluster of individual lanceolate leaflets, with veins and transparent gaps.
                float alpha=0,shade=0;
                for(int k=0;k<9;k++){
                    float cy=.12f+k*.095f;
                    for(int s=-1;s<=1;s+=2){
                        float x=(u-.5f)*s;
                        float t=x/.46f;
                        float dy=v-cy-x*.43f;
                        if(t>0&&t<1&&Mathf.Abs(dy)<.058f*Mathf.Sin(t*Mathf.PI)){
                            alpha=1;shade=Mathf.Max(shade,.65f+.25f*noise+.10f*(Mathf.Abs(dy)<.005f?1:0));
                        }
                    }
                }
                if(Mathf.Abs(u-.5f)<.009f){alpha=1;shade=.75f;}
                c=new Color(.24f*shade,.48f*shade,.12f*shade,alpha);
            }else{
                float ridge=Mathf.PerlinNoise(u*36,v*3);
                float ring=.5f+.5f*Mathf.Sin(v*95+noise*2);
                float f=.55f+.32f*ridge+.13f*ring;
                c=new Color(.48f*f,.37f*f,.25f*f,1);
            }
            px[j*n+i]=c;
        }
        tex.SetPixels32(px);tex.Apply(true);tex.wrapMode=TextureWrapMode.Clamp;tex.anisoLevel=4;
        string p=Folder+"/"+name+".asset";var old=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(p);
        if(old){EditorUtility.CopySerialized(tex,old);Object.DestroyImmediate(tex);return old;}
        global::Trainex.Modular.MaterialLibrary.Create(tex,p);return tex;
    }
    public static void Remove(){
        if(EditorApplication.isPlaying||SceneManager.GetActiveScene().name!="TRAINEX_DriverCab")return;
        var root=GameObject.Find(RootName);if(root)Undo.DestroyObjectImmediate(root);
        foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(r.name=="Ground"&&r.gameObject.scene==SceneManager.GetActiveScene()){Undo.RecordObject(r,"Restore ground");r.enabled=true;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
}
