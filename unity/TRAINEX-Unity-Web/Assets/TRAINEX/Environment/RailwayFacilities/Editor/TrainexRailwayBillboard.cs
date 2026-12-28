using System;
using UnityEditor;
using UnityEngine;
using Shared=Trainex.Modular.RailwayFacilitiesShared;
namespace Trainex.Modular {
    internal static class RailwayBillboard {
        const string Folder=Shared.Generated+"Billboard/";
        // World-space layout from the user's adjusted Inspector transform; bake actual dimensions instead of scaling columns and UVs.
        static readonly Vector3 Anchor=new Vector3(358.6794f,8.8f,27.22623f);
        const float Yaw=66.396f,Width=76.098f,Height=34.028f,PanelY=54.87f;
        internal static void Apply(){EditorApplication.delayCall+=()=>VisualCore.Run("Railway billboard depth repair",ApplyCore);}
        static void ApplyCore(){
            var land=Shared.Landscape();var old=Shared.Legacy(land.transform,"TRAINEX_Billboard");var rotation=Quaternion.Euler(0,Yaw,0);var route=Shared.LoadRoute();
            var tex=global::Trainex.Modular.MaterialLibrary.Load<Texture2D>(Shared.BillboardTexPath);if(!tex)throw new InvalidOperationException("Original billboard texture missing.");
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
            var mats=new[]{Shared.Finish(Folder,"Concrete",new Color(.72f,.72f,.69f)),Shared.Finish(Folder,"GalvanizedSteel",new Color(.55f,.58f,.60f),.55f,.32f),Shared.Finish(Folder,"Frame",new Color(.10f,.11f,.12f),.25f,.25f),Shared.Finish(Folder,"Print",Color.white,0,.10f,tex)};
            var mesh=Shared.SaveMesh(Folder,g.Bake("Billboard"));var root=Shared.EnsureRoot(land.transform);Shared.RemoveLegacy(old);Shared.Place(root,"TRAINEX_Billboard",Anchor,rotation,mesh,mats);
            Debug.Log("TRAINEX Billboard depth repair: reference position="+Anchor.ToString("F3")+", yaw="+Yaw+", panel="+Width+" x "+Height+" m; terrain-grounded columns; vegetation untouched. Replaced="+old.Length);
        }
    }
}
