using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class NightMarketScenery : MonoBehaviour
{
    [Serializable]
    private struct SceneryProp
    {
        public TilemapRenderer renderer;
        [Tooltip("Height of the footprint centre above the bottom tile, in local units.")]
        public float footHeight;
    }

    [SerializeField] private BoxCollider2D playerFeet;
    [SerializeField] private SceneryProp[] props;

    private SpriteRenderer playerSprite;

    private void Awake()
    {
        playerSprite = playerFeet.GetComponent<SpriteRenderer>();
    }

    private void LateUpdate()
    {
        float playerY = playerFeet.bounds.center.y;
        foreach (SceneryProp prop in props)
        {
            TilemapRenderer surface = prop.renderer;
            float propY = surface.transform.TransformPoint(0f, prop.footHeight, 0f).y;
            bool playerBehind = playerY > propY;

            // The rear artwork sits between the ground and the player on the Z axis.
            // Draw the prop one order above the player when their feet are behind it.
            int layer = playerBehind ? playerSprite.sortingLayerID : 0;
            int order = playerBehind ? playerSprite.sortingOrder + 1 : 0;
            if (surface.sortingLayerID != layer || surface.sortingOrder != order)
            {
                surface.sortingLayerID = layer;
                surface.sortingOrder = order;
            }
        }
    }
}
