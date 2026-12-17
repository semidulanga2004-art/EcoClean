using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Visual feedback only. The original Unity buttons still own selection and navigation.
public sealed class EcoButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    private Button button;
    private bool over, pressed, selected;

    private void Awake() => button = GetComponent<Button>();
    public void OnPointerEnter(PointerEventData e) => over = true;
    public void OnPointerExit(PointerEventData e) => over = pressed = false;
    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;

    private void OnDisable()
    {
        over = pressed = selected = false;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        float scale = !button.IsInteractable() ? 1 : pressed ? .955f : over || selected ? 1.045f : 1;
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * scale, 1 - Mathf.Exp(-22 * Time.unscaledDeltaTime));
    }
}
