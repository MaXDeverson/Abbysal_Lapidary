namespace Game.Orientation
{
    /// <summary>
    /// A component that places its own <c>RectTransform</c> while the game runs (a safe area fitter).
    /// <see cref="OrientationLayout"/> leaves the rect of such an object to it; what is under the object is still laid out.
    /// </summary>
    public interface IOwnsRectLayout
    {
    }
}
