using UnityEngine;
using UnityEngine.Rendering.Universal;

public sealed class NightMarketTrafficVehicle : MonoBehaviour
{
    private SpriteRenderer body;
    private Light2D[] lamps;
    private float[] lampIntensities;
    private float opacity = 1f;

    private void Awake()
    {
        body = GetComponentInChildren<SpriteRenderer>();
        lamps = GetComponentsInChildren<Light2D>();
        lampIntensities = new float[lamps.Length];
        for (int i = 0; i < lamps.Length; i++)
            lampIntensities[i] = lamps[i].intensity;
    }

    public void Place(Vector2 position, float heading, float visibility)
    {
        transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, 0f, heading));
        if (opacity == visibility)
            return;

        opacity = visibility;
        Color tint = body.color;
        tint.a = opacity;
        body.color = tint;
        for (int i = 0; i < lamps.Length; i++)
            lamps[i].intensity = lampIntensities[i] * opacity;
    }
}
