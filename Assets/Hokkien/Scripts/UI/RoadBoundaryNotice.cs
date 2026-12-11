using UnityEngine;

public sealed class RoadBoundaryNotice : MonoBehaviour
{
    [SerializeField] private BoxCollider2D playerFeet;
    [SerializeField] private BoxCollider2D westRoad;
    [SerializeField] private BoxCollider2D southRoad;
    [SerializeField] private RectTransform noticePrefab;

    private const float DisplaySeconds = 2f;
    private const float RearmDistance = 0.25f;
    private frogMove movement;
    private RectTransform notice;
    private float hideAt;
    private bool warnedAtEdge;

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

        if (warnedAtEdge)
        {
            // Both roads meet at one corner. Require a step back onto the pavement.
            warnedAtEdge = playerFeet.Distance(westRoad).distance < RearmDistance ||
                           playerFeet.Distance(southRoad).distance < RearmDistance;
        }

        if (warnedAtEdge)
            return;

        Vector2 intent = movement.MovementIntent;
        bool intoRoad = (intent.x < 0f && playerFeet.IsTouching(westRoad)) ||
                        (intent.y < 0f && playerFeet.IsTouching(southRoad));
        if (!intoRoad)
            return;

        if (notice == null)
            notice = Instantiate(noticePrefab, transform, false);

        notice.gameObject.SetActive(true);
        hideAt = Time.unscaledTime + DisplaySeconds;
        warnedAtEdge = true;
    }
}
