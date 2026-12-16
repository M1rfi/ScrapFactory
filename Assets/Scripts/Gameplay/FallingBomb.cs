using UnityEngine;

namespace ScrapFactory
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FallingBomb : MonoBehaviour
    {
        private Rigidbody body;
        private FactoryGame game;
        private float gravity;
        private bool exploded;
        private bool suspended;
        private Vector3 velocity;
        private Vector3 angularVelocity;
        public void ScaleVelocity(float ratio) { if (!body.isKinematic) body.linearVelocity *= ratio; }
        private void Awake() => body = GetComponent<Rigidbody>();
        public void Launch(FactoryGame owner, float acceleration) { game = owner; gravity = acceleration; }
        private void FixedUpdate()
        {
            if (!suspended) body.AddForce(Physics.gravity * gravity * (game ? game.FallRate * game.FallRate : 1f), ForceMode.Acceleration);
        }
        public void Suspend(bool pause)
        {
            if (pause == suspended) return;
            suspended = pause;
            if (pause) { velocity = body.linearVelocity; angularVelocity = body.angularVelocity; body.isKinematic = true; }
            else { body.isKinematic = false; body.linearVelocity = velocity; body.angularVelocity = angularVelocity; }
        }
        internal void Reposition(Quaternion rotation, Vector3 translation, float ratio) =>
            FactoryGame.RepositionItem(body, rotation, translation, ratio, ref gravity, ref velocity, ref angularVelocity);

        private void OnCollisionEnter(Collision collision)
        {
            if (exploded || !game || !game.IsPlaying) return;
            if (!collision.rigidbody || (!collision.rigidbody.GetComponent<CartController>() && !collision.rigidbody.GetComponent<FallingCrate>())) return;
            var crate = collision.rigidbody.GetComponent<FallingCrate>();
            if (crate && !game.IsHeldCargo(crate)) return;
            exploded = true;
            game.Explode(transform.position);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
