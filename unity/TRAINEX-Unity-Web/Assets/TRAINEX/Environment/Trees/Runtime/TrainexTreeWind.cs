using UnityEngine;
namespace Trainex.Modular {
 // Single owner/animation controller. Only nearby crowns sway; no physics or per-tree Update.
 public sealed class TrainexTreeWind : MonoBehaviour {
  public Transform[] crowns;
  public Camera driverCamera;
  [Range(0,2)] public float strength=.65f;
  public float distance=95;
  Quaternion[] rest; bool[] moved;
  void OnEnable(){if(crowns==null)return;rest=new Quaternion[crowns.Length];moved=new bool[crowns.Length];for(int i=0;i<crowns.Length;i++)if(crowns[i])rest[i]=crowns[i].localRotation;}
  void LateUpdate(){if(rest==null||!driverCamera)return;float t=Time.time;var p=driverCamera.transform.position;for(int i=0;i<crowns.Length;i++){var c=crowns[i];if(!c)continue;if((c.position-p).sqrMagnitude>distance*distance){if(moved[i]){c.localRotation=rest[i];moved[i]=false;}continue;}float phase=c.position.x*.031f+c.position.z*.023f;float a=Mathf.Sin(t*1.35f+phase)+.28f*Mathf.Sin(t*2.7f+phase*1.8f);c.localRotation=rest[i]*Quaternion.Euler(a*strength,0,Mathf.Cos(t*.92f+phase)*strength*.65f);moved[i]=true;}}
  void OnDisable(){if(rest==null)return;for(int i=0;i<crowns.Length;i++)if(crowns[i])crowns[i].localRotation=rest[i];rest=null;}
 }
}
