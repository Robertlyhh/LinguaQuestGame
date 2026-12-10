using UnityEngine;

public sealed class NightMarketTrafficLane : MonoBehaviour
{
    // All distances are in map units. Local up is the approach, local right the exit.
    [SerializeField, Min(0.1f)] private float approachLength;
    [SerializeField, Min(0f)] private float rightTurnRadius;
    [SerializeField, Min(0f)] private float exitLength;
    [SerializeField, Min(0f)] private float speed = 6f;
    [SerializeField, Min(0f)] private float initialDistance;
    [SerializeField] private NightMarketTrafficVehicle[] vehiclePrefabs;

    private NightMarketTrafficVehicle[] vehicles;
    private float arcLength;
    private float routeLength;
    private float distance;

    private void Awake()
    {
        arcLength = rightTurnRadius * Mathf.PI * 0.5f;
        routeLength = approachLength + arcLength + exitLength;
        distance = initialDistance;
        vehicles = new NightMarketTrafficVehicle[vehiclePrefabs.Length];
        for (int i = 0; i < vehicles.Length; i++)
            vehicles[i] = Instantiate(vehiclePrefabs[i], transform, false);

        PlaceVehicles();
    }

    private void Update()
    {
        distance = Mathf.Repeat(distance + speed * Time.deltaTime, routeLength);
        PlaceVehicles();
    }

    private void PlaceVehicles()
    {
        for (int i = 0; i < vehicles.Length; i++)
        {
            float progress = Mathf.Repeat(distance + routeLength * i / vehicles.Length, routeLength);
            Vector2 position;
            float heading;
            float pastApproach = progress - approachLength;
            if (pastApproach <= 0f)
            {
                position = new Vector2(0f, progress);
                heading = 0f;
            }
            else if (pastApproach < arcLength)
            {
                float angle = pastApproach / rightTurnRadius;
                position = new Vector2(rightTurnRadius * (1f - Mathf.Cos(angle)),
                    approachLength + rightTurnRadius * Mathf.Sin(angle));
                heading = -angle * Mathf.Rad2Deg;
            }
            else
            {
                position = new Vector2(rightTurnRadius + pastApproach - arcLength, approachLength + rightTurnRadius);
                heading = -90f;
            }

            // The east end of the painted road can be seen on ultrawide screens.
            float endClearance = Mathf.Min(progress, routeLength - progress);
            vehicles[i].Place(position, heading, Mathf.Clamp01(endClearance / 4f));
        }
    }
}
