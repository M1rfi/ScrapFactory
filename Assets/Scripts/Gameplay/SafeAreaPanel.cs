using UnityEngine;

namespace ScrapFactory
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaPanel : MonoBehaviour
    {
        private Rect lastArea;
        private Vector2Int lastSize;

        private void OnEnable() => Apply();
        private void Update()
        {
            if (lastArea != Screen.safeArea || lastSize != new Vector2Int(Screen.width, Screen.height))
                Apply();
        }

        private void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            lastArea = Screen.safeArea;
            lastSize = new Vector2Int(Screen.width, Screen.height);
            var panel = (RectTransform)transform;

            Rect content = lastArea;
            float width = Mathf.Min(content.width, content.height * .72f);
            content.x += (content.width - width) * .5f;
            content.width = width;
            panel.anchorMin = content.min / new Vector2(Screen.width, Screen.height);
            panel.anchorMax = content.max / new Vector2(Screen.width, Screen.height);
            panel.offsetMin = panel.offsetMax = Vector2.zero;
        }
    }
}
