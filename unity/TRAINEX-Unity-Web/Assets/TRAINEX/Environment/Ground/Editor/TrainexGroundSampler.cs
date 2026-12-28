using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Trainex.Modular {
 // Temporary sampling collider follows the real terrain transform. No persistent physics object.
 internal sealed class GroundSampler:IDisposable {
  readonly GameObject temporary;readonly MeshCollider collider;internal readonly Bounds Terrain,Track;internal readonly Bounds[] Exclusion;
  readonly MeshRenderer[] rails;RailProtection protection;
  readonly HashSet<Vector2Int> guide=new HashSet<Vector2Int>();const float Cell=16;
  internal static MeshRenderer[] RailRenderers(){var rails=VisualCore.All<MeshRenderer>().Where(r=>r.gameObject.activeInHierarchy&&r.enabled&&(r.name.StartsWith("ENV_TRACK_")||r.name.StartsWith("ENV_VIADUCT_"))).ToArray();if(rails.Length==0){var original=VisualCore.Find("Elevated_Railroad");if(original)rails=original.GetComponentsInChildren<MeshRenderer>(false).Where(r=>r.enabled).ToArray();}if(rails.Length==0)throw new InvalidOperationException("No active railway renderers found; generation refused to protect infrastructure.");return rails;}
  internal static string BoundsKey(Bounds[] values)=>string.Join(";",values.Select(b=>Ground.Vector(b.center)+":"+Ground.Vector(b.size)).OrderBy(s=>s,StringComparer.Ordinal));
  internal static string GeometryKey(MeshRenderer[] rs)=>string.Join(";",rs.Select(r=>{var f=r.GetComponent<MeshFilter>();string path=f&&f.sharedMesh?global::Trainex.Modular.MaterialLibrary.Logical(f.sharedMesh):"";return r.name+":"+Ground.Matrix(r.transform)+":"+path+":"+(string.IsNullOrEmpty(path)?"":global::Trainex.Modular.MaterialLibrary.DependencyHash(path).ToString())+":"+Ground.Vector(r.bounds.center)+":"+Ground.Vector(r.bounds.size);}).OrderBy(s=>s,StringComparer.Ordinal));
  static Vector2Int Grid(float x,float z)=>new Vector2Int(Mathf.FloorToInt(x/Cell),Mathf.FloorToInt(z/Cell));
  internal GroundSampler(){var f=Ground.Surface();Terrain=f.GetComponent<Renderer>().bounds;rails=RailRenderers();Exclusion=rails.Select(r=>r.bounds).ToArray();var track=Exclusion[0];foreach(var b in Exclusion)track.Encapsulate(b);Track=track;
   // Actual mesh vertices follow the curves; never use the combined bounds as the route centerline.
   var trackParts=rails.Where(r=>r.name.StartsWith("ENV_TRACK_")).ToArray();if(trackParts.Length==0)trackParts=rails;
   foreach(var r in trackParts){var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh||!mf.sharedMesh.isReadable)continue;var vs=mf.sharedMesh.vertices;int step=Mathf.Max(1,vs.Length/24000);for(int i=0;i<vs.Length;i+=step){var p=mf.transform.TransformPoint(vs[i]);guide.Add(Grid(p.x,p.z));}}
   Debug.Log("TRAINEX ground sampler: "+rails.Length+" protected railway renderers, "+guide.Count+" route guide cells"+(guide.Count==0?"; route guide unavailable, using broad field coverage.":"."));
   temporary=new GameObject("TRAINEX temporary terrain sampler"){hideFlags=HideFlags.HideAndDontSave};try{temporary.transform.SetParent(f.transform,false);collider=temporary.AddComponent<MeshCollider>();collider.sharedMesh=f.sharedMesh;Physics.SyncTransforms();}catch{UnityEngine.Object.DestroyImmediate(temporary);throw;}
  }
  internal bool HasGuide=>guide.Count>0;
  internal string GuideKey()=>string.Join(";",guide.OrderBy(g=>g.x).ThenBy(g=>g.y).Select(g=>g.x+","+g.y));
  internal string RailKey()=>GeometryKey(rails);
  internal float RouteDistance(float x,float z){if(guide.Count==0)return 9999;var p=Grid(x,z);float best=9999;for(int j=-9;j<=9;j++)for(int i=-9;i<=9;i++){var q=new Vector2Int(p.x+i,p.y+j);if(!guide.Contains(q))continue;float dx=x-(q.x+.5f)*Cell,dz=z-(q.y+.5f)*Cell;best=Mathf.Min(best,Mathf.Sqrt(dx*dx+dz*dz));}return best;}
  bool Hit(float x,float z,float slope,out RaycastHit hit){hit=default;if(x<Terrain.min.x||x>Terrain.max.x||z<Terrain.min.z||z>Terrain.max.z)return false;return collider.Raycast(new Ray(new Vector3(x,Terrain.max.y+10,z),Vector3.down),out hit,Terrain.size.y+20)&&hit.normal.y>=slope;}
  // Preserve the previous sampler contract for the independently owned Trees subsystem.
  internal bool Sample(float x,float z,out Vector3 p){p=default;if(!Hit(x,z,.45f,out var hit))return false;foreach(var b in Exclusion)if(x>=b.min.x-1.5f&&x<=b.max.x+1.5f&&z>=b.min.z-1.5f&&z<=b.max.z+1.5f&&hit.point.y+2>=b.min.y&&hit.point.y<=b.max.y+1)return false;p=hit.point;return true;}
  internal bool SampleCover(float x,float z,out Vector3 p,out Vector3 normal){p=default;normal=Vector3.up;if(!Hit(x,z,.55f,out var hit))return false;if(protection==null)protection=new RailProtection(rails);if(protection.Blocks(hit.point))return false;p=hit.point;normal=hit.normal;return true;}
  public void Dispose(){if(temporary)UnityEngine.Object.DestroyImmediate(temporary);}
 }
 // Local conservative triangle bounds instead of rejecting a whole curved viaduct's rectangular bounds.
 // Unreadable or unusually large meshes retain their full renderer bounds as a safety fallback.
 internal sealed class RailProtection {
  const float Step=8;readonly Dictionary<Vector2Int,Vector2> cells=new Dictionary<Vector2Int,Vector2>();readonly List<Bounds> fallback=new List<Bounds>();
  static int Cell(float v)=>Mathf.FloorToInt(v/Step);
  internal RailProtection(MeshRenderer[] rails){foreach(var r in rails){var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh||!mf.sharedMesh.isReadable){fallback.Add(r.bounds);continue;}var mesh=mf.sharedMesh;var vs=mesh.vertices;for(int i=0;i<vs.Length;i++)vs[i]=mf.transform.TransformPoint(vs[i]);bool failed=false;int visits=0;for(int sub=0;sub<mesh.subMeshCount&&!failed;sub++){if(mesh.GetTopology(sub)!=MeshTopology.Triangles){failed=true;break;}var ts=mesh.GetTriangles(sub);for(int i=0;i+2<ts.Length;i+=3){var a=vs[ts[i]];var b=vs[ts[i+1]];var c=vs[ts[i+2]];var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));int x0=Cell(lo.x),x1=Cell(hi.x),z0=Cell(lo.z),z1=Cell(hi.z);long n=(long)(x1-x0+1)*(z1-z0+1);if(n>4096||visits+n>2000000||cells.Count>100000){failed=true;break;}visits+=(int)n;for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){var key=new Vector2Int(x,z);if(cells.TryGetValue(key,out var old))cells[key]=new Vector2(Mathf.Min(lo.y,old.x),Mathf.Max(hi.y,old.y));else cells[key]=new Vector2(lo.y,hi.y);}}}if(failed)fallback.Add(r.bounds);}
   Debug.Log("TRAINEX infrastructure clearance: "+cells.Count+" local protection cells, "+fallback.Count+" conservative renderer-bound fallbacks.");
  }
  static float Distance(float x,float z,float minX,float maxX,float minZ,float maxZ){float dx=Mathf.Max(0,Mathf.Max(minX-x,x-maxX)),dz=Mathf.Max(0,Mathf.Max(minZ-z,z-maxZ));return Mathf.Sqrt(dx*dx+dz*dz);}
  internal bool Blocks(Vector3 p){for(int z=Cell(p.z-2.8f);z<=Cell(p.z+2.8f);z++)for(int x=Cell(p.x-2.8f);x<=Cell(p.x+2.8f);x++)if(cells.TryGetValue(new Vector2Int(x,z),out var h)&&p.y+4f>=h.x&&p.y<=h.y+1)return true;foreach(var b in fallback)if(p.y+4f>=b.min.y&&p.y<=b.max.y+1&&Distance(p.x,p.z,b.min.x,b.max.x,b.min.z,b.max.z)<2.8f)return true;return false;}
  internal float RaiseFactor(Vector3 p){float dist=18;for(int z=Cell(p.z-18);z<=Cell(p.z+18);z++)for(int x=Cell(p.x-18);x<=Cell(p.x+18);x++)if(cells.ContainsKey(new Vector2Int(x,z)))dist=Mathf.Min(dist,Distance(p.x,p.z,x*Step,(x+1)*Step,z*Step,(z+1)*Step));foreach(var b in fallback)dist=Mathf.Min(dist,Distance(p.x,p.z,b.min.x,b.max.x,b.min.z,b.max.z));return Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,18,dist));}
 }
}
