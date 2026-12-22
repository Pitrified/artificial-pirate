namespace Game.Systems
{
    using System;
    using UnityEngine;

    /// <summary>Which camera follows the player's ship.</summary>
    public enum CameraView
    {
        /// <summary>Behind and above the ship, following it.</summary>
        Chase,

        /// <summary>High and a little astern, looking down toward the bow.</summary>
        BirdsEye,

        /// <summary>The helmsman's eyes, looking over the bow.</summary>
        Helm,
    }

    /// <summary>The kind of ship the player sails.</summary>
    public enum PlayerShipKind
    {
        /// <summary>The sloop.</summary>
        Sloop,

        /// <summary>The brig.</summary>
        Brig,

        /// <summary>The frigate.</summary>
        Frigate,

        /// <summary>The giant three-master.</summary>
        Giant,
    }

    /// <summary>
    /// The time of day held for checking the light: after <see cref="Running"/>, the sky's palettes and
    /// the halfway points between them, in the order of the day.
    /// </summary>
    public enum HeldTime
    {
        /// <summary>Not held: the day goes on.</summary>
        Running,

        /// <summary>The morning's palette.</summary>
        Morning,

        /// <summary>Halfway from the morning to midday.</summary>
        Forenoon,

        /// <summary>The midday's palette.</summary>
        Midday,

        /// <summary>Halfway from midday to the golden hour.</summary>
        Afternoon,

        /// <summary>The golden hour's palette.</summary>
        GoldenHour,

        /// <summary>Halfway from the golden hour to the night.</summary>
        Dusk,

        /// <summary>The night's palette.</summary>
        Night,

        /// <summary>Halfway from the night to the morning.</summary>
        Dawn,
    }

    /// <summary>
    /// The player's settings, kept in <c>PlayerPrefs</c> as the volumes are: the camera, whether the
    /// helm camera rides the hull's pitch and roll, and the ship sailed and the time of day held (choices
    /// in development builds). Read when made; each change is written at once and raised as <see cref="Changed"/>.
    /// See docs/systems/game-manager.md.
    /// </summary>
    public sealed class GameSettings
    {
        /// <summary>The <c>PlayerPrefs</c> keys, for tests that clear them.</summary>
        public static readonly string[] Keys = { CameraKey, HelmRidesKey, ShipKey, TimeKey };

        private const string CameraKey = "settings.camera";
        private const string HelmRidesKey = "settings.helmRides";
        private const string ShipKey = "settings.ship";
        private const string TimeKey = "settings.time";
        private const int CameraViews = 3;
        private static readonly int ShipKinds = System.Enum.GetValues(typeof(PlayerShipKind)).Length;
        private static readonly int HeldTimes = System.Enum.GetValues(typeof(HeldTime)).Length;

        /// <summary>Reads the settings, each at its default when it was never set.</summary>
        public GameSettings()
        {
            Camera = (CameraView)Mathf.Clamp(PlayerPrefs.GetInt(CameraKey, (int)CameraView.Chase), 0, CameraViews - 1);
            HelmRides = PlayerPrefs.GetInt(HelmRidesKey, 0) != 0;
            Ship = (PlayerShipKind)Mathf.Clamp(PlayerPrefs.GetInt(ShipKey, (int)PlayerShipKind.Sloop), 0, ShipKinds - 1);
            Time = (HeldTime)Mathf.Clamp(PlayerPrefs.GetInt(TimeKey, (int)HeldTime.Running), 0, HeldTimes - 1);
        }

        /// <summary>Raised after any setting changes.</summary>
        public event Action Changed;

        /// <summary>The camera that follows the player's ship.</summary>
        public CameraView Camera { get; private set; }

        /// <summary>Whether the helm camera pitches and rolls with the hull; otherwise it keeps the horizon level.</summary>
        public bool HelmRides { get; private set; }

        /// <summary>The ship the player sails from the next game; only development builds offer a choice.</summary>
        public PlayerShipKind Ship { get; private set; }

        /// <summary>Whether this build offers the choice of ship.</summary>
        public static bool ShipChoiceOffered => Debug.isDebugBuild;

        /// <summary>The time of day held, or running; only development builds offer a choice.</summary>
        public HeldTime Time { get; private set; }

        /// <summary>Whether this build offers holding the time of day.</summary>
        public static bool TimeChoiceOffered => Debug.isDebugBuild;

        /// <summary>Sets the camera.</summary>
        public void SetCamera(CameraView view)
        {
            Camera = view;
            Write(CameraKey, (int)view);
        }

        /// <summary>The next camera, from the last back to the first.</summary>
        public void NextCamera() => SetCamera((CameraView)(((int)Camera + 1) % CameraViews));

        /// <summary>Sets whether the helm camera rides the hull.</summary>
        public void SetHelmRides(bool rides)
        {
            HelmRides = rides;
            Write(HelmRidesKey, rides ? 1 : 0);
        }

        /// <summary>Sets the ship sailed from the next game.</summary>
        public void SetShip(PlayerShipKind ship)
        {
            Ship = ship;
            Write(ShipKey, (int)ship);
        }

        /// <summary>Holds the time of day, or lets it run; at once, also in a game.</summary>
        public void SetTime(HeldTime time)
        {
            Time = time;
            Write(TimeKey, (int)time);
        }

        private void Write(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
