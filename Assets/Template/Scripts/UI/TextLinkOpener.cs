using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Opens the web page of a link tapped in a TextMeshPro text: <c>&lt;link="https://..."&gt;shown text&lt;/link&gt;</c>.
/// The text needs Raycast Target on to get the tap. Only http and https links open, so a typo in the text can't
/// start some other app.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class TextLinkOpener : MonoBehaviour, IPointerClickHandler
{
    private TMP_Text _text;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        int linkIndex = TMP_TextUtilities.FindIntersectingLink(_text, eventData.position, eventData.pressEventCamera);
        if (linkIndex < 0)
            return;

        string url = _text.textInfo.linkInfo[linkIndex].GetLinkID();
        if (url.StartsWith("https://") || url.StartsWith("http://"))
            Application.OpenURL(url);
        else
            Debug.LogWarning($"[TextLinkOpener] Not a web link, not opened: \"{url}\"", this);
    }
}
