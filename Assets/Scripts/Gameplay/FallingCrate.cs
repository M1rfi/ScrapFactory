using System.Collections.Generic;
using UnityEngine;

namespace ScrapFactory
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class FallingCrate : MonoBehaviour
    {
        [SerializeField] private Renderer shell;
        [SerializeField] private Material frontMaterial;
        [SerializeField] private Material backMaterial;

        private readonly HashSet<Collider> supports = new();
        private Rigidbody body;
        private float gravityScale;
        private bool suspended;
        private bool carried;
        private Vector3 savedVelocity;
        private Vector3 savedAngularVelocity;
        private float scatteredUntil;
        private FactoryGame owner;
        public void SetProtected(bool value)
        {
            var constraints = value ? RigidbodyConstraints.FreezeRotation : RigidbodyConstraints.None;
            if (body.constraints != constraints) body.constraints = constraints;
        }
        public void ScaleVelocity(float ratio) { if (!body.isKinematic) body.linearVelocity *= ratio; }

        public Vector3 Position => body.position;
        public int Value { get; private set; }
        public Vector3 Size => GetComponent<BoxCollider>().size;

        private void Awake() => body = GetComponent<Rigidbody>();

        public void Launch(bool backTrack, float gravity, int value, FactoryGame factory = null)
        {
            shell.sharedMaterial = backTrack ? backMaterial : frontMaterial;
            owner = factory ? factory : FindFirstObjectByType<FactoryGame>();
            gravityScale = gravity;
            Value = value;
        }

        private void FixedUpdate()
        {
            if (!suspended && !carried) body.AddForce(Physics.gravity * gravityScale * (owner ? owner.FallRate * owner.FallRate : 1f), ForceMode.Acceleration);
        }

        public void Suspend(bool pause)
        {
            if (suspended == pause) return;
            suspended = pause;
            if (pause)
            {
                savedVelocity = carried ? Vector3.zero : body.linearVelocity;
                savedAngularVelocity = carried ? Vector3.zero : body.angularVelocity;
                body.isKinematic = true;
            }
            else if (!carried)
            {
                body.isKinematic = false;
                body.linearVelocity = savedVelocity; body.angularVelocity = savedAngularVelocity;
            }
        }

        internal void Reposition(Quaternion rotation, Vector3 translation, float ratio) =>
            FactoryGame.RepositionItem(body, rotation, translation, ratio, ref gravityScale, ref savedVelocity, ref savedAngularVelocity);

        internal void FollowCart(Vector3 delta) => body.position += delta;

        internal void Carry(Vector3 lateralDelta)
        {
            carried = true;
            body.isKinematic = true;
            body.position += lateralDelta;
        }

        internal void ReleaseCarry()
        {
            if (!carried) return;
            carried = false;
            if (suspended) return;
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        public void Scatter(Vector3 velocity)
        {
            ReleaseCarry();
            supports.Clear();
            scatteredUntil = Time.time + .25f;
            body.linearVelocity = velocity;
            body.angularVelocity = new Vector3(3f, 2f, 4f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            UpdateSupport(collision);
            if (!owner || !owner.IsPlaying || !supports.Contains(collision.collider) || !collision.rigidbody) return;
            float scaleRatio = owner.transform.lossyScale.y / .32f;
            if (collision.relativeVelocity.sqrMagnitude < .025f * scaleRatio * scaleRatio) return;
            bool stacked = collision.rigidbody.TryGetComponent(out FallingCrate lower) && owner.IsHeldCargo(lower);
            if (stacked || collision.rigidbody == owner.Cart.Body) owner.PlayCargoContact(this, stacked);
        }
        private void OnCollisionStay(Collision collision) => UpdateSupport(collision);
        private void OnCollisionExit(Collision collision) => supports.Remove(collision.collider);

        private void UpdateSupport(Collision collision)
        {
            if (Time.time < scatteredUntil) return;
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (Vector3.Dot(collision.GetContact(i).normal, Vector3.up) <= .55f)
                    continue;
                if (owner && collision.rigidbody == owner.Cart.Body && !AcceptDeckContact(collision.collider, guide: true))
                    continue;
                supports.Add(collision.collider);
                return;
            }

            supports.Remove(collision.collider);
        }

        private bool AcceptDeckContact(Collider collider, bool guide = false)
        {
            if (collider is not BoxCollider deck) return false;
            Vector3 position = deck.transform.InverseTransformPoint(body.worldCenterOfMass) - deck.center;
            Vector3 half = deck.size * .5f;
            if (position.y < half.y || Mathf.Abs(position.x) > half.x || Mathf.Abs(position.z) > half.z)
                return false;

            if (guide && !body.isKinematic && (Mathf.Abs(position.x) > half.x * .7f ||
                Mathf.Abs(position.z) > half.z * .7f))
            {

                Vector3 inward = deck.transform.TransformVector(new Vector3(-position.x, 0, -position.z));
                body.AddForce(inward * 5f, ForceMode.Acceleration);
            }
            return true;
        }

        public bool IsSupportedBy(Rigidbody cart, HashSet<FallingCrate> heldCrates)
        {
            foreach (Collider support in supports)
            {
                if (!support || !support.enabled || !support.gameObject.activeInHierarchy)
                    continue;

                Rigidbody otherBody = support.attachedRigidbody;

                if (otherBody == cart && AcceptDeckContact(support))
                    return true;

                if (otherBody && otherBody.TryGetComponent(out FallingCrate otherCrate)
                    && heldCrates.Contains(otherCrate))
                    return true;
            }

            return false;
        }
    }
}
