using UnityEngine;

namespace Hokkien.UI
{
    public class ScrollTutorialTrigger : MonoBehaviour
    {
        public void OnScrollValueChanged(Vector2 _)
        {
            // The list also raises this while it fills itself on open, so require a real scroll or drag.
            if (Input.mouseScrollDelta == Vector2.zero && !Input.GetMouseButton(0))
                return;

            TutorialStepSequence.Instance?.CompleteStep("Scroll");
        }
    }
}
