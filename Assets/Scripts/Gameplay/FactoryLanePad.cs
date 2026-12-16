using UnityEngine;
using UnityEngine.EventSystems;

namespace ScrapFactory
{
    internal sealed class FactoryLanePad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler, IEndDragHandler
    {
        private FactoryGame game;
        private RectTransform pad, farMarker, nearMarker;
        private int? pointer;
        private float origin, startingX;

        internal void Bind(FactoryGame factory, RectTransform upperMarker, RectTransform lowerMarker)
        {
            game = factory;
            pad = (RectTransform)transform;
            farMarker = upperMarker;
            nearMarker = lowerMarker;
        }

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue || !game.IsPlaying || data.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(pad, data.position, data.pressEventCamera, out var point))
                return;
            pointer = data.pointerId;
            origin = point.x;
            startingX = game.Cart.LocalPosition.x;
            SelectLane(point, 0f);
        }

        public void OnDrag(PointerEventData data)
        {
            if (pointer != data.pointerId || !game.IsPlaying) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(pad, data.position, data.pressEventCamera, out var point)) return;
            float travel = game.Cart.Travel;
            float target = startingX + (point.x - origin) * 2 * travel / Mathf.Max(1, pad.rect.width * .72f);
            game.Cart.SteerTo(target);
            if (target < -travel || target > travel)
            {
                startingX = Mathf.Clamp(target, -travel, travel);
                origin = point.x;
            }
            SelectLane(point, pad.rect.height * .07f);
        }

        private void SelectLane(Vector2 point, float deadZone)
        {
            Rect bounds = pad.rect;
            float distance = point.y - bounds.center.y;
            if (bounds.Contains(point) && Mathf.Abs(distance) > deadZone)
                game.Cart.SelectTrack(distance > 0f);
        }

        public void OnPointerUp(PointerEventData data) { if (pointer == data.pointerId) pointer = null; }
        public void OnEndDrag(PointerEventData data) { if (pointer == data.pointerId) pointer = null; }
        private void OnDisable() => CancelDrag();

        private void CancelDrag()
        {
            if (pointer.HasValue && game && game.Cart) game.Cart.SteerTo(game.Cart.LocalPosition.x);
            pointer = null;
        }

        internal void Refresh()
        {
            if (!game.IsPlaying) CancelDrag();
            bool back = game.Cart.BackTrackSelected;
            farMarker.gameObject.SetActive(back);
            nearMarker.gameObject.SetActive(!back);
            var marker = back ? farMarker : nearMarker;
            var point = new Vector2(Mathf.Lerp(.10f, .90f,
                Mathf.InverseLerp(-game.Cart.Travel, game.Cart.Travel, game.Cart.LocalPosition.x)), .2825f);
            marker.anchorMin = marker.anchorMax = point;
            marker.anchoredPosition = Vector2.zero;
        }
    }
}
