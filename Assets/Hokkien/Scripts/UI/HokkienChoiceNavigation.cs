using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Let the EventSystem handle input and submit. Vertical moves follow the
// displayed choices even when other controls (such as speakers) are nearby.
public sealed class HokkienChoiceNavigation : MonoBehaviour, IMoveHandler
{
    private static HokkienChoiceNavigation focusOwner;
    private Button[] choices;
    private int index;

    public static void Show(params Button[] buttons)
    {
        focusOwner = null;
        for (int i = 0; i < buttons.Length; i++)
        {
            Button button = buttons[i];
            if (button == null)
                continue;

            if (!button.TryGetComponent(out HokkienChoiceNavigation item))
                item = button.gameObject.AddComponent<HokkienChoiceNavigation>();
            item.choices = buttons;
            item.index = i;

            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Horizontal;
            button.navigation = navigation;
            if (focusOwner == null && CanSelect(button))
                focusOwner = item;
        }

        if (focusOwner != null)
            buttons[focusOwner.index].Select();
    }

    public void OnMove(AxisEventData eventData)
    {
        if (eventData.moveDir != MoveDirection.Up && eventData.moveDir != MoveDirection.Down)
            return;

        int step = eventData.moveDir == MoveDirection.Up ? -1 : 1;
        int next = index;
        for (int i = 0; i < choices.Length; i++)
        {
            next = (next + step + choices.Length) % choices.Length;
            if (CanSelect(choices[next]))
            {
                eventData.selectedObject = choices[next].gameObject;
                return;
            }
        }
    }

    private void LateUpdate()
    {
        // A background click can clear UI focus. Recover it on the next
        // vertical key press, after the EventSystem has processed that press.
        if (focusOwner != this || EventSystem.current == null)
            return;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected != null && selected.activeInHierarchy)
            return;

        if (!(Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) ||
              Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)))
            return;

        foreach (Button button in choices)
        {
            if (CanSelect(button))
            {
                button.Select();
                return;
            }
        }
    }

    private void OnDestroy()
    {
        if (focusOwner == this)
            focusOwner = null;
    }

    private static bool CanSelect(Button button)
    {
        return button != null && button.isActiveAndEnabled && button.IsInteractable();
    }
}
