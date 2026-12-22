namespace Game.UI
{
    using System;
    using UnityEngine.UIElements;
    using Game.Systems;

    /// <summary>
    /// The settings screen's buttons over <see cref="GameSettings"/>: a row for the camera, one for the
    /// helm camera's motion and, in development builds, one for the ship and one for the time of day;
    /// the chosen button of each row lit. Back raises <see cref="CloseRequested"/>. See docs/systems/ui-system.md.
    /// </summary>
    public sealed class SettingsPanel
    {
        private const string On = "settings-btn--on";

        private readonly GameSettings _settings;
        private readonly Button[] _cameras;
        private readonly Button _steady;
        private readonly Button _riding;
        private readonly Button[] _ships;
        private readonly Button[] _times;

        /// <summary>Raised when Back is tapped.</summary>
        public event Action CloseRequested;

        /// <summary>Binds the buttons under <paramref name="root"/> to <paramref name="settings"/>.</summary>
        public SettingsPanel(VisualElement root, GameSettings settings, bool offerShip, bool offerTime)
        {
            _settings = settings;
            _cameras = new[]
            {
                root.Q<Button>("btn-camera-chase"),
                root.Q<Button>("btn-camera-birdseye"),
                root.Q<Button>("btn-camera-helm"),
            };
            for (int i = 0; i < _cameras.Length; i++)
            {
                var view = (CameraView)i;
                _cameras[i].clicked += () => _settings.SetCamera(view);
            }
            _steady = root.Q<Button>("btn-helm-steady");
            _riding = root.Q<Button>("btn-helm-riding");
            _steady.clicked += () => _settings.SetHelmRides(false);
            _riding.clicked += () => _settings.SetHelmRides(true);
            _ships = new[]
            {
                root.Q<Button>("btn-ship-sloop"),
                root.Q<Button>("btn-ship-brig"),
                root.Q<Button>("btn-ship-frigate"),
                root.Q<Button>("btn-ship-giant"),
            };
            for (int i = 0; i < _ships.Length; i++)
            {
                var ship = (PlayerShipKind)i;
                _ships[i].clicked += () => _settings.SetShip(ship);
            }
            root.Q<VisualElement>("settings-ship").style.display = offerShip ? DisplayStyle.Flex : DisplayStyle.None;
            _times = new[]
            {
                root.Q<Button>("btn-time-running"),
                root.Q<Button>("btn-time-morning"),
                root.Q<Button>("btn-time-forenoon"),
                root.Q<Button>("btn-time-midday"),
                root.Q<Button>("btn-time-afternoon"),
                root.Q<Button>("btn-time-goldenhour"),
                root.Q<Button>("btn-time-dusk"),
                root.Q<Button>("btn-time-night"),
                root.Q<Button>("btn-time-dawn"),
            };
            for (int i = 0; i < _times.Length; i++)
            {
                var time = (HeldTime)i;
                _times[i].clicked += () => _settings.SetTime(time);
            }
            root.Q<VisualElement>("settings-time").style.display = offerTime ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q<Button>("btn-settings-close").clicked += () => CloseRequested?.Invoke();
            _settings.Changed += Refresh;
            Refresh();
        }

        /// <summary>Lights the chosen button of each row.</summary>
        public void Refresh()
        {
            for (int i = 0; i < _cameras.Length; i++)
            {
                _cameras[i].EnableInClassList(On, (int)_settings.Camera == i);
            }
            _steady.EnableInClassList(On, !_settings.HelmRides);
            _riding.EnableInClassList(On, _settings.HelmRides);
            for (int i = 0; i < _ships.Length; i++)
            {
                _ships[i].EnableInClassList(On, (int)_settings.Ship == i);
            }
            for (int i = 0; i < _times.Length; i++)
            {
                _times[i].EnableInClassList(On, (int)_settings.Time == i);
            }
        }
    }
}
