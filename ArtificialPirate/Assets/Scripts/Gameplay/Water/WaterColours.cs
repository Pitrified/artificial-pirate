namespace Game.Gameplay.Water
{
    using UnityEngine;

    /// <summary>The water's colours, which change with the time of day. See docs/systems/water.md.</summary>
    [System.Serializable]
    public struct WaterColours
    {
        [Tooltip("Over sand just under the surface.")]
        public Color shallow;

        [Tooltip("Once the water is as deep as the settings' Deep At, or more.")]
        public Color deep;

        [Tooltip("The sky the surface reflects at grazing angles.")]
        public Color sky;

        [Tooltip("At the shore, on crests and in ripples.")]
        public Color foam;
    }
}
