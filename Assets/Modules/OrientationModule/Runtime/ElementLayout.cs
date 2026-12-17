using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Orientation
{
    /// <summary>
    /// How one object of a window is laid out on one shape of the screen: its rect, and what its layout group, layout
    /// element, canvas scaler and text add to it, when it has them.
    /// </summary>
    [Serializable]
    internal struct ElementLayout
    {
        public bool HasRect;
        public Vector2 AnchorMin;
        public Vector2 AnchorMax;
        public Vector2 AnchoredPosition;
        public Vector2 SizeDelta;
        public Vector2 Pivot;

        // Min, preferred and flexible size of the LayoutElement: width, then height.
        public Vector2 MinSize;
        public Vector2 PreferredSize;
        public Vector2 FlexibleSize;

        // LayoutGroup. Padding as left, right, top, bottom. Spacing: x only for a row or a column.
        public Vector4 Padding;
        public TextAnchor ChildAlignment;
        public Vector2 Spacing;

        // GridLayoutGroup.
        public Vector2 CellSize;
        public GridLayoutGroup.Constraint GridConstraint;
        public int GridConstraintCount;

        // CanvasScaler.
        public Vector2 ReferenceResolution;
        public float MatchWidthOrHeight;

        // TMP_Text.
        public float FontSize;
        public TextAlignmentOptions TextAlignment;

        public static ElementLayout Capture(RectTransform target)
        {
            var layout = new ElementLayout();

            // The rect of a root canvas is the screen's, and the one of an IOwnsRectLayout is its component's.
            if (!target.TryGetComponent(out IOwnsRectLayout _) &&
                !(target.TryGetComponent(out Canvas canvas) && canvas.isRootCanvas))
            {
                layout.HasRect = true;
                layout.AnchorMin = target.anchorMin;
                layout.AnchorMax = target.anchorMax;
                layout.AnchoredPosition = target.anchoredPosition;
                layout.SizeDelta = target.sizeDelta;
                layout.Pivot = target.pivot;
            }

            if (target.TryGetComponent(out LayoutElement element))
            {
                layout.MinSize = new Vector2(element.minWidth, element.minHeight);
                layout.PreferredSize = new Vector2(element.preferredWidth, element.preferredHeight);
                layout.FlexibleSize = new Vector2(element.flexibleWidth, element.flexibleHeight);
            }

            if (target.TryGetComponent(out LayoutGroup group))
            {
                RectOffset padding = group.padding;
                layout.Padding = new Vector4(padding.left, padding.right, padding.top, padding.bottom);
                layout.ChildAlignment = group.childAlignment;

                if (group is HorizontalOrVerticalLayoutGroup line)
                    layout.Spacing = new Vector2(line.spacing, 0f);
                else if (group is GridLayoutGroup grid)
                {
                    layout.Spacing = grid.spacing;
                    layout.CellSize = grid.cellSize;
                    layout.GridConstraint = grid.constraint;
                    layout.GridConstraintCount = grid.constraintCount;
                }
            }

            if (target.TryGetComponent(out CanvasScaler scaler))
            {
                layout.ReferenceResolution = scaler.referenceResolution;
                layout.MatchWidthOrHeight = scaler.matchWidthOrHeight;
            }

            if (target.TryGetComponent(out TMP_Text text))
            {
                layout.FontSize = text.fontSize;
                layout.TextAlignment = text.alignment;
            }

            return layout;
        }

        public void Apply(RectTransform target)
        {
            if (HasRect && !target.TryGetComponent(out IOwnsRectLayout _))
            {
                // The anchors before the position and the size, which are counted from them.
                target.pivot = Pivot;
                target.anchorMin = AnchorMin;
                target.anchorMax = AnchorMax;
                target.sizeDelta = SizeDelta;
                target.anchoredPosition = AnchoredPosition;
            }

            if (target.TryGetComponent(out LayoutElement element))
            {
                element.minWidth = MinSize.x;
                element.minHeight = MinSize.y;
                element.preferredWidth = PreferredSize.x;
                element.preferredHeight = PreferredSize.y;
                element.flexibleWidth = FlexibleSize.x;
                element.flexibleHeight = FlexibleSize.y;
            }

            if (target.TryGetComponent(out LayoutGroup group))
            {
                group.padding = new RectOffset((int)Padding.x, (int)Padding.y, (int)Padding.z, (int)Padding.w);
                group.childAlignment = ChildAlignment;

                if (group is HorizontalOrVerticalLayoutGroup line)
                    line.spacing = Spacing.x;
                else if (group is GridLayoutGroup grid)
                {
                    grid.spacing = Spacing;
                    grid.cellSize = CellSize;
                    grid.constraint = GridConstraint;
                    if (GridConstraint != GridLayoutGroup.Constraint.Flexible)
                        grid.constraintCount = GridConstraintCount;
                }
            }

            if (target.TryGetComponent(out CanvasScaler scaler) && ReferenceResolution != Vector2.zero)
            {
                scaler.referenceResolution = ReferenceResolution;
                scaler.matchWidthOrHeight = MatchWidthOrHeight;
            }

            if (target.TryGetComponent(out TMP_Text text) && FontSize > 0f)
            {
                text.fontSize = FontSize;
                text.alignment = TextAlignment;
            }
        }
    }
}
