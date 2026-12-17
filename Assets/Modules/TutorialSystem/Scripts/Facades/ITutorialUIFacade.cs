using System;

namespace Game.TutorialSystem
{
    /// <summary>
    /// UI-side operations available to tutorial actions/tasks through <see cref="ITutorialContext.UI"/>. All
    /// members take a designer-facing target id, resolved internally via <see cref="ITutorialSceneRegistry"/>.
    /// </summary>
    public interface ITutorialUIFacade
    {
        /// <summary>Highlights the target. No-op if already highlighted.</summary>
        void Highlight(string targetId);

        /// <summary>Clears a highlight previously started with <see cref="Highlight"/>.</summary>
        void ClearHighlight(string targetId);

        /// <summary>Subscribes <paramref name="callback"/> to the target's click event (target must have a UGUI Button).</summary>
        void SubscribeClick(string targetId, Action callback);

        /// <summary>Removes a subscription previously added with <see cref="SubscribeClick"/>.</summary>
        void UnsubscribeClick(string targetId, Action callback);
    }
}
