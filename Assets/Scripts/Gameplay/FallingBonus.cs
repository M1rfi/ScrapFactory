using UnityEngine;
namespace ScrapFactory {
 public enum BonusKind { Speed, Slow, Shield }
 [RequireComponent(typeof(Rigidbody),typeof(BoxCollider))]
 public sealed class FallingBonus : MonoBehaviour {
  Rigidbody body; FactoryGame game; BonusKind kind; float gravity; bool collected,paused; Vector3 velocity,spin;
  void Awake(){body=GetComponent<Rigidbody>();}
  public void Launch(FactoryGame owner,BonusKind type,float g){game=owner;kind=type;gravity=g;}
  internal void ScaleVelocity(float ratio){if(!body.isKinematic)body.linearVelocity*=ratio;}
  void FixedUpdate(){if(!paused&&game&&game.IsPlaying)body.AddForce(Physics.gravity*gravity*game.FallRate*game.FallRate,ForceMode.Acceleration);}
  public void Suspend(bool value){if(paused==value)return;paused=value;if(value){velocity=body.linearVelocity;spin=body.angularVelocity;body.isKinematic=true;}else{body.isKinematic=false;body.linearVelocity=velocity;body.angularVelocity=spin;}}
  internal void Reposition(Quaternion rotation, Vector3 translation, float ratio) =>
      FactoryGame.RepositionItem(body, rotation, translation, ratio, ref gravity, ref velocity, ref spin);
  void OnCollisionEnter(Collision hit){if(collected||!game||!game.IsPlaying||!hit.rigidbody)return;var crate=hit.rigidbody.GetComponent<FallingCrate>();if(!hit.rigidbody.GetComponent<CartController>()&&!(crate&&game.IsHeldCargo(crate)))return;collected=true;game.ApplyBonus(kind);gameObject.SetActive(false);Destroy(gameObject);}
 }
}
