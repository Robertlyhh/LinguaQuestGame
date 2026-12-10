using UnityEngine;

namespace Hokkien.UI
{
    public class ScrollTutorialTrigger : MonoBehaviour
    {
        public void OnScrollValueChanged(Vector2 _)
        {
            TutorialStepSequence.Instance?.CompleteStep("Scroll");
        }
    }
}
