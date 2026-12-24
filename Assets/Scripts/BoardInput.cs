using UnityEngine;
using UnityEngine.EventSystems;

namespace StarCoreCannon
{
    public sealed class BoardInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public StarCoreGame owner;
        public RectTransform boardRect;

        private bool pointerActive;
        private bool dragConsumed;
        private int startRow;
        private int startCol;

        public void OnPointerDown(PointerEventData eventData)
        {
            pointerActive = TryGetCell(eventData.position, out startRow, out startCol);
            dragConsumed = false;
            if (pointerActive && owner != null)
            {
                owner.OnBoardPointerDown(Match3Board.Index(startRow, startCol));
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!pointerActive || dragConsumed || owner == null)
            {
                return;
            }
            if (!TryGetCell(eventData.position, out int row, out int col))
            {
                return;
            }
            int dr = row - startRow;
            int dc = col - startCol;
            if (Mathf.Abs(dr) + Mathf.Abs(dc) != 1)
            {
                return;
            }
            dragConsumed = true;
            pointerActive = false;
            owner.OnBoardSwipe(Match3Board.Index(startRow, startCol), Match3Board.Index(row, col));
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (pointerActive && owner != null)
            {
                owner.OnBoardTap(Match3Board.Index(startRow, startCol));
            }
            pointerActive = false;
            dragConsumed = false;
        }

        private bool TryGetCell(Vector2 screenPosition, out int row, out int col)
        {
            row = -1;
            col = -1;
            if (boardRect == null)
            {
                return false;
            }
            Vector2 local;
            Camera eventCamera = null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, screenPosition, eventCamera, out local))
            {
                return false;
            }
            float nx = local.x / boardRect.rect.width;
            float ny = -local.y / boardRect.rect.height;
            if (nx < 0f || nx >= 1f || ny < 0f || ny >= 1f)
            {
                return false;
            }
            col = Mathf.Clamp((int)(nx * Match3Board.Size), 0, Match3Board.Size - 1);
            row = Mathf.Clamp((int)(ny * Match3Board.Size), 0, Match3Board.Size - 1);
            return true;
        }
    }
}
