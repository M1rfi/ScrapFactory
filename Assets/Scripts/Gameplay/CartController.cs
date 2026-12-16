using UnityEngine;

namespace ScrapFactory
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CartController : MonoBehaviour
    {
        [SerializeField] private Transform frontTrack;
        [SerializeField] private Transform backTrack;
        [Tooltip("Maximum distance from the centre of a track, in metres.")]
        [SerializeField, Min(0.05f)] private float travel = 0.30f;
        [SerializeField, Min(0.05f)] private float moveSpeed = 0.55f;
        [SerializeField, Min(0.05f)] private float acceleration = 1.55f;
        [SerializeField, Min(0.05f)] private float switchTime = 0.22f;

        private Rigidbody body;
        private Vector3 localPosition;
        private float requestedX;
        private float horizontalSpeed;
        private float trackSpeed;

        public float Travel => travel;
        public float TargetX => requestedX;
        public Vector3 LocalPosition => localPosition;
        public Rigidbody Body => body;
        internal event System.Action<Vector3, bool> MoveCargo;
        public bool BackTrackSelected { get; private set; }

        private void Awake() => body = GetComponent<Rigidbody>();

        public Vector3 TrackCentre(bool back) =>
            (back ? backTrack : frontTrack).localPosition;

        public void SteerTo(float x) => requestedX = Mathf.Clamp(x, -travel, travel);
        public void SelectTrack(bool back)
        {
            if (BackTrackSelected == back) return;
            BackTrackSelected = back;
            FactoryAudio.Play("14B", .36f);
        }

        public void ResetCart()
        {
            BackTrackSelected = false;
            requestedX = 0f;
            horizontalSpeed = 0f;
            trackSpeed = 0f;
            localPosition = TrackCentre(false);
            body.position = transform.parent.TransformPoint(localPosition);
            body.rotation = transform.parent.rotation;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float distance = requestedX - localPosition.x;
            float stoppingSpeed = Mathf.Sqrt(2f * acceleration * Mathf.Abs(distance));
            float desiredSpeed = Mathf.Sign(distance) * Mathf.Min(moveSpeed, stoppingSpeed);
            horizontalSpeed = Mathf.MoveTowards(horizontalSpeed, desiredSpeed, acceleration * dt);

            float step = horizontalSpeed * dt;
            if (Mathf.Abs(step) >= Mathf.Abs(distance) && Mathf.Sign(step) == Mathf.Sign(distance))
            {
                step = distance;
                horizontalSpeed = 0f;
            }

            float previousX = localPosition.x;
            localPosition.x = Mathf.Clamp(previousX + step, -travel, travel);
            float previousZ = localPosition.z;
            float destinationZ = TrackCentre(BackTrackSelected).z;
            localPosition.z = Mathf.SmoothDamp(previousZ, destinationZ,
                ref trackSpeed, switchTime, Mathf.Infinity, dt);
            if (Mathf.Abs(localPosition.z - destinationZ) < .0001f)
            {
                localPosition.z = destinationZ;
                trackSpeed = 0f;
            }

            Vector3 delta = localPosition - new Vector3(previousX, localPosition.y, previousZ);
            bool changingTrack = localPosition.z != destinationZ;
            if (delta != Vector3.zero || changingTrack)
            {
                Vector3 worldDelta = transform.parent.TransformVector(delta);
                MoveCargo?.Invoke(worldDelta, changingTrack);

                body.position += worldDelta;
            }
            body.Move(transform.parent.TransformPoint(localPosition), transform.parent.rotation);
        }
    }
}
