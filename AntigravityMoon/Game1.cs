using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;
using Microsoft.Xna.Framework.Audio;
using System;

namespace AntigravityMoon
{
    public partial class Game1 : Game
    {
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private Texture2D _pixelTexture;
        private Dictionary<string, Texture2D> _textures;

        private TileMap _tileMap;
        private EntityManager _entityManager;
        private Player _player;
        private Camera _camera;

        
        private Texture2D _floppyIcon;
        private bool _saveExists;
        private const string SaveFileName = "colony_save.json";
        private float _saveAnimationTimer = 0f;
        private float _inventoryFullTimer = 0f;

        private Texture2D _vignetteTexture;
        private Texture2D _shadowTexture;
        private Song _backgroundMusic;
        private Song _tunnelMusic;   // Cinematic plucky strings — loaded from Sounds/tunnel_ambience
        private SoundEffect _laserSound;

        // Lava Tunnel state
        private bool _inTunnel = false;

        // Camera Zoom
        private float _targetZoom = 2.0f;
        private const float MinZoom = 1.0f;
        private const float MaxZoom = 4.0f;
        private int _prevScrollValue = 0;

        public Game1()
        {
            _graphics = new GraphicsDeviceManager(this);
            _graphics.PreferredBackBufferWidth = 1920;
            _graphics.PreferredBackBufferHeight = 1080;
            _graphics.ApplyChanges();
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
        }

        protected override void Initialize()
        {
            _camera = new Camera(GraphicsDevice.Viewport);
            _camera.Zoom = 2.0f; // Default closer zoom
            _tileMap = new TileMap(); // Infinite map
            _entityManager = new EntityManager();
            _player = new Player(Vector2.Zero); // Start at world origin
            _player.OnInventoryFull += () => { _inventoryFullTimer = 2.0f; };

            // Subscribe to entity spawning from TileMap
            _tileMap.OnSpawnEntity += (position, entityType) =>
            {
                if (entityType == "metro_alien" || entityType == "the_destroyer" || entityType == "Alien")
                {
                    string mobType = entityType == "the_destroyer" ? "the_destroyer" : "metro_alien";
                    _aliens.Add(new Alien(position, mobType));
                }
                else
                {
                    _entityManager.AddEntity(new Entity(position, entityType, true, true, true));
                }
            };

            Window.ClientSizeChanged += (s, e) =>
            {
                 if (_camera != null)
                 {
                     _camera.UpdateViewport(GraphicsDevice.Viewport);
                 }
            };

            InitDevConsole();

            base.Initialize();
            _saveExists = File.Exists(SaveFileName);
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);

            // Create a 1x1 white texture for drawing primitives
            _pixelTexture = new Texture2D(GraphicsDevice, 1, 1);
            _pixelTexture.SetData(new[] { Color.White });

            // Load Textures
            _textures = new Dictionary<string, Texture2D>();
            _textures["Pixel"] = _pixelTexture; // Add Pixel texture for fallback
            LoadTexture("World", "astronaut");
            LoadTexture("World", "moon_ground");
            LoadTexture("World", "rock");
            LoadTexture("World", "crystal");
            LoadTexture("World", "metal");
            LoadTexture("Structures", "greenhouse");
            LoadTexture("Structures", "workbench");
            LoadTexture("Items", "corn");
            LoadTexture("Items", "potato");
            LoadTexture("Items", "bio_fuel");
            LoadTexture("World", "metro_alien");
            LoadTexture("World", "the_destroyer");
            LoadTexture("World", "cave_entrance");
            
            // Structures
            LoadTexture("Structures", "spaceship");
            LoadTexture("Structures", "spaceship_broken1");
            LoadTexture("Structures", "spaceship_broken2");
            LoadTexture("Structures", "spaceship_broken3");
            LoadTexture("Structures", "mineral");
            LoadTexture("Structures", "bionic_tech");
            LoadTexture("Structures", "reactor");
            LoadTexture("Structures", "reactor_empty");
            LoadTexture("Structures", "radar");
            LoadTexture("Structures", "wormhole");
            LoadTexture("World", "floppy");
            LoadTexture("Structures", "hab");
            LoadTexture("Structures", "machinery");
            LoadTexture("Structures", "drill");
            LoadTexture("Structures", "fence");
            LoadTexture("Structures", "fence_vertical");

            // HAB Interior Pixel Art
            LoadTexture("Hab", "hab_floor");
            LoadTexture("Hab", "hab_wall_window");
            LoadTexture("Hab", "hab_wall_plain");
            LoadTexture("Hab", "hab_bed");
            LoadTexture("Hab", "hab_locker");
            LoadTexture("Hab", "hab_terminal");
            LoadTexture("Hab", "hab_o2vent");
            LoadTexture("Hab", "hab_airlock");
            LoadTexture("Hab", "hab_rug");
            LoadTexture("Hab", "hab_plant");
            LoadTexture("Hab", "hab_debris_crate");
            LoadTexture("Hab", "hab_debris_wires");
            LoadTexture("Hab", "hab_debris_crystal");

            _textures["backpack"] = Content.Load<Texture2D>("Images/World/backpack");
            _textures["skull_crossbones"] = Content.Load<Texture2D>("Images/World/skull_crossbones");
            
            // Try loading crops.json
            string cropsPath = Path.Combine(Content.RootDirectory, "crops.json");
            if (!File.Exists(cropsPath))
            {
                cropsPath = Path.Combine("AntigravityMoon", Content.RootDirectory, "crops.json");
            }
            if (!File.Exists(cropsPath))
            {
                cropsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Content.RootDirectory, "crops.json");
            }
            if (File.Exists(cropsPath))
            {
                try
                {
                    string jsonString = File.ReadAllText(cropsPath);
                    _crops = JsonSerializer.Deserialize<List<CropData>>(jsonString);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error loading crops.json: {ex.Message}");
                }
            }
            
            // Generate Textures for Crops if they don't exist
            foreach (var crop in _crops)
            {
               try { _textures[crop.Id.ToLower()] = Content.Load<Texture2D>($"Images/Items/{crop.Id.ToLower()}"); }
               catch { /* Missing texture, fallback logic in drawing */ }
            }
            
            _backpackTexture = _textures["backpack"];
            _skullTexture = _textures["skull_crossbones"];
            _spaceshipTexture = _textures["spaceship"];
            _spaceshipPosition = new Vector2(400, -100); // Start off screen
            
            // Generate vignette programmatically instead of relying on an image
            _vignetteTexture = GenerateVignetteTexture(512);
            if (_textures.ContainsKey("floppy")) _floppyIcon = _textures["floppy"];

            // Load Global Font
            PixelTextRenderer.Font = Content.Load<SpriteFont>("DefaultFont");

            try
            {
                _backgroundMusic = Content.Load<Song>("Sounds/eerie_piano_loop");
                _laserSound = Content.Load<SoundEffect>("Sounds/pew");
                MediaPlayer.IsRepeating = true;
                ApplyMusicVolume();
                MediaPlayer.Play(_backgroundMusic);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading background music: {ex.Message}");
            }

            // Load tunnel ambience music (cinematic plucky strings).
            // TODO: Replace tunnel_ambience.wav with proper cinematic plucky strings track.
            try
            {
                _tunnelMusic = Content.Load<Song>("Sounds/tunnel_ambience");
            }
            catch
            {
                // Fallback: reuse background music if tunnel_ambience.wav is not yet added.
                _tunnelMusic = _backgroundMusic;
            }

