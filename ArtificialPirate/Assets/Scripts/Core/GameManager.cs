namespace Game.Core
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using UnityEngine;
    using Game.Systems;
    using Game.Gameplay;
    using Game.Gameplay.Sky;
    using Game.Gameplay.World;
    using Game.UI;

    /// <summary>
    /// Central application state machine and lifecycle coordinator.
    /// Lives in the Persistent scene; survives all scene loads via
    /// <see cref="Object.DontDestroyOnLoad"/>.
    /// All public methods must be called from the Unity main thread.
    /// </summary>
    public sealed class GameManager : MonoBehaviour, IGameManager
    {
        // ------------------------------------------------------------------ singleton

        /// <summary>
        /// Read-only singleton reference. Assigned in <see cref="Awake"/>; cleared in
        /// <see cref="OnDestroy"/>. Never write from outside this class.
        /// </summary>
        public static GameManager Instance { get; private set; }

        // ------------------------------------------------------------------ IGameManager state

        /// <inheritdoc/>
        public GameState CurrentState { get; private set; } = GameState.Boot;

        /// <inheritdoc/>
        public GameState PreviousState { get; private set; } = GameState.Boot;

        /// <inheritdoc/>
        public event Action<GameState, GameState> StateChanged;

        // ------------------------------------------------------------------ system references (set by Bootstrap)

        /// <summary>The scene-loading service. Assigned by <see cref="Initialize"/>.</summary>
        public ISceneLoader SceneLoader { get; private set; }

        /// <summary>The persistence service. Assigned by <see cref="Initialize"/>.</summary>
        public ISaveSystem SaveSystem { get; private set; }

        /// <summary>The input abstraction layer. Assigned by <see cref="Initialize"/>.</summary>
        public IInputManager InputManager { get; private set; }

        /// <summary>The audio router. Assigned by <see cref="Initialize"/>.</summary>
        public IAudioManager AudioManager { get; private set; }

        /// <summary>The persistent UI root. Assigned by <see cref="Initialize"/>.</summary>
        public IUISystem UISystem { get; private set; }

        /// <summary>The player's settings, read at <see cref="Initialize"/>.</summary>
        public GameSettings Settings { get; private set; }

        /// <summary>The player's ship, the one saved and followed; set by <see cref="RegisterShip"/>.</summary>
        public ShipController PlayerShip => _activeShip;

        // ------------------------------------------------------------------ active scene refs

        private ShipController _activeShip;
        private readonly Collider[] _mapHulls = new Collider[32];
        private WorldStreamer _activeWorld;
        private TimeOfDay _activeDay;

        // ------------------------------------------------------------------ initializer

        /// <summary>
        /// Wires all system dependencies. Must be called by GameBootstrap before any other
        /// method on this class. Throws <see cref="ArgumentNullException"/> for null arguments.
        /// </summary>
        public void Initialize(
            ISceneLoader sceneLoader,
            ISaveSystem saveSystem,
            IInputManager inputManager,
            IAudioManager audioManager,
            IUISystem uiSystem)
        {
            SceneLoader  = sceneLoader  ?? throw new ArgumentNullException(nameof(sceneLoader));
            SaveSystem   = saveSystem   ?? throw new ArgumentNullException(nameof(saveSystem));
            InputManager = inputManager ?? throw new ArgumentNullException(nameof(inputManager));
            AudioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
            UISystem     = uiSystem     ?? throw new ArgumentNullException(nameof(uiSystem));

            Settings = new GameSettings();
            UISystem.BindSettings(Settings);

            UISystem.OnResumeRequested       += ResumeGame;
            UISystem.OnReturnToMenuRequested += HandleReturnToMenuRequested;
            UISystem.OnMapCloseRequested     += CloseMap;

            // Expose current state to the debug overlay via the Log utility.
            Log.GetGameState = () => CurrentState.ToString();

            Log.Info(LogCat.Boot, "GameManager initialized.");
        }

        // ------------------------------------------------------------------ scene registration

        /// <summary>
        /// Called by <see cref="GameSceneWiring"/> when the Game scene loads.
        /// Stores the active ship reference and restores its saved position and damage if a save exists.
        /// </summary>
        public void RegisterShip(ShipController ship)
        {
            if (_activeShip != null && _activeShip.Damage != null)
                _activeShip.Damage.Sunk -= OnShipSunk;
            _activeShip = ship;
            if (ship == null)
                return;
            if (ship.Damage != null)
                ship.Damage.Sunk += OnShipSunk;

            if (SaveSystem != null && SaveSystem.HasSave)
            {
                GameSaveData data = SaveSystem.Load<GameSaveData>(GameSaveData.CurrentVersion);
                ship.Teleport(
                    new UnityEngine.Vector3(data.ship.x, data.ship.y, data.ship.z),
                    data.ship.yawDeg);
                if (ship.Damage != null)
                    ship.Damage.Restore(data.damage);
                Log.Info(LogCat.Boot,
                    "RegisterShip: restored position ({0:F1}, {1:F1}, {2:F1}) yaw {3:F1}.",
                    data.ship.x, data.ship.y, data.ship.z, data.ship.yawDeg);
            }
        }

        /// <summary>
        /// Called by <see cref="GameSceneWiring"/> when the Game scene loads, before the ship is
        /// wired to the world's ground. Begins the saved world with the cells explored in it, or
        /// a world of a new random seed when there is no save (a new game).
        /// </summary>
        public void RegisterWorld(WorldStreamer world)
        {
            _activeWorld = world;
            if (world == null)
                return;

            WorldSaveData saved = default;
            if (SaveSystem != null && SaveSystem.HasSave)
            {
                saved = SaveSystem.Load<GameSaveData>(GameSaveData.CurrentVersion).world;
            }

            if (saved.seed == 0)
            {
                int seed = UnityEngine.Random.Range(1, int.MaxValue);
                world.Begin(seed);
                Log.Info(LogCat.Gameplay, "RegisterWorld: a new world, seed {0}.", seed);
                return;
            }

            world.Begin(saved.seed);
            if (saved.explored != null)
            {
                foreach (CellSaveData cell in saved.explored)
                {
                    world.Explored.Add(new CellCoord(cell.x, cell.z));
                }
            }
            Log.Info(LogCat.Gameplay, "RegisterWorld: restored seed {0} with {1} cells explored.",
                saved.seed, world.Explored.Count);
        }

        /// <summary>
        /// Called by <see cref="GameSceneWiring"/> when the Game scene loads: the day whose time is saved,
        /// set to the saved time if a save exists. A new game, or a save from before the time was kept,
        /// starts in the morning.
        /// </summary>
        public void RegisterDay(TimeOfDay day)
        {
            _activeDay = day;
            if (day != null && SaveSystem != null && SaveSystem.HasSave)
            {
                day.SetClock(SaveSystem.Load<GameSaveData>(GameSaveData.CurrentVersion).timeOfDay);
            }
        }

        // ------------------------------------------------------------------ IGameManager public API

        /// <inheritdoc/>
        public void OnBootComplete()
        {
            // Fire-and-forget; async continues synchronously when the fake / real
            // SceneLoader returns a completed Task.
            _ = RunBootAsync(destroyCancellationToken);
        }

        /// <inheritdoc/>
        public async Task StartNewGameAsync(CancellationToken ct = default)
        {
            if (CurrentState != GameState.Menu)
            {
                Log.Warn(LogCat.Boot, "StartNewGameAsync called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            TransitionTo(GameState.Loading);
            SaveSystem.DeleteSave();

            try
            {
                await SceneLoader.LoadGameAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(LogCat.Boot, "StartNewGameAsync: scene load failed - {0}. Falling back to Menu.", ex.Message);
                await FallBackToMenuAsync(ct);
                return;
            }

            if (!ct.IsCancellationRequested)
                TransitionTo(GameState.Playing);
        }

        /// <inheritdoc/>
        public async Task ContinueAsync(CancellationToken ct = default)
        {
            if (!SaveSystem.HasSave)
            {
                Log.Warn(LogCat.Boot, "ContinueAsync: no save exists. Ignoring.");
                return;
            }

            if (CurrentState != GameState.Menu)
            {
                Log.Warn(LogCat.Boot, "ContinueAsync called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            TransitionTo(GameState.Loading);

            try
            {
                await SceneLoader.LoadGameAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(LogCat.Boot, "ContinueAsync: scene load failed - {0}. Falling back to Menu.", ex.Message);
                await FallBackToMenuAsync(ct);
                return;
            }

            if (!ct.IsCancellationRequested)
                TransitionTo(GameState.Playing);
        }

        /// <inheritdoc/>
        public async Task ReturnToMenuAsync(CancellationToken ct = default)
        {
            if (CurrentState != GameState.Playing && CurrentState != GameState.Paused && CurrentState != GameState.GameOver)
            {
                Log.Warn(LogCat.Boot, "ReturnToMenuAsync called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            if (CurrentState != GameState.GameOver)
                PersistCurrentState();
            RegisterShip(null);                         // Game scene is about to unload
            _activeWorld = null;
            _activeDay = null;
            UISystem?.HideScreen(ScreenId.Map);
            UISystem?.HideScreen(ScreenId.Pause);       // clear any lingering pause overlay
            UISystem?.HideScreen(ScreenId.GameOver);
            InputManager?.SetEnabled(true);             // restore input for Menu scene
            TransitionTo(GameState.Loading);

            try
            {
                await SceneLoader.LoadMenuAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(LogCat.Boot, "ReturnToMenuAsync: scene load failed - {0}. Remaining in Loading.", ex.Message);
                return;
            }

            if (!ct.IsCancellationRequested)
                TransitionTo(GameState.Menu);
        }

        /// <inheritdoc/>
        public void PauseGame()
        {
            if (CurrentState != GameState.Playing)
            {
                Log.Warn(LogCat.Boot, "PauseGame called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            InputManager?.SetEnabled(false);
            UISystem?.ShowScreen(ScreenId.Pause);
            TransitionTo(GameState.Paused);
        }

        /// <inheritdoc/>
        public void ResumeGame()
        {
            if (CurrentState != GameState.Paused)
            {
                Log.Warn(LogCat.Boot, "ResumeGame called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            UISystem?.HideScreen(ScreenId.Pause);
            InputManager?.SetEnabled(true);
            TransitionTo(GameState.Playing);
        }

        /// <summary>
        /// Opens the full map of <paramref name="map"/>'s explored cells with
        /// <paramref name="ship"/> on it, and pauses the game as the pause screen does.
        /// </summary>
        public void OpenMap(WorldMap map, Transform ship)
        {
            if (CurrentState != GameState.Playing)
            {
                Log.Warn(LogCat.Boot, "OpenMap called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }
            if (map == null || ship == null || map.World == null)
            {
                Log.Warn(LogCat.Gameplay, "OpenMap: no world or no ship - the map is not shown.");
                return;
            }

            Vector3 at = ship.position;
            Texture2D picture = map.ComposeExplored(map.World.CellAt(at.x, at.z), out Rect area);
            float cell = map.World.Settings.CellSize;
            InputManager?.SetEnabled(false);
            UISystem?.ShowMap(picture, ShipsOn(map, area, ship), map.ViewCells * cell / area.width, map.ClosestCells * cell / area.width);
            TransitionTo(GameState.Paused);
        }

        /// <summary>The ships over the map's <paramref name="area"/>, the player's first, each placed, turned and tinted, then its explored villages and their forts.</summary>
        private MapMarker[] ShipsOn(WorldMap map, Rect area, Transform player)
        {
            SO_MapStyle style = map.Style;
            var ships = new System.Collections.Generic.List<MapMarker> { Marker(style, area, player, true, true) };
            if (player.TryGetComponent(out HullContact contact) && player.TryGetComponent(out Broadside guns))
            {
                var centre = new Vector3(area.center.x, 0f, area.center.y);
                int count = Physics.OverlapSphereNonAlloc(centre, area.width * 0.75f, _mapHulls, contact.Ships, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    Broadside other = _mapHulls[i].GetComponentInParent<Broadside>();
                    Vector3 p = other != null ? other.transform.position : Vector3.zero;
                    if (other != null && other != guns && other.Afloat && area.Contains(new Vector2(p.x, p.z)))
                    {
                        ships.Add(Marker(style, area, other.transform, false, other.Side == guns.Side));
                    }
                }
            }
            AddVillages(ships, map, style, area);
            return ships.ToArray();
        }

        /// <summary>
        /// Adds a marker for each settled island of an explored cell whose centre is on the map's <paramref name="area"/>,
        /// and one for the fort of each whose fort point is on it.
        /// </summary>
        private static void AddVillages(System.Collections.Generic.List<MapMarker> markers, WorldMap map, SO_MapStyle style, Rect area)
        {
            foreach (CellCoord cell in map.Explored.Cells)
            {
                if (map.World.TryGetIsland(cell, out IslandSite site) && site.Settlement.Settled && area.Contains(site.Centre))
                {
                    markers.Add(new MapMarker
                    {
                        Uv = new Vector2((site.Centre.x - area.x) / area.width, (site.Centre.y - area.y) / area.height),
                        Icon = style.VillageIcon,
                        Tint = style.VillageTint,
                        Pixels = style.VillageFullMapPixels,
                    });
                    IslandSettlement settlement = site.Settlement;
                    if (settlement.HasFort && area.Contains(settlement.FortPoint))
                    {
                        markers.Add(new MapMarker
                        {
                            Uv = new Vector2((settlement.FortPoint.x - area.x) / area.width, (settlement.FortPoint.y - area.y) / area.height),
                            Icon = style.FortIcon,
                            Tint = style.FortTint,
                            Pixels = style.FortFullMapPixels,
                        });
                    }
                }
            }
        }

        private static MapMarker Marker(SO_MapStyle style, Rect area, Transform ship, bool players, bool sameSide)
        {
            Vector3 at = ship.position;
            SO_ShipType type = ship.TryGetComponent(out HullContact contact) ? contact.Type : null;
            return new MapMarker
            {
                Uv = new Vector2((at.x - area.x) / area.width, (at.z - area.y) / area.height),
                YawDeg = ship.eulerAngles.y,
                Icon = type != null ? type.MapIcon : null,
                Tint = style.Tint(players, sameSide),
                Pixels = style.FullMapIconPixels(type != null ? 2f * type.HalfLength : 0f),
            };
        }

        private void CloseMap()
        {
            if (CurrentState != GameState.Paused)
            {
                Log.Warn(LogCat.Boot, "CloseMap called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            UISystem?.HideScreen(ScreenId.Map);
            InputManager?.SetEnabled(true);
            TransitionTo(GameState.Playing);
        }

        /// <summary>
        /// The player's ship has gone under: the save is deleted, so the menu offers no Continue,
        /// and the game over screen leads back to the menu.
        /// </summary>
        private void OnShipSunk()
        {
            if (CurrentState != GameState.Playing && CurrentState != GameState.Paused)
            {
                Log.Warn(LogCat.Boot, "OnShipSunk called from invalid state '{0}'. Ignoring.", CurrentState);
                return;
            }

            SaveSystem?.DeleteSave();
            UISystem?.HideScreen(ScreenId.Map);
            UISystem?.HideScreen(ScreenId.Pause);
            InputManager?.SetEnabled(false);
            UISystem?.ShowScreen(ScreenId.GameOver);
            TransitionTo(GameState.GameOver);
        }

        /// <inheritdoc/>
        public void QuitGame()
        {
            PersistCurrentState();
            Log.Info(LogCat.Boot, "Application quit requested.");
            Application.Quit();
        }

        // ------------------------------------------------------------------ Unity messages

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            // DontDestroyOnLoad is only meaningful (and valid) during actual play
            // sessions. In EditMode unit tests Application.isPlaying is false,
            // and calling it outside play mode can trigger an internal Unity error
            // that fires OnDestroy, immediately clearing Instance again.
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            if (UISystem != null)
            {
                UISystem.OnResumeRequested       -= ResumeGame;
                UISystem.OnReturnToMenuRequested -= HandleReturnToMenuRequested;
                UISystem.OnMapCloseRequested     -= CloseMap;
            }

            Log.GetGameState = null;
        }

        // No allocation in Update: ConsumePausePressed returns a bool (struct).
        private void Update()
        {
            if (CurrentState == GameState.Playing
                && InputManager != null
                && InputManager.ConsumePausePressed())
            {
                PauseGame();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && CurrentState == GameState.Playing)
            {
                Log.Info(LogCat.Boot, "OS pause received while playing; auto-saving and pausing.");
                PersistCurrentState();
                PauseGame();
            }
        }

        private void OnApplicationQuit()
        {
            if (CurrentState == GameState.Playing || CurrentState == GameState.Paused)
                PersistCurrentState();
        }

        // ------------------------------------------------------------------ private helpers

        private async Task RunBootAsync(CancellationToken ct)
        {
            TransitionTo(GameState.Loading);

            try
            {
                await SceneLoader.LoadMenuAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(LogCat.Boot, "Boot: failed to load Menu scene - {0}.", ex.Message);
                return;
            }

            if (!ct.IsCancellationRequested)
                TransitionTo(GameState.Menu);
        }

        private async Task FallBackToMenuAsync(CancellationToken ct)
        {
            try
            {
                await SceneLoader.LoadMenuAsync(ct);
                if (!ct.IsCancellationRequested)
                    TransitionTo(GameState.Menu);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(LogCat.Boot, "Fallback to Menu also failed: {0}.", ex.Message);
            }
        }

        /// <summary>
        /// Captures the current ship state and writes it to the save file.
        /// Silently skips if <see cref="SaveSystem"/> is not yet assigned, or when no game is on
        /// (no ship registered: quitting from the menu writes nothing).
        /// </summary>
        private void PersistCurrentState()
        {
            if (SaveSystem == null || _activeShip == null)
                return;

            try
            {
                GameSaveData data = SaveSystem.Load<GameSaveData>(GameSaveData.CurrentVersion);

                if (_activeShip != null)
                {
                    ShipState state = _activeShip.GetState();
                    data.ship = new ShipSaveData
                    {
                        x      = state.Position.x,
                        y      = state.Position.y,
                        z      = state.Position.z,
                        yawDeg = state.YawDeg,
                    };
                    if (_activeShip.Damage != null)
                        data.damage = _activeShip.Damage.ToSaveData();
                }

                if (_activeWorld != null && _activeWorld.World != null)
                {
                    var explored = new CellSaveData[_activeWorld.Explored.Count];
                    int i = 0;
                    foreach (CellCoord cell in _activeWorld.Explored.Cells)
                    {
                        explored[i++] = new CellSaveData { x = cell.X, z = cell.Z };
                    }
                    data.world = new WorldSaveData { seed = _activeWorld.World.Seed, explored = explored };
                }

                if (_activeDay != null)
                {
                    data.timeOfDay = _activeDay.Clock; // not the time a setting holds
                }

                SaveSystem.Save(data, GameSaveData.CurrentVersion);
            }
            catch (Exception ex)
            {
                // Per spec: log the error but never block quit or flow on save failure.
                Log.Error(LogCat.Boot, "PersistCurrentState failed: {0}.", ex.Message);
            }
        }

        private void TransitionTo(GameState next)
        {
            if (!IsValidTransition(CurrentState, next))
            {
                Log.Warn(LogCat.Boot, "Rejected invalid state transition: {0} -> {1}.", CurrentState, next);
                return;
            }

            GameState previous = CurrentState;
            PreviousState = previous;
            CurrentState  = next;

            Log.Info(LogCat.Boot, "GameState: {0} -> {1}", previous, next);
            StateChanged?.Invoke(previous, next);
        }

        // Encodes the allowed transition table from docs/systems/game-manager.md.
        private static bool IsValidTransition(GameState from, GameState to)
        {
            return (from, to) switch
            {
                (GameState.Boot,    GameState.Loading) => true,
                (GameState.Loading, GameState.Menu)    => true,
                (GameState.Menu,    GameState.Loading) => true,
                (GameState.Loading, GameState.Playing) => true,
                (GameState.Playing, GameState.Paused)  => true,
                (GameState.Paused,  GameState.Playing) => true,
                (GameState.Paused,  GameState.Loading) => true,
                (GameState.Playing, GameState.Loading) => true,
                (GameState.Playing, GameState.GameOver) => true,
                (GameState.Paused,  GameState.GameOver) => true,
                (GameState.GameOver, GameState.Loading) => true,
                _                                      => false,
            };
        }

        private void HandleReturnToMenuRequested()
        {
            _ = ReturnToMenuAsync(destroyCancellationToken);
        }
    }
}
