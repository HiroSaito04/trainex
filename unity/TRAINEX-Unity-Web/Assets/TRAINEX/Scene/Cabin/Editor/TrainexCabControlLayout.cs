using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainex.EditorTools {
    // Control Panel only. No separate menu and no automatic scene save.
    public static class TrainexCabControlLayout {
        static readonly string[] DeskNames={
            "Center_Table_Desk_Part_01","Center_Table_Desk_Part_02","Left_Table_Desk_Part",
            "Left_Table_Desk_Part_02","Left_Table_Desk_Part_02.002","Left_Table_Desk_Part_02.003",
            "DeskBody","DeskBody_Front","Left_Table","Mid_Table_Desk_Part","Right_Table_Desk_Part_00","Right_Table_Desk_Part_01",
            "Right_Table_Desk_Part_01.001","Left_Shelf_Table_Desk_Part"
        };
        static readonly string[] Left={"Left_Door_Open_Button","Left_Door_Enable_Button","Left_Door_Closed_Button"};
        static readonly string[] Right={"Right_Door_Closed_Button","Right_Door_Enable_Button","Right_Door_Open_Button"};
        static readonly Dictionary<string,string> Labels=new Dictionary<string,string>{
            {"Left_Door_Open_Button","label_OPEN_LEFT_DOOR"},{"Left_Door_Enable_Button","label_ENABLE_LEFT_DOOR"},
            {"Left_Door_Closed_Button","label_CLOSED_LEFT_DOOR"},{"Right_Door_Open_Button","label_OPEN_RIGHT_DOOR"},
            {"Right_Door_Enable_Button","label_ENABLE_RIGHT_DOOR"},{"Right_Door_Closed_Button","label_CLOSED_RIGHT_DOOR"},
            {"Horn_Button","label_HORN"},{"ATO_Button","label_ATO"},{"Vigilance_Button","label_VRB1"}
        };
        sealed class Surface {
            public string name;
            public Vector3[] p;
            public int[] t;
            public Bounds bounds;
        }
        sealed class Plan {
            public Transform root,label;
            public MeshFilter face,seat;
            public bool display;
            public Vector3 center,normal,target,hit,hitNormal;
            public Surface surface;
        }
        static Transform One(IEnumerable<Transform> all,string name) {
            var a=all.Where(t=>t.name==name).ToArray();
            if(a.Length!=1)throw new InvalidOperationException("Expected one "+name+", found "+a.Length);
            return a[0];
        }
        static bool Visible(MeshFilter f) {
            var r=f?f.GetComponent<MeshRenderer>():null;
            return f&&f.sharedMesh&&r&&r.enabled&&!r.forceRenderingOff&&f.gameObject.activeInHierarchy;
        }
        static MeshFilter Part(Transform root,Func<string,bool> names) {
            var a=root.Cast<Transform>().Where(t=>names(t.name)).Select(t=>t.GetComponent<MeshFilter>()).Where(Visible).ToArray();
            if(a.Length!=1)throw new InvalidOperationException("Expected one visible mounting part in "+root.name+", found "+a.Length);
            return a[0];
        }
        static Vector3[] Points(MeshFilter f) {
            if(!f||!f.sharedMesh)throw new InvalidOperationException("Missing mesh.");
            var p=f.sharedMesh.vertices;
            if(p.Length==0)throw new InvalidOperationException("Empty mesh: "+f.name);
            for(int i=0;i<p.Length;i++)p[i]=f.transform.TransformPoint(p[i]);
            return p;
        }
        static Surface Read(MeshFilter f) {
            var p=Points(f);var b=new Bounds(p[0],Vector3.zero);
            foreach(var v in p)b.Encapsulate(v);
            return new Surface{name=f.name,p=p,t=f.sharedMesh.triangles,bounds=b};
        }
        static Vector3 Center(MeshFilter f)=>f.transform.TransformPoint(f.sharedMesh.bounds.center);
        static Vector3 UpAxis(Transform t) {
            // Normal to the actual transformed local XY plane, including nonuniform parents.
            var n=Vector3.Cross(t.TransformVector(Vector3.right),t.TransformVector(Vector3.up)).normalized;
            return Vector3.Dot(n,Vector3.up)<0?-n:n;
        }
        static bool RaySurface(IEnumerable<Surface> surfaces,Vector3 aim,Vector3 toward,float range,out Vector3 hit,out Vector3 normal,out Surface source) {
            hit=normal=Vector3.zero;source=null;
            var origin=aim+toward*range;var ray=new Ray(origin,-toward);
            float best=float.PositiveInfinity;
            foreach(var s in surfaces) {
                float broad;
                if(!s.bounds.IntersectRay(ray,out broad)||broad>range*2)continue;
                for(int i=0;i+2<s.t.Length;i+=3) {
                    var a=s.p[s.t[i]];var e1=s.p[s.t[i+1]]-a;var e2=s.p[s.t[i+2]]-a;
                    var n=Vector3.Cross(e1,e2).normalized;
                    if(Vector3.Dot(n,toward)<0)n=-n;
                    if(Vector3.Dot(n,toward)<.88f)continue;
                    var q=Vector3.Cross(ray.direction,e2);float det=Vector3.Dot(e1,q);
                    if(Mathf.Abs(det)<1e-10f)continue;
                    var d=origin-a;float u=Vector3.Dot(d,q)/det;
                    if(u<-.0001f||u>1.0001f)continue;
                    var cross=Vector3.Cross(d,e1);float v=Vector3.Dot(ray.direction,cross)/det;
                    if(v<-.0001f||u+v>1.0001f)continue;
                    float distance=Vector3.Dot(e2,cross)/det;
                    if(distance<0||distance>range*2||distance>=best)continue;
                    best=distance;hit=ray.GetPoint(distance);normal=n;source=s;
                }
            }
            return source!=null;
        }
        static Vector3 FaceNormal(MeshFilter screen,Vector3 toward) {
            var p=Points(screen);var ids=screen.sharedMesh.triangles;
            float biggest=0;Vector3 result=Vector3.zero;
            for(int i=0;i+2<ids.Length;i+=3){
                var n=Vector3.Cross(p[ids[i+1]]-p[ids[i]],p[ids[i+2]]-p[ids[i]]);
                if(n.sqrMagnitude>biggest){biggest=n.sqrMagnitude;result=n.normalized;}
            }
            if(Vector3.Dot(result,toward)<0)result=-result;
            if(biggest<1e-12f||Vector3.Dot(result,toward)<.65f)throw new InvalidOperationException("Unverified TMS screen plane: "+screen.name);
            return result;
        }
        static float SeatDepth(Plan p,Vector3 normal) {
            // The desk contact is the underside of the visible outer mounting ring,
            // not a hidden terminal or the moving cap. For the displays use the frame back.
            var points=Points(p.seat);Vector3 c=Center(p.face);
            float radius=points.Max(v=>Vector3.ProjectOnPlane(v-c,normal).magnitude);
            if(radius<.004f||radius>(p.display ? .7f : .13f))throw new InvalidOperationException("Unexpected mounting footprint: "+p.root.name);
            var ring=p.display?points:points.Where(v=>Vector3.ProjectOnPlane(v-c,normal).magnitude>=radius*.78f).ToArray();
            return ring.Min(v=>Vector3.Dot(v-c,normal));
        }
        static Plan Button(Transform[] nodes,string name,bool hitboxOnly=false) {
            var root=One(nodes,name);var face=global::Trainex.TrainexCabControlHitbox.Actuator(root);
            if(!face)throw new InvalidOperationException("Visible actuator missing: "+name);
            MeshFilter seat=null;
            if(hitboxOnly) { /* No mounting surface needed for collider-only recovery. */ }
            else if(name=="Horn_Button"||name=="ATO_Button")seat=Part(root,n=>n.StartsWith("09 |",StringComparison.Ordinal));
            else if(name.StartsWith("Vigilance_Button",StringComparison.Ordinal))seat=Part(root,n=>n.StartsWith("01_SILVER_BEZEL",StringComparison.Ordinal));
            else seat=Part(root,n=>n.StartsWith("SampleBlueButtonBezel",StringComparison.Ordinal) ||
                n.StartsWith("SampleYellowButtonBezel",StringComparison.Ordinal) ||
                n.StartsWith("SampleWhiteButtonBezel",StringComparison.Ordinal));
            var c=Center(face);var nrm=UpAxis(root);
            if(Vector3.Dot(nrm,Vector3.up)<.75f)throw new InvalidOperationException("Button axis not desk-facing: "+name);
            var control=root.GetComponent<global::Trainex.TrainexClickableControl>();
            if(name!="ATO_Button"&&(!control||!control.enabled||!root.GetComponent<BoxCollider>()))
                throw new InvalidOperationException("Existing command or collider missing: "+name);
            Bounds b;
            if(control&&!global::Trainex.TrainexCabControlHitbox.TryBounds(root,out b))throw new InvalidOperationException("Actuator bounds unsafe: "+name);
            Transform label=null;
            if(Labels.TryGetValue(name,out string labelName)){
                var matches=nodes.Where(t=>t.name==labelName).ToArray();
                if(matches.Length==1)label=matches[0];
            }
            return new Plan{root=root,face=face,seat=seat,center=c,normal=nrm,target=c,label=label};
        }
        static Plan Display(Transform[] nodes,string frameName,string screenName,Transform camera) {
            var frame=One(nodes,frameName);var screen=One(nodes,screenName);
            var seat=frame.GetComponent<MeshFilter>();var face=screen.GetComponent<MeshFilter>();
            var d=screen.GetComponent<global::Trainex.TrainexTmsDisplay>();
            if(!screen.IsChildOf(frame)||!Visible(seat)||!Visible(face)||!d||d.originalScreenMesh!=face)
                throw new InvalidOperationException("Original TMS assembly or display binding not verified: "+screenName);
            var c=Center(face);
            return new Plan{root=frame,face=face,seat=seat,center=c,target=c,display=true,
                normal=FaceNormal(face,(camera.position-c).normalized)};
        }
        // Match the exact same physical screen axes and texture aspect used by TrainexTmsDisplay.
        // Resize the entire frame (including fasteners and original screen child), not the art.
        static void FitDisplayAspect(Plan p) {
            var display=p.face.GetComponent<global::Trainex.TrainexTmsDisplay>();
            if(!display || !display.originalArt || display.originalArt.width<=0 || display.originalArt.height<=0)
                throw new InvalidOperationException("Original TMS art missing: "+p.face.name);
            var b=p.face.sharedMesh.bounds;
            float[] size={b.size.x,b.size.y,b.size.z};
            int thin=size[0]<=size[1]&&size[0]<=size[2]?0:size[1]<=size[2]?1:2;
            int h=thin==0?2:0, v=thin==1?2:1;
            var axes=new[]{Vector3.right,Vector3.up,Vector3.forward};
            var tr=p.face.transform;
            float width=tr.TransformVector(axes[h]*size[h]).magnitude;
            float height=tr.TransformVector(axes[v]*size[v]).magnitude;
            float ratio=(float)display.originalArt.width/display.originalArt.height;
            if(width<.03f||height<.03f||ratio<1f||ratio>3f)
                throw new InvalidOperationException("Unsafe TMS dimensions: "+p.face.name);
            float actual=width/height;
            float factor=Mathf.Min(actual/ratio,ratio/actual);
            if(factor>.998f){Debug.Log("TRAINEX TMS fit: already correct "+p.face.name);return;}
            if(factor<.70f)throw new InvalidOperationException("TMS aspect correction exceeds 30%: "+p.face.name);
            // Screen axes must correspond to distinct frame-local axes. Otherwise
            // scaling the root would shear the panel. Do not guess in that case.
            var map=p.root.worldToLocalMatrix*tr.localToWorldMatrix;
            var horizontal=map.MultiplyVector(axes[h]).normalized;
            var vertical=map.MultiplyVector(axes[v]).normalized;
            int hi=Enumerable.Range(0,3).OrderByDescending(i=>Mathf.Abs(Vector3.Dot(horizontal,axes[i]))).First();
            int vi=Enumerable.Range(0,3).OrderByDescending(i=>Mathf.Abs(Vector3.Dot(vertical,axes[i]))).First();
            if(hi==vi||Mathf.Abs(Vector3.Dot(horizontal,axes[hi]))<.999f||
                Mathf.Abs(Vector3.Dot(vertical,axes[vi]))<.999f)
                throw new InvalidOperationException("TMS axes do not match frame: "+p.face.name);
            var originalCenter=Center(p.face);
            var oldScale=p.root.localScale;var oldPosition=p.root.position;
            Undo.RecordObject(p.root,"Fit complete TMS assembly to artwork");
            var scale=oldScale;int axis=actual>ratio?hi:vi;scale[axis]*=factor;
            p.root.localScale=scale;
            p.root.position+=originalCenter-Center(p.face);
            float newWidth=tr.TransformVector(axes[h]*size[h]).magnitude;
            float newHeight=tr.TransformVector(axes[v]*size[v]).magnitude;
            if(Mathf.Abs(newWidth/newHeight-ratio)>.003f ||
                Vector3.Distance(Center(p.face),originalCenter)>.0003f){
                p.root.localScale=oldScale;p.root.position=oldPosition;
                throw new InvalidOperationException("TMS fit verification failed: "+p.face.name);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(p.root);
            EditorUtility.SetDirty(p.root);
            Debug.Log("TRAINEX TMS fit: "+p.face.name+" "+(width*1000f).ToString("F1")+" x "+
                (height*1000f).ToString("F1")+" mm -> "+(newWidth*1000f).ToString("F1")+" x "+
                (newHeight*1000f).ToString("F1")+" mm; original artwork and live overlay preserved.");
        }
        static void AlignRow(List<Plan> row,Vector3 across,float maxShift) {
            // Preserve outside control positions along the row, equalize pitch,
            // and use the mean depth. Never reorder or globally relocate a control.
            if(row.Count<2)return;
            Vector3 midpoint=row.Aggregate(Vector3.zero,(a,p)=>a+p.center)/row.Count;
            float a0=Vector3.Dot(row[0].center-midpoint,across),a1=Vector3.Dot(row[row.Count-1].center-midpoint,across);
            var proposed=new List<Vector3>();
            for(int i=0;i<row.Count;i++){
                float along=Mathf.Lerp(a0,a1,(float)i/(row.Count-1));
                var q=midpoint+across*along;
                q.y=row[i].center.y;
                if(Vector3.Distance(q,row[i].center)>maxShift){
                    Debug.LogWarning("TRAINEX layout: row spacing already custom; retain lateral locations for "+row[0].root.name);
                    return;
                }
                proposed.Add(q);
            }
            for(int i=0;i<row.Count;i++)row[i].target=proposed[i];
        }
        static void Prepare(Plan p,List<Surface> surfaces) {
            float depth=SeatDepth(p,p.normal);
            var expected=p.target+p.normal*depth;
            float range=p.display ? .16f : .10f;
            if(!RaySurface(surfaces,expected,p.normal,range,out p.hit,out p.hitNormal,out p.surface))
                throw new InvalidOperationException("No nearby verified mounting plane for "+p.root.name);
            if(Vector3.Distance(expected,p.hit)>(p.display ? .10f : .065f))
                throw new InvalidOperationException("Mounting correction exceeds safe distance for "+p.root.name);
            if(Vector3.Angle(p.normal,p.hitNormal)>22f)
                throw new InvalidOperationException("Unexpected surface angle for "+p.root.name);
            if(!p.display){
                // Verify a flat contact around the ring; avoid seating over a desk seam or edge.
                var center=Center(p.face);
                var right=Vector3.ProjectOnPlane(p.root.TransformVector(Vector3.right),p.hitNormal).normalized;
                var up=Vector3.Cross(p.hitNormal,right).normalized;
                var pts=Points(p.seat);
                float rx=pts.Max(v=>Mathf.Abs(Vector3.Dot(v-center,right)))*.65f;
                float ry=pts.Max(v=>Mathf.Abs(Vector3.Dot(v-center,up)))*.65f;
                foreach(var offset in new[]{right*rx,-right*rx,up*ry,-up*ry}){
                    Vector3 q=p.hit+offset,h,n;Surface src;
                    if(!RaySurface(surfaces,q,p.hitNormal,.025f,out h,out n,out src)||
                        Vector3.Distance(h,q)>.003f||Vector3.Angle(n,p.hitNormal)>3f)
                        throw new InvalidOperationException("Mounting ring crosses a non-flat desk edge: "+p.root.name);
                }
            }
        }
        static void RotateTo(Transform root,Vector3 from,Vector3 to) {
            // A normal transforms with the transpose of the parent linear matrix.
            // This avoids world-quaternion errors with scaled import hierarchies.
            var m=root.parent?root.parent.localToWorldMatrix.transpose:Matrix4x4.identity;
            var a=m.MultiplyVector(from).normalized;var b=m.MultiplyVector(to).normalized;
            root.localRotation=Quaternion.FromToRotation(a,b)*root.localRotation;
        }
        static void Mount(Plan p,Transform camera) {
            Undo.RecordObject(p.root,"Seat "+p.root.name);
            var original=Center(p.face);
            RotateTo(p.root,p.normal,p.hitNormal);
            var rotated=Center(p.face);
            // Hold the center while rotating, then place its actual outer mounting underside on the sampled plane.
            p.root.position+=original-rotated;
            var now=p.display?FaceNormal(p.face,(camera.position-Center(p.face)).normalized):UpAxis(p.root);
            if(Vector3.Angle(now,p.hitNormal)>1.5f)throw new InvalidOperationException("Could not verify rotation: "+p.root.name);
            float depth=SeatDepth(p,p.hitNormal);
            var goal=p.hit+p.hitNormal*(.0005f-depth);
            var delta=goal-Center(p.face);
            if(Vector3.Distance(goal,p.center)>(p.display ? .13f : .09f))throw new InvalidOperationException("Excessive relocation: "+p.root.name);
            p.root.position+=delta;
            // Verify the outer rim/back was placed exactly on the measured plane.
            float contact=Vector3.Dot(Center(p.face)-p.hit,p.hitNormal)+SeatDepth(p,p.hitNormal);
            if(Mathf.Abs(contact-.0005f)>.0003f)throw new InvalidOperationException("Contact verification failed: "+p.root.name);
            PrefabUtility.RecordPrefabInstancePropertyModifications(p.root);
            EditorUtility.SetDirty(p.root);
            // Keep separately mounted nameplates with small in-plane row corrections only;
            // their original height/rotation is not changed by the actuator seating.
            if(p.label){
                var lateral=Vector3.ProjectOnPlane(p.target-p.center,p.hitNormal);
                if(lateral.sqrMagnitude>1e-8f){
                    Undo.RecordObject(p.label,"Keep control nameplate aligned");
                    p.label.position+=lateral;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(p.label);
                    EditorUtility.SetDirty(p.label);
                }
            }
            FitCollider(p);

            Debug.Log("TRAINEX layout: "+p.root.name+" seated on "+p.surface.name+
                ", moved "+(Vector3.Distance(p.center,Center(p.face))*1000f).ToString("F1")+" mm; "+(p.display?"TMS assembly preserved":"actuator alignment verified"));
        }
        static void FitCollider(Plan p){
            var control=p.root.GetComponent<global::Trainex.TrainexClickableControl>();
            if(p.display||!control)return;
            var box=p.root.GetComponent<BoxCollider>();
            if(!box)throw new InvalidOperationException("Missing existing collider: "+p.root.name);
            Undo.RecordObject(box,"Fit actual actuator collider");
            if(!global::Trainex.TrainexCabControlHitbox.Fit(p.root))throw new InvalidOperationException("Unable to fit collider: "+p.root.name);
            PrefabUtility.RecordPrefabInstancePropertyModifications(box);EditorUtility.SetDirty(box);
            var helper=p.root.GetComponent<global::Trainex.TrainexCabControlHitbox>();
            if(!helper)Undo.AddComponent<global::Trainex.TrainexCabControlHitbox>(p.root.gameObject);
            else if(!helper.enabled){Undo.RecordObject(helper,"Enable one-shot collider correction");helper.enabled=true;EditorUtility.SetDirty(helper);PrefabUtility.RecordPrefabInstancePropertyModifications(helper);}
            Debug.Log("TRAINEX hitbox: "+p.root.name+" center="+box.center+" size="+box.size);
        }

        // R6: Editor-only label correction. No changes to controls, hitboxes,
        // meshes, materials, runtime rendering or the desk itself.
        static readonly string[,] LabelPairsR6={
            {"label_OPEN_LEFT_DOOR","Left_Door_Open_Button"},
            {"label_ENABLE_LEFT_DOOR","Left_Door_Enable_Button"},
            {"label_CLOSED_LEFT_DOOR","Left_Door_Closed_Button"},
            {"label_ATO","ATO_Button"},{"label_HORN","Horn_Button"},
            {"label_MCRB","MCRB_Button"},{"label_VRB1","Vigilance_Button"},
            {"label_CLOSED_RIGHT_DOOR","Right_Door_Closed_Button"},
            {"label_ENABLE_RIGHT_DOOR","Right_Door_Enable_Button"},
            {"label_OPEN_RIGHT_DOOR","Right_Door_Open_Button"},
            {"label_EMERGENCY_BRAKE_BUTTON","Emergency_Brake_Button"},
            {"label_PAN_DOWN","Pan_Down_Button"},{"label_GRAD_START","GRAD_START"}
        };
        static MeshFilter LabelPart(Transform root,Func<string,bool> predicate){
            var a=root.GetComponentsInChildren<MeshFilter>(true)
                .Where(f=>Visible(f)&&predicate(f.name)).ToArray();
            if(a.Length!=1)throw new InvalidOperationException("Expected one visible label part in "+root.name+", found "+a.Length);
            return a[0];
        }
        static string KeyR6(string s)=>new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        struct SpanR6 {
            public float min,max;
            public float Mid=>(min+max)*.5f;
            public float Size=>max-min;
        }
        static SpanR6 SpanOf(Vector3[] pts,Vector3 axis){
            return new SpanR6{min=pts.Min(p=>Vector3.Dot(p,axis)),max=pts.Max(p=>Vector3.Dot(p,axis))};
        }
        static Vector3 CenterOn(Vector3[] pts,Vector3 x,Vector3 y,Vector3 n){
            return x*SpanOf(pts,x).Mid+y*SpanOf(pts,y).Mid+n*SpanOf(pts,n).Mid;
        }
        static Vector3 PlaneAxis(Vector3 axis,Vector3 n){
            var q=Vector3.ProjectOnPlane(axis,n);
            if(q.sqrMagnitude<.000001f)throw new InvalidOperationException("Degenerate label plane axis.");
            return q.normalized;
        }
        static Vector3 LongAxis(Vector3[] pts,Vector3 n,Vector3 hint){
            // Principal axis in the actual world-space plane (not imported object origin).
            var x=PlaneAxis(hint,n);var y=Vector3.Cross(n,x).normalized;
            var center=CenterOn(pts,x,y,n);
            double xx=0,xy=0,yy=0;
            foreach(var p in pts){double a=Vector3.Dot(p-center,x),b=Vector3.Dot(p-center,y);xx+=a*a;xy+=a*b;yy+=b*b;}
            float angle=(float)(.5*Math.Atan2(2*xy,xx-yy));
            return (x*Mathf.Cos(angle)+y*Mathf.Sin(angle)).normalized;
        }
        static void TouchLabel(Transform t){
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            EditorUtility.SetDirty(t);
        }

        // Fit a plane to the complete visible mesh, not its largest triangle.
        // Extruded glyph side walls and bevels can be larger than individual front triangles.
        static Vector3 LabelNormalR7(MeshFilter mesh,Vector3 hint){
            var pts=Points(mesh);
            if(pts.Length<3)throw new InvalidOperationException("Too few vertices: "+mesh.name);
            var center=pts[0]; var sum=Vector3.zero;
            foreach(var p in pts)sum+=p-center;
            center+=sum/pts.Length;
            double[,] a=new double[3,3], v=new double[3,3];
            foreach(var p in pts){
                var d=p-center;
                for(int i=0;i<3;i++)for(int k=i;k<3;k++)a[i,k]+=(double)d[i]*d[k];
            }
            for(int i=0;i<3;i++){
                v[i,i]=1;
                for(int k=i+1;k<3;k++)a[k,i]=a[i,k];
            }
            double trace=a[0,0]+a[1,1]+a[2,2];
            if(trace<1e-14)throw new InvalidOperationException("Degenerate label mesh: "+mesh.name);
            for(int step=0;step<32;step++){
                int p=0,q=1;
                if(Math.Abs(a[0,2])>Math.Abs(a[p,q])){p=0;q=2;}
                if(Math.Abs(a[1,2])>Math.Abs(a[p,q])){p=1;q=2;}
                if(Math.Abs(a[p,q])<trace*1e-12)break;
                double theta=.5*Math.Atan2(2*a[p,q],a[q,q]-a[p,p]);
                double c=Math.Cos(theta),sn=Math.Sin(theta);
                double app=a[p,p],aqq=a[q,q],apq=a[p,q];
                for(int k=0;k<3;k++){
                    if(k!=p&&k!=q){
                        double x=a[k,p],y=a[k,q];
                        a[k,p]=a[p,k]=c*x-sn*y;
                        a[k,q]=a[q,k]=sn*x+c*y;
                    }
                    double u=v[k,p],t=v[k,q];
                    v[k,p]=c*u-sn*t;v[k,q]=sn*u+c*t;
                }
                a[p,p]=c*c*app-2*c*sn*apq+sn*sn*aqq;
                a[q,q]=sn*sn*app+2*c*sn*apq+c*c*aqq;
                a[p,q]=a[q,p]=0;
            }
            var order=Enumerable.Range(0,3).OrderBy(i=>a[i,i]).ToArray();
            int axis=order[0];
            var n=new Vector3((float)v[0,axis],(float)v[1,axis],(float)v[2,axis]).normalized;
            if(Vector3.Dot(n,hint)<0)n=-n;
            // A readable plate or lettering should have a clearly thin dimension.
            if(a[order[1],order[1]]<trace*1e-8 ||
               a[axis,axis]>a[order[1],order[1]]*.35 ||
               Vector3.Dot(n,hint)<.65f)
                throw new InvalidOperationException("Unverified label plane: "+mesh.name);
            return n;
        }
        static void NormalAndHeading(Transform root,MeshFilter face,Vector3 n,Vector3 heading){
            var oldNormal=LabelNormalR7(face,n);
            if(Vector3.Angle(oldNormal,n)>30f)throw new InvalidOperationException("Unexpected label tilt: "+root.name);
            RotateTo(root,oldNormal,n);
            var points=Points(face);
            var current=LongAxis(points,n,heading);
            var other=Vector3.Cross(n,current).normalized;
            // A nearly square mesh has no reliable long axis. Leave its yaw intact.
            if(SpanOf(points,current).Size>1.20f*SpanOf(points,other).Size){
                var desired=PlaneAxis(heading,n);
                if(Vector3.Dot(current,desired)<0)desired=-desired;
                float angle=Vector3.SignedAngle(current,desired,n);
                if(Mathf.Abs(angle)>30f)throw new InvalidOperationException("Unexpected label heading: "+root.name);
                if(Mathf.Abs(angle)>.15f){
                    root.rotation=Quaternion.AngleAxis(angle,n)*root.rotation;
                    RotateTo(root,LabelNormalR7(face,n),n);
                }
            }
            if(Vector3.Angle(LabelNormalR7(face,n),n)>1.5f)throw new InvalidOperationException("Label plane rotation not verified: "+root.name);
        }
        static void FitTextR6(Transform textRoot,MeshFilter text,MeshFilter plate,Vector3 normal,Vector3 hint){
            // Fit the existing glyph geometry to the front of the existing plate.
            // Keep its reading direction and uniform scale (never stretch one axis).
            var pp=Points(plate);
            var x=LongAxis(pp,normal,hint);var y=Vector3.Cross(normal,x).normalized;
            var plateX=SpanOf(pp,x);var plateY=SpanOf(pp,y);
            if(plateX.Size<.005f||plateY.Size<.003f||plateX.Size>.65f||plateY.Size>.5f)
                throw new InvalidOperationException("Unsafe text plate dimensions: "+plate.name);
            Undo.RecordObject(textRoot,"Align existing engraved text");
            var initial=Center(text);
            var textNormal=LabelNormalR7(text,normal);
            // The original text is already in its reading direction. Do not infer
            // yaw from uneven glyph shapes (e.g. ATO, VRB1 or stacked notches).
            if(Vector3.Angle(textNormal,normal)>45f)
                throw new InvalidOperationException("Unexpected text orientation: "+text.name);
            RotateTo(textRoot,textNormal,normal);
            // Rotate about the visible lettering, not its imported far-away origin.
            textRoot.position+=initial-Center(text);
            var tp=Points(text);var tx=SpanOf(tp,x);var ty=SpanOf(tp,y);
            if(tx.Size<.0001f||ty.Size<.0001f)throw new InvalidOperationException("Empty text footprint: "+text.name);
            float factor=Mathf.Min(1f,Mathf.Min(plateX.Size*.92f/tx.Size,plateY.Size*.88f/ty.Size));
            if(factor<.40f)throw new InvalidOperationException("Text does not match its plate: "+text.name);
            if(factor<.999f){
                var center=Center(text);textRoot.localScale*=factor;textRoot.position+=center-Center(text);
                tp=Points(text);tx=SpanOf(tp,x);ty=SpanOf(tp,y);
            }
            float front=SpanOf(pp,normal).max;
            Vector3 delta=x*(plateX.Mid-tx.Mid)+y*(plateY.Mid-ty.Mid)
                +normal*(front+.00015f-SpanOf(tp,normal).min);
            if(delta.magnitude>Mathf.Max(.065f,plateX.Size*.65f))throw new InvalidOperationException("Text would move too far: "+text.name);
            textRoot.position+=delta;
            tp=Points(text);
            if(SpanOf(tp,x).min<plateX.min-.0002f||SpanOf(tp,x).max>plateX.max+.0002f||
               SpanOf(tp,y).min<plateY.min-.0002f||SpanOf(tp,y).max>plateY.max+.0002f||
               Mathf.Abs(SpanOf(tp,normal).min-front-.00015f)>.0003f||
               Vector3.Angle(LabelNormalR7(text,normal),normal)>1.5f)
                throw new InvalidOperationException("Text fit verification failed: "+text.name);
            TouchLabel(textRoot);
        }
        static MeshFilter ButtonFaceR6(Transform root){
            var f=global::Trainex.TrainexCabControlHitbox.Actuator(root);
            if(f)return f;
            // Visual-only buttons still have visible cap meshes in the original export.
            return LabelPart(root,n=>n.StartsWith("01 |",StringComparison.Ordinal)||
                n.StartsWith("18_Red_Mushroom_Cap",StringComparison.Ordinal)||
                (n.StartsWith("Sample",StringComparison.Ordinal)&&n.Contains("Button")&&!n.Contains("Bezel")));
        }
        static Vector3[] FootprintR6(Transform root,MeshFilter cap,Vector3 n){
            var p=Points(cap);var center=Center(cap);
            // Include the visible collar where present, not hidden terminal geometry.
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true).Where(f=>Visible(f)&&
                (f.name.Contains("ButtonBezel")||f.name.StartsWith("09 |",StringComparison.Ordinal)||
                f.name.StartsWith("03_Black_Mounting_Flange",StringComparison.Ordinal)||f.name.StartsWith("01_SILVER_BEZEL",StringComparison.Ordinal)))){
                var extra=Points(f);
                if(extra.All(v=>Vector3.ProjectOnPlane(v-center,n).magnitude<.12f))p=p.Concat(extra).ToArray();
            }
            if(p.Max(v=>Vector3.ProjectOnPlane(v-center,n).magnitude)>.13f)
                throw new InvalidOperationException("Unsafe button footprint: "+root.name);
            return p;
        }
        static void AlignSilverR6(Transform label,Transform button,List<Surface> desks,Transform camera,bool fascia){
            var plate=LabelPart(label,n=>n.IndexOf("silver_plate",StringComparison.OrdinalIgnoreCase)>=0);
            var backing=label.GetComponentsInChildren<MeshFilter>(true).Where(f=>Visible(f)&&
                f.name.IndexOf("darker_base",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            var outward=fascia?PlaneAxis(-camera.forward,Vector3.up):Vector3.up;
            var oldCenter=Center(plate);
            var oldNormal=LabelNormalR7(plate,outward);
            if(Vector3.Angle(oldNormal,outward)>(fascia?30f:25f))
                throw new InvalidOperationException("Unexpected mounting orientation: "+label.name);
            if(!RaySurface(desks,oldCenter,oldNormal,.06f,out var initial,out var n,out var source)||
                Vector3.Distance(initial,oldCenter)>.045f){
                if(!RaySurface(desks,oldCenter,outward,.07f,out initial,out n,out source)||
                    Vector3.Distance(initial,oldCenter)>.055f)
                    throw new InvalidOperationException("No verified nearby desk surface: "+label.name);
            }
            var across=PlaneAxis(camera.right,n);
            var toward=fascia?PlaneAxis(Vector3.up,n):PlaneAxis(-camera.forward,n);
            // Re-orthogonalize to the surface and preserve the driver-facing side.
            toward=Vector3.ProjectOnPlane(toward,across).normalized;
            if(toward.sqrMagnitude<.9f)throw new InvalidOperationException("Desk label axes invalid.");
            var cap=ButtonFaceR6(button);var bp=FootprintR6(button,cap,n);
            var capCenter=Center(cap);
            Undo.RecordObject(label,"Align silver control plate");
            NormalAndHeading(label,plate,n,across);
            label.position+=oldCenter-Center(plate);
            var pts=Points(plate);
            var sx=SpanOf(pts,across);var sy=SpanOf(pts,toward);
            if(sx.Size<.005f||sy.Size<.002f||sx.Size>.20f||sy.Size>.10f)
                throw new InvalidOperationException("Unsafe silver plate dimensions: "+label.name);
            var bx=SpanOf(bp,across);var by=SpanOf(bp,toward);
            // Preserve the existing label side on the fascia. Top labels sit on the driver side.
            float goalX,goalY;
            const float gap=.004f;
            if(fascia){
                bool positive=Vector3.Dot(oldCenter-capCenter,across)>0;
                goalX=positive?bx.max+gap+sx.Size*.5f:bx.min-gap-sx.Size*.5f;
                goalY=Vector3.Dot(capCenter,toward);
            }else{
                goalX=Vector3.Dot(capCenter,across);
                goalY=by.max+gap+sy.Size*.5f;
            }
            // Prefer the centered position; if the edge is too close, keep the
            // original location on the same face or find a nearby supported footprint.
            Vector3 hit=Vector3.zero;
            Surface hitSource=null;
            bool found=false;
            var candidates=new List<Vector2>{new Vector2(goalX,goalY)};
            foreach(float shift in new[]{-.002f,.002f,-.004f,.004f,-.008f,.008f})
                candidates.Add(fascia?new Vector2(goalX+shift,goalY):new Vector2(goalX,goalY+shift));
            // Last resort: correct surface contact at the existing label location,
            // but only if it does not overlap the corresponding actuator.
            candidates.Add(new Vector2(Vector3.Dot(oldCenter,across),Vector3.Dot(oldCenter,toward)));
            foreach(var candidate in candidates){
                bool overlap=candidate.x+sx.Size*.5f>bx.min+.0005f &&
                    candidate.x-sx.Size*.5f<bx.max-.0005f &&
                    candidate.y+sy.Size*.5f>by.min+.0005f &&
                    candidate.y-sy.Size*.5f<by.max-.0005f;
                if(overlap)continue;
                var aim=across*candidate.x+toward*candidate.y+n*Vector3.Dot(initial,n);
                if(Vector3.Distance(aim,oldCenter)>.075f)continue;
                if(!RaySurface(desks,aim,n,.04f,out var h,out var hn,out var hs)||
                    Vector3.Angle(n,hn)>3f||Vector3.Distance(h,aim)>.025f)continue;
                bool footprint=true;
                foreach(float u in new[]{-.46f,.46f})foreach(float v in new[]{-.46f,.46f}){
                    var q=h+across*sx.Size*u+toward*sy.Size*v;
                    if(!RaySurface(desks,q,n,.015f,out var h2,out var hn2,out var hs2)||
                        Vector3.Distance(q,h2)>.002f||Vector3.Angle(hn2,n)>3f)footprint=false;
                }
                if(!footprint)continue;
                hit=h;hitSource=hs;found=true;break;
            }
            if(!found)throw new InvalidOperationException("No supported non-overlapping label footprint: "+label.name);
            var allPlate=pts.Concat(backing.SelectMany(Points)).ToArray();
            var delta=across*(Vector3.Dot(hit,across)-sx.Mid)+toward*(Vector3.Dot(hit,toward)-sy.Mid)
                +n*(Vector3.Dot(hit,n)+.00025f-SpanOf(allPlate,n).min);
            if(delta.magnitude>.075f)throw new InvalidOperationException("Unsafe label displacement: "+label.name);
            label.position+=delta;
            var finalPts=Points(plate).Concat(backing.SelectMany(Points)).ToArray();
            if(Mathf.Abs(SpanOf(finalPts,n).min-Vector3.Dot(hit,n)-.00025f)>.0003f)
                throw new InvalidOperationException("Plate contact verification failed: "+label.name);
            TouchLabel(label);
            Debug.Log("TRAINEX R7 label: "+label.name+" seated on "+hitSource.name+" and centered relative to "+button.name);
        }
        static void AlignScaleR6(Transform[] nodes,string labelName,string controlName,string plateKey,Transform camera){
            var label=One(nodes,labelName);var control=One(nodes,controlName);
            var plate=LabelPart(control,n=>KeyR6(n)==plateKey);
            var glyph=LabelPart(label,n=>n.StartsWith("Text_",StringComparison.OrdinalIgnoreCase));
            var n=LabelNormalR7(plate,Vector3.up);
            if(Vector3.Dot(n,Vector3.up)<.75f)throw new InvalidOperationException("Scale plate is not desk-facing: "+plate.name);
            // Only the label group moves; the static plate and animated lever stay intact.
            FitTextR6(label,glyph,plate,n,PlaneAxis(camera.right,n));
            Debug.Log("TRAINEX R7 scale: "+labelName+" fitted to "+plate.name);
        }
        public static void ApplyLabels(){
            var scene=SceneManager.GetActiveScene();
            if(!global::Trainex.Modular.VisualCore.Ready()||scene.isDirty)
                throw new InvalidOperationException("Open TRAINEX_DriverCab outside Play Mode and save first.");
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
            var nodes=One(all,"TRAINEX_Cabin_Source_GLTF").GetComponentsInChildren<Transform>(true);
            var camera=One(all,"TRAINEX_Driver_Camera");
            var front=One(nodes,"Front_Labels");
            var desks=new List<Surface>();
            foreach(var f in nodes.Where(t=>DeskNames.Contains(t.name)||t.name=="Front_Desk"||
                t.name=="Right_Table_Desk_Part_01.002").Select(t=>t.GetComponent<MeshFilter>()).Where(Visible)){
                try{desks.Add(Read(f));}catch(Exception ex){Debug.LogWarning("TRAINEX R7 desk mesh skipped: "+f.name+"; "+ex.Message);}
            }
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TRAINEX Backups","CabLabelsR7");
            Directory.CreateDirectory(dir);
            var backup=Path.Combine(dir,"DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".unity");
            File.Copy(Path.GetFullPath(scene.path),backup,false);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("TRAINEX label alignment R7");
            int ok=0,skipped=0,textOk=0,textSkipped=0;
            for(int i=0;i<LabelPairsR6.GetLength(0);i++){
                string label=LabelPairsR6[i,0],button=LabelPairsR6[i,1];
                Undo.IncrementCurrentGroup();int sub=Undo.GetCurrentGroup();
                try{
                    var groupLabel=One(front.GetComponentsInChildren<Transform>(true),label);
                    AlignSilverR6(groupLabel,One(nodes,button),desks,camera,
                        label=="label_GRAD_START"||label=="label_PAN_DOWN");ok++;
                }catch(Exception ex){Undo.RevertAllDownToGroup(sub);skipped++;Debug.LogWarning("TRAINEX R7 plate preserved "+label+": "+ex.Message);continue;}
                // A text issue must never undo an already verified plate placement.
                Undo.IncrementCurrentGroup();int textGroup=Undo.GetCurrentGroup();
                try{
                    var groupLabel=One(front.GetComponentsInChildren<Transform>(true),label);
                    var plate=LabelPart(groupLabel,n=>n.IndexOf("silver_plate",StringComparison.OrdinalIgnoreCase)>=0);
                    var glyph=LabelPart(groupLabel,n=>n.StartsWith("Text_",StringComparison.OrdinalIgnoreCase));
                    var outward=(label=="label_GRAD_START"||label=="label_PAN_DOWN")
                        ?PlaneAxis(-camera.forward,Vector3.up):Vector3.up;
                    var normal=LabelNormalR7(plate,outward);
                    FitTextR6(glyph.transform,glyph,plate,normal,PlaneAxis(camera.right,normal));
                    textOk++;
                }catch(Exception ex){
                    Undo.RevertAllDownToGroup(textGroup);textSkipped++;
                    Debug.LogWarning("TRAINEX R7 plate fitted; original lettering retained for "+label+": "+ex.Message);
                }
            }
            foreach(var pair in new[]{
                new[]{"label_MASTER_CONTROL_HANDLE","Master_Control_Handle","01staticbasepositionscalebackplate"},
                new[]{"label_REVERSER_HANDLE","Reverse_Handle","staticbasepositionscalebackplate"}}){
                Undo.IncrementCurrentGroup();int sub=Undo.GetCurrentGroup();
                try{AlignScaleR6(nodes,pair[0],pair[1],pair[2],camera);ok++;}
                catch(Exception ex){Undo.RevertAllDownToGroup(sub);skipped++;Debug.LogWarning("TRAINEX R7 preserved "+pair[0]+": "+ex.Message);}
            }
            if(ok>0){EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(group);}
            Debug.Log("TRAINEX R7 label alignment: "+ok+" plate/scale assemblies fitted, "+skipped+" preserved/skipped; "+textOk+" individual letter meshes fitted, "+textSkipped+" lettering preserved. Desk and controls unchanged. Scene backup: "+backup);
        }

        public static void Apply() {
            var scene=SceneManager.GetActiveScene();
            if(!global::Trainex.Modular.VisualCore.Ready()||scene.isDirty)throw new InvalidOperationException("Open TRAINEX_DriverCab outside Play Mode and save first.");
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
            var model=One(all,"TRAINEX_Cabin_Source_GLTF");var nodes=model.GetComponentsInChildren<Transform>(true);
            var camera=One(all,"TRAINEX_Driver_Camera");
            var desks=new List<Surface>();
            foreach(var f in nodes.Where(t=>DeskNames.Contains(t.name)).Select(t=>t.GetComponent<MeshFilter>()).Where(Visible)){
                try{desks.Add(Read(f));}catch(Exception ex){Debug.LogWarning("TRAINEX desk mesh skipped: "+f.name+"; "+ex.Message);}
            }
            Surface board=null;
            try{board=Read(One(nodes,"Front_Display_Board").GetComponent<MeshFilter>());}
            catch(Exception ex){Debug.LogWarning("TRAINEX dashboard seating unavailable: "+ex.Message+"; TMS aspect fit still available.");}
            var across=Vector3.ProjectOnPlane(camera.right,Vector3.up).normalized;
            var names=new[]{Left,Right,new[]{"ATO_Button","Horn_Button"},new[]{"Vigilance_Button"},new[]{"Vigilance_Button.001"}};
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"TRAINEX Backups","CabControlLayoutR5");
            Directory.CreateDirectory(dir);
            string backup=Path.Combine(dir,"DriverCab_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".unity");
            File.Copy(Path.GetFullPath(scene.path),backup,false);
            int seated=0,hitboxes=0,displayFits=0,skipped=0;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("TRAINEX control layout R5");
            foreach(var rowNames in names){
                var row=new List<Plan>();
                foreach(var name in rowNames){
                    try{row.Add(Button(nodes,name));}
                    catch(Exception ex){
                        Debug.LogWarning("TRAINEX seating unavailable for "+name+": "+ex.Message);
                        skipped++;
                        try{var p=Button(nodes,name,true);FitCollider(p);if(p.root.GetComponent<global::Trainex.TrainexClickableControl>())hitboxes++;}
                        catch(Exception err){Debug.LogWarning("TRAINEX hitbox skipped for "+name+": "+err.Message);}
                    }
                }
                if(row.Count==0)continue;
                if(row.Count==rowNames.Length&&across.sqrMagnitude>.9f)
                    AlignRow(row,across,rowNames[0]=="ATO_Button"?.012f:.018f);
                try{foreach(var p in row)Prepare(p,desks);}
                catch(Exception){
                    foreach(var p in row)p.target=p.center;
                }
                // Each control can succeed independently, even if its neighbor is unavailable.
                foreach(var p in row){
                    Undo.IncrementCurrentGroup();int sub=Undo.GetCurrentGroup();
                    try{Prepare(p,desks);Mount(p,camera);seated++;}
                    catch(Exception ex){
                        Undo.RevertAllDownToGroup(sub);
                        skipped++;
                        Debug.LogWarning("TRAINEX seating preserved for "+p.root.name+": "+ex.Message);
                        try{FitCollider(p);if(p.root.GetComponent<global::Trainex.TrainexClickableControl>())hitboxes++;}
                        catch(Exception err){Debug.LogWarning("TRAINEX hitbox skipped for "+p.root.name+": "+err.Message);}
                    }
                }
            }
            foreach(var pair in new[]{new[]{"TMS_PANEL_Frame_001","TMS_PANEL_Screen_01"},new[]{"TMS_PANEL_Frame_002","TMS_PANEL_Screen_02"}}){
                Plan p;
                try{p=Display(nodes,pair[0],pair[1],camera);}
                catch(Exception ex){skipped++;Debug.LogWarning("TRAINEX TMS skipped: "+ex.Message);continue;}
                // Fit independently of dashboard intersection. An aperture is not an error.
                Undo.IncrementCurrentGroup();int fitGroup=Undo.GetCurrentGroup();
                try{FitDisplayAspect(p);displayFits++;}
                catch(Exception ex){Undo.RevertAllDownToGroup(fitGroup);skipped++;Debug.LogWarning("TRAINEX TMS size preserved: "+ex.Message);}
                if(board!=null){
                    Undo.IncrementCurrentGroup();int mountGroup=Undo.GetCurrentGroup();
                    try{p.center=Center(p.face);p.target=p.center;Prepare(p,new List<Surface>{board});Mount(p,camera);}
                    catch(Exception ex){Undo.RevertAllDownToGroup(mountGroup);Debug.LogWarning("TRAINEX TMS mounting preserved: "+ex.Message);}
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(group);
            Debug.Log("TRAINEX Control Layout R5: seated "+seated+" controls; "+hitboxes+" hitbox-only repairs; "+displayFits+
                " TMS aspect fits verified; "+skipped+" skipped corrections (see warnings). Desk untouched. Scene backup: "+backup);
        }
    }
}
