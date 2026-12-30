using System;
using UnityEditor;
using UnityEngine;
using Shared=Trainex.Modular.RailwayFacilitiesShared;
namespace Trainex.Modular {
    internal static class RailwayBillboard {
        const string Folder=Shared.Generated+"Billboard/";
        // TRAINEX_BILLBOARD_PRINT_R2: versioned print, not a shared material mutation.
        const string PrintTexture=Shared.Base+"Textures/Billboard_Trainex_R2.png";
        const string PrintName="Print_Trainex_R2";
        // World-space layout from the user's adjusted Inspector transform; bake actual dimensions instead of scaling columns and UVs.
        static readonly Vector3 Anchor=new Vector3(358.6794f,8.8f,27.22623f);
        const float Yaw=66.396f,Width=76.098f,Height=34.028f,PanelY=54.87f;
        internal static void Apply(){EditorApplication.delayCall+=()=>VisualCore.Run("Apply TRAINEX billboard print R2",ApplyCore);}
        static void ApplyCore(){
            var land=Shared.Landscape();
            // Shared.Legacy only accepts generated facility meshes/materials and known parents.
            // Do not delete manually authored or similarly named unrelated objects.
            var old=Shared.Legacy(land.transform,"TRAINEX_Billboard");
            var tex=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(PrintTexture);
            if(!tex || tex.width<1800 || tex.height<780)
                throw new InvalidOperationException("TRAINEX print R2 missing or downscaled; verify texture import before replacing the billboard.");
            var print=PrintMaterial(tex);
            // A single recognized modern billboard needs no new mesh or layout.
            // Replace the scene object and keep its exact transform, parent, geometry
            // and other material slots. Undo can restore the original billboard.
            if(old.Length==1 && TryReplacePrintOnly(old[0],print))return;
            // Older or duplicate owned billboards use the existing canonical geometry.
            var rotation=Quaternion.Euler(0,Yaw,0);var route=Shared.LoadRoute();
            var g=new Shared.Geometry(4);float bottom=PanelY-Height*.5f;
            using(var ground=new Shared.TerrainProbe()){
                foreach(float x in new[]{-25.7f,25.7f}){
                    var q=Anchor+rotation*new Vector3(x,0,1.65f);float y=ground.Height(q)-Anchor.y;
                    if(Shared.DistanceToRoute(q,route)<10f)throw new InvalidOperationException("Billboard footing conflicts with railway at "+q.ToString("F2"));
                    g.Box(new Vector3(x,y-.16f,1.65f),new Vector3(4.0f,.7f,4.0f),0);
                    float h=PanelY+1-y;g.Box(new Vector3(x,y+h*.5f,1.65f),new Vector3(2.1f,h,2.1f),0);
                    g.Beam(new Vector3(x,bottom+2,1.2f),new Vector3(x+Mathf.Sign(x)*8,bottom+9,1.2f),.38f,1);
                }
            }
            // Build a closed frame with one non-overlapping printed front surface.
            // The old 12 mm layered face z-fought the backing at distance.
            float xh=Width*.5f,yh=Height*.5f,px=Width*.487f,py=Height*.475f;
            var c=new Vector3(0,PanelY,0);
            var xAxis=Vector3.right;var yAxis=Vector3.up;var zAxis=Vector3.forward;
            g.Face(c+zAxis*.4f,xAxis*xh,yAxis*yh,zAxis,2);
            g.Face(c+xAxis*xh,zAxis*.4f,yAxis*yh,xAxis,2);
            g.Face(c-xAxis*xh,zAxis*.4f,yAxis*yh,-xAxis,2);
            g.Face(c+yAxis*yh,xAxis*xh,zAxis*.4f,yAxis,2);
            g.Face(c-yAxis*yh,xAxis*xh,zAxis*.4f,-yAxis,2);
            var front=c-zAxis*.4f;
            g.Face(front,xAxis*px,yAxis*py,-zAxis,3,true);
            foreach(float side in new[]{-1f,1f}){
                g.Face(front+xAxis*side*(xh+px)*.5f,xAxis*(xh-px)*.5f,yAxis*yh,-zAxis,2);
                g.Face(front+yAxis*side*(yh+py)*.5f,xAxis*px,yAxis*(yh-py)*.5f,-zAxis,2);
            }
            foreach(float y in new[]{bottom+1,PanelY+Height*.5f-1})g.Box(new Vector3(0,y,1.1f),new Vector3(Width-1,.36f,.62f),1);
            for(int i=-4;i<=4;i++)g.Box(new Vector3(i*8.6f,PanelY,1.0f),new Vector3(.25f,Height-2,.60f),1);
            g.Box(new Vector3(0,bottom-.45f,1.5f),new Vector3(Width-4,.22f,1.6f),1);
            for(int i=-5;i<=5;i++){float x=i*6.4f;g.Box(new Vector3(x,bottom+.1f,2.1f),new Vector3(.10f,1.10f,.10f),1);}
            g.Box(new Vector3(0,bottom+.65f,2.1f),new Vector3(Width-4,.10f,.10f),1);
            var mats=new[]{Shared.Finish(Folder,"Concrete",new Color(.72f,.72f,.69f)),Shared.Finish(Folder,"GalvanizedSteel",new Color(.55f,.58f,.60f),.55f,.32f),Shared.Finish(Folder,"Frame",new Color(.10f,.11f,.12f),.25f,.25f),print};
            var mesh=Shared.SaveMesh(Folder,g.Bake("Billboard"));var root=Shared.EnsureRoot(land.transform);
            // The replacement must exist before any old object is removed.
            Shared.Place(root,"TRAINEX_Billboard",Anchor,rotation,mesh,mats);
            Shared.RemoveLegacy(old);
            Debug.Log("TRAINEX Billboard print R2: reference position="+Anchor.ToString("F3")+", yaw="+Yaw+", panel="+Width+" x "+Height+" m; terrain-grounded columns; vegetation untouched. Replaced="+old.Length);
        }

