using UnityEngine;

namespace ScrapFactory
{
    [RequireComponent(typeof(Camera))]
    public sealed class SandboxCamera : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float minimumHalfWidth = 0.46f;

        private Camera view;
        private float minimumHalfHeight;

        private void Awake()
        {
            view = GetComponent<Camera>();
            minimumHalfHeight = view.orthographicSize;
        }

        private void LateUpdate()
        {
            view.orthographicSize = Mathf.Max(minimumHalfHeight, minimumHalfWidth / view.aspect);
        }
    }
}
