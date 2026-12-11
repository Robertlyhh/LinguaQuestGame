using TMPro;
using UnityEngine;

public sealed class RoadBoundaryNotice : MonoBehaviour
{
    [SerializeField] private BoxCollider2D playerFeet;
    [SerializeField] private BoxCollider2D westRoad;
    [SerializeField] private BoxCollider2D southRoad;
    [SerializeField] private BoxCollider2D northBoundary;
    [SerializeField] private Transform eastBarricades;
    [SerializeField] private RectTransform noticePrefab;

    private const string BarricadeMessage = "前方禁止進入，請沿著夜市走喔！\nNo entry here. Please stay on the night market path.";
    private const float BarricadeNoticeDistance = 2.5f;
    private const float DisplaySeconds = 2f;
    private const float RearmDistance = 0.25f;
    private frogMove movement;
    private RectTransform notice;
    private TMP_Text messageLabel;
    private string roadMessage;
    private float hideAt;
    private bool warnedAtEdge;
    private bool nearBarricade;

    private void Awake()
    {
        movement = playerFeet.GetComponent<frogMove>();
    }

    private void LateUpdate()
    {
        bool paused = !movement.isActiveAndEnabled || movement.IsMovementPaused || Time.timeScale == 0f;
        if (notice != null && notice.gameObject.activeSelf && (paused || Time.unscaledTime >= hideAt))
            notice.gameObject.SetActive(false);

        if (paused)
            return;

        float radius = BarricadeNoticeDistance + (nearBarricade ? RearmDistance : 0f);
        bool nearby = IsNearBarricade(radius);
        bool enteredBarricadeArea = nearby && !nearBarricade;
        nearBarricade = nearby;

        if (warnedAtEdge)
        {
            // Both roads meet at one corner. Require a step back onto the pavement.
            warnedAtEdge = playerFeet.Distance(westRoad).distance < RearmDistance ||
                           playerFeet.Distance(southRoad).distance < RearmDistance;
        }

        Vector2 intent = movement.MovementIntent;
        bool intoRoad = (intent.x < 0f && playerFeet.IsTouching(westRoad)) ||
                        (intent.y < 0f && playerFeet.IsTouching(southRoad));
        if (intoRoad && !warnedAtEdge)
        {
            ShowNotice(false);
            warnedAtEdge = true;
        }
        else if (enteredBarricadeArea)
            ShowNotice(true);
    }

    private bool IsNearBarricade(float radius)
    {
        Vector2 feet = playerFeet.bounds.center;
        if (northBoundary != null && (northBoundary.ClosestPoint(feet) - feet).sqrMagnitude <= radius * radius)
            return true;

        if (eastBarricades == null)
            return false;

        for (int i = 0; i < eastBarricades.childCount; i++)
        {
            Vector2 offset = (Vector2)eastBarricades.GetChild(i).position - feet;
            if (offset.sqrMagnitude <= radius * radius)
                return true;
        }
        return false;
    }

    private void ShowNotice(bool forBarricade)
    {
        if (notice == null)
        {
            notice = Instantiate(noticePrefab, transform, false);
            messageLabel = notice.GetComponentInChildren<TMP_Text>(true);
            roadMessage = messageLabel.text;
        }

        messageLabel.text = forBarricade ? BarricadeMessage : roadMessage;
        notice.gameObject.SetActive(true);
        hideAt = Time.unscaledTime + DisplaySeconds;
    }
}