        static Material PrintMaterial(Texture2D tex){
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader)throw new InvalidOperationException("URP/Unlit is unavailable; previous billboard retained.");
            string path=Folder+PrintName+".mat";
            var existing=global::Trainex.Modular.MaterialLibrary.Load<Material>(path);
            if(existing){
                if(existing.shader!=shader || existing.GetTexture("_BaseMap")!=tex)
                    throw new InvalidOperationException("Existing R2 print material differs; preserved for manual review.");
                return existing;
            }
            VisualCore.Folder(Folder.TrimEnd('/'));
            // Matte, readable print, independent of the scene lighting. No new lights.
            var material=new Material(shader){name=PrintName};
            material.SetColor("_BaseColor",Color.white);
            material.SetTexture("_BaseMap",tex);
            return VisualCore.NewAsset(material,path);
        }
        static bool TryReplacePrintOnly(GameObject old,Material print){
            var f=old.GetComponent<MeshFilter>();var r=old.GetComponent<MeshRenderer>();
            if(!f || !r || !f.sharedMesh || f.sharedMesh.subMeshCount!=4)return false;
            var mats=r.sharedMaterials;
            if(mats.Length!=4)return false;
            // The current depth-repaired billboard uses these four ordered slots.
            // Do not assign a print texture to an unknown legacy mesh.
            string meshPath=global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh);
            if(!meshPath.StartsWith(Folder,StringComparison.Ordinal))return false;
            string[] expected={"Concrete","GalvanizedSteel","Frame"};
            for(int i=0;i<3;i++){
                if(!mats[i] || global::Trainex.Modular.MaterialLibrary.Logical(mats[i])!=Folder+expected[i]+".mat")return false;
            }
            if(!mats[3])return false;
            var oldPrint=global::Trainex.Modular.MaterialLibrary.Logical(mats[3]);
            if(oldPrint!=Folder+"Print.mat" && oldPrint!=Folder+PrintName+".mat")return false;
            if(mats[3]==print){
                Debug.Log("TRAINEX Billboard print R2: already applied; one owned billboard, no duplicate.");
                return true;
            }
            var replacement=UnityEngine.Object.Instantiate(old,old.transform.parent,false);
            Undo.RegisterCreatedObjectUndo(replacement,"Replace TRAINEX billboard print");
            replacement.name="TRAINEX_Billboard";
            mats[3]=print;
            replacement.GetComponent<MeshRenderer>().sharedMaterials=mats;
            Shared.RemoveLegacy(new[]{old});
            Debug.Log("TRAINEX Billboard print R2: original geometry, position and frame preserved; replaced=1.");
            return true;
        }
    }
}