            // Metal texture is now loaded from Content/Images/World/metal.png above
            _lightMaskTexture = CreateLightMaskTexture(512);
            _shadowTexture = CreateOvalShadowTexture(64, 32);
            GenerateAstronautStepFrames();
        }

        private Texture2D CreateOvalShadowTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(GraphicsDevice, width, height);
            Color[] data = new Color[width * height];
            float rx = width / 2f;
            float ry = height / 2f;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f - rx) / rx;
                    float ny = (y + 0.5f - ry) / ry;
                    float d = (float)Math.Sqrt(nx * nx + ny * ny);
                    float alpha = MathHelper.Clamp(1f - d, 0f, 1f);
                    alpha = alpha * alpha;
                    byte a = (byte)(alpha * 255);
                    data[y * width + x] = new Color(a, a, a, a);
                }
            }
            tex.SetData(data);
            return tex;
        }

        private void GenerateAstronautStepFrames()
        {
            if (!_textures.TryGetValue("astronaut", out Texture2D baseTex) || baseTex == null || baseTex == _pixelTexture)
                return;

            int w = baseTex.Width;
            int h = baseTex.Height;
            Color[] src = new Color[w * h];
            baseTex.GetData(src);

            int bootStartY = (int)(h * 0.78f);
            int liftPx = Math.Max(2, (int)(h * 0.042f));
            int midX = w / 2;

            Texture2D MakeStep(bool liftLeft)
            {
                Color[] dst = new Color[w * h];
                Array.Copy(src, dst, src.Length);
                int xStart = liftLeft ? 0 : midX;
                int xEnd = liftLeft ? midX : w;

                // Clear the lifted foot strip first
                for (int y = bootStartY; y < h; y++)
                    for (int x = xStart; x < xEnd; x++)
                        dst[y * w + x] = Color.Transparent;

                // Shift that boot upward by liftPx for a crisp pixel-art step
                for (int y = bootStartY; y < h; y++)
                {
                    int targetY = y - liftPx;
                    if (targetY < 0) continue;
                    for (int x = xStart; x < xEnd; x++)
                    {
                        Color c = src[y * w + x];
                        if (c.A > 0)
                            dst[targetY * w + x] = c;
                    }
                }

                Texture2D stepTex = new Texture2D(GraphicsDevice, w, h);
                stepTex.SetData(dst);
                return stepTex;
            }

            _textures["astronaut_step1"] = MakeStep(true);
            _textures["astronaut_step2"] = MakeStep(false);
        }

        private Texture2D CreateLightMaskTexture(int size)
        {
            Texture2D tex = new Texture2D(GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float center = size / 2f;
            float maxDist = size / 2f;
            
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(center, center), new Vector2(x, y));
                    // Radial gradient: transparent at center, black at edge
                    float alpha = MathHelper.Clamp(dist / maxDist, 0f, 1f);
                    // Square it for a smoother, nicer drop-off
                    alpha = alpha * alpha;
                    
                    data[y * size + x] = Color.Black * alpha;
                }
            }
            tex.SetData(data);
            return tex;
        }

        private void LoadTexture(string folder, string name)
        {
            string path = Path.Combine("Content", "Images", folder, name + ".png");
            if (!File.Exists(path))
            {
                path = Path.Combine("AntigravityMoon", "Content", "Images", folder, name + ".png");
            }
            if (!File.Exists(path))
            {
                path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Content", "Images", folder, name + ".png");
            }

            if (File.Exists(path))
            {
                using (var stream = File.OpenRead(path))
                {
                    var tex = Texture2D.FromStream(GraphicsDevice, stream);
                    
                    // Apply ColorKey (Magenta: 255, 0, 255) and premultiply alpha for SpriteBatch.AlphaBlend
                    Color[] data = new Color[tex.Width * tex.Height];
                    tex.GetData(data);
                    for (int i = 0; i < data.Length; i++)
                    {
                        Color c = data[i];
                        if (c.A == 0 || (c.R == 255 && c.G == 0 && c.B == 255))
                        {
                            data[i] = Color.Transparent;
                        }
                        else if (c.A < 255)
                        {
                            data[i] = Color.FromNonPremultiplied(c.R, c.G, c.B, c.A);
                        }
                    }
                    tex.SetData(data);
                    
                    _textures[name] = tex;
                }
            }
            else
            {
                // Fallback to pixel texture if file missing
                _textures[name] = _pixelTexture; 
            }
        }

        private void TriggerDialogue(string speaker, List<string> lines)
        {
            _dialogueSpeaker = speaker;
            _activeDialogueLines = new List<string>(lines);
            _currentDialogueIndex = 0;
        }

        private void TriggerMorningDialogue()
        {
            if (_day == 2)
            {
                TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                {
                    "Good morning, Commander! A new lunar day begins.",
                    "Base sensors have detected high-energy Crystal fluctuations\ndeep in the cave networks (lava tubes).",
                    "We need to explore those cavern tunnels to gather Metal\nand repair our ship's power grids.",
                    "Look for dark crater openings on the surface, stand over\nthem, and press 'E' to descend."
                });
            }
            else if (_day == 3)
            {
                TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                {
                    "Good morning! Did you know Selenite crop soil is\nrich in helium-3 isotopes?",
                    "Eating crops like Crispy Corn or Raw Potatoes will boost\nyour maximum oxygen supply and hunger.",
                    "Be sure to construct Fences (cost: 1 Rock) around your base.\nAliens are territorial and will attack your homestead!"
                });
            }
            else if (_day == 5)
            {
                TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                {
                    "Warning: High-altitude solar winds detected.",
                    "This radiation increases alien aggression levels.\nEnsure your homestead is protected by fences!"
                });
            }
        }

        private KeyboardState _prevKeyboardState;
        private MouseState _prevMouseState;
        private bool _showInventory = false;
        private float _respawnTimer = 0f;
        private System.Random _random = new System.Random();

        // UI State
        private bool _showWorkbenchMenu = false;
        private bool _showGreenhouseMenu = false;
        private bool _nearGreenhouseO2 = false;
        private List<CropData> _crops = new List<CropData>();
        private bool _showSpaceshipMenu = false;
        private bool _showColonyMenu = false;
        private Texture2D _lightMaskTexture;
        private Structure _interactedStructure;
        
        // Context Menu
        private bool _showInventoryContextMenu = false;
        private Vector2 _contextMenuPos;
        private string _contextMenuItem;
        private Point _contextMenuItemGridPos;

        // Build System
        public enum BuildModeState { None, Menu, Placing, Editing, Wiring }
        private BuildModeState _buildModeState = BuildModeState.None;
        private string _selectedBuildStructure;
        private Backpack _interactedBackpack = null;
        // Edit Mode Context Menu
        private bool _showEditContextMenu = false;
        private Vector2 _editContextMenuPos;
        private Structure _editTargetStructure = null;
        private Structure _hoveredEditStructure = null;

        // Game State
        public enum GameState { StartMenu, Intro, Playing }
        private GameState _currentGameState = GameState.StartMenu;
        private float _introTimer = 0f;
        private Vector2 _spaceshipPosition;
        private Texture2D _spaceshipTexture;

        // Story State
        public enum StoryState
        {
            NotStarted,
            IntroDialogue,
            WaitingForWorkbench,
            WorkbenchBuiltDialogue,
            WaitingForGreenhouse,
            GreenhouseBuiltDialogue,
            WaitingForCave,
            CaveEnteredDialogue,
            WaitingForReactor,
            ReactorBuiltDialogue,
            WaitingForRadar,
            RadarBuiltDialogue,
            WaitingForShipRepair,
            ShipRepairedDialogue,
            WaitingForHabCleanup
        }
        private StoryState _currentStoryState = StoryState.NotStarted;
        private List<string> _activeDialogueLines = new List<string>();
        private int _currentDialogueIndex = -1;
        private string _dialogueSpeaker = "L.A.I.K.A. (AI)";

        // Sleeping / Day end transition
        private int _day = 1;
        private bool _isSleeping = false;
        private float _sleepTimer = 0f;
        private bool _sleepTriggered = false;
        private float _sleepFadeAlpha = 0f;
        private string _morningNotificationText = "";
        private float _morningNotificationTimer = 0f;
        
        // Alien Logic
        private List<Alien> _aliens = new List<Alien>();
        private float _alienSpawnTimer = 0f;
        private const float AlienSpawnInterval = 15f;
        private const int MaxSurfaceAliens = 8;
        private const int MaxCaveAliens = 6;
        
        // Death Screen & Pause Menu
        private bool _showDeathScreen = false;
        private bool _showCharacterScreen = false;
        private bool _isPaused = false;
        private float _musicVolume = 0.5f;   // 0.0 .. 1.0
        private bool _musicMuted = false;
        private float _sfxVolume = 0.5f;     // 0.0 .. 1.0
        private bool _sfxMuted = false;
        private float _pauseSavedBannerTimer = 0f;

        private void ApplyMusicVolume()
        {
            MediaPlayer.IsMuted = _musicMuted;
            MediaPlayer.Volume = _musicMuted ? 0f : MathHelper.Clamp(_musicVolume, 0f, 1f);
        }

        private void PlaySfx(SoundEffect sfx, float baseGain = 0.2f)
        {
            if (sfx == null || _sfxMuted || _sfxVolume <= 0.001f) return;
            float vol = MathHelper.Clamp(baseGain * (_sfxVolume * 2f), 0f, 1f);
            sfx.Play(vol, 0f, 0f);
        }

        // Tabbed Panel
        private enum PanelTab { Character, Inventory }
        private PanelTab _activeTab = PanelTab.Character;
        private int _quickbarSelectedSlot = 0; // 0-4 for slots 1-5
        private Point? _selectedInventorySlot = null; // Currently selected slot for move/swap
        private float _unequipWarningTimer = 0f;
        private string _unequipWarningMessage = "";

        // Laser System
        private struct Laser
        {
            public Vector2 Start;
            public Vector2 End;
            public float Duration;
            public float MaxDuration;
            public Color Color;
        }
        private List<Laser> _lasers = new List<Laser>();

        // Electricity Particle System (for alien deaths)
        private struct ElectricityParticle
        {
            public Vector2 Start;
            public Vector2 End;
            public float Duration;
            public float MaxDuration;
            public Vector2 RandomOffset; // For flickering effect
        }
        private List<ElectricityParticle> _electricityParticles = new List<ElectricityParticle>();

        // Minimap
        private bool _showMinimap = true;
        private int _minimapSize = 1; // 0=Hidden, 1=Small, 2=Large
        private Texture2D _minimapFrameTexture; // Optional
        
        // Death Drop
        private bool _showLootMenu = false;
        private Texture2D _backpackTexture;
        private Texture2D _skullTexture;
        
        // Backpack Context Menu
        private bool _showBackpackContextMenu = false;
        private Vector2 _backpackContextMenuPos;
        private string _backpackContextMenuItem;
        private Point _backpackContextMenuItemGridPos;
        private int _backpackContextMenuItemCount; // Track stack count
        private const int MinimapScaleSmall = 4;
        private const int MinimapScaleLarge = 8;

        // Contribution Popup
        private bool _showContributePopup = false;
        private Dictionary<string, int> _contributeAmounts = new Dictionary<string, int>();
        private int _contributeFocusedField = -1; // Which field is being typed into (-1 = none)
        private string _contributeTypingBuffer = "";
        private List<string> _contributeMaterialKeys = new List<string>(); // Ordered keys for display

        private Vector2 GetInventoryPosition()
        {
            int cellSize = 40;
            int padding = 5;
            int width = _player.Inventory.Cols * (cellSize + padding) + padding;
            int height = _player.Inventory.Rows * (cellSize + padding) + padding;
            
            int x = (GraphicsDevice.Viewport.Width - width) / 2; // Centered
            int y = GraphicsDevice.Viewport.Height - height - 20; // 20px from bottom
            
            return new Vector2(x, y);
        }

        /// <summary>
        /// Returns the material costs for each spaceship upgrade stage.
        /// Extensible: just add new entries to the dictionaries for new materials.
        /// </summary>
        private Dictionary<string, int> GetSpaceshipUpgradeCosts(int currentRepairStage)
        {
            switch (currentRepairStage)
            {
                case 0:
                case 1: // Stage 1 -> 2
                    return new Dictionary<string, int>
                    {
                        { "Crystal", 5 },
                        { "Rock", 5 }
                    };
                case 2: // Stage 2 -> 3
                    return new Dictionary<string, int>
                    {
                        { "Metal", 3 },
                        { "Crystal", 10 },
                        { "Rock", 10 }
                    };
                case 3: // Stage 3 -> 4 (Full Restoration)
                    return new Dictionary<string, int>
                    {
                        { "Metal", 8 },
                        { "Crystal", 15 },
                        { "Rock", 20 }
                    };
                default:
                    return null;
            }
        }

        private Dictionary<string, int> GetColonyUpgradeCosts(int stage)
        {
            switch (stage)
            {
                case 0: // Stage 0 -> 1: HAB Dome
                    return new Dictionary<string, int>
                    {
                        { "Rock", 50 },
                        { "Crystal", 20 },
                        { "Metal", 15 }
                    };
                case 1: // Stage 1 -> 2: Reactor
                    return new Dictionary<string, int>
                    {
                        { "Rock", 60 },
                        { "Crystal", 30 },
                        { "Metal", 20 },
                        { "Volcanic Ore", 10 }
                    };
                case 2: // Stage 2 -> 3: Defense Node
                    return new Dictionary<string, int>
                    {
                        { "Rock", 80 },
                        { "Crystal", 40 },
                        { "Metal", 25 },
                        { "Radioactive Slag", 15 },
                        { "Ice Crystal", 10 }
                    };
                default:
                    return null;
            }
        }

        private Dictionary<string, int> GetUpgradeCostsForStructure(Structure s)
        {
            if (s == null) return null;
            if (s.Type == "Colony Depot") return GetColonyUpgradeCosts(s.RepairStage);
            if (s.Type == "HAB" || s.Type == "HAB Dome") return GetHabUpgradeCosts(s.RepairStage);
            return GetSpaceshipUpgradeCosts(s.RepairStage);
        }

        /// <summary>
        /// Commits the current typing buffer to the focused contribution field,
        /// clamping to the valid range (0 to min(inventory, still needed)).
        /// </summary>
        private void CommitContributeTyping()
        {
            if (_contributeFocusedField < 0 || _contributeFocusedField >= _contributeMaterialKeys.Count) return;
            
            string mat = _contributeMaterialKeys[_contributeFocusedField];
            if (int.TryParse(_contributeTypingBuffer, out int val))
            {
                int have = _player.Inventory.CountItem(mat);
                var costs = GetUpgradeCostsForStructure(_interactedStructure);
                int stillNeeded = (costs != null && costs.ContainsKey(mat)) ? costs[mat] - (_interactedStructure != null ? _interactedStructure.GetContributed(mat) : 0) : 0;
                int maxVal = Math.Min(have, Math.Max(stillNeeded, 0));
                _contributeAmounts[mat] = Math.Clamp(val, 0, maxVal);
            }
            else
            {
                _contributeAmounts[mat] = 0;
            }
            _contributeTypingBuffer = _contributeAmounts[mat].ToString();
        }

        protected override void Update(GameTime gameTime)
        {
            KeyboardState currentKeyboardState = Keyboard.GetState();
            MouseState currentMouseState = Mouse.GetState();
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            // Update wake-up notification timer & HAB airlock transition cooldown
            if (_morningNotificationTimer > 0f)
            {
                _morningNotificationTimer -= dt;
            }
            if (_habTransitionCooldown > 0f)
            {
                _habTransitionCooldown = Math.Max(0f, _habTransitionCooldown - dt);
            }

            if (_isSleeping)
            {
                _sleepTimer += dt;
                if (_sleepTimer < 1.0f)
                {
                    _sleepFadeAlpha = _sleepTimer;
                }
                else if (_sleepTimer < 2.0f)
                {
                    _sleepFadeAlpha = 1.0f;
                    if (!_sleepTriggered)
                    {
                        _sleepTriggered = true;
                        
                        // 1. Advance Day
                        _day++;
                        
                        // 2. Restore stats
                        _player.SleepRestore();
                        
                        // 3. Grow crops instantly
                        foreach (var entity in _entityManager.GetEntities())
                        {
                            if (entity is Structure s && s.Type == "Greenhouse" && s.IsGrowing)
                            {
                                s.Update(1000f); // Grow fully
                            }
                        }
                        
                        // 3b. Simulate powered Drills overnight
                        bool drillsWorked = SimulateDrillsOvernight();
                        
                        // 4. Autosave
                        SaveGame();
                        
                        // 5. Trigger dialogue or notification
                        TriggerMorningDialogue();
                        
                        _morningNotificationText = drillsWorked
                            ? $"DAY {_day} - MORNING\nSTATS RESTORED  |  RESPAWN SET TO BED\nCROPS MATURED  |  DRILLS MINED OVERNIGHT\nAUTO-SAVED"
                            : $"DAY {_day} - MORNING\nSTATS RESTORED  |  RESPAWN SET TO BED\nCROPS MATURED  |  AUTO-SAVED";
                        _morningNotificationTimer = 4.0f;
                    }
                }
                else if (_sleepTimer < 3.0f)
                {
                    _sleepFadeAlpha = 3.0f - _sleepTimer;
                }
                else
                {
                    _isSleeping = false;
                    _sleepTimer = 0f;
                    _sleepFadeAlpha = 0f;
                }
                
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            if (_currentDialogueIndex >= 0)
            {
                if ((currentKeyboardState.IsKeyDown(Keys.Space) && !_prevKeyboardState.IsKeyDown(Keys.Space)) ||
                    (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released))
                {
                    _currentDialogueIndex++;
                    if (_currentDialogueIndex >= _activeDialogueLines.Count)
                    {
                        _activeDialogueLines.Clear();
                        _currentDialogueIndex = -1;
                    }
                }
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            // --- Camera Zoom (scroll wheel + Z/X keys) ---
            int currentScrollValue = currentMouseState.ScrollWheelValue;
            int scrollDelta = currentScrollValue - _prevScrollValue;
            _prevScrollValue = currentScrollValue;

            if (scrollDelta > 0)
                _targetZoom = Math.Clamp(_targetZoom + 0.25f, MinZoom, MaxZoom);
            else if (scrollDelta < 0)
                _targetZoom = Math.Clamp(_targetZoom - 0.25f, MinZoom, MaxZoom);

            if (currentKeyboardState.IsKeyDown(Keys.Z) && !_prevKeyboardState.IsKeyDown(Keys.Z))
                _targetZoom = Math.Clamp(_targetZoom + 0.25f, MinZoom, MaxZoom);
            if (currentKeyboardState.IsKeyDown(Keys.X) && !_prevKeyboardState.IsKeyDown(Keys.X))
                _targetZoom = Math.Clamp(_targetZoom - 0.25f, MinZoom, MaxZoom);

            // Smooth lerp towards target zoom
            _camera.Zoom += (_targetZoom - _camera.Zoom) * Math.Min(dt * 12f, 1f);

            if (_unequipWarningTimer > 0f)
            {
                _unequipWarningTimer -= dt;
            }

            // --- ADMIN / DEV CONSOLE ('/' key) ---
            if (_showDevConsole)
            {
                UpdateDevConsole(currentKeyboardState);
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }
            if (_currentGameState == GameState.Playing && !_isPaused && !_showDeathScreen && !_showContributePopup &&
                currentKeyboardState.IsKeyDown(Keys.OemQuestion) && !_prevKeyboardState.IsKeyDown(Keys.OemQuestion))
            {
                OpenDevConsole();
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            if (currentKeyboardState.IsKeyDown(Keys.Escape) && !_prevKeyboardState.IsKeyDown(Keys.Escape) && !_showContributePopup)
            {
                if (_showCharacterScreen || _showInventory || _showWorkbenchMenu || _showGreenhouseMenu || _showSpaceshipMenu || _showColonyMenu || _showLootMenu || _showDrillMenu || _showBionicTechMenu || _showHabStorageMenu || _showHabUpgradeMenu || _showRadarMenu || _showTechTreeMenu)
                {
                    _showCharacterScreen = false;
                    _showInventory = false;
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showColonyMenu = false;
                    _showLootMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showHabStorageMenu = false;
                    _showHabUpgradeMenu = false;
                    _showRadarMenu = false;
                    _showTechTreeMenu = false;
                    _showInventoryContextMenu = false;
                    _selectedInventorySlot = null;
                }
                else if (_inHab && _habDecorateMode)
                {
                    if (_movingHabFurniture != null)
                        _movingHabFurniture = null;
                    else
                        _habDecorateMode = false;
                }
                else if (_buildModeState != BuildModeState.None)
                {
                    if (_wireSourceStructure != null)
                        _wireSourceStructure = null;
                    else
                    {
                        _buildModeState = BuildModeState.None;
                        _showEditContextMenu = false;
                        _player.CancelBuild();
                    }
                }
                else if (_currentGameState == GameState.Playing)
                {
                    _isPaused = !_isPaused;
                    if (_isPaused) _pauseSavedBannerTimer = 0f;
                }
            }

            // Fullscreen Toggle
            if (currentKeyboardState.IsKeyDown(Keys.F11) && !_prevKeyboardState.IsKeyDown(Keys.F11))
            {
                _graphics.ToggleFullScreen();
            }

            // --- PAUSE MENU UPDATE (freezes all gameplay while open) ---
            if (_isPaused && _currentGameState == GameState.Playing)
            {
                if (_pauseSavedBannerTimer > 0f)
                    _pauseSavedBannerTimer = Math.Max(0f, _pauseSavedBannerTimer - dt);

                UpdatePauseMenu(currentMouseState);

                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            // Contribution Popup keyboard input
            if (_showContributePopup && _contributeFocusedField >= 0)
            {
                // Number keys (0-9)
                Keys[] numKeys = { Keys.D0, Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9 };
                Keys[] numPadKeys = { Keys.NumPad0, Keys.NumPad1, Keys.NumPad2, Keys.NumPad3, Keys.NumPad4, Keys.NumPad5, Keys.NumPad6, Keys.NumPad7, Keys.NumPad8, Keys.NumPad9 };
                for (int k = 0; k < 10; k++)
                {
                    if ((currentKeyboardState.IsKeyDown(numKeys[k]) && !_prevKeyboardState.IsKeyDown(numKeys[k])) ||
                        (currentKeyboardState.IsKeyDown(numPadKeys[k]) && !_prevKeyboardState.IsKeyDown(numPadKeys[k])))
                    {
                        _contributeTypingBuffer += k.ToString();
                        // Clamp to valid range
                        if (int.TryParse(_contributeTypingBuffer, out int val))
                        {
                            string mat = _contributeMaterialKeys[_contributeFocusedField];
                            int have = _player.Inventory.CountItem(mat);
                            var costs = GetUpgradeCostsForStructure(_interactedStructure);
                            int stillNeeded = (costs != null && costs.ContainsKey(mat)) ? costs[mat] - _interactedStructure.GetContributed(mat) : 0;
                            int maxVal = Math.Min(have, stillNeeded);
                            val = Math.Clamp(val, 0, maxVal);
                            _contributeAmounts[mat] = val;
                            _contributeTypingBuffer = val.ToString();
                        }
                    }
                }
                
                // Backspace
                if (currentKeyboardState.IsKeyDown(Keys.Back) && !_prevKeyboardState.IsKeyDown(Keys.Back))
                {
                    if (_contributeTypingBuffer.Length > 0)
                        _contributeTypingBuffer = _contributeTypingBuffer.Substring(0, _contributeTypingBuffer.Length - 1);
                    if (_contributeTypingBuffer.Length == 0) _contributeTypingBuffer = "0";
                    if (int.TryParse(_contributeTypingBuffer, out int val))
                    {
                        string mat = _contributeMaterialKeys[_contributeFocusedField];
                        _contributeAmounts[mat] = val;
                    }
                }
                
                // Tab to cycle fields
                if (currentKeyboardState.IsKeyDown(Keys.Tab) && !_prevKeyboardState.IsKeyDown(Keys.Tab))
                {
                    CommitContributeTyping();
                    _contributeFocusedField = (_contributeFocusedField + 1) % _contributeMaterialKeys.Count;
                    string nextMat = _contributeMaterialKeys[_contributeFocusedField];
                    _contributeTypingBuffer = _contributeAmounts[nextMat].ToString();
                }
                
                // Enter to confirm
                if (currentKeyboardState.IsKeyDown(Keys.Enter) && !_prevKeyboardState.IsKeyDown(Keys.Enter))
                {
                    CommitContributeTyping();
                    _contributeFocusedField = -1;
                }
            }
            
            // Escape closes contribute popup
            if (_showContributePopup && currentKeyboardState.IsKeyDown(Keys.Escape) && !_prevKeyboardState.IsKeyDown(Keys.Escape))
            {
                _showContributePopup = false;
            }

            if (_currentGameState == GameState.StartMenu)
            {
                // UI Buttons
                Rectangle newGameBtn = new Rectangle(500, 600, 300, 50);
                Rectangle loadGameBtn = new Rectangle(500, 670, 300, 50);

                // Mouse Interaction
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    if (newGameBtn.Contains(currentMouseState.Position))
                    {
                        // New Game
                        _currentGameState = GameState.Intro;
                        _spaceshipPosition = new Vector2(400 - 32, -100); 
                    }
                    else if (_saveExists && loadGameBtn.Contains(currentMouseState.Position))
                    {
                        // Load Game
                        LoadGame();
                        // Note: LoadGame sets state to Playing directly, skipping Intro
                    }
                }
            }
            else if (_currentGameState == GameState.Intro)
            {
                _spaceshipPosition.Y += 200f * dt; // Speed
                _camera.Position = _spaceshipPosition + new Vector2(32, 32); // Follow center

                if (_spaceshipPosition.Y >= 200) // Land higher (Y=200)
                {
                    _spaceshipPosition.Y = 200;
                    
                    // Add a small delay/pause before switching to playing
                    _introTimer += dt;
                    if (_introTimer > 1.0f)
                    {
                         _currentGameState = GameState.Playing;
                         _introTimer = 0f;

                        // Create persistent spaceship structure
                        // Position, Type, Width, Height
                        Structure ship = new Structure(_spaceshipPosition, "Spaceship", 384, 168);
                        ship.RepairStage = 1;
                        _entityManager.AddEntity(ship);

                        // Spawn consolidated starter HAB at the colony site (1200, 600) — needs cleaning & hull repairs!
                        ResetHabStateForNewGame();
                        ResetProgressionForNewGame();
                        Structure starterHab = new Structure(new Vector2(1200, 600), "HAB", 100, 100);
                        starterHab.RepairStage = 0;
                        _entityManager.AddEntity(starterHab);

                        // Spawn rich initial starter resources around the landing site
                        SpawnStarterResources();
                        
                        // Ensure player is at a spawn point below the ship & set initial spawn point there
                        Vector2 shipSpawnPos = new Vector2(_spaceshipPosition.X + 192, _spaceshipPosition.Y + 180);
                        _player.Position = shipSpawnPos;
                        _player.SetSpawnPoint(shipSpawnPos);

                        // Trigger Intro Story Dialogues
                        TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                        {
                            "System reboot complete... Hostile lunar environment detected.",
                            "Commander, our landing thrusters failed during descent.\nThe spaceship is crashed and its life support is completely offline.",
                            "Good news: our scanners locked onto a damaged emergency HAB dome\nsoutheast of the crash site (follow the blue beacon on your minimap)!",
                            "Head to the HAB and press 'E' (or click it) to go inside.\nClean up the crash debris and repair its hull at the Terminal to set up camp!"
                        });
                        _currentStoryState = StoryState.WaitingForHabCleanup;
                    }
                }
            }
            else if (_currentGameState == GameState.Playing)
            {
            // Check for player death
            if (_player.IsDead && !_showDeathScreen)
            {
                _showDeathScreen = true;
            }

            // Handle Death Screen Input
            if (_showDeathScreen)
            {
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    // Respawn button: 960-150, 540+50, 300, 60
                    Rectangle respawnBtn = new Rectangle(GraphicsDevice.Viewport.Width / 2 - 150, GraphicsDevice.Viewport.Height / 2 + 50, 300, 60);
                    if (respawnBtn.Contains(currentMouseState.Position))
                    {
                        // Drop Backpack before respawning
                        if (!_player.Inventory.IsEmpty())
                        {
                            Backpack droppedPack = new Backpack(_player.Position, _player.Inventory.Clone());
                            _entityManager.AddEntity(droppedPack);
                        }

                        _showDeathScreen = false;
                        RespawnPlayerMinecraftStyle();
                        // Reset game state for respawn
                        _alienSpawnTimer = 0f;
                        _aliens.Clear();
                  }
                }
                // Skip normal game logic while death screen is showing
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            // --- Story Progression State Checks ---
            if (_currentStoryState == StoryState.WaitingForWorkbench)
            {
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s && s.Type == "Workbench")
                    {
                        TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                        {
                            "Excellent! The Workbench is operational.",
                            "Stand close to the Workbench and click it to open the crafting menu.",
                            "From there, you can upgrade your Oxygen suit or construct a Backpack to carry more resources.",
                            "Next, we should secure a food source. Gather 2 Rocks and 1 Crystal to build a Greenhouse."
                        });
                        _currentStoryState = StoryState.WaitingForGreenhouse;
                        break;
                    }
                }
            }
            else if (_currentStoryState == StoryState.WaitingForGreenhouse)
            {
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s && s.Type == "Greenhouse")
                    {
                        TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                        {
                            "Greenhouse established! We can now cultivate lunar crops AND produce fresh Oxygen.",
                            "Stand near your Greenhouse or open its console anytime to refill your suit O2 for free!",
                            "Pro tip: Use Wire Mode (Press 'B' -> WIRE) to pipe your Greenhouse to the HAB\nso stepping inside automatically recharges your oxygen!",
                            "You can sleep in your HAB bed to pass the day, restore your stats, and grow crops instantly!",
                            "Now, let's explore the lunar caves. Head to a cave entrance (marked by dark holes on the surface).",
                            "Build Fences (cost: 1 rock) to protect your base structures from being overrun by cave mobs!"
                        });
                        _currentStoryState = StoryState.WaitingForCave;
                        break;
                    }
                }
            }
            else if (_currentStoryState == StoryState.WaitingForCave)
            {
                if (_inTunnel)
                {
                    TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                    {
                        "Warning: Entering lava tube cavern.",
                        "Scanners show underground mineral deposits, but they also detect hostile alien lifeforms.",
                        "Aliens will attack on sight! Harvest crystals and Metal down here to build a Reactor to power our colony.",
                        "Stand near the portal rope and press 'E' to return to the surface."
                    });
                    _currentStoryState = StoryState.WaitingForReactor;
                }
            }
            else if (_currentStoryState == StoryState.WaitingForReactor)
            {
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s && s.Type == "Reactor")
                    {
                        TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                        {
                            "Reactor is online! The colony power grid is established.",
                            "Now, we need to construct a Radar (40 Rocks, 40 Crystals) to transmit our location coordinates to Earth."
                        });
                        _currentStoryState = StoryState.WaitingForRadar;
                        break;
                    }
                }
            }
            else if (_currentStoryState == StoryState.WaitingForRadar)
            {
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s && s.Type == "Radar")
                    {
                        TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                        {
                            "Radar established! Communications with Earth are now active.",
                            "They have sent the blueprints for repairing the Spaceship core.",
                            "Go to the Spaceship menu and contribute Rocks, Crystals, and Metal to begin Stage 1 repairs."
                        });
                        _currentStoryState = StoryState.WaitingForShipRepair;
                        break;
                    }
                }
            }
            else if (_currentStoryState == StoryState.WaitingForShipRepair)
            {
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s && s.Type == "Spaceship" && s.RepairStage >= 4)
                    {
                        TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
                        {
                            "Spaceship systems at 100%! Navigation computer online, fuel cells fully charged.",
                            "We are ready to leave this orbit. Excellent work, Commander.",
                            "Press ESC to exit to menu, or continue exploring the Antigravity Moon! Returning to Earth!"
                        });
                        _currentStoryState = StoryState.ShipRepairedDialogue;
                        break;
                    }
                }
            }

            if (currentKeyboardState.IsKeyDown(Keys.I) && !_prevKeyboardState.IsKeyDown(Keys.I))
            {
                if (_showInventory && _activeTab == PanelTab.Inventory)
                {
                    // Close panel entirely
                    _showInventory = false;
                    _showCharacterScreen = false;
                    _selectedInventorySlot = null;
                    _showInventoryContextMenu = false;
                }
                else
                {
                    // Open on Inventory tab
                    _showInventory = true;
                    _activeTab = PanelTab.Inventory;
                    _showCharacterScreen = false;
                    _selectedInventorySlot = null;
                    _buildModeState = BuildModeState.None;
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showHabStorageMenu = false;
                    _showHabUpgradeMenu = false;
                    _showRadarMenu = false;
                    _showTechTreeMenu = false;
                    _showInventoryContextMenu = false;
                }
            }

            if (currentKeyboardState.IsKeyDown(Keys.C) && !_prevKeyboardState.IsKeyDown(Keys.C))
            {
                if (_showInventory && _activeTab == PanelTab.Character)
                {
                    // Close panel entirely
                    _showInventory = false;
                    _showCharacterScreen = false;
                    _selectedInventorySlot = null;
                    _showInventoryContextMenu = false;
                }
                else
                {
                    // Open on Character tab
                    _showInventory = true;
                    _activeTab = PanelTab.Character;
                    _showCharacterScreen = true;
                    _selectedInventorySlot = null;
                    _buildModeState = BuildModeState.None;
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showColonyMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showHabStorageMenu = false;
                    _showHabUpgradeMenu = false;
                    _showRadarMenu = false;
                    _showTechTreeMenu = false;
                    _showInventoryContextMenu = false;
                }
            }

            if (currentKeyboardState.IsKeyDown(Keys.T) && !_prevKeyboardState.IsKeyDown(Keys.T) && !_showContributePopup)
            {
                _showTechTreeMenu = !_showTechTreeMenu;
                if (_showTechTreeMenu)
                {
                    _showInventory = false;
                    _showCharacterScreen = false;
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showColonyMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showHabStorageMenu = false;
                    _showHabUpgradeMenu = false;
                    _showRadarMenu = false;
                    _buildModeState = BuildModeState.None;
                    _player.CancelBuild();
                }
            }

            // Quickbar slot selection: keys 1-5
            for (int qs = 0; qs < 5; qs++)
            {
                Keys qKey = Keys.D1 + qs;
                if (currentKeyboardState.IsKeyDown(qKey) && !_prevKeyboardState.IsKeyDown(qKey))
                {
                    _quickbarSelectedSlot = qs;
                }
            }

            // Minimap Toggle
            if (currentKeyboardState.IsKeyDown(Keys.M) && !_prevKeyboardState.IsKeyDown(Keys.M))
            {
                _minimapSize++;
                if (_minimapSize > 2) _minimapSize = 1;
            }

            // Update Exploration (only when outside HAB)
            bool consumedEKey = false;
            if (!_inHab)
            {
                _tileMap.Explore(_player.Position, 300f); // 300px radius

                // --- Stardew Valley Tunnel Teleportation & HAB Entry ---
                int currentTileX = (int)Math.Floor(_player.Position.X / TileMap.TileSize);
                int currentTileY = (int)Math.Floor(_player.Position.Y / TileMap.TileSize);
                int currentTile = _tileMap.GetTile(currentTileX, currentTileY);

                bool nearEntrance = false;
                bool nearExit = false;

                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int tile = _tileMap.GetTile(currentTileX + dx, currentTileY + dy);
                        if (tile == 3) nearEntrance = true;
                        if (tile == 6) nearExit = true;
                    }
                }

                if (nearEntrance && currentKeyboardState.IsKeyDown(Keys.E) && !_prevKeyboardState.IsKeyDown(Keys.E))
                {
                    consumedEKey = true;
                    // Find nearest entrance tile in the 5x5 grid around the player
                    int bestX = 0;
                    int bestY = 0;
                    float minDist = float.MaxValue;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        for (int dy = -2; dy <= 2; dy++)
                        {
                            int tx = currentTileX + dx;
                            int ty = currentTileY + dy;
                            if (_tileMap.GetTile(tx, ty) == 3)
                            {
                                float dist = Vector2.Distance(_player.Position, new Vector2(tx * 64, ty * 64));
                                if (dist < minDist)
                                {
                                    minDist = dist;
                                    bestX = tx;
                                    bestY = ty;
                                }
                            }
                        }
                    }

                    // Warp Y depending on the entrance coordinate
                    if (bestX == 15 && bestY == 45) // Dark Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y - 1_024_000);
                    }
                    else if (bestX == 75 && bestY == 20) // Ice Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y - 2_048_000);
                    }
                    else if (bestX == 20 && bestY == 80) // Volcanic Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y - 3_072_000);
                    }
                    else if (bestX == 80 && bestY == 80) // Radioactive Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y - 4_096_000);
                    }
                }
                else if (nearExit && currentKeyboardState.IsKeyDown(Keys.E) && !_prevKeyboardState.IsKeyDown(Keys.E))
                {
                    consumedEKey = true;
                    // Warp back to surface depending on current Y coordinate range
                    if (_player.Position.Y < -3_500_000) // Radioactive Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y + 4_096_000);
                    }
                    else if (_player.Position.Y < -2_500_000) // Volcanic Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y + 3_072_000);
                    }
                    else if (_player.Position.Y < -1_500_000) // Ice Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y + 2_048_000);
                    }
                    else if (_player.Position.Y < -500_000) // Dark Caves
                    {
                        _player.Position = new Vector2(_player.Position.X, _player.Position.Y + 1_024_000);
                    }
                }
                else if (_habTransitionCooldown <= 0f && currentKeyboardState.IsKeyDown(Keys.E) && !_prevKeyboardState.IsKeyDown(Keys.E) &&
                         !_showInventory && !_showWorkbenchMenu && !_showGreenhouseMenu && !_showSpaceshipMenu &&
                         !_showColonyMenu && !_showLootMenu && !_showDrillMenu && !_showBionicTechMenu &&
                         _buildModeState == BuildModeState.None)
                {
                    Structure nearHab = FindNearbyHab();
                    if (nearHab != null)
                    {
                        consumedEKey = true;
                        EnterHab(nearHab);
                        _prevKeyboardState = currentKeyboardState;
                        _prevMouseState = currentMouseState;
                        base.Update(gameTime);
                        return;
                    }
                }

                // --- Lava Tunnel Detection ---
                bool nearTunnel = _player.Position.Y < -500_000;
                if (nearTunnel && !_inTunnel)
                {
                    _inTunnel = true;
                    // Swap to tunnel music
                    if (_tunnelMusic != null)
                    {
                        MediaPlayer.Stop();
                        MediaPlayer.IsRepeating = true;
                        ApplyMusicVolume();
                        MediaPlayer.Play(_tunnelMusic);
                    }
                }
                else if (!nearTunnel && _inTunnel)
                {
                    _inTunnel = false;
                    // Swap back to background music
                    if (_backgroundMusic != null)
                    {
                        MediaPlayer.Stop();
                        MediaPlayer.IsRepeating = true;
                        ApplyMusicVolume();
                        MediaPlayer.Play(_backgroundMusic);
                    }
                }
            }

            // Inventory Context Menu Logic
            if (_showInventoryContextMenu)
            {
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    bool isFood = _crops.Exists(c => c.Id == _contextMenuItem);
                    bool isEquippable = _player.IsEquippable(_contextMenuItem);
                    
                    Rectangle actionRect = (isFood || isEquippable) ? new Rectangle((int)_contextMenuPos.X, (int)_contextMenuPos.Y, 70, 25) : Rectangle.Empty;
                    Rectangle dropRect = (isFood || isEquippable) ? 
                        new Rectangle((int)_contextMenuPos.X, (int)_contextMenuPos.Y + 25, 70, 25) : 
                        new Rectangle((int)_contextMenuPos.X, (int)_contextMenuPos.Y, 70, 25);
                    
                    if (isFood && actionRect.Contains(currentMouseState.Position))
                    {
                        // Eat
                        if (_contextMenuItem != null)
                        {
                            var cropData = _crops.Find(c => c.Id == _contextMenuItem);
                            if (cropData != null)
                            {
                                _player.Inventory.RemoveItem((int)_contextMenuItemGridPos.X, (int)_contextMenuItemGridPos.Y);
                                _player.Eat(100f);
                                _player.AddBuff(cropData.HungerBuffReward, cropData.OxygenBuffReward, cropData.BuffDuration);
                            }
                        }
                        _showInventoryContextMenu = false;
                    }
                    else if (isEquippable && actionRect.Contains(currentMouseState.Position))
                    {
                        // Equip
                        _player.EquipItemFromInventory((int)_contextMenuItemGridPos.X, (int)_contextMenuItemGridPos.Y);
                        _showCharacterScreen = true;
                        _showInventory = true;
                        _activeTab = PanelTab.Character;
                        _showInventoryContextMenu = false;
                    }
                    else if (dropRect.Contains(currentMouseState.Position))
                    {
                        // Drop
                        if (_contextMenuItem != null)
                        {
                            _player.Inventory.RemoveItem((int)_contextMenuItemGridPos.X, (int)_contextMenuItemGridPos.Y);
                            // Spawn item entity at player position
                            Vector2 dropPos = _player.Position + new Vector2(0, 32);
                            _entityManager.AddEntity(new Entity(dropPos, _contextMenuItem, true, true));
                        }
                        _showInventoryContextMenu = false;
                    }
                    else
                    {
                        _showInventoryContextMenu = false;
                    }
                }
            }

            if (_showInventory)
            {
                int winW = 860;
                int winH = 580;
                int winX = (GraphicsDevice.Viewport.Width - winW) / 2;
                int winY = (GraphicsDevice.Viewport.Height - winH) / 2;
                Rectangle winRect = new Rectangle(winX, winY, winW, winH);

                Rectangle charTabBtn = new Rectangle(winX + 24, winY + 12, 190, 34);
                Rectangle invTabBtn  = new Rectangle(winX + 224, winY + 12, 190, 34);
                Rectangle closeBtn   = new Rectangle(winX + winW - 40, winY + 12, 28, 28);

                // Right Click on Item / Slot to open Context Menu
                if (currentMouseState.RightButton == ButtonState.Pressed && _prevMouseState.RightButton == ButtonState.Released)
                {
                    _selectedInventorySlot = null;
                    Point? clickedSlot = GetModalSlotAt(currentMouseState.Position, winX, winY, winW, winH);
                    if (clickedSlot.HasValue)
                    {
                        string item = _player.Inventory.GetItem(clickedSlot.Value.X, clickedSlot.Value.Y);
                        if (item != null)
                        {
                            _showInventoryContextMenu = true;
                            _contextMenuItem = item;
                            _contextMenuItemGridPos = clickedSlot.Value;

                            bool isFood = _crops.Exists(c => c.Id == item);
                            bool isEquip = _player.IsEquippable(item);
                            int menuH = (1 + (isFood || isEquip ? 1 : 0)) * 25;
                            float mx = Math.Min(currentMouseState.X, GraphicsDevice.Viewport.Width - 75);
                            float my = Math.Min(currentMouseState.Y, GraphicsDevice.Viewport.Height - menuH - 5);
                            _contextMenuPos = new Vector2(mx, my);
                        }
                        else
                        {
                            _showInventoryContextMenu = false;
                        }
                    }
                    else
                    {
                        _showInventoryContextMenu = false;
                    }
                }

                // Left Click in Modal Window
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    if (closeBtn.Contains(currentMouseState.Position))
                    {
                        _showInventory = false;
                        _showCharacterScreen = false;
                        _selectedInventorySlot = null;
                        _showInventoryContextMenu = false;
                    }
                    else if (charTabBtn.Contains(currentMouseState.Position))
                    {
                        _activeTab = PanelTab.Character;
                        _showCharacterScreen = true;
                        _selectedInventorySlot = null;
                        _showInventoryContextMenu = false;
                    }
                    else if (invTabBtn.Contains(currentMouseState.Position))
                    {
                        _activeTab = PanelTab.Inventory;
                        _showCharacterScreen = false;
                        _selectedInventorySlot = null;
                        _showInventoryContextMenu = false;
                    }
                    else if (!winRect.Contains(currentMouseState.Position))
                    {
                        // Click outside closes modal
                        _showInventory = false;
                        _showCharacterScreen = false;
                        _selectedInventorySlot = null;
                        _showInventoryContextMenu = false;
                    }
                    else
                    {
                        // Inside modal window interactions
                        if (_activeTab == PanelTab.Character)
                        {
                            int rightX = winX + 350;
                            int rightY = winY + 62;
                            int rightW = winW - 380;
                            int cardH = 64;
                            int cardGap = 6;

                            // Unequip buttons
                            Rectangle suitUnequip = new Rectangle(rightX + rightW - 85, rightY + cardH - 30, 78, 24);
                            Rectangle laserUnequip = new Rectangle(rightX + rightW - 85, rightY + cardH + cardGap + cardH - 30, 78, 24);
                            Rectangle lanternUnequip = new Rectangle(rightX + rightW - 85, rightY + (cardH + cardGap) * 2 + cardH - 30, 78, 24);
                            Rectangle auxUnequip = new Rectangle(rightX + rightW - 85, rightY + (cardH + cardGap) * 3 + cardH - 30, 78, 24);
                            Rectangle bagUnequip = new Rectangle(rightX + rightW - 85, rightY + (cardH + cardGap) * 4 + cardH - 30, 78, 24);

                            if (_player.EquippedSuit != "Standard EVA Suit" && suitUnequip.Contains(currentMouseState.Position))
                            {
                                if (!_player.UnequipSlot("Suit")) _inventoryFullTimer = 2.0f;
                            }
                            else if (_player.EquippedLaser != "Basic Mining Laser" && laserUnequip.Contains(currentMouseState.Position))
                            {
                                if (!_player.UnequipSlot("Laser")) _inventoryFullTimer = 2.0f;
                            }
                            else if (_player.EquippedLantern != null && lanternUnequip.Contains(currentMouseState.Position))
                            {
                                if (!_player.UnequipSlot("Lantern")) _inventoryFullTimer = 2.0f;
                            }
                            else if (_player.EquippedAccessory != null && auxUnequip.Contains(currentMouseState.Position))
                            {
                                if (!_player.UnequipSlot("Accessory")) _inventoryFullTimer = 2.0f;
                            }
                            else if (_player.EquippedBag != null && bagUnequip.Contains(currentMouseState.Position))
                            {
                                if (!_player.Inventory.IsStorageEmpty())
                                {
                                    _unequipWarningTimer = 3.0f;
                                    _unequipWarningMessage = "EMPTY SPACE BAG STORAGE SLOTS FIRST!";
                                }
                                else
                                {
                                    if (!_player.UnequipSlot("Bag")) _inventoryFullTimer = 2.0f;
                                }
                            }
                            else
                            {
                                // Check quickbar click on Character tab
                                Point? clickedSlot = GetModalSlotAt(currentMouseState.Position, winX, winY, winW, winH);
                                if (clickedSlot.HasValue)
                                {
                                    HandleSlotLeftClick(clickedSlot.Value);
                                }
                                else
                                {
                                    _selectedInventorySlot = null;
                                }
                            }
                        }
                        else if (_activeTab == PanelTab.Inventory)
                        {
                            Rectangle sortBtn = new Rectangle(winX + winW - 120, winY + 66, 90, 30);
                            if (sortBtn.Contains(currentMouseState.Position))
                            {
                                _player.Inventory.MergeAndSort();
                                _selectedInventorySlot = null;
                            }
                            else
                            {
                                Point? clickedSlot = GetModalSlotAt(currentMouseState.Position, winX, winY, winW, winH);
                                if (clickedSlot.HasValue)
                                {
                                    HandleSlotLeftClick(clickedSlot.Value);
                                }
                                else
                                {
                                    _selectedInventorySlot = null;
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                int totalW = 5 * (48 + 4) + 4;
                int qX = (GraphicsDevice.Viewport.Width - totalW) / 2;
                int qY = GraphicsDevice.Viewport.Height - 48 - 14;

                // When modal is NOT open, clicking HUD Quickbar slots selects them
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        Rectangle hudSlot = new Rectangle(qX + 4 + i * (48 + 4), qY, 48, 48);
                        if (hudSlot.Contains(currentMouseState.Position))
                        {
                            _quickbarSelectedSlot = i;
                            break;
                        }
                    }
                }

                // Right click on HUD quickbar slot opens context menu (Eat / Drop / Equip)
                if (currentMouseState.RightButton == ButtonState.Pressed && _prevMouseState.RightButton == ButtonState.Released)
                {
                    bool clickedHudSlot = false;
                    for (int i = 0; i < 5; i++)
                    {
                        Rectangle hudSlot = new Rectangle(qX + 4 + i * (48 + 4), qY, 48, 48);
                        if (hudSlot.Contains(currentMouseState.Position))
                        {
                            clickedHudSlot = true;
                            _quickbarSelectedSlot = i;
                            string item = _player.Inventory.GetItem(i, 0);
                            if (item != null)
                            {
                                _showInventoryContextMenu = true;
                                _contextMenuItem = item;
                                _contextMenuItemGridPos = new Point(i, 0);

                                bool isFood = _crops.Exists(c => c.Id == item);
                                bool isEquip = _player.IsEquippable(item);
                                int menuH = (1 + (isFood || isEquip ? 1 : 0)) * 25;
                                float mx = Math.Min(currentMouseState.X, GraphicsDevice.Viewport.Width - 75);
                                float my = Math.Min(currentMouseState.Y, GraphicsDevice.Viewport.Height - menuH - 5);
                                _contextMenuPos = new Vector2(mx, my);
                            }
                            else
                            {
                                _showInventoryContextMenu = false;
                            }
                            break;
                        }
                    }

                    // Direct world eating: Right-clicking in world while holding food on active hotbar slot directly eats 1!
                    if (!clickedHudSlot && !_showInventoryContextMenu && !_showWorkbenchMenu && !_showGreenhouseMenu && !_showSpaceshipMenu && !_showColonyMenu && !_showLootMenu && !_showDrillMenu && !_showBionicTechMenu && !_player.IsPlacing && _buildModeState != BuildModeState.Wiring)
                    {
                        string heldItem = _player.Inventory.GetItem(_quickbarSelectedSlot, 0);
                        if (heldItem != null)
                        {
                            var cropData = _crops.Find(c => c.Id == heldItem);
                            if (cropData != null)
                            {
                                _player.Inventory.RemoveItem(_quickbarSelectedSlot, 0);
                                _player.Eat(100f);
                                _player.AddBuff(cropData.HungerBuffReward, cropData.OxygenBuffReward, cropData.BuffDuration);
                            }
                        }
                    }
                }

                // Press Q to drop 1 item from active hotbar slot into the world
                if (currentKeyboardState.IsKeyDown(Keys.Q) && !_prevKeyboardState.IsKeyDown(Keys.Q) && !_showWorkbenchMenu && !_showGreenhouseMenu && !_showSpaceshipMenu && !_showColonyMenu && !_showLootMenu && !_showDrillMenu && !_showBionicTechMenu)
                {
                    string heldItem = _player.Inventory.GetItem(_quickbarSelectedSlot, 0);
                    if (heldItem != null)
                    {
                        _player.Inventory.RemoveItem(_quickbarSelectedSlot, 0);
                        Vector2 dropPos = _player.Position + new Vector2(0, 32);
                        _entityManager.AddEntity(new Entity(dropPos, heldItem, true, true));
                    }
                }
            }

            // Handle Loot Menu Input
            if (_showLootMenu && _interactedBackpack != null)
            {
                if (currentKeyboardState.IsKeyDown(Keys.Escape) || !_interactedBackpack.GetBounds().Intersects(new Rectangle((int)_player.Position.X - 60, (int)_player.Position.Y - 60, 160, 160)))
                {
                    _showLootMenu = false;
                    _interactedBackpack = null;
                    _showBackpackContextMenu = false;
                }
                
                // Handle Backpack Context Menu
                if (_showBackpackContextMenu)
                {
                    if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                    {
                        int menuHeight = _backpackContextMenuItemCount > 1 ? 50 : 25;
                        Rectangle lootRect = new Rectangle((int)_backpackContextMenuPos.X, (int)_backpackContextMenuPos.Y, 80, 25);
                        Rectangle lootAllRect = new Rectangle((int)_backpackContextMenuPos.X, (int)_backpackContextMenuPos.Y + 25, 80, 25);
                        
                        if (lootRect.Contains(currentMouseState.Position))
                        {
                            // Loot single item
                            if (_backpackContextMenuItem != null)
                            {
                                if (_player.Inventory.AddItem(_backpackContextMenuItem))
                                {
                                    _interactedBackpack.Storage.RemoveItem(_backpackContextMenuItemGridPos.X, _backpackContextMenuItemGridPos.Y);
                                    
                                    // If backpack empty, destroy it
                                    if (_interactedBackpack.Storage.IsEmpty())
                                    {
                                        _entityManager.RemoveEntity(_interactedBackpack);
                                        _showLootMenu = false;
                                        _interactedBackpack = null;
                                    }
                                }
                            }
                            _showBackpackContextMenu = false;
                        }
                        else if (_backpackContextMenuItemCount > 1 && lootAllRect.Contains(currentMouseState.Position))
                        {
                            // Loot all items in stack
                            if (_backpackContextMenuItem != null)
                            {
                                int count = _backpackContextMenuItemCount;
                                bool success = true;
                                
                                // Try to add all items
                                for (int i = 0; i < count; i++)
                                {
                                    if (!_player.Inventory.AddItem(_backpackContextMenuItem))
                                    {
                                        success = false;
                                        break;
                                    }
                                }
                                
                                if (success)
                                {
                                    // Remove all from backpack
                                    for (int i = 0; i < count; i++)
                                    {
                                        _interactedBackpack.Storage.RemoveItem(_backpackContextMenuItemGridPos.X, _backpackContextMenuItemGridPos.Y);
                                    }
                                    
                                    // If backpack empty, destroy it
                                    if (_interactedBackpack.Storage.IsEmpty())
                                    {
                                        _entityManager.RemoveEntity(_interactedBackpack);
                                        _showLootMenu = false;
                                        _interactedBackpack = null;
                                    }
                                }
                            }
                            _showBackpackContextMenu = false;
                        }
                        else
                        {
                            _showBackpackContextMenu = false;
                        }
                    }
                }
                else
                {
                    // Right Click to Loot Item (open context menu)
                    if (currentMouseState.RightButton == ButtonState.Pressed && _prevMouseState.RightButton == ButtonState.Released)
                    {
                        Vector2 lootPos = new Vector2(GraphicsDevice.Viewport.Width / 2 - 200, GraphicsDevice.Viewport.Height / 2 - 150);
                        int startX = (int)lootPos.X;
                        int startY = (int)lootPos.Y;
                        int cellSize = 40;
                        int padding = 5;
                        
                        int mx = currentMouseState.X;
                        int my = currentMouseState.Y;
                        
                        if (mx >= startX && my >= startY)
                        {
                            int col = (mx - startX) / (cellSize + padding);
                            int row = (my - startY) / (cellSize + padding);
                            
                            if (col >= 0 && col < _interactedBackpack.Storage.Cols && row >= 0 && row < _interactedBackpack.Storage.Rows)
                            {
                                string item = _interactedBackpack.Storage.GetItem(col, row);
                                if (item != null)
                                {
                                    _showBackpackContextMenu = true;
                                    _backpackContextMenuPos = new Vector2(mx, my);
                                    _backpackContextMenuItem = item;
                                    _backpackContextMenuItemGridPos = new Point(col, row);
                                    _backpackContextMenuItemCount = _interactedBackpack.Storage.GetItemCount(col, row);
                                }
                            }
                        }
                    }
                }
                
                // Handle Collect All button
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    Rectangle collectAllBtn = new Rectangle(GraphicsDevice.Viewport.Width / 2 + 220, GraphicsDevice.Viewport.Height / 2 - 150, 150, 40);
                    
                    if (collectAllBtn.Contains(currentMouseState.Position))
                    {
                        // Try to transfer all items (Best Effort)
                        bool backpackEmpty = true;
                        
                        for (int y = 0; y < _interactedBackpack.Storage.Rows; y++)
                        {
                            for (int x = 0; x < _interactedBackpack.Storage.Cols; x++)
                            {
                                string item = _interactedBackpack.Storage.GetItem(x, y);
                                if (item != null)
                                {
                                    int stackCount = _interactedBackpack.Storage.GetItemCount(x, y);
                                    
                                    // Try to transfer each item in the stack
                                    for (int i = 0; i < stackCount; i++)
                                    {
                                        if (_player.Inventory.AddItem(item))
                                        {
                                            _interactedBackpack.Storage.RemoveItem(x, y);
                                        }
                                        else
                                        {
                                            backpackEmpty = false; // Couldn't take everything
                                            // Don't break completely, try other items (maybe they stack)
                                        }
                                    }
                                    
                                    // Check if slot still has items (partially full or full)
                                    if (_interactedBackpack.Storage.GetItem(x, y) != null)
                                    {
                                        backpackEmpty = false;
                                    }
                                }
                            }
                        }
                        
                        if (_interactedBackpack.Storage.IsEmpty())
                        {
                            // Destroy backpack
                            _entityManager.RemoveEntity(_interactedBackpack);
                            _showLootMenu = false;
                            _interactedBackpack = null;
                            _showBackpackContextMenu = false;
                        }
                    }
                }
            }

            // Centralized Contribution Popup Click Consumer (works for Spaceship, Colony Depot, AND HAB!)
            if (_showContributePopup && _interactedStructure != null &&
                currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
            {
                Vector2 mousePos = new Vector2(currentMouseState.X, currentMouseState.Y);
                int popW = 380;
                int popH = 60 + _contributeMaterialKeys.Count * 65 + 60;
                int popX = (GraphicsDevice.Viewport.Width - popW) / 2;
                int popY = (GraphicsDevice.Viewport.Height - popH) / 2;
                
                var upgradeCosts = GetUpgradeCostsForStructure(_interactedStructure);
                bool clickedInside = false;
                
                for (int i = 0; i < _contributeMaterialKeys.Count; i++)
                {
                    string mat = _contributeMaterialKeys[i];
                    int rowY = popY + 55 + i * 65 + 18;
                    
                    Rectangle minusBtn = new Rectangle(popX + 30, rowY, 35, 30);
                    Rectangle plusBtn = new Rectangle(popX + 310, rowY, 35, 30);
                    Rectangle numField = new Rectangle(popX + 75, rowY, 225, 30);
                    
                    if (minusBtn.Contains(mousePos))
                    {
                        int current = _contributeAmounts[mat];
                        if (current > 0) _contributeAmounts[mat] = current - 1;
                        if (_contributeFocusedField == i) _contributeTypingBuffer = _contributeAmounts[mat].ToString();
                        clickedInside = true;
                    }
                    else if (plusBtn.Contains(mousePos))
                    {
                        int current = _contributeAmounts[mat];
                        int have = _player.Inventory.CountItem(mat);
                        int stillNeeded = (upgradeCosts != null && upgradeCosts.ContainsKey(mat)) ? 
                            upgradeCosts[mat] - _interactedStructure.GetContributed(mat) : 0;
                        int maxAdd = Math.Min(have, stillNeeded);
                        if (current < maxAdd) _contributeAmounts[mat] = current + 1;
                        if (_contributeFocusedField == i) _contributeTypingBuffer = _contributeAmounts[mat].ToString();
                        clickedInside = true;
                    }
                    else if (numField.Contains(mousePos))
                    {
                        if (_contributeFocusedField >= 0 && _contributeFocusedField < _contributeMaterialKeys.Count)
                        {
                            CommitContributeTyping();
                        }
                        _contributeFocusedField = i;
                        _contributeTypingBuffer = _contributeAmounts[mat].ToString();
                        clickedInside = true;
                    }
                }
                
                Rectangle confirmBtn = new Rectangle(popX + 30, popY + popH - 55, 140, 40);
                Rectangle cancelBtn = new Rectangle(popX + 210, popY + popH - 55, 140, 40);
                
                if (confirmBtn.Contains(mousePos))
                {
                    CommitContributeTyping();
                    
                    bool contributed = false;
                    foreach (var mat in _contributeMaterialKeys)
                    {
                        int amount = _contributeAmounts[mat];
                        if (amount > 0)
                        {
                            _player.Inventory.RemoveItems(mat, amount);
                            _interactedStructure.ContributeMaterial(mat, amount);
                            contributed = true;
                        }
                    }
                    
                    if (contributed && upgradeCosts != null)
                    {
                        bool allMet = true;
                        foreach (var cost in upgradeCosts)
                        {
                            if (_interactedStructure.GetContributed(cost.Key) < cost.Value)
                            {
                                allMet = false;
                                break;
                            }
                        }
                        if (allMet)
                        {
                            int prevStage = _interactedStructure.RepairStage;
                            _interactedStructure.ClearContributions();
                            _interactedStructure.UpgradeRepairStage();
                            
                            if (_interactedStructure.Type == "Colony Depot")
                            {
                                if (prevStage == 0)
                                {
                                    var habDome = new Structure(new Vector2(_interactedStructure.Position.X - 140, _interactedStructure.Position.Y), "HAB Dome", 120, 120);
                                    _entityManager.AddEntity(habDome);
                                }
                                else if (prevStage == 1)
                                {
                                    var reactor = new Structure(new Vector2(_interactedStructure.Position.X + 180, _interactedStructure.Position.Y), "Reactor", 80, 80);
                                    _entityManager.AddEntity(reactor);
                                }
                                else if (prevStage == 2)
                                {
                                    var defNode = new Structure(new Vector2(_interactedStructure.Position.X, _interactedStructure.Position.Y + 180), "Defense Node", 80, 80);
                                    _entityManager.AddEntity(defNode);
                                }
                            }
                            else if (_interactedStructure.Type == "HAB" || _interactedStructure.Type == "HAB Dome")
                            {
                                OnHabUpgraded(_interactedStructure);
                            }
                        }
                    }
                    
                    _showContributePopup = false;
                    clickedInside = true;
                }
                else if (cancelBtn.Contains(mousePos))
                {
                    _showContributePopup = false;
                    clickedInside = true;
                }
                
                if (!clickedInside && _contributeFocusedField >= 0)
                {
                    CommitContributeTyping();
                    _contributeFocusedField = -1;
                }
                
                _prevMouseState = currentMouseState;
                _prevKeyboardState = currentKeyboardState;
                base.Update(gameTime);
                return;
            }

            // Tech Tree & Houston Radar Comms Click Consumers (work outside & inside HAB)
            if (_showTechTreeMenu)
            {
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    HandleTechTreeClick(new Vector2(currentMouseState.X, currentMouseState.Y));
                }
                UpdateProgression(dt);
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }
            if (_showRadarMenu)
            {
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    HandleRadarMenuClick(new Vector2(currentMouseState.X, currentMouseState.Y));
                }
                UpdateProgression(dt);
                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            // --- HAB INTERIOR UPDATE BRANCH ---
            if (_inHab)
            {
                UpdateHabInterior(gameTime, currentKeyboardState, currentMouseState);
                UpdateProgression(dt);

                // Keep exterior crops, drills & toasts ticking gently while inside!
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s) s.Update(dt);
                }
                UpdateAutomation(dt);

                // Handle Save Button Click inside HAB too
                Rectangle saveBtnHab = new Rectangle(GraphicsDevice.Viewport.Width - 50, GraphicsDevice.Viewport.Height - 50, 40, 40);
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    if (saveBtnHab.Contains(currentMouseState.Position))
                        SaveGame();
                }

                if (_saveAnimationTimer > 0)
                {
                    _saveAnimationTimer -= dt;
                    if (_saveAnimationTimer < 0) _saveAnimationTimer = 0;
                }

                _prevKeyboardState = currentKeyboardState;
                _prevMouseState = currentMouseState;
                base.Update(gameTime);
                return;
            }

            // Close Menus with Escape or moving away
            if (_showWorkbenchMenu || _showGreenhouseMenu || _showSpaceshipMenu || _showColonyMenu || _showDrillMenu || _showBionicTechMenu)
            {
                if (currentKeyboardState.IsKeyDown(Keys.Escape))
                {
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showColonyMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showContributePopup = false;
                    _interactedStructure = null;
                }
                else if (_interactedStructure != null && !_interactedStructure.GetBounds().Intersects(new Rectangle((int)_player.Position.X - 60, (int)_player.Position.Y - 60, 160, 160)))
                {
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showColonyMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showContributePopup = false;
                    _interactedStructure = null;
                }
                
                // Handle Menu Clicks (Simple UI logic)
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    // Check UI bounds (Dynamic)
                    Vector2 mousePos = new Vector2(currentMouseState.X, currentMouseState.Y);
                    
                    // Drill & Bionic Tech menus (custom layouts handled in Game1.Automation.cs)
                    if (_showDrillMenu)
                    {
                        HandleDrillMenuClick(mousePos);
                        _prevMouseState = currentMouseState;
                        return;
                    }
                    if (_showBionicTechMenu)
                    {
                        HandleBionicTechMenuClick(mousePos);
                        _prevMouseState = currentMouseState;
                        return;
                    }

                    // Menu Rect: Centered 600x400
                    int menuWidth = Math.Min(GraphicsDevice.Viewport.Width - 40, 600);
                    int menuHeight = 400; // Default for Workbench
                    if (_showGreenhouseMenu)
                    {
                        menuHeight = Math.Min(GraphicsDevice.Viewport.Height - 40, 200 + (_crops.Count * 80) + 120);
                    }
                    Rectangle menuRect = new Rectangle((GraphicsDevice.Viewport.Width - menuWidth) / 2, (GraphicsDevice.Viewport.Height - menuHeight) / 2, menuWidth, menuHeight);

                    // Close Button
                    if (new Rectangle(menuRect.Right - 40, menuRect.Top + 10, 30, 30).Contains(mousePos) && !_showSpaceshipMenu && !_showColonyMenu)
                    {
                        _showWorkbenchMenu = false;
                        _showGreenhouseMenu = false;
                        _interactedStructure = null;
                        _prevMouseState = currentMouseState;
                        return;
                    }

                    if (_showWorkbenchMenu)
                    {
                        // Upgrade Backpack Button
                        Rectangle bagRect = new Rectangle(menuRect.X + 30, menuRect.Top + 75, 260, 60);
                        Rectangle heatRect = new Rectangle(menuRect.X + 330, menuRect.Top + 75, 260, 60);
                        Rectangle lanternRect = new Rectangle(menuRect.X + 30, menuRect.Top + 145, 260, 60);
                        Rectangle radRect = new Rectangle(menuRect.X + 330, menuRect.Top + 145, 260, 60);
                        Rectangle pulseLaserRect = new Rectangle(menuRect.X + 30, menuRect.Top + 215, 260, 60);
                        Rectangle reinfSuitRect = new Rectangle(menuRect.X + 330, menuRect.Top + 215, 260, 60);
                        Rectangle plasmaLaserRect = new Rectangle(menuRect.X + 30, menuRect.Top + 285, 260, 60);
                        Rectangle radSuitRect = new Rectangle(menuRect.X + 330, menuRect.Top + 285, 260, 60);
                        
                        if (bagRect.Contains(mousePos))
                        {
                            int cost = 0;
                            if (_player.Inventory.UpgradeLevel == 0) cost = 10;
                            else if (_player.Inventory.UpgradeLevel == 1) cost = 20;

                            if (cost > 0 && CountAvailableMaterial(_interactedStructure, "Crystal") >= cost)
                            {
                                if (ConsumeAvailableMaterial(_interactedStructure, "Crystal", cost))
                                {
                                    if (_player.Inventory.UpgradeLevel == 0)
                                    {
                                        _player.Inventory.Upgrade();
                                        _player.EquippedBag = "Space Bag";
                                    }
                                    else if (_player.Inventory.UpgradeLevel == 1)
                                    {
                                        _player.Inventory.Upgrade();
                                        _player.EquippedBag = "Advanced Space Bag";
                                    }
                                }
                            }
                        }
                        else if (lanternRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Rock") >= 5 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 5)
                            {
                                if (_player.Inventory.CanAddItem("Lantern"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Rock", 5);
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 5);
                                    _player.Inventory.AddItem("Lantern");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                        else if (heatRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Rock") >= 10 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 10 && CountAvailableMaterial(_interactedStructure, "Metal") >= 5)
                            {
                                if (_player.Inventory.CanAddItem("Heat Shield"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Rock", 10);
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 10);
                                    ConsumeAvailableMaterial(_interactedStructure, "Metal", 5);
                                    _player.Inventory.AddItem("Heat Shield");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                        else if (radRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Rock") >= 15 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 15 && CountAvailableMaterial(_interactedStructure, "Metal") >= 8)
                            {
                                if (_player.Inventory.CanAddItem("Rad Shield"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Rock", 15);
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 15);
                                    ConsumeAvailableMaterial(_interactedStructure, "Metal", 8);
                                    _player.Inventory.AddItem("Rad Shield");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                        else if (pulseLaserRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Rock") >= 10 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 10 && CountAvailableMaterial(_interactedStructure, "Metal") >= 10)
                            {
                                if (_player.Inventory.CanAddItem("Pulse Laser"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Rock", 10);
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 10);
                                    ConsumeAvailableMaterial(_interactedStructure, "Metal", 10);
                                    _player.Inventory.AddItem("Pulse Laser");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                        else if (reinfSuitRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Rock") >= 15 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 10 && CountAvailableMaterial(_interactedStructure, "Metal") >= 15)
                            {
                                if (_player.Inventory.CanAddItem("Reinforced Suit"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Rock", 15);
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 10);
                                    ConsumeAvailableMaterial(_interactedStructure, "Metal", 15);
                                    _player.Inventory.AddItem("Reinforced Suit");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                        else if (plasmaLaserRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Crystal") >= 15 && CountAvailableMaterial(_interactedStructure, "Metal") >= 15 && CountAvailableMaterial(_interactedStructure, "Volcanic Ore") >= 5)
                            {
                                if (_player.Inventory.CanAddItem("Plasma Laser"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 15);
                                    ConsumeAvailableMaterial(_interactedStructure, "Metal", 15);
                                    ConsumeAvailableMaterial(_interactedStructure, "Volcanic Ore", 5);
                                    _player.Inventory.AddItem("Plasma Laser");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                        else if (radSuitRect.Contains(mousePos))
                        {
                            if (CountAvailableMaterial(_interactedStructure, "Crystal") >= 15 && CountAvailableMaterial(_interactedStructure, "Metal") >= 20 && CountAvailableMaterial(_interactedStructure, "Radioactive Slag") >= 5)
                            {
                                if (_player.Inventory.CanAddItem("Radiation Suit"))
                                {
                                    ConsumeAvailableMaterial(_interactedStructure, "Crystal", 15);
                                    ConsumeAvailableMaterial(_interactedStructure, "Metal", 20);
                                    ConsumeAvailableMaterial(_interactedStructure, "Radioactive Slag", 5);
                                    _player.Inventory.AddItem("Radiation Suit");
                                }
                                else _inventoryFullTimer = 2.0f;
                            }
                        }
                    }
                    else if (_showGreenhouseMenu)
                    {
                        int cropIndex = 0;
                        int startYOffset = 100;
                        int buttonSpacing = 80;
                        
                        foreach (var crop in _crops)
                        {
                            Rectangle plantBtnRect = new Rectangle(menuRect.X + 50, menuRect.Top + startYOffset + (cropIndex * buttonSpacing), 300, 60);
                            
                            if (plantBtnRect.Contains(mousePos))
                            {
                                if (_interactedStructure != null)
                                {
                                    bool canAfford = true;
                                    foreach (var cost in crop.Costs)
                                    {
                                        if (_player.Inventory.CountItem(cost.Key) < cost.Value)
                                        {
                                            canAfford = false;
                                            break;
                                        }
                                    }

                                    if (canAfford)
                                    {
                                        foreach (var cost in crop.Costs)
                                        {
                                            _player.Inventory.RemoveItems(cost.Key, cost.Value);
                                        }
                                        _interactedStructure.StartGrowing(crop.Id, crop.GrowthTime);
                                    }
                                }
                            }
                            cropIndex++;
                        }

                        int harvestYOffset = startYOffset + (_crops.Count * buttonSpacing) + 20;
                        Rectangle harvestBtnRect = new Rectangle(menuRect.X + 50, menuRect.Top + harvestYOffset, 300, 60);
                        Rectangle refillO2BtnRect = new Rectangle(menuRect.X + 370, menuRect.Top + harvestYOffset, 190, 60);

                        if (refillO2BtnRect.Contains(mousePos))
                        {
                            _player.RefillOxygen();
                            ShowToast("SUIT OXYGEN REFILLED FROM GREENHOUSE!", Color.LimeGreen, 2.5f);
                        }
                        else if (harvestBtnRect.Contains(mousePos))
                        {
                             if (_interactedStructure != null && _interactedStructure.IsReadyToHarvest)
                             {
                                 while (_interactedStructure.ReadyCount > 0)
                                 {
                                     string readyCrop = _interactedStructure.CropType;
                                     if (string.IsNullOrEmpty(readyCrop)) readyCrop = "Corn";
                                     
                                     if (_player.Inventory.CanAddItem(readyCrop))
                                     {
                                         string crop = _interactedStructure.Harvest();
                                         if (crop != null)
                                         {
                                             _player.Inventory.AddItem(crop);
                                         }
                                     }
                                     else
                                     {
                                         _inventoryFullTimer = 2.0f;
                                         break;
                                     }
                                 }
                             }
                        }
                    }
                    else if (_showSpaceshipMenu)
                    {
                        int spWidth = 360;
                        int spHeight = 360;
                        int spX = (GraphicsDevice.Viewport.Width - spWidth) / 2;
                        int spY = (GraphicsDevice.Viewport.Height - spHeight) / 2;
                        
                        Rectangle upgradeBtn = new Rectangle(spX + 55, spY + 125, 250, 40);
                        Rectangle exitBtn = new Rectangle(spX + spWidth - 50, spY + 10, 40, 40);

                        if (_interactedStructure != null && _interactedStructure.RepairStage < 4 && upgradeBtn.Contains(mousePos) && !_showContributePopup)
                        {
                            var upgradeCosts = GetSpaceshipUpgradeCosts(_interactedStructure.RepairStage);
                            if (upgradeCosts != null)
                            {
                                _showContributePopup = true;
                                _contributeAmounts.Clear();
                                _contributeMaterialKeys.Clear();
                                _contributeFocusedField = -1;
                                _contributeTypingBuffer = "";
                                foreach (var cost in upgradeCosts)
                                {
                                    _contributeMaterialKeys.Add(cost.Key);
                                    _contributeAmounts[cost.Key] = 0;
                                }
                                _prevMouseState = currentMouseState;
                                return;
                            }
                        }
                        else if (exitBtn.Contains(mousePos))
                        {
                            _showSpaceshipMenu = false;
                            _prevMouseState = currentMouseState;
                            return;
                        }
                        else if (!new Rectangle(spX, spY, spWidth, spHeight).Contains(mousePos) && !_showContributePopup)
                        {
                            _showSpaceshipMenu = false;
                            _prevMouseState = currentMouseState;
                            return;
                        }
                    }
                    else if (_showColonyMenu)
                    {
                        int colWidth = 350;
                        int colHeight = 300;
                        int colX = (GraphicsDevice.Viewport.Width - colWidth) / 2;
                        int colY = (GraphicsDevice.Viewport.Height - colHeight) / 2;
                        
                        Rectangle upgradeBtn = new Rectangle(colX + 50, colY + 120, 250, 40);
                        Rectangle exitBtn = new Rectangle(colX + 300, colY + 10, 40, 40);

                        if (exitBtn.Contains(mousePos))
                        {
                            _showColonyMenu = false;
                            _prevMouseState = currentMouseState;
                            return;
                        }
                        else if (_interactedStructure != null && _interactedStructure.RepairStage < 3 && upgradeBtn.Contains(mousePos) && !_showContributePopup)
                        {
                            var upgradeCosts = GetColonyUpgradeCosts(_interactedStructure.RepairStage);
                            if (upgradeCosts != null)
                            {
                                _showContributePopup = true;
                                _contributeAmounts.Clear();
                                _contributeMaterialKeys.Clear();
                                _contributeFocusedField = -1;
                                _contributeTypingBuffer = "";
                                foreach (var cost in upgradeCosts)
                                {
                                    _contributeMaterialKeys.Add(cost.Key);
                                    _contributeAmounts[cost.Key] = 0;
                                }
                                _prevMouseState = currentMouseState;
                                return;
                            }
                        }
                        else if (!new Rectangle(colX, colY, colWidth, colHeight).Contains(mousePos) && !_showContributePopup)
                        {
                            _showColonyMenu = false;
                            _prevMouseState = currentMouseState;
                            return;
                        }
                    }
                }
            }
            // Game World Updates (Run even if inventory is open)
            bool allowWorldPlayerInput = _player.IsPlacing || _player.IsMoving ||
                (!_showInventory && !_showWorkbenchMenu && !_showGreenhouseMenu && !_showSpaceshipMenu && !_showColonyMenu && !_showLootMenu && !_showDrillMenu && !_showBionicTechMenu && !_showRadarMenu && !_showTechTreeMenu &&
                 _buildModeState != BuildModeState.Wiring && _buildModeState != BuildModeState.Editing && _buildModeState != BuildModeState.Menu);
            _player.Update(gameTime, _entityManager, _camera, _tileMap, allowWorldPlayerInput);
            _camera.Position = _player.Position; // Follow player

            // Camera bounds clamping
            bool isUnderground = _player.Position.Y < -500_000;
            float invZoom = 1f / _camera.Zoom;
            float halfW = (GraphicsDevice.Viewport.Width * 0.5f) * invZoom;
            float halfH = (GraphicsDevice.Viewport.Height * 0.5f) * invZoom;

            if (isUnderground)
            {
                // Cave room (1024x1024 px) boundaries
                int chunkX = (int)Math.Floor(_player.Position.X / 1024f);
                int chunkY = (int)Math.Floor(_player.Position.Y / 1024f);
                
                float minCamX = chunkX * 1024f + halfW;
                float maxCamX = chunkX * 1024f + 1024f - halfW;
                float minCamY = chunkY * 1024f + halfH;
                float maxCamY = chunkY * 1024f + 1024f - halfH;

                float cx = (1024f < halfW * 2) ? (chunkX * 1024f + 512f) : MathHelper.Clamp(_camera.Position.X, minCamX, maxCamX);
                float cy = (1024f < halfH * 2) ? (chunkY * 1024f + 512f) : MathHelper.Clamp(_camera.Position.Y, minCamY, maxCamY);
                _camera.Position = new Vector2(cx, cy);
            }
            else
            {
                // Surface (6400x6400 px) boundaries
                float minCamX = halfW;
                float maxCamX = 6400f - halfW;
                float minCamY = halfH;
                float maxCamY = 6400f - halfH;

                float cx = (6400f < halfW * 2) ? 3200f : MathHelper.Clamp(_camera.Position.X, minCamX, maxCamX);
                float cy = (6400f < halfH * 2) ? 3200f : MathHelper.Clamp(_camera.Position.Y, minCamY, maxCamY);
                _camera.Position = new Vector2(cx, cy);
            }

            if (!_showInventory && _buildModeState != BuildModeState.Editing && _buildModeState != BuildModeState.Wiring && _buildModeState != BuildModeState.Placing && !_showWorkbenchMenu && !_showGreenhouseMenu && !_showSpaceshipMenu && !_showColonyMenu && !_showLootMenu && !_showDrillMenu && !_showBionicTechMenu && !_showRadarMenu && !_showTechTreeMenu) // Wrap normal interaction logic
            {
                // Check for interactions
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    Vector2 mouseWorldPos = _camera.ScreenToWorld(new Vector2(currentMouseState.X, currentMouseState.Y));
                    
                    // Check for alien clicks first
                    bool hitAlien = false;
                    foreach (var alien in _aliens)
                    {
                        Rectangle alienBounds = new Rectangle((int)alien.Position.X, (int)alien.Position.Y, alien.Width, alien.Height);
                        if (alienBounds.Contains(mouseWorldPos))
                        {
                            alien.TakeDamage(10f); // 10% damage per click
                            // Add Laser
                            _lasers.Add(new Laser { Start = _player.Position + new Vector2(16, 16), End = mouseWorldPos, Duration = 0.2f, MaxDuration = 0.2f });
                            PlaySfx(_laserSound, 0.2f);
                            hitAlien = true;
                            break;
                        }
                    }
                    
                    // Only check structure interactions if we didn't hit an alien
                    if (!hitAlien)
                    {
                        foreach (var entity in _entityManager.GetEntities())
                    {
                        if (entity is Structure s && s.GetBounds().Contains(mouseWorldPos))
                        {
                            // Add Laser for object interaction too
                            _lasers.Add(new Laser { Start = _player.Position + new Vector2(16, 16), End = mouseWorldPos, Duration = 0.2f, MaxDuration = 0.2f });
                            PlaySfx(_laserSound, 0.2f);

                            if (s.GetBounds().Intersects(new Rectangle((int)_player.Position.X - 60, (int)_player.Position.Y - 60, 160, 160))) // Must be close
                            {
                                if (s.Type == "Workbench")
                                {
                                    _showWorkbenchMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "Greenhouse")
                                {
                                    _showGreenhouseMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "Spaceship")
                                {
                                    // Open Spaceship Menu
                                    _showSpaceshipMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "Colony Depot")
                                {
                                    _showColonyMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "Drill")
                                {
                                    _showDrillMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "Bionic Tech")
                                {
                                    _showBionicTechMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "Radar")
                                {
                                    _showRadarMenu = true;
                                    _interactedStructure = s;
                                    _showInventory = false;
                                }
                                else if (s.Type == "HAB" || s.Type == "HAB Dome")
                                {
                                    EnterHab(s);
                                    break;
                                }
                                else if (s.Type == "WormHole")
                                {
                                    // Teleport Logic
                                    float darkSideX = 1600000; // Chunk ~2083
                                    if (_player.Position.X < 800000)
                                    {
                                        // Go to Dark Side
                                        _player.Position = new Vector2(darkSideX, _player.Position.Y);
                                    }
                                    else
                                    {
                                        // Return Home
                                        _player.Position = new Vector2(0, _player.Position.Y);
                                    }
                                    _showInventory = false;
                                }
                            }
                        }
                        else if (entity is Backpack bp && bp.GetBounds().Contains(mouseWorldPos))
                        {
                             if (bp.GetBounds().Intersects(new Rectangle((int)_player.Position.X - 60, (int)_player.Position.Y - 60, 160, 160)))
                             {
                                 _showLootMenu = true;
                                 _interactedBackpack = bp;
                                 _showInventory = false; // Close player inventory for consistency
                             }
                        }
                    }
                        }

                // Handle Save Button Click
                Rectangle saveBtnRect = new Rectangle(GraphicsDevice.Viewport.Width - 50, GraphicsDevice.Viewport.Height - 50, 40, 40);
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    if (saveBtnRect.Contains(currentMouseState.Position))
                    {
                        SaveGame();
                    }
                }
            }

                
                if (!consumedEKey && currentKeyboardState.IsKeyDown(Keys.E) && !_prevKeyboardState.IsKeyDown(Keys.E))
                {
                    foreach (var crop in _crops)
                    {
                        if (_player.Inventory.RemoveItems(crop.Id, 1))
                        {
                            _player.Eat(100f);
                            _player.AddBuff(crop.HungerBuffReward, crop.OxygenBuffReward, crop.BuffDuration);
                            break;
                        }
                    }
                }


            }

                // Update Structures & Greenhouse passive O2 proximity recharge
                bool nearGreenhouseO2 = false;
                Vector2 playerCenterPos = _player.Position + new Vector2(20, 20);
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s)
                    {
                        s.Update(dt);
                        if (s.Type == "Greenhouse" && Vector2.Distance(playerCenterPos, s.GetCenter()) <= 115f)
                        {
                            nearGreenhouseO2 = true;
                        }
                    }
                }
                _nearGreenhouseO2 = nearGreenhouseO2;
                if (nearGreenhouseO2 && _player.Oxygen < 100f)
                {
                    _player.Oxygen = Math.Min(100f, _player.Oxygen + 16f * dt);
                }

                // Update Drills, Power Grid, and Material Wires
                UpdateAutomation(dt);

                // Update L.A.I.K.A. Suit Quests, XP & Level-Up Banners
                UpdateProgression(dt);

                // Sparse Auto-Respawn Logic (plenty at start, sparse over time)
                UpdateSparseResourceRespawn(dt);

                // Alien Spawning Logic
                bool inCave = _player.Position.Y < -500_000;
                _alienSpawnTimer += dt;
                if (_alienSpawnTimer >= AlienSpawnInterval)
                {
                    _alienSpawnTimer = 0f;
                    TrySpawnRandomAlien(inCave);
                }

            // Update Aliens
                for (int i = _aliens.Count - 1; i >= 0; i--)
                {
                    _aliens[i].Update(dt, _player, _entityManager, _tileMap);
                    if (_aliens[i].IsDead)
                    {
                        // Spawn Electricity Particles
                        Vector2 deathPos = _aliens[i].Position + new Vector2(_aliens[i].Width / 2f, _aliens[i].Height / 2f); // Center of alien
                        int particleCount = _random.Next(8, 13); // 8-12 particles
                        
                        for (int p = 0; p < particleCount; p++)
                        {
                            // Random direction
                            float angle = (float)(_random.NextDouble() * Math.PI * 2);
                            float length = (float)(_random.NextDouble() * 50 + 30); // 30-80 pixels
                            
                            Vector2 direction = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
                            Vector2 endPos = deathPos + direction * length;
                            
                            _electricityParticles.Add(new ElectricityParticle
                            {
                                Start = deathPos,
                                End = endPos,
                                Duration = (float)(_random.NextDouble() * 0.2 + 0.3), // 0.3-0.5 seconds
                                MaxDuration = 0.5f,
                                RandomOffset = Vector2.Zero
                            });
                        }
                        
                        // Loot Drop & XP / Quest kill tracking
                        SpawnAlienLootDrops(_aliens[i]);
                        OnAlienDefeated(_aliens[i]);
                        
                        _aliens.RemoveAt(i);
                    }
                }

            // Update Lasers
            for (int i = _lasers.Count - 1; i >= 0; i--)
            {
                Laser l = _lasers[i];
                l.Duration -= dt;
                _lasers[i] = l; // Update struct in list
                if (l.Duration <= 0)
                {
                    _lasers.RemoveAt(i);
                }
            }

            // Update Electricity Particles
            for (int i = _electricityParticles.Count - 1; i >= 0; i--)
            {
                ElectricityParticle p = _electricityParticles[i];
                p.Duration -= dt;
                // Update random offset for flickering
                p.RandomOffset = new Vector2(
                    (float)(_random.NextDouble() * 4 - 2),
                    (float)(_random.NextDouble() * 4 - 2)
                );
                _electricityParticles[i] = p;
                if (p.Duration <= 0)
                {
                    _electricityParticles.RemoveAt(i);
                }
            }
            }



            // Revamped Build UI, Wire Mode & Edit Mode
            UpdateBuildUI(currentMouseState, currentKeyboardState);



            _prevKeyboardState = currentKeyboardState;
            _prevMouseState = currentMouseState;


            base.Update(gameTime);
            
            // Update Save Animation
            if (_saveAnimationTimer > 0)
            {
                _saveAnimationTimer -= dt;
                if (_saveAnimationTimer < 0) _saveAnimationTimer = 0;
            }
        }

        private void SpawnRandomEntity()
        {
            // Scatter sparse surface respawns outward so the starting area stays sparse and encourages exploration
            for (int i = 0; i < 12; i++)
            {
                float dist = (float)(350 + _random.NextDouble() * 900);
                float angle = (float)(_random.NextDouble() * Math.PI * 2);
                Vector2 origin = _player.Position.Y < -500_000 ? new Vector2(560, 284) : _player.Position;
                Vector2 pos = origin + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * dist;
                pos.X = MathHelper.Clamp((int)(pos.X / 32) * 32, 64, 6272);
                pos.Y = MathHelper.Clamp((int)(pos.Y / 32) * 32, 64, 6272);

                int tx = (int)Math.Floor(pos.X / TileMap.TileSize);
                int ty = (int)Math.Floor(pos.Y / TileMap.TileSize);
                if (_tileMap.GetTile(tx, ty) == 2) continue;

                bool clear = true;
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (Vector2.Distance(entity.Position, pos) < 48)
                    {
                        clear = false;
                        break;
                    }
                }

                if (clear)
                {
                    string type = _random.NextDouble() < 0.7 ? "Rock" : "Crystal";
                    _entityManager.AddEntity(new Entity(pos, type, true, true, true));
                    break;
                }
            }
        }

        private void TrySpawnRandomAlien(bool inCave)
        {
            // Count current living aliens in the current realm
            int currentCount = 0;
            foreach (var a in _aliens)
            {
                if (a.IsDead) continue;
                bool alienInCave = a.Position.Y < -500_000;
                if (alienInCave == inCave)
                {
                    currentCount++;
                }
            }

            int maxAllowed = inCave ? MaxCaveAliens : MaxSurfaceAliens;
            if (currentCount >= maxAllowed) return;

            // Attempt to find a suitable random location around the player
            for (int attempt = 0; attempt < 15; attempt++)
            {
                // Random distance: between 400 and 750 pixels away (periphery / off-screen)
                float dist = (float)(_random.NextDouble() * 350 + 400);
                float angle = (float)(_random.NextDouble() * Math.PI * 2);
                Vector2 candidatePos = _player.Position + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * dist;

                if (!inCave)
                {
                    // Surface bounds check: within map limits [64, 6336]
                    if (candidatePos.X < 64 || candidatePos.X > 6336 || candidatePos.Y < 64 || candidatePos.Y > 6336)
                        continue;

                    // Avoid player's base / spaceship hub (560, 284) and colony depot (1200, 600)
                    if (Vector2.Distance(candidatePos, new Vector2(560, 284)) < 350f)
                        continue;
                    if (Vector2.Distance(candidatePos, new Vector2(1200, 600)) < 250f)
                        continue;

                    // Avoid spawning on crater rim walls (tile 2)
                    int tileX = (int)Math.Floor(candidatePos.X / TileMap.TileSize);
                    int tileY = (int)Math.Floor(candidatePos.Y / TileMap.TileSize);
                    int tileType = _tileMap.GetTile(tileX, tileY);
                    if (tileType == 2) continue;

                    // Check solid entity collision
                    Rectangle candidateRect = new Rectangle((int)candidatePos.X, (int)candidatePos.Y, 128, 64);
                    bool blocked = false;
                    foreach (var entity in _entityManager.GetEntities())
                    {
                        if (entity.IsSolid && candidateRect.Intersects(entity.GetBounds()))
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;

                    _aliens.Add(new Alien(candidatePos, "metro_alien"));
                    break;
                }
                else
                {
                    // Cave room spawn
                    int tileX = (int)Math.Floor(candidatePos.X / TileMap.TileSize);
                    int tileY = (int)Math.Floor(candidatePos.Y / TileMap.TileSize);
                    int tileType = _tileMap.GetTile(tileX, tileY);
                    // Must be floor tile (4), not wall (5), not rope (6), not lava (7)
                    if (tileType != 4) continue;

                    string mobType = _random.NextDouble() < 0.65 ? "the_destroyer" : "metro_alien";
                    int width = mobType == "the_destroyer" ? 64 : 128;
                    int height = 64;
                    Rectangle candidateRect = new Rectangle((int)candidatePos.X, (int)candidatePos.Y, width, height);

                    bool blocked = false;
                    foreach (var entity in _entityManager.GetEntities())
                    {
                        if (entity.IsSolid && candidateRect.Intersects(entity.GetBounds()))
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;

                    _aliens.Add(new Alien(candidatePos, mobType));
                    break;
                }
            }
        }

        private Texture2D GenerateVignetteTexture(int size)
        {
            Texture2D tex = new Texture2D(GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            Vector2 center = new Vector2(size / 2f, size / 2f);
            float maxDist = size / 2f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(center, new Vector2(x, y));
                    // Start fading out towards the edges (alpha 0 at center, 1 at edge)
                    float alpha = MathHelper.Clamp((dist - maxDist * 0.2f) / (maxDist * 0.8f), 0f, 1f);
                    
                    // smoothstep
                    alpha = alpha * alpha * (3f - 2f * alpha);

                    // Pre-multiply alpha for MonoGame
                    byte a = (byte)(alpha * 255);
                    data[y * size + x] = new Color(a, a, a, a);
                }
            }
            tex.SetData(data);
            return tex;
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(Color.Black);

            if (_currentGameState == GameState.StartMenu)
            {
                _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "ANTIGRAVITY MOON", new Vector2(400, 400), Color.White, 8);
                
                // New Colony Button
                Rectangle newGameBtn = new Rectangle(500, 600, 300, 50);
                _spriteBatch.Draw(_pixelTexture, newGameBtn, Color.Green);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "NEW COLONY", new Vector2(newGameBtn.X + 20, newGameBtn.Y + 10), Color.White, 3);
                
                // Load Colony Button
                if (_saveExists)
                {
                    Rectangle loadGameBtn = new Rectangle(500, 670, 300, 50);
                    _spriteBatch.Draw(_pixelTexture, loadGameBtn, Color.Blue);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "LOAD COLONY", new Vector2(loadGameBtn.X + 20, loadGameBtn.Y + 10), Color.White, 3);
                }

                _spriteBatch.End();
                return;
            }

            // Apply Camera Transform
            _spriteBatch.Begin(transformMatrix: _camera.GetViewMatrix(), samplerState: SamplerState.PointClamp);

    // Calculate camera view rectangle for culling (account for zoom)
    float invZoom = 1f / _camera.Zoom;
    int viewHalfW = (int)(GraphicsDevice.Viewport.Width  * 0.5f * invZoom) + TileMap.TileSize;
    int viewHalfH = (int)(GraphicsDevice.Viewport.Height * 0.5f * invZoom) + TileMap.TileSize;
    Rectangle cameraRect = new Rectangle(
        (int)(_camera.Position.X - viewHalfW),
        (int)(_camera.Position.Y - viewHalfH),
        viewHalfW * 2,
        viewHalfH * 2
    );
    if (!_inHab)
    {
        _tileMap.Draw(_spriteBatch, _textures, _pixelTexture, cameraRect, gameTime.TotalGameTime.TotalSeconds);
    }
            
            if (_currentGameState == GameState.Intro)
            {
                 // Draw the spaceship dropping (preserving original aspect ratio)
                 int targetWidth = 384; 
                 int targetHeight = (int)(targetWidth * ((float)_spaceshipTexture.Height / _spaceshipTexture.Width));
                 
                 _spriteBatch.Draw(_spaceshipTexture, new Rectangle((int)_spaceshipPosition.X, (int)_spaceshipPosition.Y, targetWidth, targetHeight), Color.White);
            }
            else if (_currentGameState == GameState.Playing && _inHab)
            {
                Vector2 mouseWorldPos = _camera.ScreenToWorld(new Vector2(Mouse.GetState().X, Mouse.GetState().Y));
                DrawHabInteriorWorld(gameTime, mouseWorldPos);
            }
            else if (_currentGameState == GameState.Playing)
            {
                // Calculate Mouse World Pos for Hover Logic
                Vector2 mouseWorldPos = _camera.ScreenToWorld(new Vector2(Mouse.GetState().X, Mouse.GetState().Y));
                
                // Draw Entities
                foreach (var entity in _entityManager.GetEntities())
                {
                    // Draw Hover Glow in Edit Mode
                    bool isBeingEdited = (_showEditContextMenu && entity == _editTargetStructure);
                    bool isHovered = (entity == _hoveredEditStructure);

                    if (_buildModeState == BuildModeState.Editing && (isHovered || isBeingEdited))
                    {
                        Structure s = entity as Structure;
                        if (s != null)
                        {
                            int w = s.Width > 0 ? s.Width : 32;
                            int h = s.Height > 0 ? s.Height : 32;
                            
                            // Pulse effect for the outline
                            float pulse = 1.0f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 6) * 0.2f;
                            Color glowColor = Color.DeepSkyBlue * pulse;

                            _spriteBatch.Draw(_pixelTexture, new Rectangle((int)s.Position.X - 4, (int)s.Position.Y - 4, w + 8, h + 8), glowColor);
                        }
                    }
                }
                _entityManager.Draw(_spriteBatch, _textures, mouseWorldPos, _tileMap);
                
                // Draw Automation Wires, Wiring Preview, and Drill Overlays
                DrawAutomationWorld(gameTime, mouseWorldPos);
                DrawRadarWorldBeacons(gameTime);
                
                // Draw Greenhouse Exterior Progress
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s && s.Type == "Greenhouse")
                    {
                        int barWidth = 40;
                        int barHeight = 8;
                        int cw = s.Width > 0 ? s.Width : 32;
                        int barX = (int)s.Position.X + (cw / 2) - (barWidth / 2);
                        int barY = (int)s.Position.Y - 15;

                        if (s.PlantedCount > 0 && s.MaxPlantedCount > 0)
                        {
                            // Calculate total progress
                            float totalDuration = s.MaxPlantedCount * s.MaxGrowthTimer;
                            float elapsedDuration = ((s.MaxPlantedCount - s.PlantedCount) * s.MaxGrowthTimer) + s.GrowthTimer;
                            float progress = elapsedDuration / totalDuration;
                            int fillWidth = (int)(barWidth * progress);

                            // Draw Background
                            _spriteBatch.Draw(_pixelTexture, new Rectangle(barX, barY, barWidth, barHeight), Color.DarkGray);
                            // Draw Fill
                            _spriteBatch.Draw(_pixelTexture, new Rectangle(barX, barY, fillWidth, barHeight), Color.Cyan);
                            
                            // Adjust barY for the Ready Text if drawn below
                            barY -= 15; 
                        }

                        if (s.ReadyCount > 0)
                        {
                            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"READY: {s.ReadyCount}", new Vector2(barX - 10, barY), Color.LimeGreen, 1);
                        }
                    }
                }
                
                // Draw Backpacks explicitly if needed, or let EntityManager handle it if we pass textures correctly?
                // EntityManager.Draw iterates and calls entity.Draw(sb, texture, mouse).
                // But EntityManager.Draw takes a Dictionary and tries to find texture by name?
                // Let's check EntityManager.Draw.
                
                // If EntityManager.Draw does:
                // foreach(e) { 
                //    tex = textures.ContainsKey(e.Type.ToLower()) ? textures[e.Type.ToLower()] : pixel;
                //    e.Draw(sb, tex, mouse);
                // }
                // Then we just need to make sure "backpack" is in textures.
                // We added "backpack" to textures in LoadContent.
                // Backpack entity Type is "Backpack". ToLower is "backpack".
                // So EntityManager should handle it correctly now that signatures match.
                
                // Draw Aliens (animated, preserving kids' original art!)
                foreach (var alien in _aliens)
                {
                    string textureKey = alien.Type.ToLower();
                    Texture2D tex = _textures.ContainsKey(textureKey) ? _textures[textureKey] : _pixelTexture;
                    alien.Draw(_spriteBatch, tex, mouseWorldPos, _shadowTexture);
                }

                // Draw Lasers
                foreach (var laser in _lasers)
                {
                    float alpha = laser.Duration / laser.MaxDuration;
                    DrawLine(_spriteBatch, _pixelTexture, laser.Start, laser.End, Color.Cyan * alpha, 2);
                }

                // Draw Electricity Particles
                foreach (var particle in _electricityParticles)
                {
                    float alpha = particle.Duration / particle.MaxDuration;
                    // Apply random offset for flickering effect
                    Vector2 offsetEnd = particle.End + particle.RandomOffset;
                    DrawLine(_spriteBatch, _pixelTexture, particle.Start, offsetEnd, Color.Yellow * alpha, 3);
                }

                _player.Draw(_spriteBatch, _textures.ContainsKey("astronaut") ? _textures["astronaut"] : _pixelTexture, _textures, _shadowTexture, false);

                // --- Cavern world-space shadow and lighting ---
                bool inDarkCaves = _player.Position.Y < -500_000 && _player.Position.Y > -1_500_000;
                if (inDarkCaves)
                {
                    float radius = _player.Inventory.CountItem("Lantern") > 0 ? 300f : 80f;
                    Vector2 playerCenter = _player.Position + new Vector2(20, 20);
                    
                    // Draw circular light mask
                    _spriteBatch.Draw(_lightMaskTexture, 
                        new Rectangle((int)(playerCenter.X - radius), (int)(playerCenter.Y - radius), (int)(radius * 2), (int)(radius * 2)), 
                        Color.White);
                    
                    // Draw four black cover rectangles outside the light circle to block light leakage
                    // Left
                    _spriteBatch.Draw(_pixelTexture, 
                        new Rectangle(cameraRect.Left, cameraRect.Top, (int)(playerCenter.X - radius - cameraRect.Left), cameraRect.Height), 
                        Color.Black);
                    // Right
                    _spriteBatch.Draw(_pixelTexture, 
                        new Rectangle((int)(playerCenter.X + radius), cameraRect.Top, (int)(cameraRect.Right - (playerCenter.X + radius)), cameraRect.Height), 
                        Color.Black);
                    // Top
                    _spriteBatch.Draw(_pixelTexture, 
                        new Rectangle((int)(playerCenter.X - radius), cameraRect.Top, (int)(radius * 2), (int)(playerCenter.Y - radius - cameraRect.Top)), 
                        Color.Black);
                    // Bottom
                    _spriteBatch.Draw(_pixelTexture, 
                        new Rectangle((int)(playerCenter.X - radius), (int)(playerCenter.Y + radius), (int)(radius * 2), (int)(cameraRect.Bottom - (playerCenter.Y + radius))), 
                        Color.Black);
                }
                else if (_player.Position.Y < -500_000)
                {
                    _spriteBatch.Draw(_pixelTexture, cameraRect, Color.Black * 0.4f); // Simple darkness overlay for other caverns
                }
            }

            _spriteBatch.End();

            if (_currentGameState == GameState.Playing)
            {
                // Draw UI (Inventory) separately without camera transform (Screen Space)
                _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            
            // === QUICKBAR (visible on HUD when modal window is closed) ===
            if (!_showInventory)
            {
                DrawQuickbar(gameTime);
            }

            // === CONSOLIDATED MODAL (Character Tab & Inventory Tab) ===
            if (_showInventory)
            {
                DrawConsolidatedModal(gameTime);
            }


            // Draw Health Bar
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HEALTH", new Vector2(20, 20), Color.White, 2);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(20, 50, 400, 40), Color.Gray);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(20, 50, (int)(_player.Health * 4), 40), Color.Green);

            // Draw Hunger Bar
            int hBuff = _player.GetTotalHungerBuff();
            string hText = hBuff > 0 ? $"HUNGER (+{hBuff}% SLOWER)" : "HUNGER";
            Color hColor = hBuff > 0 ? Color.LimeGreen : Color.White;
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, hText, new Vector2(20, 100), hColor, 2);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(20, 130, 400, 40), Color.Gray);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(20, 130, (int)(_player.Hunger * 4), 40), Color.Orange);

                // Draw Vignettes
                if (_vignetteTexture != null)
                {
                    // Draw red health vignette overlay based on missing health
                    float healthPercent = _player.Health / 100f; // max health 100
                    if (healthPercent < 1.0f)
                    {
                        float healthAlpha = (1.0f - healthPercent) * 0.9f; // intensify as it gets lower
                        if (healthPercent < 0.2f)
                        {
                            // pulse strongly when very low
                            float pulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.2f;
                            healthAlpha *= pulse;
                        }
                        _spriteBatch.Draw(_vignetteTexture, GraphicsDevice.Viewport.Bounds, Color.Red * healthAlpha);
                    }

                    // Oxygen and Hunger danger pulse
                    float danger = 0f;
                    if (_player.Oxygen < 20) danger = Math.Max(danger, (20 - _player.Oxygen) / 20f);
                    if (_player.Hunger < 20) danger = Math.Max(danger, (20 - _player.Hunger) / 20f);

                    if (danger > 0)
                    {
                        // Pulse
                        float pulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.2f;
                        float alpha = danger * pulse;
                        _spriteBatch.Draw(_vignetteTexture, GraphicsDevice.Viewport.Bounds, Color.White * alpha);
                    }
                }
            // Draw Oxygen Bar
            int oBuff = _player.GetTotalOxygenBuff();
            bool habO2Linked = _inHab && IsHabConnectedToGreenhouse();
            string oText = _inHab
                ? (habO2Linked ? (_player.Oxygen < 99.5f ? "OXYJIN (GREENHOUSE LINK - CHARGING)" : "OXYJIN (GREENHOUSE LINK - FULL)") : "OXYJIN (HAB - SAFE)")
                : (_nearGreenhouseO2 ? (_player.Oxygen < 99.5f ? "OXYJIN (GREENHOUSE - CHARGING)" : "OXYJIN (GREENHOUSE - FULL)")
                : (oBuff > 0 ? $"OXYJIN (+{oBuff}% SLOWER)" : "OXYJIN"));
            Color oColor = (_inHab || _nearGreenhouseO2) ? (habO2Linked || _nearGreenhouseO2 ? Color.LimeGreen : Color.Cyan) : (oBuff > 0 ? Color.LimeGreen : Color.White);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, oText, new Vector2(20, 180), oColor, 2);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(20, 210, 400, 40), Color.Gray);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(20, 210, (int)(_player.Oxygen * 4), 40), (habO2Linked || _nearGreenhouseO2) ? Color.MediumSpringGreen : (_inHab ? Color.DeepSkyBlue : Color.CornflowerBlue));

            if (_inHab)
            {
                DrawHabScreenUI(gameTime);
            }
            else
            {
                // Draw Control Labels (Centered)
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS B TO BUILD", new Vector2(GraphicsDevice.Viewport.Width / 2 - 140, 20), Color.White, 2);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS I FOR INVENTORY", new Vector2(GraphicsDevice.Viewport.Width / 2 - 140, 60), Color.White, 2);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "SCROLL / Z X TO ZOOM", new Vector2(GraphicsDevice.Viewport.Width / 2 - 140, 100), Color.Gray, 2);

                // Transition Prompts (Screen Space Center)
                int drawTileX = (int)Math.Floor(_player.Position.X / TileMap.TileSize);
                int drawTileY = (int)Math.Floor(_player.Position.Y / TileMap.TileSize);
                
                bool nearPromptEntrance = false;
                bool nearPromptExit = false;
                
                for (int dx = -2; dx <= 2; dx++)
                {
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int tile = _tileMap.GetTile(drawTileX + dx, drawTileY + dy);
                        if (tile == 3) nearPromptEntrance = true;
                        if (tile == 6) nearPromptExit = true;
                    }
                }

                if (nearPromptEntrance)
                {
                    float promptPulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.2f;
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS E TO ENTER CAVE", 
                        new Vector2(GraphicsDevice.Viewport.Width / 2 - 150, GraphicsDevice.Viewport.Height / 2 - 80), 
                        Color.Yellow * promptPulse, 2);
                }
                else if (nearPromptExit)
                {
                    float promptPulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.2f;
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS E TO CLIMB TO SURFACE", 
                        new Vector2(GraphicsDevice.Viewport.Width / 2 - 190, GraphicsDevice.Viewport.Height / 2 - 80), 
                        Color.Yellow * promptPulse, 2);
                }
                else if (FindNearbyHab() != null && !_showInventory && !_showWorkbenchMenu && !_showGreenhouseMenu && !_showSpaceshipMenu && !_showColonyMenu && !_showDrillMenu && !_showBionicTechMenu && _buildModeState == BuildModeState.None)
                {
                    float promptPulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.2f;
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS E OR CLICK TO ENTER HAB",
                        new Vector2(GraphicsDevice.Viewport.Width / 2 - 190, GraphicsDevice.Viewport.Height / 2 - 80),
                        Color.Cyan * promptPulse, 2);
                }
            }

            // --- Cavern Screen-Space Overlay ---
            if (_player.Position.Y < -500_000)
            {
                Color vignetteColor = Color.Transparent;
                string labelText = "";
                
                if (_player.Position.Y < -3_500_000) // Radioactive Caves
                {
                    vignetteColor = new Color(50, 255, 50) * 0.3f; // LimeGreen
                    labelText = "RADIOACTIVE WASTES  -  CRITICAL RADIATION LEVELS!";
                }
                else if (_player.Position.Y < -2_500_000) // Volcanic Caves
                {
                    vignetteColor = new Color(255, 50, 0) * 0.35f; // OrangeRed
                    labelText = "VOLCANIC CAVERNS  -  EXTREME HEAT & LAVA!";
                }
                else if (_player.Position.Y < -1_500_000) // Ice Caves
                {
                    vignetteColor = new Color(0, 150, 255) * 0.35f; // Ice Blue
                    labelText = "FROZEN ICE CAVERNS  -  HAZARDOUS TEMPERATURES!";
                }
                else // Dark Caves
                {
                    vignetteColor = Color.Black * 0.5f;
                    labelText = "DARK CAVERNS  -  ILLUMINATING GEAR RECOMMENDED!";
                }

                // Draw Vignette
                if (_vignetteTexture != null && vignetteColor != Color.Transparent)
                {
                    _spriteBatch.Draw(_vignetteTexture, GraphicsDevice.Viewport.Bounds, vignetteColor);
                }

                // Draw Biome Label (Centered at bottom of screen)
                float labelPulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 3) * 0.2f;
                int charWidth = 12; // approximate character width at scale 2
                int totalTextWidth = labelText.Length * charWidth;
                int labelX = Math.Max(20, (GraphicsDevice.Viewport.Width - totalTextWidth) / 2);
                int labelY = GraphicsDevice.Viewport.Height - 80;
                
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, labelText,
                    new Vector2(labelX, labelY),
                    new Color((int)(255 * labelPulse), (int)(255 * labelPulse), (int)(255 * labelPulse)), 2);
            }

            // Draw Menus
            if (_showWorkbenchMenu)
            {
                // Background (Centered)
                int wbWidth = Math.Min(GraphicsDevice.Viewport.Width - 40, 600);
                int wbHeight = 400;
                Rectangle menuRect = new Rectangle((GraphicsDevice.Viewport.Width - wbWidth) / 2, (GraphicsDevice.Viewport.Height - wbHeight) / 2, wbWidth, wbHeight);
                _spriteBatch.Draw(_pixelTexture, menuRect, new Color(26, 30, 42));
                DrawBorder(menuRect, new Color(70, 130, 220), 2);
                
                // Close Button
                Rectangle closeBtn = new Rectangle(menuRect.Right - 40, menuRect.Top + 10, 30, 30);
                _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 8, closeBtn.Y + 6), Color.White, 2);
                
                // Title
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "WORKBENCH", new Vector2(menuRect.X + 24, menuRect.Top + 20), Color.White, 3);
                int wbDrills = GetConnectedDrillsForBench(_interactedStructure).Count;
                if (wbDrills > 0)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"[+{wbDrills} WIRED DRILL]", new Vector2(menuRect.X + 240, menuRect.Top + 28), Color.Gold, 1.5f);
                }

                // Row 0: Bag (left) & Heat Shield (right)
                Rectangle bagRect = new Rectangle(menuRect.X + 30, menuRect.Top + 75, 260, 60);
                Rectangle heatRect = new Rectangle(menuRect.X + 330, menuRect.Top + 75, 260, 60);

                // Row 1: Lantern (left) & Rad Shield (right)
                Rectangle lanternRect = new Rectangle(menuRect.X + 30, menuRect.Top + 145, 260, 60);
                Rectangle radRect = new Rectangle(menuRect.X + 330, menuRect.Top + 145, 260, 60);

                // Row 2: Pulse Laser (left) & Reinforced Suit (right)
                Rectangle pulseLaserRect = new Rectangle(menuRect.X + 30, menuRect.Top + 215, 260, 60);
                Rectangle reinfSuitRect = new Rectangle(menuRect.X + 330, menuRect.Top + 215, 260, 60);

                // Row 3: Plasma Laser (left) & Radiation Suit (right)
                Rectangle plasmaLaserRect = new Rectangle(menuRect.X + 30, menuRect.Top + 285, 260, 60);
                Rectangle radSuitRect = new Rectangle(menuRect.X + 330, menuRect.Top + 285, 260, 60);

                // 1. Space Bag
                if (_player.Inventory.UpgradeLevel < 2)
                {
                    int bagCost = _player.Inventory.UpgradeLevel == 0 ? 10 : 20;
                    string costText = $"{bagCost} CRYSTAL";
                    bool canUpgrade = CountAvailableMaterial(_interactedStructure, "Crystal") >= bagCost;
                    string bagBtnTitle = _player.Inventory.UpgradeLevel == 0 ? "CRAFT SPACE BAG" : "UPGRADE SPACE BAG";
                    _spriteBatch.Draw(_pixelTexture, bagRect, canUpgrade ? Color.Blue : Color.Gray);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, bagBtnTitle, new Vector2(bagRect.X + 10, bagRect.Y + 12), Color.White, 1.5f);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, costText, new Vector2(bagRect.X + 10, bagRect.Y + 36), canUpgrade ? Color.White : Color.Red, 1.2f);
                }
                else
                {
                    _spriteBatch.Draw(_pixelTexture, bagRect, Color.DarkGoldenrod);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "BAG AT MAX LVL", new Vector2(bagRect.X + 10, bagRect.Y + 20), Color.Gold, 1.5f);
                }

                // 2. Heat Shield
                bool canCraftHeat = CountAvailableMaterial(_interactedStructure, "Rock") >= 10 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 10 && CountAvailableMaterial(_interactedStructure, "Metal") >= 5;
                _spriteBatch.Draw(_pixelTexture, heatRect, canCraftHeat ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT HEAT SHIELD", new Vector2(heatRect.X + 10, heatRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "10 R, 10 C, 5 M", new Vector2(heatRect.X + 10, heatRect.Y + 36), canCraftHeat ? Color.White : Color.Red, 1.2f);

                // 3. Lantern
                bool canCraftLantern = CountAvailableMaterial(_interactedStructure, "Rock") >= 5 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 5;
                _spriteBatch.Draw(_pixelTexture, lanternRect, canCraftLantern ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT LANTERN", new Vector2(lanternRect.X + 10, lanternRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "5 ROCK, 5 CRYSTAL", new Vector2(lanternRect.X + 10, lanternRect.Y + 36), canCraftLantern ? Color.White : Color.Red, 1.2f);

                // 4. Rad Shield
                bool canCraftRad = CountAvailableMaterial(_interactedStructure, "Rock") >= 15 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 15 && CountAvailableMaterial(_interactedStructure, "Metal") >= 8;
                _spriteBatch.Draw(_pixelTexture, radRect, canCraftRad ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT RAD SHIELD", new Vector2(radRect.X + 10, radRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "15 R, 15 C, 8 M", new Vector2(radRect.X + 10, radRect.Y + 36), canCraftRad ? Color.White : Color.Red, 1.2f);

                // 5. Pulse Laser
                bool canCraftPulse = CountAvailableMaterial(_interactedStructure, "Rock") >= 10 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 10 && CountAvailableMaterial(_interactedStructure, "Metal") >= 10;
                _spriteBatch.Draw(_pixelTexture, pulseLaserRect, canCraftPulse ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT PULSE LASER", new Vector2(pulseLaserRect.X + 10, pulseLaserRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "10 R, 10 C, 10 M", new Vector2(pulseLaserRect.X + 10, pulseLaserRect.Y + 36), canCraftPulse ? Color.White : Color.Red, 1.2f);

                // 6. Reinforced Suit
                bool canCraftReinfSuit = CountAvailableMaterial(_interactedStructure, "Rock") >= 15 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 10 && CountAvailableMaterial(_interactedStructure, "Metal") >= 15;
                _spriteBatch.Draw(_pixelTexture, reinfSuitRect, canCraftReinfSuit ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT REINF SUIT", new Vector2(reinfSuitRect.X + 10, reinfSuitRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "15 R, 10 C, 15 M", new Vector2(reinfSuitRect.X + 10, reinfSuitRect.Y + 36), canCraftReinfSuit ? Color.White : Color.Red, 1.2f);

                // 7. Plasma Laser
                bool canCraftPlasma = CountAvailableMaterial(_interactedStructure, "Crystal") >= 15 && CountAvailableMaterial(_interactedStructure, "Metal") >= 15 && CountAvailableMaterial(_interactedStructure, "Volcanic Ore") >= 5;
                _spriteBatch.Draw(_pixelTexture, plasmaLaserRect, canCraftPlasma ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT PLASMA LASER", new Vector2(plasmaLaserRect.X + 10, plasmaLaserRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "15 C, 15 M, 5 VOLC", new Vector2(plasmaLaserRect.X + 10, plasmaLaserRect.Y + 36), canCraftPlasma ? Color.White : Color.Red, 1.2f);

                // 8. Radiation Suit
                bool canCraftRadSuit = CountAvailableMaterial(_interactedStructure, "Crystal") >= 15 && CountAvailableMaterial(_interactedStructure, "Metal") >= 20 && CountAvailableMaterial(_interactedStructure, "Radioactive Slag") >= 5;
                _spriteBatch.Draw(_pixelTexture, radSuitRect, canCraftRadSuit ? Color.Blue : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CRAFT RAD SUIT", new Vector2(radSuitRect.X + 10, radSuitRect.Y + 12), Color.White, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "15 C, 20 M, 5 SLAG", new Vector2(radSuitRect.X + 10, radSuitRect.Y + 36), canCraftRadSuit ? Color.White : Color.Red, 1.2f);
            }
            else if (_showGreenhouseMenu)
            {
                // Background
                int menuWidth = Math.Min(GraphicsDevice.Viewport.Width - 40, 600);
                int menuHeight = Math.Min(GraphicsDevice.Viewport.Height - 40, 200 + (_crops.Count * 80) + 120);
                Rectangle menuRect = new Rectangle((GraphicsDevice.Viewport.Width - menuWidth) / 2, (GraphicsDevice.Viewport.Height - menuHeight) / 2, menuWidth, menuHeight);
                _spriteBatch.Draw(_pixelTexture, menuRect, Color.DarkGreen);
                
                // Close Button
                _spriteBatch.Draw(_pixelTexture, new Rectangle(menuRect.Right - 40, menuRect.Top + 10, 30, 30), Color.Red);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(menuRect.Right - 32, menuRect.Top + 18), Color.White, 2);

                // Title
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "GREENHOUSE", new Vector2(menuRect.X + 20, menuRect.Top + 20), Color.White, 4);

                // Dynamic Crop Buttons
                int cropIndex = 0;
                int startYOffset = 100;
                int buttonSpacing = 80;

                foreach (var crop in _crops)
                {
                    bool canAfford = true;
                    foreach (var cost in crop.Costs)
                    {
                        if (_player.Inventory.CountItem(cost.Key) < cost.Value)
                        {
                            canAfford = false;
                            break;
                        }
                    }

                    Color plantColor = canAfford ? crop.GetFallbackColor() : Color.Gray;
                    Rectangle plantBtnRect = new Rectangle(menuRect.X + 50, menuRect.Top + startYOffset + (cropIndex * buttonSpacing), 300, 60);
                    
                    _spriteBatch.Draw(_pixelTexture, plantBtnRect, plantColor);
                    
                    // Determine text color for contrast 
                    Color textColor = Color.Black; 
                    if (!canAfford) textColor = Color.DarkGray; // Dim if cannot afford
                    
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"PLANT {crop.Name.ToUpper()}", new Vector2(plantBtnRect.X + 10, plantBtnRect.Y + 20), textColor, 2);
                    
                    // Draw Costs
                    int offsetX = 0;
                    foreach (var cost in crop.Costs)
                    {
                        string costTextureKey = cost.Key.ToLower();
                        if (_textures.ContainsKey(costTextureKey))
                        {
                            _spriteBatch.Draw(_textures[costTextureKey], new Rectangle(plantBtnRect.Right + 10 + offsetX, plantBtnRect.Y, 40, 40), Color.White);
                            Color costColor = _player.Inventory.CountItem(cost.Key) >= cost.Value ? Color.White : Color.Red;
                            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"x{cost.Value}", new Vector2(plantBtnRect.Right + 60 + offsetX, plantBtnRect.Y + 10), costColor, 2);
                            offsetX += 100; // Space for next item icon + text
                        }
                    }

                    cropIndex++;
                }

                // Harvest Button & Refill O2 Button
                int harvestYOffset = startYOffset + (_crops.Count * buttonSpacing) + 20;
                Color harvestColor = (_interactedStructure != null && _interactedStructure.IsReadyToHarvest) ? Color.Green : Color.Gray;
                Rectangle harvestBtnRect = new Rectangle(menuRect.X + 50, menuRect.Top + harvestYOffset, 300, 60);
                _spriteBatch.Draw(_pixelTexture, harvestBtnRect, harvestColor);
                
                string harvestText = _interactedStructure != null && _interactedStructure.ReadyCount > 0 ? $"HARVEST ({_interactedStructure.ReadyCount})" : "HARVEST";
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, harvestText, new Vector2(harvestBtnRect.X + 10, harvestBtnRect.Y + 20), Color.Black, 2);

                Rectangle refillO2BtnRect = new Rectangle(menuRect.X + 370, menuRect.Top + harvestYOffset, 190, 60);
                _spriteBatch.Draw(_pixelTexture, refillO2BtnRect, Color.Cyan);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "REFILL O2", new Vector2(refillO2BtnRect.X + 26, refillO2BtnRect.Y + 12), Color.Black, 1.8f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "(PLANT AIR)", new Vector2(refillO2BtnRect.X + 34, refillO2BtnRect.Y + 36), Color.DarkSlateGray, 1.2f);

                // Growth Timer and Planted Count
                if (_interactedStructure != null)
                {
                    int textYOffset = harvestYOffset + 80;
                    if (_interactedStructure.IsGrowing)
                    {
                        string timerText = "GROWING: " + ((int)(_interactedStructure.MaxGrowthTimer - _interactedStructure.GrowthTimer)).ToString() + "S";
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, timerText, new Vector2(menuRect.X + 50, menuRect.Top + textYOffset), Color.White, 2);
                    }
                    if (_interactedStructure.PlantedCount > 0)
                    {
                         PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"PLANTED: {_interactedStructure.PlantedCount}", new Vector2(menuRect.X + 50, menuRect.Top + textYOffset + 40), Color.Cyan, 2);
                    }
                }
            }

            // Draw Drill Console, Bionic Tech Bench, Revamped Build UI & Status Toast
            DrawDrillMenu(gameTime);
            DrawBionicTechMenu(gameTime);
            DrawBuildUI(gameTime);
            DrawStatusToast(gameTime);

            // Draw Edit Mode Context Menu
            if (_showEditContextMenu)
            {
                _spriteBatch.Draw(_pixelTexture, new Rectangle((int)_editContextMenuPos.X, (int)_editContextMenuPos.Y, 80, 50), Color.White);
                
                // Move Option
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "MOVE", new Vector2(_editContextMenuPos.X + 5, _editContextMenuPos.Y + 5), Color.Black, 1);
                
                // Delete Option
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "DELETE", new Vector2(_editContextMenuPos.X + 5, _editContextMenuPos.Y + 25), Color.Red, 1);
            }

            // Draw Spaceship Menu (Crashed ship — repair contributions only; sleep/O2 moved to HAB!)
            if (_showSpaceshipMenu)
            {
                int menuWidth = 360;
                int menuHeight = 360;
                int menuX = (GraphicsDevice.Viewport.Width - menuWidth) / 2;
                int menuY = (GraphicsDevice.Viewport.Height - menuHeight) / 2;
                
                // Background
                _spriteBatch.Draw(_pixelTexture, new Rectangle(menuX, menuY, menuWidth, menuHeight), Color.DarkGray);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(menuX + 5, menuY + 5, menuWidth - 10, menuHeight - 10), Color.Black);
                
                // Title
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "SPACESHIP", new Vector2(menuX + 108, menuY + 18), Color.White, 2);
                
                // Exit Button
                Rectangle exitBtn = new Rectangle(menuX + menuWidth - 50, menuY + 10, 40, 40);
                _spriteBatch.Draw(_pixelTexture, exitBtn, Color.Red);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(exitBtn.X + 12, exitBtn.Y + 10), Color.White, 2);

                // Status Note
                int shipStage = _interactedStructure != null ? _interactedStructure.RepairStage : 1;
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                    shipStage >= 4 ? "STATUS: SYSTEMS ONLINE" : "CRASHED - LIFE SUPPORT OFFLINE",
                    new Vector2(menuX + 42, menuY + 58), shipStage >= 4 ? Color.LimeGreen : Color.OrangeRed, 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HAB: BED & STORAGE | GREENHOUSE: O2",
                    new Vector2(menuX + 26, menuY + 82), Color.CornflowerBlue, 1.15f);
                
                // Upgrade Section
                if (_interactedStructure != null)
                {
                    int stage = _interactedStructure.RepairStage;
                    
                    if (stage >= 4)
                    {
                        // Fully repaired!
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "SHIP FULLY RESTORED!", new Vector2(menuX + 52, menuY + 165), Color.Cyan, 2);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "READY FOR LAUNCH", new Vector2(menuX + 72, menuY + 198), Color.LimeGreen, 2);
                    }
                    else
                    {
                        // Get costs for current stage
                        var costs = GetSpaceshipUpgradeCosts(stage);
                        string[] stageNames = { "INITIAL REPAIR", "HULL REBUILD", "ENGINE RESTORE", "FULL RESTORATION" };
                        string stageName = stage < stageNames.Length ? stageNames[stage] : "UPGRADE";
                        
                        // Check if player has anything to contribute
                        bool hasAnythingToGive = false;
                        if (costs != null)
                        {
                            foreach (var cost in costs)
                            {
                                int contributed = _interactedStructure.GetContributed(cost.Key);
                                int have = _player.Inventory.CountItem(cost.Key);
                                if (have > 0 && contributed < cost.Value) { hasAnythingToGive = true; break; }
                            }
                        }
                        
                        Rectangle upgradeBtn = new Rectangle(menuX + 55, menuY + 125, 250, 40);
                        _spriteBatch.Draw(_pixelTexture, upgradeBtn, hasAnythingToGive ? Color.Green : Color.Gray);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CONTRIBUTE", new Vector2(upgradeBtn.X + 70, upgradeBtn.Y + 12), Color.Black, 1.8f);
                        
                        // Stage name
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, stageName, new Vector2(menuX + 95, menuY + 176), Color.Yellow, 1.2f);
                        
                        // Draw costs with contributed/needed and progress bars
                        int costY = menuY + 205;
                        if (costs != null)
                        {
                            foreach (var cost in costs)
                            {
                                int contributed = _interactedStructure.GetContributed(cost.Key);
                                bool fulfilled = contributed >= cost.Value;
                                Color costColor = fulfilled ? Color.LimeGreen : Color.Orange;
                                string costStr = $"{cost.Key.ToUpper()}: {contributed}/{cost.Value}";
                                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, costStr, new Vector2(menuX + 60, costY - 10), costColor, 1.8f);
                                
                                // Progress bar
                                int barWidth = 230;
                                int barHeight = 6;
                                float progress = Math.Min(1f, (float)contributed / cost.Value);
                                _spriteBatch.Draw(_pixelTexture, new Rectangle(menuX + 60, costY + 16, barWidth, barHeight), Color.DarkGray);
                                _spriteBatch.Draw(_pixelTexture, new Rectangle(menuX + 60, costY + 16, (int)(barWidth * progress), barHeight), fulfilled ? Color.LimeGreen : Color.Orange);
                                
                                costY += 34;
                            }
                        }
                        
                        // Stage indicator
                        string progressStr = $"STAGE {stage}/4";
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, progressStr, new Vector2(menuX + 125, menuY + menuHeight - 30), Color.Yellow, 1.8f);
                    }
                }
            }
            // Draw Colony Menu
            if (_showColonyMenu)
            {
                int colWidth = 350;
                int colHeight = 300;
                int colX = (GraphicsDevice.Viewport.Width - colWidth) / 2;
                int colY = (GraphicsDevice.Viewport.Height - colHeight) / 2;
                
                // Outer background (Silver/DarkGray border, Black inner)
                _spriteBatch.Draw(_pixelTexture, new Rectangle(colX, colY, colWidth, colHeight), Color.DarkGray);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(colX + 5, colY + 5, colWidth - 10, colHeight - 10), Color.Black);
                
                // Title
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COLONY DEPOT", new Vector2(colX + 80, colY + 20), Color.White, 2);
                
                // Exit button
                Rectangle exitBtn = new Rectangle(colX + 300, colY + 10, 40, 40);
                _spriteBatch.Draw(_pixelTexture, exitBtn, Color.Red);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(exitBtn.X + 12, exitBtn.Y + 10), Color.White, 2);
                
                if (_interactedStructure != null)
                {
                    int stage = _interactedStructure.RepairStage;
                    
                    if (stage >= 3)
                    {
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COLONY FULLY BUILT!", new Vector2(colX + 50, colY + 100), Color.Cyan, 2);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HAB DOME, REACTOR,", new Vector2(colX + 60, colY + 140), Color.LimeGreen, 1.5f);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "& DEFENSE NODE ONLINE", new Vector2(colX + 45, colY + 170), Color.LimeGreen, 1.5f);
                    }
                    else
                    {
                        var costs = GetColonyUpgradeCosts(stage);
                        string[] stageNames = { "PROJECT: HAB DOME", "PROJECT: REACTOR", "PROJECT: DEFENSE NODE" };
                        string stageName = stage < stageNames.Length ? stageNames[stage] : "UPGRADE";
                        
                        // Check if player has anything to contribute
                        bool hasAnythingToGive = false;
                        if (costs != null)
                        {
                            foreach (var cost in costs)
                            {
                                int contributed = _interactedStructure.GetContributed(cost.Key);
                                int have = _player.Inventory.CountItem(cost.Key);
                                if (have > 0 && contributed < cost.Value) { hasAnythingToGive = true; break; }
                            }
                        }
                        
                        // Upgrade Button
                        Rectangle upgradeBtn = new Rectangle(colX + 50, colY + 120, 250, 40);
                        _spriteBatch.Draw(_pixelTexture, upgradeBtn, hasAnythingToGive ? Color.Green : Color.Gray);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CONTRIBUTE", new Vector2(upgradeBtn.X + 70, upgradeBtn.Y + 12), Color.Black, 1.8f);
                        
                        // Project name
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, stageName, new Vector2(colX + 50, colY + 80), Color.Yellow, 1.5f);
                        
                        // Draw costs list
                        int costY = colY + 180;
                        if (costs != null)
                        {
                            int idx = 0;
                            foreach (var cost in costs)
                            {
                                int contributed = _interactedStructure.GetContributed(cost.Key);
                                bool fulfilled = contributed >= cost.Value;
                                Color costColor = fulfilled ? Color.LimeGreen : Color.Orange;
                                string costStr = $"{cost.Key}: {contributed}/{cost.Value}";
                                
                                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, costStr, new Vector2(colX + 50, costY + idx * 22), costColor, 1.2f);
                                idx++;
                            }
                        }
                        
                        // Stage progress
                        string progressStr = $"PROJECT {stage + 1}/3";
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, progressStr, new Vector2(colX + 115, colY + colHeight - 35), Color.Cyan, 1.5f);
                    }
                }
            }
            // Draw Contribution Popup (on top of spaceship menu)
            if (_showContributePopup && _interactedStructure != null)
            {
                int popW = 380;
                int popH = 60 + _contributeMaterialKeys.Count * 65 + 60;
                int popX = (GraphicsDevice.Viewport.Width - popW) / 2;
                int popY = (GraphicsDevice.Viewport.Height - popH) / 2;
                
                // Background
                _spriteBatch.Draw(_pixelTexture, new Rectangle(popX - 2, popY - 2, popW + 4, popH + 4), Color.White);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(popX, popY, popW, popH), new Color(20, 20, 30));
                
                // Title
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CONTRIBUTE MATERIALS", new Vector2(popX + 40, popY + 15), Color.Cyan, 2);
                
                var upgradeCosts = GetUpgradeCostsForStructure(_interactedStructure);
                
                for (int i = 0; i < _contributeMaterialKeys.Count; i++)
                {
                    string mat = _contributeMaterialKeys[i];
                    int labelY = popY + 55 + i * 65;
                    int controlY = labelY + 18;
                    
                    int have = _player.Inventory.CountItem(mat);
                    int alreadyContributed = _interactedStructure.GetContributed(mat);
                    int needed = (upgradeCosts != null && upgradeCosts.ContainsKey(mat)) ? upgradeCosts[mat] : 0;
                    int stillNeeded = needed - alreadyContributed;
                    
                    // Material name + info on same line
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, mat.ToUpper(), new Vector2(popX + 30, labelY - 10), Color.White, 2);
                    string infoStr = $"HAVE {have}  NEED {Math.Max(stillNeeded, 0)}";
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, infoStr, new Vector2(popX + 180, labelY + 3), Color.Gray, 1);
                    
                    // Minus button
                    Rectangle minusBtn = new Rectangle(popX + 30, controlY, 35, 30);
                    _spriteBatch.Draw(_pixelTexture, minusBtn, Color.DarkRed);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "-", new Vector2(minusBtn.X + 12, minusBtn.Y + 6), Color.White, 2);
                    
                    // Number input field
                    Rectangle numField = new Rectangle(popX + 75, controlY, 225, 30);
                    bool isFocused = (_contributeFocusedField == i);
                    _spriteBatch.Draw(_pixelTexture, numField, isFocused ? new Color(60, 60, 80) : new Color(40, 40, 50));
                    // Border for focused field
                    if (isFocused)
                    {
                        _spriteBatch.Draw(_pixelTexture, new Rectangle(numField.X - 1, numField.Y - 1, numField.Width + 2, 1), Color.Cyan);
                        _spriteBatch.Draw(_pixelTexture, new Rectangle(numField.X - 1, numField.Y + numField.Height, numField.Width + 2, 1), Color.Cyan);
                        _spriteBatch.Draw(_pixelTexture, new Rectangle(numField.X - 1, numField.Y, 1, numField.Height), Color.Cyan);
                        _spriteBatch.Draw(_pixelTexture, new Rectangle(numField.X + numField.Width, numField.Y, 1, numField.Height), Color.Cyan);
                    }
                    
                    string displayNum = isFocused ? _contributeTypingBuffer : _contributeAmounts[mat].ToString();
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, displayNum, new Vector2(numField.X + 10, numField.Y + 6), Color.White, 2);
                    
                    // Plus button
                    Rectangle plusBtn = new Rectangle(popX + 310, controlY, 35, 30);
                    _spriteBatch.Draw(_pixelTexture, plusBtn, Color.DarkGreen);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "+", new Vector2(plusBtn.X + 10, plusBtn.Y + 6), Color.White, 2);
                }
                
                // Confirm button
                Rectangle confirmBtn = new Rectangle(popX + 30, popY + popH - 55, 140, 40);
                _spriteBatch.Draw(_pixelTexture, confirmBtn, Color.Green);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CONFIRM", new Vector2(confirmBtn.X + 20, confirmBtn.Y + 10), Color.Black, 2);
                
                // Cancel button
                Rectangle cancelBtn = new Rectangle(popX + 210, popY + popH - 55, 140, 40);
                _spriteBatch.Draw(_pixelTexture, cancelBtn, Color.DarkRed);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CANCEL", new Vector2(cancelBtn.X + 25, cancelBtn.Y + 10), Color.White, 2);
            }

            // Draw Loot Menu
            if (_showLootMenu && _interactedBackpack != null)
            {
                // Draw Backpack Inventory
                _interactedBackpack.Storage.Draw(_spriteBatch, _pixelTexture, _textures, new Vector2(GraphicsDevice.Viewport.Width / 2 - 200, GraphicsDevice.Viewport.Height / 2 - 150));
                
                // Draw Title
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "LOOT BACKPACK", new Vector2(GraphicsDevice.Viewport.Width / 2 - 100, GraphicsDevice.Viewport.Height / 2 - 200), Color.White, 2);
                
                // Draw "COLLECT ALL" Button
                Rectangle collectAllBtn = new Rectangle(GraphicsDevice.Viewport.Width / 2 + 220, GraphicsDevice.Viewport.Height / 2 - 150, 150, 40);
                
                // Check if player has space for all items by simulating the transfer
                bool canCollectAll = true;
                Inventory tempInv = _player.Inventory.Clone();
                
                for (int y = 0; y < _interactedBackpack.Storage.Rows && canCollectAll; y++)
                {
                    for (int x = 0; x < _interactedBackpack.Storage.Cols && canCollectAll; x++)
                    {
                        string item = _interactedBackpack.Storage.GetItem(x, y);
                        if (item != null)
                        {
                            int count = _interactedBackpack.Storage.GetItemCount(x, y);
                            for (int i = 0; i < count; i++)
                            {
                                if (!tempInv.AddItem(item))
                                {
                                    canCollectAll = false;
                                    break;
                                }
                            }
                        }
                    }
                }
                Color btnColor = canCollectAll ? Color.Green : Color.Gray;
                Color textColor = canCollectAll ? Color.White : Color.DarkGray;
                
                _spriteBatch.Draw(_pixelTexture, collectAllBtn, btnColor);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COLLECT ALL", new Vector2(collectAllBtn.X + 10, collectAllBtn.Y + 10), textColor, 2);
            }

            // Draw Backpack Context Menu
            if (_showBackpackContextMenu)
            {
                int menuHeight = _backpackContextMenuItemCount > 1 ? 50 : 25;
                _spriteBatch.Draw(_pixelTexture, new Rectangle((int)_backpackContextMenuPos.X, (int)_backpackContextMenuPos.Y, 100, menuHeight), Color.White);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "LOOT", new Vector2(_backpackContextMenuPos.X + 5, _backpackContextMenuPos.Y + 5), Color.Black, 2);
                
                if (_backpackContextMenuItemCount > 1)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "LOOT ALL", new Vector2(_backpackContextMenuPos.X + 5, _backpackContextMenuPos.Y + 30), Color.Black, 2);
                }
            }

            // Draw Inventory Context Menu
            if (_showInventoryContextMenu)
            {
                bool isFood       = _crops.Exists(c => c.Id == _contextMenuItem);
                bool isEquippable = _player.IsEquippable(_contextMenuItem);
                int numOptions    = 1 + (isFood || isEquippable ? 1 : 0); // action + drop
                int menuH         = numOptions * 25;
                int menuW         = 70;

                _spriteBatch.Draw(_pixelTexture,
                    new Rectangle((int)_contextMenuPos.X, (int)_contextMenuPos.Y, menuW, menuH),
                    new Color(20, 22, 30));
                _spriteBatch.Draw(_pixelTexture,
                    new Rectangle((int)_contextMenuPos.X, (int)_contextMenuPos.Y, menuW, 2),
                    new Color(60, 140, 255));

                int optY = (int)_contextMenuPos.Y + 4;

                if (isFood)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "EAT",
                        new Vector2(_contextMenuPos.X + 5, optY), Color.LimeGreen, 2);
                    optY += 25;
                }
                else if (isEquippable)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "EQUIP",
                        new Vector2(_contextMenuPos.X + 5, optY), Color.Cyan, 2);
                    optY += 25;
                }

                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "DROP",
                    new Vector2(_contextMenuPos.X + 5, optY), Color.Red, 2);
            }


            // Draw Death Screen
            if (_showDeathScreen)
            {
                // Dark overlay
                _spriteBatch.Draw(_pixelTexture, new Rectangle(0, 0, GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height), Color.Black * 0.8f);
                
                // Death message
                string deathMessage = "YOU D.E.D.";
                string causeMessage = "";
                switch (_player.LastDeathCause)
                {
                    case DeathCause.Oxygen:
                        causeMessage = "YOUR OXYJIN DEPLETED - IF YOU KNOW, YOU KNOW...";
                        break;
                    case DeathCause.Hunger:
                        causeMessage = "YOU STARVED TO DEATH - YOU SHOULD HAVE EATEN THAT CRISPY CORN";
                        break;
                    case DeathCause.Alien:
                        causeMessage = "YOU WERE KILLED BY AN ALIEN - THANKS SCHMOLLIE...";
                        break;
                }
                
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, deathMessage, new Vector2(GraphicsDevice.Viewport.Width / 2 - 200, GraphicsDevice.Viewport.Height / 2 - 150), Color.Red, 6);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, causeMessage, new Vector2(GraphicsDevice.Viewport.Width / 2 - 300, GraphicsDevice.Viewport.Height / 2 - 50), Color.White, 3);
                
                // Respawn button
                Rectangle respawnBtn = new Rectangle(GraphicsDevice.Viewport.Width / 2 - 150, GraphicsDevice.Viewport.Height / 2 + 50, 300, 60);
                _spriteBatch.Draw(_pixelTexture, respawnBtn, Color.Green);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "RESPAWN", new Vector2(respawnBtn.X + 50, respawnBtn.Y + 20), Color.Black, 3);
            }
            
            // Inventory Full Warning
            if (_inventoryFullTimer > 0)
            {
                _inventoryFullTimer -= (float)gameTime.ElapsedGameTime.TotalSeconds;
                string msg = "INVENTORY FULL";
                Vector2 msgPos = new Vector2(GraphicsDevice.Viewport.Width / 2 - 100, GraphicsDevice.Viewport.Height / 2);
                
                // Pulse effect
                float scale = 3f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 10) * 0.2f;
                // Shadow
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, msg, msgPos + new Vector2(2,2), Color.Black, (int)scale);
                // Text
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, msg, msgPos, Color.Red, (int)scale);
            }

            // Draw Progression HUD (Level/XP Bar, L.A.I.K.A. Suit AI + Houston Radar Trackers, Tech Tree & Radar Comms Modals)
            DrawProgressionHud(gameTime);

            // Draw Dialogue Box
            if (_currentDialogueIndex >= 0 && _currentDialogueIndex < _activeDialogueLines.Count)
            {
                int dbX = 100;
                int dbY = GraphicsDevice.Viewport.Height - 160;
                int dbWidth = GraphicsDevice.Viewport.Width - 200;
                int dbHeight = 130;
                bool isHouston = _dialogueSpeaker != null && _dialogueSpeaker.Contains("HOUSTON");
                Color speakerAccent = isHouston ? Color.LimeGreen : Color.Cyan;
                
                // Outer border
                _spriteBatch.Draw(_pixelTexture, new Rectangle(dbX - 4, dbY - 4, dbWidth + 8, dbHeight + 8), speakerAccent);
                // Inside background (Black)
                _spriteBatch.Draw(_pixelTexture, new Rectangle(dbX, dbY, dbWidth, dbHeight), Color.Black);
                
                // Speaker Title
                int titlePillW = Math.Max(240, (_dialogueSpeaker?.Length ?? 10) * 13 + 32);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(dbX + 10, dbY - 35, titlePillW, 35), speakerAccent);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, _dialogueSpeaker, new Vector2(dbX + 20, dbY - 28), Color.Black, 2.0f);
                
                // Text Line (splits newlines dynamically)
                string currentLine = _activeDialogueLines[_currentDialogueIndex];
                string[] splitLines = currentLine.Split('\n');
                for (int sIdx = 0; sIdx < splitLines.Length; sIdx++)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, splitLines[sIdx], new Vector2(dbX + 30, dbY + 20 + sIdx * 35), Color.White, 2.2f);
                }
                
                // Bottom indicator
                float pulse = 0.7f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.3f;
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "[ PRESS SPACE TO CONTINUE ]", new Vector2(dbX + dbWidth - 240, dbY + dbHeight - 25), Color.Yellow * pulse, 1.5f);
            }

            _spriteBatch.End();
            }

            // Draw Minimap (UI Layer - hidden while inside HAB)
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            if (_showMinimap && !_inHab && _currentGameState == GameState.Playing)
            {
                int scale = _minimapSize == 1 ? MinimapScaleSmall : MinimapScaleLarge;
                int mapRange = 30; // Show 60x60 tiles (30 in each direction)
                int mapWidth = mapRange * 2 * scale;
                int mapHeight = mapRange * 2 * scale;
                int mapX = GraphicsDevice.Viewport.Width - mapWidth - 20;
                int mapY = 20;

                // Background
                _spriteBatch.Draw(_pixelTexture, new Rectangle(mapX - 2, mapY - 2, mapWidth + 4, mapHeight + 4), Color.Black * 0.5f);

                // Draw Tiles around player
                int playerTileX = (int)Math.Floor(_player.Position.X / TileMap.TileSize);
                int playerTileY = (int)Math.Floor(_player.Position.Y / TileMap.TileSize);
                
                for (int x = playerTileX - mapRange; x < playerTileX + mapRange; x++)
                {
                    for (int y = playerTileY - mapRange; y < playerTileY + mapRange; y++)
                    {
                        if (_tileMap.IsExplored(x, y))
                        {
                            int tileType = _tileMap.GetTile(x, y);
                            Color color = Color.Gray;
                            if (tileType == 1) color = Color.DarkGray; // Rock
                            else if (tileType == 2) color = Color.Black; // Crater
                            
                            int screenX = mapX + (x - (playerTileX - mapRange)) * scale;
                            int screenY = mapY + (y - (playerTileY - mapRange)) * scale;
                            _spriteBatch.Draw(_pixelTexture, new Rectangle(screenX, screenY, scale, scale), color);
                        }
                    }
                }

                // Draw Entities on Minimap
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Backpack)
                    {
                        // Draw Skull (Clamp to edge if out of range)
                        int entityTileX = (int)Math.Floor(entity.Position.X / TileMap.TileSize);
                        int entityTileY = (int)Math.Floor(entity.Position.Y / TileMap.TileSize);
                        
                        int relX = entityTileX - playerTileX;
                        int relY = entityTileY - playerTileY;
                        
                        // Check if out of range
                        bool outOfRange = Math.Abs(relX) >= mapRange || Math.Abs(relY) >= mapRange;
                        
                        // Clamp relative coordinates to [-mapRange, mapRange]
                        int clampedRelX = Math.Clamp(relX, -mapRange, mapRange - 1);
                        int clampedRelY = Math.Clamp(relY, -mapRange, mapRange - 1);
                        
                        int minimapX = mapX + (clampedRelX + mapRange) * scale;
                        int minimapY = mapY + (clampedRelY + mapRange) * scale;
                        
                        // Draw larger skull (3x scale) for visibility
                        int skullSize = scale * 3;
                        int skullX = minimapX - scale; // Center it
                        int skullY = minimapY - scale;
                        
                        if (_textures.ContainsKey("skull_crossbones"))
                        {
                            // Draw Red background to make it pop
                            _spriteBatch.Draw(_pixelTexture, new Rectangle(skullX, skullY, skullSize, skullSize), Color.Red);
                            _spriteBatch.Draw(_textures["skull_crossbones"], new Rectangle(skullX, skullY, skullSize, skullSize), Color.White);
                        }
                        else
                        {
                            _spriteBatch.Draw(_pixelTexture, new Rectangle(skullX, skullY, skullSize, skullSize), Color.Magenta);
                        }
                    }
                    else if (entity is Structure s && s.Type != "Rock" && s.Type != "Crystal")
                    {
                        // Draw colored dots for major structures
                        int entityTileX = (int)Math.Floor(entity.Position.X / TileMap.TileSize);
                        int entityTileY = (int)Math.Floor(entity.Position.Y / TileMap.TileSize);

                        int relX = entityTileX - playerTileX;
                        int relY = entityTileY - playerTileY;

                        // Check if in range to draw
                        if (Math.Abs(relX) < mapRange && Math.Abs(relY) < mapRange)
                        {
                            int minimapX = mapX + (relX + mapRange) * scale;
                            int minimapY = mapY + (relY + mapRange) * scale;

                            Color structColor = Color.Yellow; // Default

                            if (s.Type == "Spaceship") structColor = Color.Cyan;
                            else if (s.Type == "HAB" || s.Type == "HAB Dome") structColor = Color.DeepSkyBlue;
                            else if (s.Type == "Radar") structColor = Color.Lime;
                            else if (s.Type == "Greenhouse") structColor = Color.LimeGreen;
                            else if (s.Type == "Workbench") structColor = Color.Orange;

                            int iconSize = scale * 2;
                            int iconX = minimapX - (scale / 2);
                            int iconY = minimapY - (scale / 2);

                            _spriteBatch.Draw(_pixelTexture, new Rectangle(iconX, iconY, iconSize, iconSize), structColor);
                        }
                    }
                }

                // Draw Tunnel Entrances on Minimap (orange dots)
                foreach (var entrance in _tileMap.TunnelEntrances)
                {
                    int entTileX = (int)Math.Floor(entrance.X / TileMap.TileSize);
                    int entTileY = (int)Math.Floor(entrance.Y / TileMap.TileSize);

                    if (_tileMap.IsExplored(entTileX, entTileY))
                    {
                        int relX = entTileX - playerTileX;
                        int relY = entTileY - playerTileY;

                        if (Math.Abs(relX) < mapRange && Math.Abs(relY) < mapRange)
                        {
                            int mmX = mapX + (relX + mapRange) * scale;
                            int mmY = mapY + (relY + mapRange) * scale;
                            int iconSz = scale * 2;
                            _spriteBatch.Draw(_pixelTexture, new Rectangle(mmX - scale / 2, mmY - scale / 2, iconSz, iconSz), new Color(220, 70, 0));
                        }
                    }
                }

                // Draw Player (center of minimap)
                int playerScreenX = mapX + mapRange * scale;
                int playerScreenY = mapY + mapRange * scale;
                _spriteBatch.Draw(_pixelTexture, new Rectangle(playerScreenX, playerScreenY, scale, scale), Color.Red);
            }
            // Draw Save Button (Floppy)
            if (_floppyIcon != null)
            {
                Rectangle saveBtnRect = new Rectangle(GraphicsDevice.Viewport.Width - 50, GraphicsDevice.Viewport.Height - 50, 40, 40);
                
                if (_saveAnimationTimer > 0)
                {
                    // Pulse Effect
                    float scale = 1.0f + (float)Math.Sin(_saveAnimationTimer * Math.PI * 4) * 0.2f;
                    int size = (int)(40 * scale);
                    int offset = (size - 40) / 2;
                    Rectangle animRect = new Rectangle(saveBtnRect.X - offset, saveBtnRect.Y - offset, size, size);
                    _spriteBatch.Draw(_floppyIcon, animRect, Color.LimeGreen);
                }
                else
                {
                    _spriteBatch.Draw(_floppyIcon, saveBtnRect, Color.White);
                }
            }

            // Draw Waking Alert Notification
            if (_morningNotificationTimer > 0f && !_isSleeping && _currentDialogueIndex < 0)
            {
                int notifW = 400;
                int notifH = 100;
                int notifX = (GraphicsDevice.Viewport.Width - notifW) / 2;
                int notifY = 100;
                
                // Draw background panel
                _spriteBatch.Draw(_pixelTexture, new Rectangle(notifX, notifY, notifW, notifH), Color.Black * 0.75f);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(notifX, notifY, notifW, 4), Color.Cyan); // top stripe
                
                // Split multi-line notification text
                string[] lines = _morningNotificationText.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, lines[i], new Vector2(notifX + 20, notifY + 15 + i * 20), Color.White, 1.2f);
                }
            }

            // Draw Sleep Fade Overlay
            if (_sleepFadeAlpha > 0f)
            {
                _spriteBatch.Draw(_pixelTexture, GraphicsDevice.Viewport.Bounds, Color.Black * _sleepFadeAlpha);
                
                if (_sleepFadeAlpha >= 0.9f)
                {
                    string sleepStr = "SLEEPING...";
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, sleepStr, 
                        new Vector2(GraphicsDevice.Viewport.Width / 2 - 80, GraphicsDevice.Viewport.Height / 2 - 15), 
                        Color.White, 3f);
                }
            }

            // Draw Pause Menu Overlay (on top of all gameplay & HUD)
            if (_isPaused && _currentGameState == GameState.Playing)
            {
                DrawPauseMenu();
            }

            // Draw Admin Console & Active Dev Mode Badges
            if (_currentGameState == GameState.Playing)
            {
                DrawDevConsole(gameTime);
            }

            _spriteBatch.End();
            
            base.Draw(gameTime);
        }
        private void DrawLine(SpriteBatch spriteBatch, Texture2D texture, Vector2 start, Vector2 end, Color color, int thickness)
        {
            Vector2 edge = end - start;
            float angle = (float)Math.Atan2(edge.Y, edge.X);
            spriteBatch.Draw(texture, new Rectangle((int)start.X, (int)start.Y, (int)edge.Length(), thickness), null, color, angle, new Vector2(0, 0.5f), SpriteEffects.None, 0);
        }

        // ───────────────────────────── QUICKBAR (HUD) ─────────────────────────────
        private void DrawQuickbar(GameTime gameTime)
        {
            int qSlots = 5;
            int cellSize  = 48;
            int padding   = 4;
            int totalW    = qSlots * (cellSize + padding) + padding;
            int qX        = (GraphicsDevice.Viewport.Width - totalW) / 2;
            int qY        = GraphicsDevice.Viewport.Height - cellSize - 14;

            // Background panel
            _spriteBatch.Draw(_pixelTexture,
                new Rectangle(qX - 4, qY - 4, totalW + 8, cellSize + 12),
                Color.Black * 0.8f);
            DrawBorder(new Rectangle(qX - 4, qY - 4, totalW + 8, cellSize + 12), new Color(50, 55, 70), 1);

            for (int i = 0; i < qSlots; i++)
            {
                int slotX = qX + padding + i * (cellSize + padding);
                Rectangle cellRect = new Rectangle(slotX, qY, cellSize, cellSize);
                DrawSlot(cellRect, i, 0, gameTime);
            }
        }

        // ────────────────────── CONSOLIDATED MODAL WINDOW ──────────────────────
        private void DrawConsolidatedModal(GameTime gameTime)
        {
            int winW = 860;
            int winH = 580;
            int winX = (GraphicsDevice.Viewport.Width - winW) / 2;
            int winY = (GraphicsDevice.Viewport.Height - winH) / 2;
            Rectangle winRect = new Rectangle(winX, winY, winW, winH);

            // 1. Dark semi-transparent backdrop
            _spriteBatch.Draw(_pixelTexture, GraphicsDevice.Viewport.Bounds, Color.Black * 0.6f);

            // 2. Window panel body
            _spriteBatch.Draw(_pixelTexture, winRect, new Color(14, 16, 24) * 0.98f);
            Color accentColor = (_activeTab == PanelTab.Character) ? new Color(20, 180, 130) : new Color(30, 140, 240);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(winX, winY, winW, 3), accentColor);
            DrawBorder(winRect, new Color(50, 55, 75), 1);

            // 3. Tab buttons
            Rectangle charTabBtn = new Rectangle(winX + 24, winY + 12, 190, 34);
            Rectangle invTabBtn  = new Rectangle(winX + 224, winY + 12, 190, 34);
            Rectangle closeBtn   = new Rectangle(winX + winW - 40, winY + 12, 28, 28);

            bool charActive = _activeTab == PanelTab.Character;
            bool invActive  = _activeTab == PanelTab.Inventory;

            // Character tab button
            _spriteBatch.Draw(_pixelTexture, charTabBtn, charActive ? new Color(20, 70, 55) : new Color(25, 28, 38));
            DrawBorder(charTabBtn, charActive ? new Color(30, 200, 140) : new Color(50, 55, 70), 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "[ CHARACTER (C) ]",
                new Vector2(charTabBtn.X + 12, charTabBtn.Y + 8), charActive ? Color.White : Color.Gray, 1.7f);

            // Inventory tab button
            _spriteBatch.Draw(_pixelTexture, invTabBtn, invActive ? new Color(20, 60, 110) : new Color(25, 28, 38));
            DrawBorder(invTabBtn, invActive ? new Color(40, 150, 255) : new Color(50, 55, 70), 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "[ INVENTORY (I) ]",
                new Vector2(invTabBtn.X + 16, invTabBtn.Y + 8), invActive ? Color.White : Color.Gray, 1.7f);

            // Close button [X]
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X",
                new Vector2(closeBtn.X + 8, closeBtn.Y + 6), Color.White, 2f);

            // Separator line under tabs
            _spriteBatch.Draw(_pixelTexture, new Rectangle(winX, winY + 52, winW, 2), new Color(40, 45, 60));

            // 4. Tab contents
            if (_activeTab == PanelTab.Character)
            {
                DrawCharacterTab(gameTime, winX, winY, winW, winH);
            }
            else
            {
                DrawInventoryTab(gameTime, winX, winY, winW, winH);
            }
        }

        // ───────────────────────── TAB 1: CHARACTER ─────────────────────────
        private void DrawCharacterTab(GameTime gameTime, int winX, int winY, int winW, int winH)
        {
            int topY = winY + 62;

            // ── Left column: silhouette + stat bars ──
            int leftX = winX + 30;

            // Silhouette preview
            Color suitTint = _player.EquippedSuit == "Radiation Suit" ? Color.GreenYellow
                           : _player.EquippedSuit == "Reinforced Suit" ? Color.DarkOrange
                           : Color.SteelBlue;
            Rectangle astroRect = new Rectangle(leftX + 40, topY, 120, 160);
            _spriteBatch.Draw(_pixelTexture, astroRect, new Color(18, 22, 32));
            DrawBorder(astroRect, new Color(40, 50, 70), 1);
            if (_textures.ContainsKey("astronaut"))
                _spriteBatch.Draw(_textures["astronaut"], astroRect, suitTint * 0.95f);

            // Stat bars
            int barY = topY + 172;
            DrawStatBar("HP",     _player.Health, 100f, Color.LimeGreen,     leftX, barY);
            DrawStatBar("O2",     _player.Oxygen, 100f, Color.CornflowerBlue, leftX, barY + 32);
            DrawStatBar("HUNGER", _player.Hunger, 100f, Color.Orange,         leftX, barY + 64);

            // Laser indicator
            string laserText = $"LASER: {_player.EquippedLaser}  [{_player.LaserDamage:0} DMG]";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, laserText,
                new Vector2(leftX, barY + 104), _player.LaserColor, 1.5f);

            // Protection row
            string radText = $"RAD PROT: {_player.RadiationProtectionPercentage}%";
            string heatText = $"HEAT PROT: {_player.HeatProtectionPercentage}%";
            Color radColor = _player.RadiationProtectionPercentage > 0 ? Color.LimeGreen : Color.Red;
            Color heatColor = _player.HeatProtectionPercentage > 0 ? Color.Orange : Color.Red;
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, radText,  new Vector2(leftX, barY + 126), radColor,  1.4f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, heatText, new Vector2(leftX, barY + 144), heatColor, 1.4f);

            // ── Right column: 5 equipment cards ──
            int rightX = winX + 350;
            int rightY = topY;
            int rightW = winW - 380;
            int cardH = 64;
            int cardGap = 6;

            // 1. Suit
            DrawEquipCard(rightX, rightY, rightW, cardH,
                "SUIT", _player.EquippedSuit,
                $"Rad: {_player.RadiationProtectionPercentage}%   Heat: {_player.HeatProtectionPercentage}%",
                _player.EquippedSuit != "Standard EVA Suit", "Suit",
                new Color(50, 50, 80), Color.SteelBlue);

            // 2. Laser
            DrawEquipCard(rightX, rightY + cardH + cardGap, rightW, cardH,
                "LASER", _player.EquippedLaser,
                $"Damage: {_player.LaserDamage:0} DMG / strike",
                _player.EquippedLaser != "Basic Mining Laser", "Laser",
                new Color(35, 55, 75), _player.LaserColor);

            // 3. Lantern
            DrawEquipCard(rightX, rightY + (cardH + cardGap) * 2, rightW, cardH,
                "LANTERN", _player.EquippedLantern ?? "(none)",
                _player.EquippedLantern != null ? "Cave light radius: 300px" : "No lantern equipped",
                _player.EquippedLantern != null, "Lantern",
                new Color(55, 50, 20), Color.Yellow);

            // 4. Accessory
            DrawEquipCard(rightX, rightY + (cardH + cardGap) * 3, rightW, cardH,
                "ACCESSORY", _player.EquippedAccessory ?? "(none)",
                _player.EquippedAccessory == "Heat Shield" ? "Protects against extreme volcanic heat"
                : _player.EquippedAccessory == "Rad Shield" ? "Protects against toxic radiation"
                : "No accessory equipped",
                _player.EquippedAccessory != null, "Accessory",
                new Color(40, 55, 45), Color.LimeGreen);

            // 5. Space Bag
            string bagStat = _player.EquippedBag == "Advanced Space Bag" ? "+20 Storage Slots (4 Rows)  |  Max Stack: 99"
                           : _player.EquippedBag == "Space Bag" ? "+10 Storage Slots (2 Rows)  |  Max Stack: 50"
                           : "Requires Space Bag to expand inventory. Craft at Workbench!";
            DrawEquipCard(rightX, rightY + (cardH + cardGap) * 4, rightW, cardH,
                "SPACE BAG", _player.EquippedBag ?? "(none)",
                bagStat,
                _player.EquippedBag != null, "Bag",
                new Color(35, 50, 65), Color.Cyan);

            // Unequip warning message if active
            if (_unequipWarningTimer > 0f)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, _unequipWarningMessage,
                    new Vector2(winX + 40, winY + 448), Color.Red, 1.5f);
            }

            // Quickbar strip at bottom
            int qCellSize = 48;
            int qPad = 8;
            int totalQW = 5 * (qCellSize + qPad) - qPad;
            int qStartX = winX + (winW - totalQW) / 2;
            int qY = winY + 472;

            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "QUICKBAR (HOTKEYS 1 - 5)",
                new Vector2(qStartX, qY - 18), new Color(140, 180, 240), 1.4f);

            for (int i = 0; i < 5; i++)
            {
                Rectangle cellRect = new Rectangle(qStartX + i * (qCellSize + qPad), qY, qCellSize, qCellSize);
                DrawSlot(cellRect, i, 0, gameTime);
            }

            // Key hint
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                "[1-5] Select Slot   |   RIGHT-CLICK Item to Use/Equip/Drop   |   LEFT-CLICK to Move/Swap",
                new Vector2(winX + 30, winY + winH - 22), new Color(110, 130, 150), 1.3f);
        }

        // ───────────────────────── TAB 2: INVENTORY ─────────────────────────
        private void DrawInventoryTab(GameTime gameTime, int winX, int winY, int winW, int winH)
        {
            int topY = winY + 62;

            // Header info
            if (_player.HasSpaceBag)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                    $"SPACE BAG STORAGE  [{_player.EquippedBag ?? "Space Bag"}]",
                    new Vector2(winX + 30, topY), Color.Cyan, 2.2f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                    $"Capacity: {(_player.Inventory.Rows - 1) * 5} Slots   |   Max Stack: {_player.Inventory.MaxStack}   |   Bag Level: {_player.Inventory.UpgradeLevel}",
                    new Vector2(winX + 30, topY + 22), new Color(160, 180, 200), 1.4f);
            }
            else
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                    "SPACE BAG REQUIRED",
                    new Vector2(winX + 30, topY), Color.Orange, 2.2f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                    "Construct a Space Bag at the Workbench (10 Crystals) to unlock storage rows",
                    new Vector2(winX + 30, topY + 22), new Color(180, 180, 190), 1.4f);
            }

            // SORT button
            Rectangle sortBtn = new Rectangle(winX + winW - 120, topY + 4, 90, 30);
            _spriteBatch.Draw(_pixelTexture, sortBtn, new Color(40, 70, 120));
            DrawBorder(sortBtn, new Color(70, 120, 200), 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "SORT",
                new Vector2(sortBtn.X + 24, sortBtn.Y + 8), Color.White, 1.7f);

            // Storage slots or Locked banner
            int cellSize = 54;
            int padding = 8;
            int totalRowW = 5 * (cellSize + padding) - padding;
            int gridStartX = winX + (winW - totalRowW) / 2;
            int storageStartY = winY + 110;

            if (_player.HasSpaceBag)
            {
                for (int y = 1; y < _player.Inventory.Rows; y++)
                {
                    for (int x = 0; x < 5; x++)
                    {
                        Rectangle cellRect = new Rectangle(gridStartX + x * (cellSize + padding), storageStartY + (y - 1) * (cellSize + padding), cellSize, cellSize);
                        DrawSlot(cellRect, x, y, gameTime);
                    }
                }
            }
            else
            {
                Rectangle lockRect = new Rectangle(winX + 160, storageStartY + 10, winW - 320, 120);
                _spriteBatch.Draw(_pixelTexture, lockRect, new Color(24, 26, 36) * 0.95f);
                DrawBorder(lockRect, new Color(200, 100, 50), 2);
                if (_textures.ContainsKey("backpack"))
                {
                    _spriteBatch.Draw(_textures["backpack"], new Rectangle(lockRect.X + 24, lockRect.Y + 24, 72, 72), Color.Gray);
                }
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "NO SPACE BAG EQUIPPED",
                    new Vector2(lockRect.X + 115, lockRect.Y + 24), Color.Orange, 2f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "A Space Bag is required to store additional resources.",
                    new Vector2(lockRect.X + 115, lockRect.Y + 54), Color.White, 1.4f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Craft one at the Workbench (10 Crystals) or equip from Character tab.",
                    new Vector2(lockRect.X + 115, lockRect.Y + 76), Color.CornflowerBlue, 1.3f);
            }

            // Quickbar section at bottom
            int qY = storageStartY + (_player.HasSpaceBag ? (_player.Inventory.Rows - 1) * (cellSize + padding) + 20 : 160);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(gridStartX - 20, qY - 10, totalRowW + 40, 2), new Color(45, 55, 75));
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "QUICKBAR (HOTKEYS 1 - 5)",
                new Vector2(gridStartX, qY - 6), new Color(140, 180, 240), 1.5f);

            for (int x = 0; x < 5; x++)
            {
                Rectangle cellRect = new Rectangle(gridStartX + x * (cellSize + padding), qY + 16, cellSize, cellSize);
                DrawSlot(cellRect, x, 0, gameTime);
            }

            // Key hints
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                "[1-5] Select Slot   |   [LEFT-CLICK] Move/Swap Items   |   [RIGHT-CLICK] Use/Equip/Drop",
                new Vector2(winX + 30, winY + winH - 22), new Color(110, 130, 150), 1.3f);
        }

        // ──────────────────────── REUSABLE SLOT RENDERER ────────────────────────
        private void DrawSlot(Rectangle cellRect, int x, int y, GameTime gameTime)
        {
            bool isQuickbar = (y == 0);
            bool isSelectedQuickbar = isQuickbar && (x == _quickbarSelectedSlot);
            bool isMoveSelected = _selectedInventorySlot.HasValue && _selectedInventorySlot.Value.X == x && _selectedInventorySlot.Value.Y == y;

            Color bg = isMoveSelected ? new Color(70, 60, 20)
                     : isSelectedQuickbar ? new Color(30, 80, 140)
                     : new Color(28, 32, 44);
            _spriteBatch.Draw(_pixelTexture, cellRect, bg);

            // Border
            Color borderCol = isMoveSelected ? Color.Gold
                            : isSelectedQuickbar ? new Color(80, 180, 255)
                            : new Color(55, 60, 75);
            int borderThickness = (isMoveSelected || isSelectedQuickbar) ? 2 : 1;
            DrawBorder(cellRect, borderCol, borderThickness);

            // Slot number for quickbar
            if (isQuickbar)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"{x + 1}",
                    new Vector2(cellRect.X + 3, cellRect.Y + 2), isSelectedQuickbar ? Color.White : new Color(120, 130, 160), 1);
            }

            // Draw item
            string itemName = _player.Inventory.GetItem(x, y);
            if (itemName != null)
            {
                Texture2D drawTex = null;
                Color drawTint = Color.White;
                string texKey = itemName.ToLower().Replace(" ", "_").Replace("-", "_");

                if (itemName == "Ice Crystal" && _textures.ContainsKey("crystal"))        { drawTex = _textures["crystal"];       drawTint = Color.LightCyan; }
                else if (itemName == "Volcanic Ore" && _textures.ContainsKey("metal"))    { drawTex = _textures["metal"];         drawTint = Color.Red; }
                else if (itemName == "Radioactive Slag" && _textures.ContainsKey("metal")){ drawTex = _textures["metal"];        drawTint = Color.Green; }
                else if (itemName == "Lantern" && _textures.ContainsKey("crystal"))       { drawTex = _textures["crystal"];       drawTint = Color.Yellow; }
                else if (itemName == "Heat Shield" && _textures.ContainsKey("bionic_tech")){ drawTex = _textures["bionic_tech"]; drawTint = Color.Coral; }
                else if (itemName == "Rad Shield" && _textures.ContainsKey("bionic_tech")){ drawTex = _textures["bionic_tech"];  drawTint = Color.LimeGreen; }
                else if (itemName == "Pulse Laser" && _textures.ContainsKey("bionic_tech")){ drawTex = _textures["bionic_tech"]; drawTint = Color.LimeGreen; }
                else if (itemName == "Plasma Laser" && _textures.ContainsKey("bionic_tech")){ drawTex = _textures["bionic_tech"]; drawTint = Color.MediumPurple; }
                else if (itemName == "Reinforced Suit" && _textures.ContainsKey("astronaut")){ drawTex = _textures["astronaut"]; drawTint = Color.DarkOrange; }
                else if (itemName == "Radiation Suit" && _textures.ContainsKey("astronaut")){ drawTex = _textures["astronaut"];  drawTint = Color.GreenYellow; }
                else if ((itemName == "Space Bag" || itemName == "Advanced Space Bag") && _textures.ContainsKey("backpack"))
                {
                    drawTex = _textures["backpack"];
                    drawTint = itemName == "Advanced Space Bag" ? Color.Gold : Color.White;
                }
                else if (_textures.ContainsKey(texKey)) drawTex = _textures[texKey];

                int pad = Math.Max(4, cellRect.Width / 6);
                Rectangle itemRect = new Rectangle(cellRect.X + pad, cellRect.Y + pad, cellRect.Width - pad * 2, cellRect.Height - pad * 2);

                if (drawTex != null)
                    _spriteBatch.Draw(drawTex, itemRect, drawTint);
                else
                {
                    Color fc = itemName == "Rock" ? Color.Gray
                             : itemName == "Crystal" ? Color.Cyan
                             : itemName == "Corn" ? Color.Yellow
                             : itemName == "Space Bag" ? Color.Tan
                             : itemName == "Advanced Space Bag" ? Color.Gold
                             : Color.White;
                    _spriteBatch.Draw(_pixelTexture, itemRect, fc);
                }

                int cnt = _player.Inventory.GetItemCount(x, y);
                if (cnt > 1)
                {
                    string cText = $"x{cnt}";
                    int bgW = cText.Length * 6 + 2;
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(cellRect.Right - bgW - 2, cellRect.Bottom - 11, bgW, 9), Color.Black * 0.9f);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, cText,
                        new Vector2(cellRect.Right - bgW - 1, cellRect.Bottom - 10), Color.White, 1);
                }
            }
        }

        private void DrawBorder(Rectangle rect, Color color, int thickness)
        {
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
        }

        private Point? GetModalSlotAt(Point mousePos, int winX, int winY, int winW, int winH)
        {
            if (_activeTab == PanelTab.Character)
            {
                int qCellSize = 48;
                int qPad = 8;
                int totalQW = 5 * (qCellSize + qPad) - qPad;
                int qStartX = winX + (winW - totalQW) / 2;
                int qY = winY + 472;

                for (int x = 0; x < 5; x++)
                {
                    Rectangle slotRect = new Rectangle(qStartX + x * (qCellSize + qPad), qY, qCellSize, qCellSize);
                    if (slotRect.Contains(mousePos))
                    {
                        return new Point(x, 0);
                    }
                }
                return null;
            }
            else if (_activeTab == PanelTab.Inventory)
            {
                int cellSize = 54;
                int padding = 8;
                int totalRowW = 5 * (cellSize + padding) - padding;
                int gridStartX = winX + (winW - totalRowW) / 2;
                int storageStartY = winY + 110;

                // 1. Storage slots
                if (_player.HasSpaceBag)
                {
                    for (int y = 1; y < _player.Inventory.Rows; y++)
                    {
                        for (int x = 0; x < 5; x++)
                        {
                            Rectangle slotRect = new Rectangle(gridStartX + x * (cellSize + padding), storageStartY + (y - 1) * (cellSize + padding), cellSize, cellSize);
                            if (slotRect.Contains(mousePos))
                            {
                                return new Point(x, y);
                            }
                        }
                    }
                }

                // 2. Quickbar slots
                int qY = storageStartY + (_player.HasSpaceBag ? (_player.Inventory.Rows - 1) * (cellSize + padding) + 20 : 160);
                for (int x = 0; x < 5; x++)
                {
                    Rectangle qSlotRect = new Rectangle(gridStartX + x * (cellSize + padding), qY + 16, cellSize, cellSize);
                    if (qSlotRect.Contains(mousePos))
                    {
                        return new Point(x, 0);
                    }
                }
            }
            return null;
        }

        private void HandleSlotLeftClick(Point slot)
        {
            if (!_selectedInventorySlot.HasValue)
            {
                if (slot.Y == 0)
                {
                    _quickbarSelectedSlot = slot.X;
                }
                if (_player.Inventory.GetItem(slot.X, slot.Y) != null)
                {
                    _selectedInventorySlot = slot;
                }
            }
            else
            {
                if (_selectedInventorySlot.Value == slot)
                {
                    _selectedInventorySlot = null;
                }
                else
                {
                    _player.Inventory.SwapSlots(_selectedInventorySlot.Value.X, _selectedInventorySlot.Value.Y, slot.X, slot.Y);
                    _selectedInventorySlot = null;
                    if (slot.Y == 0)
                    {
                        _quickbarSelectedSlot = slot.X;
                    }
                }
            }
        }

        private void DrawStatBar(string label, float value, float max, Color barColor, int x, int y)
        {
            _spriteBatch.Draw(_pixelTexture, new Rectangle(x, y, 60, 12), new Color(20, 20, 30));
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, label, new Vector2(x, y), new Color(160, 160, 180), 1.5f);
            int bX = x + 70;
            _spriteBatch.Draw(_pixelTexture, new Rectangle(bX, y, 200, 12), new Color(30, 30, 40));
            int filled = (int)(Math.Clamp(value / max, 0, 1) * 200);
            if (filled > 0)
                _spriteBatch.Draw(_pixelTexture, new Rectangle(bX, y, filled, 12), barColor);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"{(int)value}",
                new Vector2(bX + 208, y), Color.White, 1.5f);
        }

        private void DrawEquipCard(int x, int y, int w, int h,
            string slotLabel, string itemName, string statLine,
            bool canUnequip, string slotType, Color bgColor, Color accentColor)
        {
            // Card bg
            _spriteBatch.Draw(_pixelTexture, new Rectangle(x, y, w, h), bgColor);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(x, y, w, 2), accentColor);
            DrawBorder(new Rectangle(x, y, w, h), new Color(45, 50, 65), 1);

            // Slot label
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, slotLabel,
                new Vector2(x + 8, y + 6), new Color(160, 160, 180), 1.5f);

            // Item name
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, itemName,
                new Vector2(x + 8, y + 22), Color.White, 1.8f);

            // Stat line
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, statLine,
                new Vector2(x + 8, y + 42), new Color(150, 190, 160), 1.3f);

            // Unequip button
            if (canUnequip)
            {
                Rectangle unequipBtn = new Rectangle(x + w - 85, y + h - 30, 78, 24);
                _spriteBatch.Draw(_pixelTexture, unequipBtn, new Color(130, 35, 35));
                DrawBorder(unequipBtn, new Color(180, 50, 50), 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "UNEQUIP",
                    new Vector2(unequipBtn.X + 6, unequipBtn.Y + 5), Color.White, 1.4f);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  PAUSE MENU (ESC) — MUSIC & SFX VOLUME/MUTE, SAVE, MAIN MENU, EXIT
        // ═══════════════════════════════════════════════════════════════════════

        private void GetPauseMenuLayout(
            out Rectangle panel,
            out Rectangle musicMuteBtn, out Rectangle musicMinusBtn, out Rectangle musicSlider, out Rectangle musicPlusBtn,
            out Rectangle sfxMuteBtn, out Rectangle sfxMinusBtn, out Rectangle sfxSlider, out Rectangle sfxPlusBtn,
            out Rectangle resumeBtn, out Rectangle saveBtn, out Rectangle mainMenuBtn, out Rectangle exitBtn)
        {
            int w = 480;
            int h = 475;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            panel = new Rectangle(x, y, w, h);

            int musicRowY = y + 102;
            musicMuteBtn  = new Rectangle(x + 28,  musicRowY, 74, 30);
            musicMinusBtn = new Rectangle(x + 112, musicRowY, 30, 30);
            musicSlider   = new Rectangle(x + 150, musicRowY + 4, 210, 22);
            musicPlusBtn  = new Rectangle(x + 368, musicRowY, 30, 30);

            int sfxRowY = y + 174;
            sfxMuteBtn  = new Rectangle(x + 28,  sfxRowY, 74, 30);
            sfxMinusBtn = new Rectangle(x + 112, sfxRowY, 30, 30);
            sfxSlider   = new Rectangle(x + 150, sfxRowY + 4, 210, 22);
            sfxPlusBtn  = new Rectangle(x + 368, sfxRowY, 30, 30);

            int btnW = 340;
            int btnX = x + (w - btnW) / 2;
            resumeBtn   = new Rectangle(btnX, y + 236, btnW, 44);
            saveBtn     = new Rectangle(btnX, y + 292, btnW, 44);
            mainMenuBtn = new Rectangle(btnX, y + 348, btnW, 44);
            exitBtn     = new Rectangle(btnX, y + 404, btnW, 44);
        }

        private void UpdatePauseMenu(MouseState currentMouseState)
        {
            GetPauseMenuLayout(
                out _,
                out var musicMuteBtn, out var musicMinusBtn, out var musicSlider, out var musicPlusBtn,
                out var sfxMuteBtn, out var sfxMinusBtn, out var sfxSlider, out var sfxPlusBtn,
                out var resumeBtn, out var saveBtn, out var mainMenuBtn, out var exitBtn);

            Point mousePt = currentMouseState.Position;
            bool leftJustClicked = currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released;
            bool leftHeld = currentMouseState.LeftButton == ButtonState.Pressed;

            // Smooth drag / click on volume sliders
            if (leftHeld && musicSlider.Contains(mousePt))
            {
                _musicVolume = MathHelper.Clamp((mousePt.X - musicSlider.X) / (float)musicSlider.Width, 0f, 1f);
                if (_musicVolume > 0.01f) _musicMuted = false;
                ApplyMusicVolume();
            }
            if (leftHeld && sfxSlider.Contains(mousePt))
            {
                _sfxVolume = MathHelper.Clamp((mousePt.X - sfxSlider.X) / (float)sfxSlider.Width, 0f, 1f);
                if (_sfxVolume > 0.01f) _sfxMuted = false;
                if (leftJustClicked) PlaySfx(_laserSound, 0.2f);
            }

            if (!leftJustClicked) return;

            // Music controls
            if (musicMuteBtn.Contains(mousePt))
            {
                _musicMuted = !_musicMuted;
                ApplyMusicVolume();
            }
            else if (musicMinusBtn.Contains(mousePt))
            {
                _musicVolume = MathHelper.Clamp((float)Math.Round((_musicVolume - 0.1f) * 10f) / 10f, 0f, 1f);
                if (_musicVolume <= 0.001f) _musicMuted = true;
                ApplyMusicVolume();
            }
            else if (musicPlusBtn.Contains(mousePt))
            {
                _musicVolume = MathHelper.Clamp((float)Math.Round((_musicVolume + 0.1f) * 10f) / 10f, 0f, 1f);
                _musicMuted = false;
                ApplyMusicVolume();
            }
            // SFX controls
            else if (sfxMuteBtn.Contains(mousePt))
            {
                _sfxMuted = !_sfxMuted;
                if (!_sfxMuted) PlaySfx(_laserSound, 0.2f);
            }
            else if (sfxMinusBtn.Contains(mousePt))
            {
                _sfxVolume = MathHelper.Clamp((float)Math.Round((_sfxVolume - 0.1f) * 10f) / 10f, 0f, 1f);
                if (_sfxVolume <= 0.001f) _sfxMuted = true;
                else PlaySfx(_laserSound, 0.2f);
            }
            else if (sfxPlusBtn.Contains(mousePt))
            {
                _sfxVolume = MathHelper.Clamp((float)Math.Round((_sfxVolume + 0.1f) * 10f) / 10f, 0f, 1f);
                _sfxMuted = false;
                PlaySfx(_laserSound, 0.2f);
            }
            // Action buttons
            else if (resumeBtn.Contains(mousePt))
            {
                _isPaused = false;
            }
            else if (saveBtn.Contains(mousePt))
            {
                SaveGame();
                _pauseSavedBannerTimer = 2.5f;
            }
            else if (mainMenuBtn.Contains(mousePt))
            {
                SaveGame();
                _isPaused = false;
                _currentGameState = GameState.StartMenu;
            }
            else if (exitBtn.Contains(mousePt))
            {
                Exit();
            }
        }

        private void DrawPauseMenu()
        {
            // Dim full screen
            _spriteBatch.Draw(_pixelTexture, GraphicsDevice.Viewport.Bounds, Color.Black * 0.68f);

            GetPauseMenuLayout(
                out var panel,
                out var musicMuteBtn, out var musicMinusBtn, out var musicSlider, out var musicPlusBtn,
                out var sfxMuteBtn, out var sfxMinusBtn, out var sfxSlider, out var sfxPlusBtn,
                out var resumeBtn, out var saveBtn, out var mainMenuBtn, out var exitBtn);

            Point mousePt = Mouse.GetState().Position;

            // Panel body & border
            _spriteBatch.Draw(_pixelTexture, panel, new Color(16, 20, 32) * 0.97f);
            DrawBorder(panel, Color.Cyan, 2);

            // Title & hint
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "GAME PAUSED", new Vector2(panel.X + 132, panel.Y + 20), Color.Cyan, 2.5f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS ESC TO RESUME", new Vector2(panel.X + 158, panel.Y + 52), Color.LightGray, 1.2f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(panel.X + 24, panel.Y + 72, panel.Width - 48, 2), new Color(45, 65, 92));

            // Helper to draw a volume row
            void DrawAudioRow(string label, int labelY, bool muted, float volume, Rectangle muteBtn, Rectangle minusBtn, Rectangle slider, Rectangle plusBtn)
            {
                int pct = muted ? 0 : (int)Math.Round(volume * 100f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, label, new Vector2(panel.X + 28, labelY), Color.White, 1.4f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, muted ? "MUTED" : $"{pct}%",
                    new Vector2(plusBtn.Right + 10, muteBtn.Y + 7), muted ? Color.OrangeRed : Color.Cyan, 1.3f);

                // Mute toggle button
                bool mHov = muteBtn.Contains(mousePt);
                Color mCol = muted ? new Color(150, 45, 45) : new Color(36, 108, 86);
                _spriteBatch.Draw(_pixelTexture, muteBtn, mHov ? Color.Lerp(mCol, Color.White, 0.2f) : mCol);
                DrawBorder(muteBtn, muted ? Color.OrangeRed : Color.LimeGreen, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, muted ? "OFF" : "ON",
                    new Vector2(muteBtn.X + (muted ? 22 : 26), muteBtn.Y + 7), Color.White, 1.4f);

                // Minus button
                _spriteBatch.Draw(_pixelTexture, minusBtn, minusBtn.Contains(mousePt) ? new Color(70, 82, 105) : new Color(40, 48, 66));
                DrawBorder(minusBtn, Color.Gray, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "-", new Vector2(minusBtn.X + 10, minusBtn.Y + 4), Color.White, 2f);

                // Volume Slider Track & Fill
                _spriteBatch.Draw(_pixelTexture, slider, new Color(28, 34, 48));
                DrawBorder(slider, new Color(70, 90, 120), 1);
                float visualFill = muted ? 0f : volume;
                int fillW = (int)(slider.Width * visualFill);
                if (fillW > 0)
                {
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(slider.X + 1, slider.Y + 1, Math.Max(0, fillW - 2), slider.Height - 2), Color.Cyan);
                }
                // Slider knob
                int knobX = slider.X + Math.Clamp(fillW, 3, slider.Width - 3) - 3;
                _spriteBatch.Draw(_pixelTexture, new Rectangle(knobX, slider.Y - 3, 6, slider.Height + 6), Color.White);

                // Plus button
                _spriteBatch.Draw(_pixelTexture, plusBtn, plusBtn.Contains(mousePt) ? new Color(70, 82, 105) : new Color(40, 48, 66));
                DrawBorder(plusBtn, Color.Gray, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "+", new Vector2(plusBtn.X + 9, plusBtn.Y + 4), Color.White, 2f);
            }

            DrawAudioRow("MUSIC VOLUME", panel.Y + 82, _musicMuted, _musicVolume, musicMuteBtn, musicMinusBtn, musicSlider, musicPlusBtn);
            DrawAudioRow("SOUND EFFECTS", panel.Y + 154, _sfxMuted, _sfxVolume, sfxMuteBtn, sfxMinusBtn, sfxSlider, sfxPlusBtn);

            // Helper for action buttons
            void DrawActionBtn(Rectangle rect, string text, Color baseColor, Color borderCol)
            {
                bool hov = rect.Contains(mousePt);
                _spriteBatch.Draw(_pixelTexture, rect, hov ? Color.Lerp(baseColor, Color.White, 0.18f) : baseColor);
                DrawBorder(rect, hov ? Color.White : borderCol, hov ? 2 : 1);
                int textW = text.Length * 10;
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, text,
                    new Vector2(rect.Center.X - textW / 2, rect.Y + 13), Color.White, 1.7f);
            }

            DrawActionBtn(resumeBtn, "RESUME GAME", new Color(34, 115, 76), Color.LimeGreen);
            DrawActionBtn(saveBtn, _pauseSavedBannerTimer > 0f ? "GAME SAVED!" : "SAVE GAME",
                _pauseSavedBannerTimer > 0f ? new Color(34, 130, 95) : new Color(36, 82, 135), Color.Cyan);
            DrawActionBtn(mainMenuBtn, "SAVE & MAIN MENU", new Color(54, 64, 92), Color.CornflowerBlue);
            DrawActionBtn(exitBtn, "EXIT GAME", new Color(145, 38, 38), Color.OrangeRed);
        }

        private void SaveGame()
        {
            SaveData data = new SaveData();
            
            // Player Data
            data.PlayerX = _player.Position.X;
            data.PlayerY = _player.Position.Y;
            data.Oxygen = _player.Oxygen;
            data.Hunger = _player.Hunger;
            data.BackpackLevel = _player.Inventory.UpgradeLevel;
            data.SuitLevel = _player.SuitLevel;
            data.StoryState = (int)_currentStoryState;
            data.Day = _day;
            data.EquippedSuit = _player.EquippedSuit;
            data.EquippedLaser = _player.EquippedLaser;
            data.EquippedLantern = _player.EquippedLantern;
            data.EquippedAccessory = _player.EquippedAccessory;
            data.EquippedBag = _player.EquippedBag;
            data.HasUnlockedDrill = _hasUnlockedDrill;
            
            // Inventory
            for (int y = 0; y < _player.Inventory.Rows; y++)
            {
                for (int x = 0; x < _player.Inventory.Cols; x++)
                {
                    string item = _player.Inventory.GetItem(x, y);
                    if (item != null)
                    {
                        data.Inventory.Add(new SaveData.InventoryItemData
                        {
                            Name = item,
                            Count = _player.Inventory.GetItemCount(x, y),
                            X = x,
                            Y = y
                        });
                    }
                }
            }
            
            // Structures
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s)
                {
                    data.Structures.Add(new SaveData.StructureData
                    {
                        Id = s.Id,
                        Type = s.Type,
                        X = s.Position.X,
                        Y = s.Position.Y,
                        RepairStage = s.RepairStage,
                        ContributedMaterials = s.ContributedMaterials.Count > 0 ? new Dictionary<string, int>(s.ContributedMaterials) : null,
                        Rotation = s.Rotation,
                        DrillLevel = s.DrillLevel,
                        BiofuelTimer = s.BiofuelTimer,
                        DrillStorage = s.DrillStorage.Count > 0 ? new Dictionary<string, int>(s.DrillStorage) : null
                    });
                }
            }

            // Wires
            foreach (var w in _wires)
            {
                data.Wires.Add(new SaveData.WireConnectionData
                {
                    SourceId = w.SourceId,
                    TargetId = w.TargetId,
                    WireType = w.WireType
                });
            }

            // HAB Interior & Storage State
            data.InHab = _inHab;
            data.HabReturnX = _habReturnPosition.X;
            data.HabReturnY = _habReturnPosition.Y;
            data.HabLevel = _habLevel;
            data.HabCleaned = _habCleaned;
            data.HabDebrisInitialized = _habDebrisInitialized;
            data.HasSleptInHabBed = _hasSleptInHabBed;
            data.RespawnHabId = _respawnHabId;

            // Progression, XP, Tech Tree & Quests
            data.PlayerLevel = _playerLevel;
            data.PlayerXp = _playerXp;
            data.TechPoints = _techPoints;
            data.UnlockedBuildings = new List<string>(_unlockedBuildings);
            data.HoustonContacted = _houstonContacted;
            data.TotalAliensKilled = _totalAliensKilled;
            data.TotalDestroyersKilled = _totalDestroyersKilled;
            data.CompletedLaikaQuests = new List<string>(_completedLaikaQuests);
            data.HoustonQuests = new List<SaveData.HoustonQuestSaveData>();
            foreach (var hq in _houstonQuests)
            {
                data.HoustonQuests.Add(new SaveData.HoustonQuestSaveData
                {
                    Id = hq.Id,
                    Status = (int)hq.Status,
                    StartKills = hq.StartKills,
                    StartDestroyerKills = hq.StartDestroyerKills
                });
            }

            foreach (var d in _habDebris)
            {
                data.HabDebris.Add(new SaveData.HabDebrisData
                {
                    Kind = d.Kind,
                    RewardItem = d.RewardItem,
                    TileX = d.TileX,
                    TileY = d.TileY
                });
            }

            for (int hy = 0; hy < _habStorage.Rows; hy++)
            {
                for (int hx = 0; hx < _habStorage.Cols; hx++)
                {
                    string item = _habStorage.GetItem(hx, hy);
                    if (item != null)
                    {
                        data.HabStorage.Add(new SaveData.InventoryItemData
                        {
                            Name = item,
                            Count = _habStorage.GetItemCount(hx, hy),
                            X = hx,
                            Y = hy
                        });
                    }
                }
            }

            foreach (var f in _habFurniture)
            {
                data.HabFurniture.Add(new SaveData.HabFurnitureData
                {
                    Type = f.Type,
                    TileX = f.TileX,
                    TileY = f.TileY,
                    WidthTiles = f.WidthTiles,
                    HeightTiles = f.HeightTiles,
                    IsSolid = f.IsSolid
                });
            }
            
            try
            {
                data.Explored = _tileMap.GetExploredChunks();

                string jsonString = JsonSerializer.Serialize(data);
                File.WriteAllText(SaveFileName, jsonString);
                System.Console.WriteLine("Game Saved!");
                _saveExists = true;
                _saveAnimationTimer = 0.5f; // Trigger animation
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"Save Failed: {ex.Message}");
            }
        }

        private void LoadGame()
        {
            if (!File.Exists(SaveFileName)) return;

            try
            {
                string jsonString = File.ReadAllText(SaveFileName);
                SaveData data = JsonSerializer.Deserialize<SaveData>(jsonString);
                
                // Clear existing entities
                _entityManager.Clear();
                _aliens.Clear();
                _wires.Clear();
                _wireSourceStructure = null;
                _alienSpawnTimer = 0f;
                _hasUnlockedDrill = data.HasUnlockedDrill;
                
                // Update existing player instead of creating new one (preserves any references)
                _player.Position = new Vector2(data.PlayerX, data.PlayerY);
                // Safety check: if position is 0,0 (invalid save?), move to spawn
                if (_player.Position == Vector2.Zero)
                {
                    _player.Position = new Vector2(400, 304);
                }
                
                _player.Oxygen = data.Oxygen;
                _player.Hunger = data.Hunger;
                _player.SuitLevel = data.SuitLevel > 0 ? data.SuitLevel : 1;
                _currentStoryState = (StoryState)data.StoryState;
                _day = data.Day > 0 ? data.Day : 1;
                _player.Inventory.Clear();

                if (!string.IsNullOrEmpty(data.EquippedSuit)) _player.EquippedSuit = data.EquippedSuit;
                if (!string.IsNullOrEmpty(data.EquippedLaser)) _player.EquippedLaser = data.EquippedLaser;
                _player.EquippedLantern = data.EquippedLantern;
                _player.EquippedAccessory = data.EquippedAccessory;
                _player.EquippedBag = data.EquippedBag;

                // Backward compatibility: If save has BackpackLevel > 0 but no EquippedBag recorded
                if (string.IsNullOrEmpty(_player.EquippedBag) && data.BackpackLevel > 0)
                {
                    _player.EquippedBag = data.BackpackLevel >= 2 ? "Advanced Space Bag" : "Space Bag";
                }

                // Restore Backpack Size / UpgradeLevel based on bag or saved level
                int targetLevel = data.BackpackLevel;
                if (!string.IsNullOrEmpty(_player.EquippedBag))
                {
                    targetLevel = _player.EquippedBag == "Advanced Space Bag" ? 2 : 1;
                }
                _player.Inventory.SetUpgradeLevel(targetLevel);
                
                // Snap Camera
                _camera.Position = _player.Position;
                
                // Reset Intro/Menu state
                _spaceshipPosition = new Vector2(400, 200); // Set to landed position just in case
                _introTimer = 0f;

                // Restore Inventory to exact positions (or fallback to AddItem if coordinates shifted)
                if (data.Inventory != null)
                {
                    foreach (var item in data.Inventory)
                    {
                        if (item.X >= 0 && item.X < _player.Inventory.Cols && item.Y >= 0 && item.Y < _player.Inventory.Rows)
                        {
                            _player.Inventory.SetItem(item.X, item.Y, item.Name, item.Count);
                        }
                        else
                        {
                            _player.Inventory.AddItem(item.Name, item.Count);
                        }
                    }
                }
                
                // Restore Structures
                if (data.Structures != null)
                {
                    foreach (var sData in data.Structures)
                    {
                        // Create local copy to modify
                        var currentData = sData;

                        // Repair logic for corrupted save (missing Type)
                        if (string.IsNullOrEmpty(currentData.Type))
                        {
                            // Detect Spaceship by location (approx 400, 200)
                            if (Math.Abs(currentData.X - 400) < 10 && Math.Abs(currentData.Y - 200) < 10)
                            {
                                currentData.Type = "Spaceship";
                                currentData.RepairStage = 0; // Ensure it has a valid stage
                            }
                            else
                            {
                                // Unknown corrupted entity, skip it
                                continue;
                            }
                        }

                        Point dims = BuildCatalog.GetDimensions(currentData.Type);
                        Structure s = new Structure(new Vector2(currentData.X, currentData.Y), currentData.Type, dims.X, dims.Y);
                        if (!string.IsNullOrEmpty(currentData.Id)) s.Id = currentData.Id;
                        
                        s.Rotation = currentData.Rotation;
                        s.RepairStage = currentData.RepairStage;
                        s.DrillLevel = currentData.DrillLevel > 0 ? currentData.DrillLevel : 1;
                        s.BiofuelTimer = currentData.BiofuelTimer;
                        if (currentData.DrillStorage != null)
                        {
                            foreach (var kvp in currentData.DrillStorage)
                            {
                                s.AddToDrillStorage(kvp.Key, kvp.Value);
                            }
                        }
                        if (currentData.ContributedMaterials != null)
                        {
                            foreach (var kvp in currentData.ContributedMaterials)
                            {
                                s.ContributeMaterial(kvp.Key, kvp.Value);
                            }
                        }
                        _entityManager.AddEntity(s);
                    }
                }

                // Restore Wires
                if (data.Wires != null)
                {
                    foreach (var wData in data.Wires)
                    {
                        _wires.Add(new WireConnection
                        {
                            SourceId = wData.SourceId,
                            TargetId = wData.TargetId,
                            WireType = wData.WireType
                        });
                    }
                }

                // Migrate legacy Colony Depot saves -> consolidated Starter HAB at (1200, 600)
                List<Entity> legacyDepots = new List<Entity>();
                Structure existingHab = null;
                foreach (var entity in _entityManager.GetEntities())
                {
                    if (entity is Structure s)
                    {
                        if (s.Type == "Colony Depot") legacyDepots.Add(s);
                        else if (s.Type == "HAB" || s.Type == "HAB Dome") existingHab = s;
                    }
                }
                foreach (var depot in legacyDepots)
                {
                    RemoveWiresForStructure(((Structure)depot).Id);
                    _entityManager.RemoveEntity(depot);
                }
                if (existingHab == null)
                {
                    Structure starterHab = new Structure(new Vector2(1200, 600), "HAB", 100, 100);
                    starterHab.RepairStage = 0;
                    _entityManager.AddEntity(starterHab);
                }
                else if (legacyDepots.Count > 0 && Math.Abs(existingHab.Position.X - 238) < 40 && Math.Abs(existingHab.Position.Y - 240) < 40)
                {
                    // Relocate temporary crash-side HAB to the consolidated (1200, 600) colony site
                    existingHab.Position = new Vector2(1200, 600);
                }

                // Restore HAB Interior & Storage State
                _habLevel = data.HabLevel > 0 ? Math.Clamp(data.HabLevel, 1, 3) : 1;
                _habCleaned = data.HabCleaned;
                _habDebrisInitialized = data.HabDebrisInitialized;
                _hasSleptInHabBed = data.HasSleptInHabBed;
                _respawnHabId = data.RespawnHabId;

                // Restore Progression, XP, Tech Tree & Quests
                _playerLevel = data.PlayerLevel > 0 ? data.PlayerLevel : 1;
                _playerXp = Math.Max(0, data.PlayerXp);
                _techPoints = Math.Max(0, data.TechPoints);
                _unlockedBuildings = data.UnlockedBuildings != null && data.UnlockedBuildings.Count > 0
                    ? new HashSet<string>(data.UnlockedBuildings)
                    : new HashSet<string> { "Workbench", "Greenhouse", "Fence" };
                _houstonContacted = data.HoustonContacted;
                _totalAliensKilled = data.TotalAliensKilled;
                _totalDestroyersKilled = data.TotalDestroyersKilled;
                _completedLaikaQuests = data.CompletedLaikaQuests != null
                    ? new HashSet<string>(data.CompletedLaikaQuests)
                    : new HashSet<string>();

                InitDefaultHoustonQuests();
                if (data.HoustonQuests != null)
                {
                    foreach (var savedHq in data.HoustonQuests)
                    {
                        var hq = _houstonQuests.Find(x => x.Id == savedHq.Id);
                        if (hq != null)
                        {
                            hq.Status = (HoustonQuestStatus)savedHq.Status;
                            hq.StartKills = savedHq.StartKills;
                            hq.StartDestroyerKills = savedHq.StartDestroyerKills;
                        }
                    }
                }
                MigrateLegacyProgressionOnLoad();
                _habDebris.Clear();
                if (data.HabDebris != null && data.HabDebris.Count > 0)
                {
                    foreach (var d in data.HabDebris)
                    {
                        _habDebris.Add(new HabDebrisItem
                        {
                            Kind = d.Kind,
                            RewardItem = d.RewardItem,
                            TileX = d.TileX,
                            TileY = d.TileY
                        });
                    }
                }
                _habFurniture.Clear();
                if (data.HabFurniture != null && data.HabFurniture.Count > 0)
                {
                    foreach (var f in data.HabFurniture)
                    {
                        _habFurniture.Add(new HabFurnitureItem
                        {
                            Type = f.Type,
                            TileX = f.TileX,
                            TileY = f.TileY,
                            WidthTiles = f.WidthTiles,
                            HeightTiles = f.HeightTiles,
                            IsSolid = f.IsSolid
                        });
                    }
                }
                _habStorage = new Inventory();
                EnsureHabInitialized();
                if (data.HabStorage != null)
                {
                    foreach (var item in data.HabStorage)
                    {
                        if (item.X >= 0 && item.X < _habStorage.Cols && item.Y >= 0 && item.Y < _habStorage.Rows)
                            _habStorage.SetItem(item.X, item.Y, item.Name, item.Count);
                        else
                            _habStorage.AddItem(item.Name, item.Count);
                    }
                }
                _inHab = data.InHab;
                _player.IsInPressurizedHab = _inHab;
                _habReturnPosition = new Vector2(data.HabReturnX, data.HabReturnY);
                _enteredHabStructure = GetPrimaryHabStructure();
                if (_inHab)
                {
                    _camera.Position = new Vector2(HabRoomWidth / 2f, HabRoomHeight / 2f);
                }
                
                // Unstuck Logic: Check if player is inside the Spaceship (only when outside HAB)
                Rectangle shipRect = new Rectangle(400, 200, 384, 168);
                Rectangle playerRect = new Rectangle((int)_player.Position.X, (int)_player.Position.Y, 32, 64); // Approx player size
                
                if (!_inHab && shipRect.Intersects(playerRect))
                {
                    // Move player down to safe spot below the ship
                    _player.Position = new Vector2(400 + 192, 200 + 180);
                    _camera.Position = _player.Position;
                }
                
                // Add Player back to entity manager? 
                // The main Update loop handles _player separately, but _entityManager holds other things.
                // Wait, _player is NOT in _entityManager usually in this code base?
                // Lines 120+ in Update: _player.Update(...) is called explicitly.
                // Lines 247 in LoadContent: _player is created.
                // So _player is separate. Safe.
                
                // Restore Exploration
                if (data.Explored != null)
                {
                    _tileMap.LoadExploredChunks(data.Explored);
                }

                _currentGameState = GameState.Playing;
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"Load Failed: {ex.Message}");
            }
        }
    }
}
