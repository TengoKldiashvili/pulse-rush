using UnityEngine;
namespace PulseRush
{
 public sealed class MachinePanelMotion:MonoBehaviour
 {
  CanvasGroup group;float elapsed;
  void Awake(){group=gameObject.AddComponent<CanvasGroup>();}
  void Update(){elapsed+=Time.unscaledDeltaTime;float t=NeonStyle.Reduced?1:NeonStyle.EaseOut(elapsed/.20f);group.alpha=t;transform.localScale=Vector3.one*Mathf.Lerp(.97f,1,t);}
 }
}
