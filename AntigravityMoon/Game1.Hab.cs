using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Media;

namespace AntigravityMoon
{
    public partial class Game1
    {
        // --- HAB Interior State ---
        private bool _inHab = false;
        private float _habTransitionCooldown = 0f;
        private Structure _enteredHabStructure = null;
        private Vector2 _habReturnPosition = Vector2.Zero;
        private int _habLevel = 1; // 1 = Starter (8x6), 2 = Expanded (10x8), 3 = Lunar Suite (12x9)
        private bool _habCleaned = false;
        private bool _habDebrisInitialized = false;
        private bool _hasSleptInHabBed = false;
        private string _respawnHabId = null;

        private bool _showHabStorageMenu = false;
        private bool _showHabUpgradeMenu = false;
        private bool _habDecorateMode = false;
        private HabFurnitureItem _movingHabFurniture = null;

        private Inventory _habStorage = new Inventory();

        private const int HabTileSize = 48;

        private class HabDebrisItem
        {
            public string Kind { get; set; }
            public string RewardItem { get; set; }
            public int TileX { get; set; }
            public int TileY { get; set; }
        }

        private class HabFurnitureItem
        {
            public string Type { get; set; } // "Bed", "Storage", "Terminal", "O2Vent", "Rug", "Plant"
            public int TileX { get; set; }
            public int TileY { get; set; }
            public int WidthTiles { get; set; }
            public int HeightTiles { get; set; }
            public bool IsSolid { get; set; }

            public Rectangle GetBounds()
            {
                return new Rectangle(TileX * HabTileSize, TileY * HabTileSize, WidthTiles * HabTileSize, HeightTiles * HabTileSize);
            }
        }

        private class HabCleanPuff
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Life;
            public float MaxLife;
            public Color Color;
        }

        private List<HabDebrisItem> _habDebris = new List<HabDebrisItem>();
        private List<HabFurnitureItem> _habFurniture = new List<HabFurnitureItem>();
        private List<HabCleanPuff> _habCleanPuffs = new List<HabCleanPuff>();

        private int HabCols => _habLevel <= 1 ? 8 : (_habLevel == 2 ? 10 : 12);
        private int HabRows => _habLevel <= 1 ? 6 : (_habLevel == 2 ? 8 : 9);
        private int HabRoomWidth => HabCols * HabTileSize;
        private int HabRoomHeight => HabRows * HabTileSize;

        private int GetHabStorageRows(int level)
        {
            return level <= 1 ? 3 : (level == 2 ? 6 : 9); // 15 / 30 / 45 slots
        }

        private Dictionary<string, int> GetHabUpgradeCosts(int repairStage)
        {
            switch (repairStage)
            {
                case 0: // Stage 0 -> 1: Repair Damaged Starter HAB Hull
                    return new Dictionary<string, int>
                    {
                        { "Rock", 6 },
                        { "Crystal", 3 }
                    };
                case 1: // Stage 1 -> 2: Tier 2 Expanded Quarters (10x8, 30 Storage Slots + Space Rug)
                    return new Dictionary<string, int>
                    {
                        { "Rock", 15 },
                        { "Crystal", 10 },
                        { "Metal", 5 }
                    };
                case 2: // Stage 2 -> 3: Tier 3 Luxury Lunar Suite (12x9, 45 Storage Slots + Lunar Bonsai)
                    return new Dictionary<string, int>
                    {
                        { "Rock", 30 },
                        { "Crystal", 20 },
                        { "Metal", 15 },
                        { "Ice Crystal", 5 }
                    };
                default:
                    return null;
            }
        }

        private bool IsHabRepaired()
        {
            Structure hab = GetPrimaryHabStructure();
            return hab != null && hab.RepairStage >= 1;
        }

        private int HabStageToTier(int repairStage)
        {
            if (repairStage <= 1) return 1;
            if (repairStage == 2) return 2;
            return 3;
        }

        private void EnsureHabInitialized()
        {
            _habLevel = Math.Clamp(_habLevel, 1, 3);
            _habStorage.ConfigureCustom(5, GetHabStorageRows(_habLevel), 99);

            if (!_habDebrisInitialized && !_habCleaned)
            {
                _habDebris.Clear();
                _habDebris.Add(new HabDebrisItem { Kind = "Crushed Crate", RewardItem = "Rock", TileX = 2, TileY = 2 });
                _habDebris.Add(new HabDebrisItem { Kind = "Loose Wiring", RewardItem = "Metal", TileX = 5, TileY = 2 });
                _habDebris.Add(new HabDebrisItem { Kind = "Lunar Dust Pile", RewardItem = "Rock", TileX = 1, TileY = 4 });
                _habDebris.Add(new HabDebrisItem { Kind = "Shattered Crystal", RewardItem = "Crystal", TileX = 4, TileY = 3 });
                _habDebris.Add(new HabDebrisItem { Kind = "Bent Hull Panel", RewardItem = "Metal", TileX = 6, TileY = 4 });
                _habDebris.Add(new HabDebrisItem { Kind = "Torn Thermal Foil", RewardItem = "Rock", TileX = 3, TileY = 4 });
                _habDebrisInitialized = true;
            }

            if (_habFurniture.Count == 0)
            {
                _habFurniture.Add(new HabFurnitureItem { Type = "Bed", TileX = 0, TileY = 0, WidthTiles = 2, HeightTiles = 2, IsSolid = true });
                _habFurniture.Add(new HabFurnitureItem { Type = "Terminal", TileX = 3, TileY = 0, WidthTiles = 2, HeightTiles = 1, IsSolid = true });
                _habFurniture.Add(new HabFurnitureItem { Type = "O2Vent", TileX = 5, TileY = 0, WidthTiles = 1, HeightTiles = 1, IsSolid = true });
                _habFurniture.Add(new HabFurnitureItem { Type = "Storage", TileX = 6, TileY = 0, WidthTiles = 2, HeightTiles = 1, IsSolid = true });
            }
        }

        private void ResetHabStateForNewGame()
        {
            _inHab = false;
            _enteredHabStructure = null;
            _habReturnPosition = Vector2.Zero;
            _habLevel = 1;
            _habCleaned = false;
            _habDebrisInitialized = false;
            _hasSleptInHabBed = false;
            _respawnHabId = null;
            _showHabStorageMenu = false;
            _showHabUpgradeMenu = false;
            _habDecorateMode = false;
            _movingHabFurniture = null;
            _habDebris.Clear();
            _habFurniture.Clear();
            _habCleanPuffs.Clear();
            _habStorage = new Inventory();
            EnsureHabInitialized();
            if (_player != null) _player.IsInPressurizedHab = false;
        }

        private Structure GetPrimaryHabStructure()
        {
            if (_enteredHabStructure != null) return _enteredHabStructure;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && (s.Type == "HAB" || s.Type == "HAB Dome"))
                    return s;
            }
            return null;
        }

        private Structure FindNearbyHab()
        {
            Rectangle playerReach = new Rectangle((int)_player.Position.X - 70, (int)_player.Position.Y - 70, 180, 180);
            Structure closest = null;
            float bestDist = float.MaxValue;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && (s.Type == "HAB" || s.Type == "HAB Dome"))
                {
                    if (s.GetBounds().Intersects(playerReach))
                    {
                        float d = Vector2.Distance(_player.Position, s.GetCenter());
                        if (d < bestDist)
                        {
                            bestDist = d;
                            closest = s;
                        }
                    }
                }
            }
            return closest;
        }

        private void EnterHab(Structure habStructure)
        {
            if (habStructure == null) return;

            _enteredHabStructure = habStructure;
            _habReturnPosition = _player.Position;

            // Sync upgrade level between structure RepairStage and interior tier
            // RepairStage 0 = Damaged Tier 1, 1 = Repaired Tier 1, 2 = Tier 2, 3 = Tier 3
            int maxStage = habStructure.RepairStage;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && (s.Type == "HAB" || s.Type == "HAB Dome"))
                    maxStage = Math.Max(maxStage, s.RepairStage);
            }
            habStructure.RepairStage = maxStage;
            _habLevel = HabStageToTier(maxStage);

            EnsureHabInitialized();

            _inHab = true;
            _habTransitionCooldown = 0.25f;
            _player.IsInPressurizedHab = true;
            _habDecorateMode = false;
            _movingHabFurniture = null;

            // Close any exterior menus / modes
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
            _showContributePopup = false;
            _buildModeState = BuildModeState.None;
            _player.CancelBuild();

            // Place player just inside the bottom airlock door
            _player.Position = new Vector2(HabRoomWidth / 2f - 20f, HabRoomHeight - HabTileSize - 16f);
            _camera.Position = new Vector2(HabRoomWidth / 2f, HabRoomHeight / 2f);
            ShowToast("ENTERED HAB - PRESSURIZED O2 SAFE", Color.Cyan, 2.5f);
        }

        private void ExitHab()
        {
            _inHab = false;
            _habTransitionCooldown = 0.25f;
            _player.IsInPressurizedHab = false;
            _showHabStorageMenu = false;
            _showHabUpgradeMenu = false;
            _showContributePopup = false;
            _habDecorateMode = false;
            _movingHabFurniture = null;

            if (_habReturnPosition != Vector2.Zero)
            {
                _player.Position = _habReturnPosition;
            }
            else if (_enteredHabStructure != null)
            {
                _player.Position = new Vector2(_enteredHabStructure.Position.X + _enteredHabStructure.Width / 2f - 20f,
                                               _enteredHabStructure.Position.Y + _enteredHabStructure.Height + 14f);
            }
            else
            {
                _player.Position = new Vector2(280, 360);
            }

            _camera.Position = _player.Position;
            ShowToast("EXITED HAB TO LUNAR SURFACE", Color.LightGray, 2.0f);
        }

        private void OnHabUpgraded(Structure hab)
        {
            int stage = Math.Clamp(hab.RepairStage, 0, 3);
            int newLevel = HabStageToTier(stage);
            _habLevel = newLevel;
            _habStorage.ConfigureCustom(5, GetHabStorageRows(_habLevel), 99);

            // Sync all HAB structures to share the repaired/upgraded stage
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && (s.Type == "HAB" || s.Type == "HAB Dome"))
                {
                    s.RepairStage = stage;
                }
            }

            if (stage == 1)
            {
                ShowToast("HAB HULL REPAIRED! FULL LIFE SUPPORT & EXPANSIONS UNLOCKED!", Color.Cyan, 4.5f);
                CheckHabSetupQuestCompletion();
                return;
            }

            // Add bonus unlockable decor when expanding the room
            if (_habLevel >= 2 && !_habFurniture.Exists(f => f.Type == "Rug"))
            {
                _habFurniture.Add(new HabFurnitureItem { Type = "Rug", TileX = 3, TileY = 3, WidthTiles = 3, HeightTiles = 2, IsSolid = false });
            }
            if (_habLevel >= 3 && !_habFurniture.Exists(f => f.Type == "Plant"))
            {
                _habFurniture.Add(new HabFurnitureItem { Type = "Plant", TileX = HabCols - 1, TileY = HabRows - 2, WidthTiles = 1, HeightTiles = 1, IsSolid = true });
            }

            int slots = 5 * GetHabStorageRows(_habLevel);
            ShowToast($"HAB UPGRADED TO TIER {_habLevel}! ({HabCols}x{HabRows} ROOM, {slots} STORAGE)", Color.LimeGreen, 4.5f);
        }

        private void CheckHabSetupQuestCompletion()
        {
            if (_currentStoryState != StoryState.WaitingForHabCleanup) return;
            if (!_habCleaned || !IsHabRepaired()) return;

            TriggerDialogue("L.A.I.K.A. (AI)", new List<string>
            {
                "Outstanding work, Commander! The HAB is clean, sealed, and fully operational!",
                "You can rest in the Bed to restore stats & pass the day, stash gear\nin the Storage Locker, or expand the HAB further at the Terminal.",
                "Press 'F' anytime inside to rearrange your furniture! You can also\nbuild extra outpost HABs anywhere on the moon via the Build Menu.",
                "Next mission: head outside, gather 3 Rocks, and build a Workbench (Press 'B')."
            });
            _currentStoryState = StoryState.WaitingForWorkbench;
        }

        private Rectangle GetHabExitDoorRect()
        {
            return new Rectangle(HabRoomWidth / 2 - 34, HabRoomHeight - 36, 68, 60);
        }

        private Rectangle GetHabExitTriggerRect()
        {
            return new Rectangle(HabRoomWidth / 2 - 48, HabRoomHeight - 54, 96, 68);
        }

        private void SpawnHabCleanBurst(Vector2 center, Color baseColor)
        {
            for (int i = 0; i < 10; i++)
            {
                float angle = (float)(_random.NextDouble() * Math.PI * 2);
                float speed = 35f + (float)_random.NextDouble() * 65f;
                _habCleanPuffs.Add(new HabCleanPuff
                {
                    Position = center,
                    Velocity = new Vector2((float)Math.Cos(angle) * speed, (float)Math.Sin(angle) * speed),
                    Life = 0.45f,
                    MaxLife = 0.45f,
                    Color = i % 2 == 0 ? baseColor : Color.LightCyan
                });
            }
        }

        private void CleanHabDebris(HabDebrisItem debris)
        {
            Vector2 center = new Vector2(debris.TileX * HabTileSize + HabTileSize / 2f, debris.TileY * HabTileSize + HabTileSize / 2f);
            SpawnHabCleanBurst(center, Color.Tan);
            _habDebris.Remove(debris);

            string rewardNote = "";
            if (!string.IsNullOrEmpty(debris.RewardItem))
            {
                if (_player.Inventory.AddItem(debris.RewardItem))
                {
                    rewardNote = $" (+1 {debris.RewardItem.ToUpper()})";
                }
                else if (_habStorage.AddItem(debris.RewardItem))
                {
                    rewardNote = $" (+1 {debris.RewardItem.ToUpper()} -> LOCKER)";
                }
            }

            if (_habDebris.Count > 0)
            {
                ShowToast($"CLEANED {debris.Kind.ToUpper()}{rewardNote} ({_habDebris.Count} LEFT)", Color.LimeGreen, 2.8f);
            }
            else
            {
                _habCleaned = true;
                if (!IsHabRepaired())
                {
                    ShowToast("HAB CLEAN! NOW REPAIR HULL AT THE HAB TERMINAL (6 ROCK, 3 CRYSTAL)", Color.Gold, 4.5f);
                }
                else
                {
                    ShowToast("HAB COMPLETELY CLEAN!", Color.Cyan, 3.5f);
                    CheckHabSetupQuestCompletion();
                }
            }
        }

        private void UpdateHabInterior(GameTime gameTime, KeyboardState currentKeyboardState, MouseState currentMouseState)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            EnsureHabInitialized();

            // Update cleaning particle puffs
            for (int i = _habCleanPuffs.Count - 1; i >= 0; i--)
            {
                _habCleanPuffs[i].Position += _habCleanPuffs[i].Velocity * dt;
                _habCleanPuffs[i].Velocity *= 0.92f;
                _habCleanPuffs[i].Life -= dt;
                if (_habCleanPuffs[i].Life <= 0f) _habCleanPuffs.RemoveAt(i);
            }

            // Toggle Decorate / Rearrange Furniture Mode with F (when no modal is open)
            if (currentKeyboardState.IsKeyDown(Keys.F) && !_prevKeyboardState.IsKeyDown(Keys.F) &&
                !_showInventory && !_showHabStorageMenu && !_showHabUpgradeMenu && !_showContributePopup)
            {
                _habDecorateMode = !_habDecorateMode;
                _movingHabFurniture = null;
                ShowToast(_habDecorateMode ? "DECORATE MODE: CLICK FURNITURE TO MOVE IT" : "EXITED DECORATE MODE",
                    _habDecorateMode ? Color.Gold : Color.LightGray, 2.5f);
            }

            // Gently inform player if they try to open exterior Build Menu inside HAB
            if (currentKeyboardState.IsKeyDown(Keys.B) && !_prevKeyboardState.IsKeyDown(Keys.B) &&
                !_showInventory && !_showHabStorageMenu && !_showHabUpgradeMenu && !_showContributePopup)
            {
                ShowToast("EXIT HAB TO BUILD OUTSIDE (PRESS F TO ARRANGE ROOM)", Color.Orange, 3.0f);
            }

            bool anyModalOpen = _showInventory || _showHabStorageMenu || _showHabUpgradeMenu || _showContributePopup || _showTechTreeMenu || _showRadarMenu;

            // Handle HAB Storage Menu Clicks
            if (_showHabStorageMenu)
            {
                HandleHabStorageMenuInput(currentMouseState);
            }
            // Handle HAB Upgrade Menu Clicks (when Contribute popup is NOT on top)
            else if (_showHabUpgradeMenu && !_showContributePopup)
            {
                if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    HandleHabUpgradeMenuClick(new Vector2(currentMouseState.X, currentMouseState.Y));
                }
            }

            // Collect solid furniture rectangles for player collision
            List<Rectangle> solidFurniture = new List<Rectangle>();
            foreach (var f in _habFurniture)
            {
                if (f.IsSolid && f != _movingHabFurniture)
                {
                    solidFurniture.Add(f.GetBounds());
                }
            }

            // Update player movement inside the HAB (O2 decay paused inside; recharges if wired to a Greenhouse!)
            _player.IsInPressurizedHab = true;
            if (IsHabConnectedToGreenhouse() && _player.Oxygen < 100f)
            {
                _player.Oxygen = Math.Min(100f, _player.Oxygen + 25f * dt);
            }
            _player.UpdateInsideHab(gameTime, new Rectangle(0, 0, HabRoomWidth, HabRoomHeight), solidFurniture, !anyModalOpen);

            // Smoothly center camera on HAB room (shifted slightly up so bulkhead wall + floor + airlock frame cleanly)
            Vector2 targetCam = new Vector2(HabRoomWidth / 2f, HabRoomHeight / 2f - 18f);
            _camera.Position = Vector2.Lerp(_camera.Position, targetCam, Math.Min(dt * 10f, 1f));

            if (anyModalOpen) return;

            Vector2 mouseWorldPos = _camera.ScreenToWorld(new Vector2(currentMouseState.X, currentMouseState.Y));
            Rectangle playerRect = new Rectangle((int)_player.Position.X, (int)_player.Position.Y, 40, 40);

            // Decorate Mode interaction
            if (_habDecorateMode)
            {
                if (currentMouseState.RightButton == ButtonState.Pressed && _prevMouseState.RightButton == ButtonState.Released)
                {
                    if (_movingHabFurniture != null)
                        _movingHabFurniture = null;
                    else
                        _habDecorateMode = false;
                }
                else if (currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
                {
                    int tx = (int)Math.Floor(mouseWorldPos.X / HabTileSize);
                    int ty = (int)Math.Floor(mouseWorldPos.Y / HabTileSize);

                    if (_movingHabFurniture == null)
                    {
                        foreach (var f in _habFurniture)
                        {
                            if (f.GetBounds().Contains(mouseWorldPos) || GetHabFurnitureVisualRect(f).Contains(mouseWorldPos))
                            {
                                _movingHabFurniture = f;
                                break;
                            }
                        }
                    }
                    else
                    {
                        // Validate placement inside room bounds, clear of door and other solid furniture
                        bool inBounds = tx >= 0 && ty >= 0 && tx + _movingHabFurniture.WidthTiles <= HabCols && ty + _movingHabFurniture.HeightTiles <= HabRows;
                        Rectangle candidate = new Rectangle(tx * HabTileSize, ty * HabTileSize, _movingHabFurniture.WidthTiles * HabTileSize, _movingHabFurniture.HeightTiles * HabTileSize);
                        bool blocksDoor = _movingHabFurniture.IsSolid && candidate.Intersects(GetHabExitTriggerRect());
                        bool overlapsOther = false;
                        foreach (var other in _habFurniture)
                        {
                            if (other == _movingHabFurniture) continue;
                            if ((other.IsSolid || _movingHabFurniture.IsSolid) && other.Type != "Rug" && _movingHabFurniture.Type != "Rug")
                            {
                                if (other.GetBounds().Intersects(candidate)) { overlapsOther = true; break; }
                            }
                        }
                        if (inBounds && !blocksDoor && !overlapsOther)
                        {
                            _movingHabFurniture.TileX = tx;
                            _movingHabFurniture.TileY = ty;
                            _movingHabFurniture = null;
                            ShowToast("FURNITURE PLACED!", Color.Gold, 1.5f);
                        }
                        else
                        {
                            ShowToast("CANNOT PLACE HERE (BLOCKED OR DOORWAY)", Color.OrangeRed, 2.0f);
                        }
                    }
                }
                return;
            }

            // 'E' Key interaction inside HAB
            if (_habTransitionCooldown <= 0f && currentKeyboardState.IsKeyDown(Keys.E) && !_prevKeyboardState.IsKeyDown(Keys.E))
            {
                if (playerRect.Intersects(GetHabExitTriggerRect()))
                {
                    ExitHab();
                    return;
                }

                // Check closest interactive furniture within reach
                Rectangle reach = new Rectangle(playerRect.X - 30, playerRect.Y - 30, playerRect.Width + 60, playerRect.Height + 60);
                foreach (var f in _habFurniture)
                {
                    if (f.Type == "Rug" || f.Type == "Plant") continue;
                    if (f.GetBounds().Intersects(reach))
                    {
                        InteractWithHabFurniture(f);
                        return;
                    }
                }
            }

            // Left-Click interaction inside HAB
            if (_habTransitionCooldown <= 0f && currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released)
            {
                // 1. Check Debris piles first!
                for (int i = _habDebris.Count - 1; i >= 0; i--)
                {
                    var d = _habDebris[i];
                    Rectangle dRect = new Rectangle(d.TileX * HabTileSize + 4, d.TileY * HabTileSize + 4, HabTileSize - 8, HabTileSize - 8);
                    if (dRect.Contains(mouseWorldPos))
                    {
                        CleanHabDebris(d);
                        return;
                    }
                }

                // 2. Check Airlock Exit Door
                if (GetHabExitTriggerRect().Contains(mouseWorldPos) || GetHabExitDoorRect().Contains(mouseWorldPos))
                {
                    ExitHab();
                    return;
                }

                // 3. Check Furniture
                foreach (var f in _habFurniture)
                {
                    if (f.Type == "Rug" || f.Type == "Plant") continue;
                    if (f.GetBounds().Contains(mouseWorldPos) || GetHabFurnitureVisualRect(f).Contains(mouseWorldPos))
                    {
                        InteractWithHabFurniture(f);
                        return;
                    }
                }
            }
        }

        private Vector2 GetShipRespawnPosition()
        {
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Type == "Spaceship")
                {
                    return new Vector2(s.Position.X + s.Width / 2f - 20f, s.Position.Y + s.Height + 16f);
                }
            }
            return new Vector2(_spaceshipPosition.X + 192f, _spaceshipPosition.Y + 184f);
        }

        private Vector2 GetHabBedWakePosition()
        {
            EnsureHabInitialized();
            HabFurnitureItem bed = _habFurniture.Find(f => f.Type == "Bed");
            if (bed != null)
            {
                Rectangle bedRect = bed.GetBounds();
                // Try just below the bed first, then to its right, then to its left, then above
                Vector2[] candidates = new Vector2[]
                {
                    new Vector2(bedRect.X + 8, bedRect.Bottom + 6),
                    new Vector2(bedRect.Right + 6, bedRect.Y + 8),
                    new Vector2(bedRect.Left - 46, bedRect.Y + 8),
                    new Vector2(bedRect.X + 8, bedRect.Top - 46)
                };
                Rectangle room = new Rectangle(0, 0, HabRoomWidth, HabRoomHeight);
                foreach (var pos in candidates)
                {
                    Rectangle pRect = new Rectangle((int)pos.X, (int)pos.Y, 40, 40);
                    if (!room.Contains(pRect)) continue;
                    bool blocked = false;
                    foreach (var f in _habFurniture)
                    {
                        if (f.IsSolid && f.GetBounds().Intersects(pRect)) { blocked = true; break; }
                    }
                    if (!blocked) return pos;
                }
            }
            return new Vector2(HabRoomWidth / 2f - 20f, HabRoomHeight / 2f - 20f);
        }

        private void RespawnPlayerMinecraftStyle()
        {
            // Restore surface music if player died underground in a cave
            if (_inTunnel)
            {
                _inTunnel = false;
                if (_backgroundMusic != null)
                {
                    MediaPlayer.Stop();
                    MediaPlayer.IsRepeating = true;
                    ApplyMusicVolume();
                    MediaPlayer.Play(_backgroundMusic);
                }
            }

            if (_hasSleptInHabBed)
            {
                Structure respawnHab = !string.IsNullOrEmpty(_respawnHabId)
                    ? FindStructureById(_respawnHabId)
                    : GetPrimaryHabStructure();

                if (respawnHab != null && (respawnHab.Type == "HAB" || respawnHab.Type == "HAB Dome"))
                {
                    _player.DoRespawn(Vector2.Zero);
                    EnterHab(respawnHab);
                    // Override return position so exiting the airlock puts you right outside THAT HAB (not back where you died!)
                    _habReturnPosition = new Vector2(
                        respawnHab.Position.X + respawnHab.Width / 2f - 20f,
                        respawnHab.Position.Y + respawnHab.Height + 16f);
                    // Wake up right beside the bed inside the HAB
                    _player.Position = GetHabBedWakePosition();
                    _camera.Position = new Vector2(HabRoomWidth / 2f, HabRoomHeight / 2f - 18f);
                    ShowToast("RESPAWNED AT YOUR HAB BED!", Color.Cyan, 3.5f);
                    return;
                }

                // Fallback if that outpost HAB was demolished
                _hasSleptInHabBed = false;
                _respawnHabId = null;
                _inHab = false;
                _player.IsInPressurizedHab = false;
                Vector2 fallbackShipPos = GetShipRespawnPosition();
                _player.DoRespawn(fallbackShipPos);
                _camera.Position = _player.Position;
                ShowToast("HAB BED MISSING - RESPAWNED OUTSIDE SHIP!", Color.Orange, 3.5f);
                return;
            }

            // Default before sleeping in any bed: respawn right outside the crashed spaceship
            _inHab = false;
            _player.IsInPressurizedHab = false;
            Vector2 shipSpawn = GetShipRespawnPosition();
            _player.DoRespawn(shipSpawn);
            _camera.Position = _player.Position;
            ShowToast("RESPAWNED OUTSIDE CRASHED SHIP", Color.Cyan, 3.0f);
        }

        private void InteractWithHabFurniture(HabFurnitureItem f)
        {
            if (f.Type == "Bed")
            {
                _hasSleptInHabBed = true;
                Structure currentHab = _enteredHabStructure ?? GetPrimaryHabStructure();
                if (currentHab != null) _respawnHabId = currentHab.Id;

                _isSleeping = true;
                _sleepTimer = 0f;
                _sleepTriggered = false;
            }
            else if (f.Type == "Storage")
            {
                _showHabStorageMenu = true;
                _showInventory = false;
            }
            else if (f.Type == "Terminal")
            {
                _interactedStructure = GetPrimaryHabStructure();
                _showHabUpgradeMenu = true;
                _showInventory = false;
            }
            else if (f.Type == "O2Vent")
            {
                if (IsHabConnectedToGreenhouse())
                {
                    _player.RefillOxygen();
                    ShowToast("GREENHOUSE O2 LINK: SUIT REFILLED TO 100%!", Color.LimeGreen, 2.5f);
                }
                else
                {
                    ShowToast("WIRE A GREENHOUSE TO THE HAB (B -> WIRE) FOR O2 REFILLS!", Color.Orange, 3.5f);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  HAB INTERIOR WORLD DRAWING (16-BIT PIXEL ART + Y-SORTED DEPTH)
        // ═══════════════════════════════════════════════════════════════════════

        private Rectangle GetHabFurnitureVisualRect(HabFurnitureItem f)
        {
            Rectangle baseRect = f.GetBounds();
            // Preserve crisp native pixel-art aspect ratios anchored cleanly at each item's floor footprint!
            return f.Type switch
            {
                "Bed" => new Rectangle(baseRect.X + 2, baseRect.Y - 12, baseRect.Width - 4, baseRect.Height + 10),
                "Storage" => new Rectangle(baseRect.Center.X - 30, baseRect.Bottom - 84, 60, 86),
                "Terminal" => new Rectangle(baseRect.Center.X - 42, baseRect.Bottom - 70, 84, 72),
                "O2Vent" => new Rectangle(baseRect.Center.X - 24, baseRect.Bottom - 74, 48, 76),
                "Plant" => new Rectangle(baseRect.Center.X - 24, baseRect.Bottom - 58, 48, 58),
                "Rug" => new Rectangle(baseRect.X + 4, baseRect.Y + 6, baseRect.Width - 8, baseRect.Height - 12),
                _ => baseRect
            };
        }

        private void DrawHabInteriorWorld(GameTime gameTime, Vector2 mouseWorldPos)
        {
            double time = gameTime.TotalGameTime.TotalSeconds;
            int wallHeight = 72;
            int sideThick = 16;
            int bottomThick = 24;

            // 1. Deep space starfield outside the HAB dome
            Random starRng = new Random(4207);
            for (int i = 0; i < 110; i++)
            {
                int sx = starRng.Next(-380, HabRoomWidth + 380);
                int sy = starRng.Next(-320, HabRoomHeight + 300);
                if (sx > -sideThick - 10 && sx < HabRoomWidth + sideThick + 10 && sy > -wallHeight - 20 && sy < HabRoomHeight + bottomThick + 10) continue;
                float twinkle = 0.4f + 0.6f * (float)Math.Sin(time * (1.4 + (i % 4) * 0.65) + i);
                int sz = (i % 6 == 0) ? 3 : 2;
                Color starCol = (i % 7 == 0) ? Color.LightCyan : ((i % 11 == 0) ? Color.LightGoldenrodYellow : Color.White);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(sx, sy, sz, sz), starCol * (twinkle * 0.8f));
            }

            // 2. Outer metallic hull shell (dark outlined pixel-art casing)
            Color hullOutline = new Color(18, 22, 30);
            Color hullBody = new Color(46, 56, 72);
            Color hullBevel = new Color(76, 90, 112);

            Rectangle outerShell = new Rectangle(-sideThick - 4, -wallHeight - 12, HabRoomWidth + (sideThick + 4) * 2, HabRoomHeight + wallHeight + bottomThick + 18);
            _spriteBatch.Draw(_pixelTexture, outerShell, hullOutline);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(outerShell.X + 3, outerShell.Y + 3, outerShell.Width - 6, outerShell.Height - 6), hullBody);
            DrawBorder(new Rectangle(outerShell.X + 3, outerShell.Y + 3, outerShell.Width - 6, outerShell.Height - 6), hullBevel, 2);

            // Ambient lighting tint (dim weathered before repair/cleanup -> crisp pressurized once restored!)
            bool habRepaired = IsHabRepaired();
            Color roomTint = (_habCleaned && habRepaired)
                ? (_habLevel >= 3 ? Color.White : new Color(242, 246, 255))
                : (!habRepaired ? new Color(192, 182, 174) : new Color(214, 208, 198));

            // 3. Top Pixel-Art Bulkhead Wall with Earth-view Porthole Windows (each panel spans 2 floor tiles = 96x72!)
            Texture2D wallWindowTex = _textures.ContainsKey("hab_wall_window") ? _textures["hab_wall_window"] : null;
            Texture2D wallPlainTex = _textures.ContainsKey("hab_wall_plain") ? _textures["hab_wall_plain"] : wallWindowTex;
            int panelCount = HabCols / 2;
            for (int p = 0; p < panelCount; p++)
            {
                // Place porthole windows evenly along the bulkhead
                bool useWindow = (panelCount <= 4) ? (p == 1 || p == 2) : (p == 1 || p == panelCount - 2 || (panelCount >= 6 && p == 3));
                Texture2D panelTex = useWindow ? wallWindowTex : wallPlainTex;
                Rectangle panelRect = new Rectangle(p * HabTileSize * 2, -wallHeight, HabTileSize * 2, wallHeight);
                if (panelTex != null)
                {
                    _spriteBatch.Draw(panelTex, panelRect, roomTint);
                }
                else
                {
                    _spriteBatch.Draw(_pixelTexture, panelRect, new Color(54, 66, 86));
                }
            }

            // Subtle hull crack marks on bulkhead wall while HAB hull still needs repairs
            if (!habRepaired)
            {
                DrawLine(_spriteBatch, _pixelTexture, new Vector2(56, -60), new Vector2(74, -40), new Color(22, 24, 30), 2);
                DrawLine(_spriteBatch, _pixelTexture, new Vector2(74, -40), new Vector2(68, -22), new Color(22, 24, 30), 2);
                DrawLine(_spriteBatch, _pixelTexture, new Vector2(HabRoomWidth - 78, -56), new Vector2(HabRoomWidth - 62, -32), new Color(22, 24, 30), 2);
                DrawLine(_spriteBatch, _pixelTexture, new Vector2(HabRoomWidth - 62, -32), new Vector2(HabRoomWidth - 70, -14), new Color(22, 24, 30), 2);
            }

            // 4. Pixel-Art Metallic Floor Grid
            Texture2D floorTex = _textures.ContainsKey("hab_floor") ? _textures["hab_floor"] : null;
            for (int ty = 0; ty < HabRows; ty++)
            {
                for (int tx = 0; tx < HabCols; tx++)
                {
                    Rectangle tileRect = new Rectangle(tx * HabTileSize, ty * HabTileSize, HabTileSize, HabTileSize);
                    if (floorTex != null)
                    {
                        // Very subtle alternating shade so tile layout reads clearly
                        Color tTint = ((tx + ty) % 2 == 0) ? roomTint : new Color((int)(roomTint.R * 0.95f), (int)(roomTint.G * 0.95f), (int)(roomTint.B * 0.97f));
                        _spriteBatch.Draw(floorTex, tileRect, tTint);
                    }
                    else
                    {
                        _spriteBatch.Draw(_pixelTexture, tileRect, ((tx + ty) % 2 == 0) ? new Color(62, 72, 88) : new Color(56, 66, 80));
                    }

                    if (_habDecorateMode)
                    {
                        DrawBorder(tileRect, Color.Cyan * 0.45f, 1);
                    }
                }
            }

            // Subtle ambient wall-to-floor contact shadow along top & side walls
            _spriteBatch.Draw(_pixelTexture, new Rectangle(0, 0, HabRoomWidth, 8), Color.Black * 0.30f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(0, 0, 6, HabRoomHeight), Color.Black * 0.22f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(HabRoomWidth - 6, 0, 6, HabRoomHeight), Color.Black * 0.22f);

            // 5. Floor-layer Decor (Rugs sit flat underneath player & furniture)
            foreach (var f in _habFurniture)
            {
                if (f.Type == "Rug" && f != _movingHabFurniture)
                    DrawHabFurnitureItem(f, mouseWorldPos, gameTime);
            }

            // 6. Y-Sorted Depth Layer: Furniture + Messy Debris + Animated Astronaut!
            var drawables = new List<(float SortY, Action DrawAction)>();

            foreach (var f in _habFurniture)
            {
                if (f.Type == "Rug" || f == _movingHabFurniture) continue;
                var captured = f;
                drawables.Add((captured.GetBounds().Bottom, () => DrawHabFurnitureItem(captured, mouseWorldPos, gameTime)));
            }

            foreach (var d in _habDebris)
            {
                var captured = d;
                float dBottom = (captured.TileY + 1) * HabTileSize;
                drawables.Add((dBottom, () => DrawHabDebris(captured, mouseWorldPos, time)));
            }

            drawables.Add((_player.Position.Y + 40f, () =>
                _player.Draw(_spriteBatch, _textures.ContainsKey("astronaut") ? _textures["astronaut"] : _pixelTexture, _textures, _shadowTexture, true)
            ));

            drawables.Sort((a, b) => a.SortY.CompareTo(b.SortY));
            foreach (var item in drawables)
            {
                item.DrawAction();
            }

            // 7. Bottom Pixel-Art Airlock Exit Door
            Rectangle doorRect = GetHabExitDoorRect();
            bool doorHover = GetHabExitTriggerRect().Contains(mouseWorldPos) || doorRect.Contains(mouseWorldPos);
            if (_textures.TryGetValue("hab_airlock", out Texture2D airlockTex) && airlockTex != _pixelTexture)
            {
                if (doorHover)
                {
                    _spriteBatch.Draw(airlockTex, new Rectangle(doorRect.X - 2, doorRect.Y - 2, doorRect.Width + 4, doorRect.Height + 4), Color.Cyan * 0.45f);
                }
                _spriteBatch.Draw(airlockTex, doorRect, doorHover ? Color.White : new Color(235, 240, 248));
            }
            else
            {
                _spriteBatch.Draw(_pixelTexture, doorRect, doorHover ? new Color(85, 130, 155) : new Color(64, 86, 106));
            }
            if (doorHover)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "EXIT AIRLOCK", new Vector2(doorRect.Center.X - 38, doorRect.Y - 14), Color.Yellow, 1f);
            }

            // 8. Cleaning Particle Puffs
            foreach (var puff in _habCleanPuffs)
            {
                float alpha = Math.Clamp(puff.Life / puff.MaxLife, 0f, 1f);
                int sz = (int)(3 + alpha * 4);
                _spriteBatch.Draw(_pixelTexture, new Rectangle((int)puff.Position.X - sz / 2, (int)puff.Position.Y - sz / 2, sz, sz), puff.Color * alpha);
            }

            // 9. Decorate Mode Ghost when repositioning furniture
            if (_habDecorateMode && _movingHabFurniture != null)
            {
                int tx = (int)Math.Floor(mouseWorldPos.X / HabTileSize);
                int ty = (int)Math.Floor(mouseWorldPos.Y / HabTileSize);
                Rectangle ghostFootprint = new Rectangle(tx * HabTileSize, ty * HabTileSize, _movingHabFurniture.WidthTiles * HabTileSize, _movingHabFurniture.HeightTiles * HabTileSize);
                bool inBounds = tx >= 0 && ty >= 0 && tx + _movingHabFurniture.WidthTiles <= HabCols && ty + _movingHabFurniture.HeightTiles <= HabRows;
                Color ghostTint = inBounds ? Color.Gold * 0.45f : Color.Red * 0.45f;
                _spriteBatch.Draw(_pixelTexture, ghostFootprint, ghostTint);
                DrawBorder(ghostFootprint, inBounds ? Color.Yellow : Color.Red, 2);

                // Draw semi-transparent sprite preview at ghost position
                var tempItem = new HabFurnitureItem
                {
                    Type = _movingHabFurniture.Type,
                    TileX = tx,
                    TileY = ty,
                    WidthTiles = _movingHabFurniture.WidthTiles,
                    HeightTiles = _movingHabFurniture.HeightTiles
                };
                string ghostKey = GetHabFurnitureTextureKey(_movingHabFurniture.Type);
                if (ghostKey != null && _textures.TryGetValue(ghostKey, out Texture2D gTex))
                {
                    _spriteBatch.Draw(gTex, GetHabFurnitureVisualRect(tempItem), (inBounds ? Color.White : Color.Salmon) * 0.7f);
                }
            }
        }

        private string GetHabFurnitureTextureKey(string type)
        {
            return type switch
            {
                "Bed" => "hab_bed",
                "Storage" => "hab_locker",
                "Terminal" => "hab_terminal",
                "O2Vent" => "hab_o2vent",
                "Rug" => "hab_rug",
                "Plant" => "hab_plant",
                _ => null
            };
        }

        private void DrawHabFurnitureItem(HabFurnitureItem f, Vector2 mouseWorldPos, GameTime gameTime)
        {
            Rectangle baseRect = f.GetBounds();
            Rectangle visRect = GetHabFurnitureVisualRect(f);
            bool hover = baseRect.Contains(mouseWorldPos) || visRect.Contains(mouseWorldPos);
            double t = gameTime.TotalGameTime.TotalSeconds;

            // Ground shadow underneath solid furniture
            if (f.Type != "Rug" && _shadowTexture != null)
            {
                Rectangle sh = new Rectangle(visRect.X + 4, baseRect.Bottom - 10, visRect.Width - 8, 14);
                _spriteBatch.Draw(_shadowTexture, sh, Color.Black * 0.42f);
            }

            string texKey = GetHabFurnitureTextureKey(f.Type);
            Color tint = Color.White;
            if (f.Type == "O2Vent")
            {
                bool o2Linked = IsHabConnectedToGreenhouse();
                tint = o2Linked ? Color.White : new Color(175, 180, 192);
            }

            if (texKey != null && _textures.TryGetValue(texKey, out Texture2D tex) && tex != _pixelTexture)
            {
                // Soft highlight outline when hovering interactive/movable items
                bool interactive = f.Type != "Rug" && f.Type != "Plant";
                if (hover && (interactive || _habDecorateMode))
                {
                    Color glow = _habDecorateMode ? Color.Gold : Color.Cyan;
                    _spriteBatch.Draw(tex, new Rectangle(visRect.X - 2, visRect.Y - 2, visRect.Width + 4, visRect.Height + 4), glow * 0.45f);
                }
                _spriteBatch.Draw(tex, visRect, tint);
            }
            else
            {
                _spriteBatch.Draw(_pixelTexture, baseRect, new Color(75, 88, 108));
                DrawBorder(baseRect, hover ? Color.Yellow : Color.Black, 2);
            }

            // Subtle animated status LED accent for O2 Vent (pulsing green when linked, amber when unlinked)
            if (f.Type == "O2Vent")
            {
                bool o2Linked = IsHabConnectedToGreenhouse();
                float pulse = 0.65f + 0.35f * (float)Math.Sin(t * 4.0);
                Color dotCol = o2Linked ? Color.LimeGreen : Color.Orange;
                _spriteBatch.Draw(_pixelTexture, new Rectangle(visRect.Center.X - 3, visRect.Bottom - 18, 6, 4), dotCol * pulse);
            }

            // Hover tooltips
            if (hover)
            {
                string label = null;
                Color labelColor = Color.Yellow;
                if (_habDecorateMode)
                {
                    label = $"MOVE {f.Type.ToUpper()}";
                    labelColor = Color.Gold;
                }
                else if (f.Type == "Bed") { label = "BED (SLEEP / END DAY)"; labelColor = Color.Yellow; }
                else if (f.Type == "Storage") { label = "STORAGE LOCKER"; labelColor = Color.Cyan; }
                else if (f.Type == "Terminal") { label = "HAB UPGRADES"; labelColor = Color.LimeGreen; }
                else if (f.Type == "O2Vent")
                {
                    bool o2Linked = IsHabConnectedToGreenhouse();
                    label = o2Linked ? "O2 VENT (REFILL OXYGEN)" : "O2 VENT (LINK GREENHOUSE)";
                    labelColor = o2Linked ? Color.LimeGreen : Color.Orange;
                }

                if (label != null)
                {
                    int lw = label.Length * 6 + 10;
                    Rectangle tip = new Rectangle(visRect.Center.X - lw / 2, visRect.Y - 18, lw, 14);
                    _spriteBatch.Draw(_pixelTexture, tip, Color.Black * 0.82f);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, label, new Vector2(tip.X + 4, tip.Y + 3), labelColor, 1f);
                }
            }
        }

        private void DrawHabDebris(HabDebrisItem d, Vector2 mouseWorldPos, double time)
        {
            Rectangle r = new Rectangle(d.TileX * HabTileSize + 2, d.TileY * HabTileSize + 2, HabTileSize - 4, HabTileSize - 4);
            bool hover = r.Contains(mouseWorldPos);

            if (_shadowTexture != null)
            {
                _spriteBatch.Draw(_shadowTexture, new Rectangle(r.X + 2, r.Bottom - 10, r.Width - 4, 12), Color.Black * 0.42f);
            }

            string texKey;
            SpriteEffects fx = SpriteEffects.None;
            if (d.Kind == "Crushed Crate" || d.Kind == "Bent Hull Panel")
            {
                texKey = "hab_debris_crate";
                if (d.Kind == "Bent Hull Panel") fx = SpriteEffects.FlipHorizontally;
            }
            else if (d.Kind == "Loose Wiring")
            {
                texKey = "hab_debris_wires";
            }
            else
            {
                texKey = "hab_debris_crystal";
                if (d.Kind == "Torn Thermal Foil") fx = SpriteEffects.FlipHorizontally;
            }

            if (_textures.TryGetValue(texKey, out Texture2D tex) && tex != _pixelTexture)
            {
                if (hover)
                {
                    _spriteBatch.Draw(tex, new Rectangle(r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4), null, Color.Yellow * 0.55f, 0f, Vector2.Zero, fx, 0f);
                }
                _spriteBatch.Draw(tex, r, null, Color.White, 0f, Vector2.Zero, fx, 0f);

                // Little animated spark on loose wiring
                if (d.Kind == "Loose Wiring" && Math.Sin(time * 10 + d.TileX) > 0.55)
                {
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(r.X + r.Width - 10, r.Y + 6, 4, 4), Color.Yellow);
                }
            }
            else
            {
                _spriteBatch.Draw(_pixelTexture, r, new Color(145, 102, 62));
            }

            if (hover)
            {
                string label = $"CLEAN: {d.Kind.ToUpper()}";
                int lw = label.Length * 6 + 10;
                Rectangle tip = new Rectangle(r.Center.X - lw / 2, r.Y - 18, lw, 14);
                _spriteBatch.Draw(_pixelTexture, tip, Color.Black * 0.85f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, label, new Vector2(tip.X + 4, tip.Y + 3), Color.Yellow, 1f);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  HAB STORAGE LOCKER UI & HAB UPGRADE UI
        // ═══════════════════════════════════════════════════════════════════════

        private void HandleHabStorageMenuInput(MouseState currentMouseState)
        {
            bool leftClick = currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released;
            bool rightClick = currentMouseState.RightButton == ButtonState.Pressed && _prevMouseState.RightButton == ButtonState.Released;
            if (!leftClick && !rightClick) return;

            Vector2 mousePos = new Vector2(currentMouseState.X, currentMouseState.Y);
            int winW = 860;
            int winH = 560;
            int winX = (GraphicsDevice.Viewport.Width - winW) / 2;
            int winY = (GraphicsDevice.Viewport.Height - winH) / 2;
            Rectangle winRect = new Rectangle(winX, winY, winW, winH);
            Rectangle closeBtn = new Rectangle(winX + winW - 42, winY + 12, 30, 30);
            Rectangle sortBtn = new Rectangle(winX + winW - 180, winY + 12, 126, 30);

            if (leftClick && (closeBtn.Contains(mousePos) || !winRect.Contains(mousePos)))
            {
                _showHabStorageMenu = false;
                return;
            }

            if (leftClick && sortBtn.Contains(mousePos))
            {
                _habStorage.MergeAndSort();
                ShowToast("HAB LOCKER SORTED", Color.Cyan, 1.5f);
                return;
            }

            // Left pane: Player Inventory slots
            int cellSize = 44;
            int pad = 5;
            int leftX = winX + 36;
            int gridY = winY + 95;
            for (int y = 0; y < _player.Inventory.Rows; y++)
            {
                for (int x = 0; x < _player.Inventory.Cols; x++)
                {
                    Rectangle slotRect = new Rectangle(leftX + x * (cellSize + pad), gridY + y * (cellSize + pad), cellSize, cellSize);
                    if (slotRect.Contains(mousePos))
                    {
                        TransferInventorySlot(_player.Inventory, _habStorage, x, y, rightClick ? 1 : -1, "HAB LOCKER FULL!");
                        return;
                    }
                }
            }

            // Right pane: HAB Storage Locker slots
            int rightX = winX + 460;
            int storageCell = _habStorage.Rows > 6 ? 40 : 44;
            int storagePad = 4;
            for (int y = 0; y < _habStorage.Rows; y++)
            {
                for (int x = 0; x < _habStorage.Cols; x++)
                {
                    Rectangle slotRect = new Rectangle(rightX + x * (storageCell + storagePad), gridY + y * (storageCell + storagePad), storageCell, storageCell);
                    if (slotRect.Contains(mousePos))
                    {
                        TransferInventorySlot(_habStorage, _player.Inventory, x, y, rightClick ? 1 : -1, "INVENTORY FULL!");
                        return;
                    }
                }
            }
        }

        private void TransferInventorySlot(Inventory source, Inventory dest, int x, int y, int requestedCount, string fullMessage)
        {
            string item = source.GetItem(x, y);
            int have = source.GetItemCount(x, y);
            if (string.IsNullOrEmpty(item) || have <= 0) return;

            int toMove = requestedCount < 0 ? have : Math.Min(requestedCount, have);
            int added = dest.AddItemReturningAdded(item, toMove);
            if (added <= 0)
            {
                ShowToast(fullMessage, Color.OrangeRed, 2.0f);
                return;
            }

            int remaining = have - added;
            if (remaining <= 0)
                source.ClearSlot(x, y);
            else
                source.SetItem(x, y, item, remaining);
        }

        private void HandleHabUpgradeMenuClick(Vector2 mousePos)
        {
            int w = 380;
            int h = 400;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;

            Rectangle exitBtn = new Rectangle(x + w - 48, y + 10, 38, 38);
            Rectangle contributeBtn = new Rectangle(x + 55, y + 165, 270, 40);

            if (exitBtn.Contains(mousePos) || !new Rectangle(x, y, w, h).Contains(mousePos))
            {
                _showHabUpgradeMenu = false;
                return;
            }

            Structure hab = GetPrimaryHabStructure();
            if (hab != null && hab.RepairStage < 3 && contributeBtn.Contains(mousePos))
            {
                _interactedStructure = hab;
                var costs = GetHabUpgradeCosts(hab.RepairStage);
                if (costs != null)
                {
                    _showContributePopup = true;
                    _contributeAmounts.Clear();
                    _contributeMaterialKeys.Clear();
                    _contributeFocusedField = -1;
                    _contributeTypingBuffer = "";
                    foreach (var cost in costs)
                    {
                        _contributeMaterialKeys.Add(cost.Key);
                        _contributeAmounts[cost.Key] = 0;
                    }
                }
            }
        }

        private void DrawHabScreenUI(GameTime gameTime)
        {
            // Top-center subtle HAB Banner & Controls
            int cx = GraphicsDevice.Viewport.Width / 2;
            bool habRepaired = IsHabRepaired();
            string tierName = !habRepaired
                ? "DAMAGED HAB (NEEDS REPAIR)"
                : (_habLevel == 1 ? "TIER 1 STARTER HAB" : (_habLevel == 2 ? "TIER 2 EXPANDED HAB" : "TIER 3 LUNAR SUITE"));
            _spriteBatch.Draw(_pixelTexture, new Rectangle(cx - 240, 14, 480, 52), new Color(12, 18, 28) * 0.85f);
            DrawBorder(new Rectangle(cx - 240, 14, 480, 52), _habDecorateMode ? Color.Gold : (!habRepaired ? Color.Orange : Color.Cyan), 2);

            bool greenhouseLinked = IsHabConnectedToGreenhouse();
            string o2Status = greenhouseLinked ? "GREENHOUSE O2 LINKED" : "O2 SAFE";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"{tierName}  -  {o2Status}",
                new Vector2(cx - 224, 22), !habRepaired ? Color.Orange : (greenhouseLinked ? Color.LimeGreen : Color.Cyan), 1.45f);

            string hintLine = _habDecorateMode
                ? "DECORATE MODE: CLICK FURNITURE TO MOVE  |  [F / R-CLICK] DONE"
                : "[CLICK / E] BED, LOCKER, TERMINAL, EXIT   |   [F] ARRANGE ROOM";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, hintLine,
                new Vector2(cx - 215, 44), _habDecorateMode ? Color.Gold : Color.LightGray, 1.15f);

            // Contextual E prompt when standing near door or furniture (and no modal open)
            if (!_showInventory && !_showHabStorageMenu && !_showHabUpgradeMenu && !_showContributePopup && !_habDecorateMode)
            {
                Rectangle playerRect = new Rectangle((int)_player.Position.X, (int)_player.Position.Y, 40, 40);
                string prompt = null;
                if (playerRect.Intersects(GetHabExitTriggerRect()))
                {
                    prompt = "PRESS E TO EXIT HAB";
                }
                else
                {
                    Rectangle reach = new Rectangle(playerRect.X - 30, playerRect.Y - 30, playerRect.Width + 60, playerRect.Height + 60);
                    foreach (var f in _habFurniture)
                    {
                        if (!f.GetBounds().Intersects(reach)) continue;
                        if (f.Type == "Bed") { prompt = "PRESS E TO SLEEP (END DAY)"; break; }
                        if (f.Type == "Storage") { prompt = "PRESS E TO OPEN STORAGE LOCKER"; break; }
                        if (f.Type == "Terminal") { prompt = "PRESS E TO OPEN HAB UPGRADES"; break; }
                        if (f.Type == "O2Vent") { prompt = IsHabConnectedToGreenhouse() ? "PRESS E TO REFILL OXYGEN" : "WIRE GREENHOUSE TO HAB FOR O2"; break; }
                    }
                }

                if (prompt != null)
                {
                    float pulse = 0.8f + (float)Math.Sin(gameTime.TotalGameTime.TotalSeconds * 5) * 0.2f;
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, prompt,
                        new Vector2(cx - 150, GraphicsDevice.Viewport.Height - 110), Color.Yellow * pulse, 2f);
                }
            }

            if (_showHabStorageMenu)
                DrawHabStorageMenu(gameTime);

            if (_showHabUpgradeMenu)
                DrawHabUpgradeMenu();
        }

        private void DrawHabStorageMenu(GameTime gameTime)
        {
            int winW = 860;
            int winH = 560;
            int winX = (GraphicsDevice.Viewport.Width - winW) / 2;
            int winY = (GraphicsDevice.Viewport.Height - winH) / 2;
            Rectangle winRect = new Rectangle(winX, winY, winW, winH);

            _spriteBatch.Draw(_pixelTexture, winRect, new Color(16, 20, 30) * 0.96f);
            DrawBorder(winRect, Color.Cyan, 2);

            // Header
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HAB STORAGE LOCKER", new Vector2(winX + 24, winY + 16), Color.Cyan, 2.2f);

            Rectangle sortBtn = new Rectangle(winX + winW - 180, winY + 12, 126, 30);
            _spriteBatch.Draw(_pixelTexture, sortBtn, new Color(40, 75, 110));
            DrawBorder(sortBtn, Color.Cyan, 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "SORT LOCKER", new Vector2(sortBtn.X + 14, sortBtn.Y + 8), Color.White, 1.3f);

            Rectangle closeBtn = new Rectangle(winX + winW - 42, winY + 12, 30, 30);
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 9, closeBtn.Y + 6), Color.White, 1.8f);

            // Divider
            _spriteBatch.Draw(_pixelTexture, new Rectangle(winX + 425, winY + 60, 2, winH - 100), new Color(45, 60, 82));

            // Left Pane: Player Inventory
            int leftX = winX + 36;
            int gridY = winY + 95;
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "YOUR INVENTORY", new Vector2(leftX, winY + 64), Color.White, 1.7f);
            int cellSize = 44;
            int pad = 5;
            for (int y = 0; y < _player.Inventory.Rows; y++)
            {
                for (int x = 0; x < _player.Inventory.Cols; x++)
                {
                    Rectangle slotRect = new Rectangle(leftX + x * (cellSize + pad), gridY + y * (cellSize + pad), cellSize, cellSize);
                    DrawGenericInventorySlot(slotRect, _player.Inventory, x, y, y == 0 ? $"{x + 1}" : null);
                }
            }

            // Right Pane: HAB Storage
            int rightX = winX + 460;
            int totalSlots = _habStorage.Cols * _habStorage.Rows;
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"HAB LOCKER ({totalSlots} SLOTS - TIER {_habLevel})", new Vector2(rightX, winY + 64), Color.LimeGreen, 1.7f);
            int storageCell = _habStorage.Rows > 6 ? 40 : 44;
            int storagePad = 4;
            for (int y = 0; y < _habStorage.Rows; y++)
            {
                for (int x = 0; x < _habStorage.Cols; x++)
                {
                    Rectangle slotRect = new Rectangle(rightX + x * (storageCell + storagePad), gridY + y * (storageCell + storagePad), storageCell, storageCell);
                    DrawGenericInventorySlot(slotRect, _habStorage, x, y, null);
                }
            }

            // Footer instructions
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                "[LEFT-CLICK] TRANSFER STACK   |   [RIGHT-CLICK] TRANSFER 1   |   [ESC] CLOSE",
                new Vector2(winX + 120, winY + winH - 28), new Color(150, 180, 210), 1.4f);
        }

        private void DrawGenericInventorySlot(Rectangle cellRect, Inventory inv, int x, int y, string cornerTag)
        {
            MouseState ms = Mouse.GetState();
            bool hovered = cellRect.Contains(ms.Position);

            _spriteBatch.Draw(_pixelTexture, cellRect, hovered ? new Color(46, 62, 88) : new Color(28, 32, 44));
            DrawBorder(cellRect, hovered ? Color.Cyan : new Color(55, 65, 82), hovered ? 2 : 1);

            if (!string.IsNullOrEmpty(cornerTag))
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, cornerTag, new Vector2(cellRect.X + 3, cellRect.Y + 2), new Color(120, 135, 160), 1f);
            }

            string itemName = inv.GetItem(x, y);
            if (itemName != null)
            {
                Texture2D drawTex = null;
                Color drawTint = Color.White;
                string texKey = itemName.ToLower().Replace(" ", "_").Replace("-", "_");

                if (itemName == "Ice Crystal" && _textures.ContainsKey("crystal")) { drawTex = _textures["crystal"]; drawTint = Color.LightCyan; }
                else if (itemName == "Volcanic Ore" && _textures.ContainsKey("metal")) { drawTex = _textures["metal"]; drawTint = Color.Red; }
                else if (itemName == "Radioactive Slag" && _textures.ContainsKey("metal")) { drawTex = _textures["metal"]; drawTint = Color.Green; }
                else if (itemName == "Lantern" && _textures.ContainsKey("crystal")) { drawTex = _textures["crystal"]; drawTint = Color.Yellow; }
                else if (itemName == "Heat Shield" && _textures.ContainsKey("bionic_tech")) { drawTex = _textures["bionic_tech"]; drawTint = Color.Coral; }
                else if (itemName == "Rad Shield" && _textures.ContainsKey("bionic_tech")) { drawTex = _textures["bionic_tech"]; drawTint = Color.LimeGreen; }
                else if (itemName == "Pulse Laser" && _textures.ContainsKey("bionic_tech")) { drawTex = _textures["bionic_tech"]; drawTint = Color.LimeGreen; }
                else if (itemName == "Plasma Laser" && _textures.ContainsKey("bionic_tech")) { drawTex = _textures["bionic_tech"]; drawTint = Color.MediumPurple; }
                else if (itemName == "Reinforced Suit" && _textures.ContainsKey("astronaut")) { drawTex = _textures["astronaut"]; drawTint = Color.DarkOrange; }
                else if (itemName == "Radiation Suit" && _textures.ContainsKey("astronaut")) { drawTex = _textures["astronaut"]; drawTint = Color.GreenYellow; }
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
                    _spriteBatch.Draw(_pixelTexture, itemRect, Color.LightGray);

                int cnt = inv.GetItemCount(x, y);
                if (cnt > 1)
                {
                    string cText = $"x{cnt}";
                    int bgW = cText.Length * 6 + 2;
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(cellRect.Right - bgW - 2, cellRect.Bottom - 11, bgW, 9), Color.Black * 0.9f);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, cText, new Vector2(cellRect.Right - bgW - 1, cellRect.Bottom - 10), Color.White, 1f);
                }

                if (hovered)
                {
                    // Tooltip above slot
                    string tip = $"{itemName.ToUpper()} (x{cnt})";
                    int tipW = Math.Max(80, tip.Length * 7 + 12);
                    Rectangle tipRect = new Rectangle(cellRect.X, cellRect.Y - 22, tipW, 18);
                    _spriteBatch.Draw(_pixelTexture, tipRect, Color.Black * 0.92f);
                    DrawBorder(tipRect, Color.Cyan, 1);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, tip, new Vector2(tipRect.X + 5, tipRect.Y + 4), Color.White, 1f);
                }
            }
        }

        private void DrawHabUpgradeMenu()
        {
            int w = 380;
            int h = 400;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;

            _spriteBatch.Draw(_pixelTexture, new Rectangle(x, y, w, h), Color.DarkGray);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(x + 5, y + 5, w - 10, h - 10), new Color(16, 20, 30));

            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HAB TERMINAL", new Vector2(x + 95, y + 18), Color.Cyan, 2f);

            Rectangle exitBtn = new Rectangle(x + w - 48, y + 10, 38, 38);
            _spriteBatch.Draw(_pixelTexture, exitBtn, Color.Red);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(exitBtn.X + 11, exitBtn.Y + 8), Color.White, 2f);

            Structure hab = GetPrimaryHabStructure();
            int stage = hab != null ? hab.RepairStage : 0;

            int slots = 5 * GetHabStorageRows(_habLevel);
            string statusHeader = stage == 0 ? "STATUS: DAMAGED HULL (NEEDS REPAIR)" : $"CURRENT: TIER {_habLevel}/3 ({HabCols}x{HabRows} ROOM)";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, statusHeader, new Vector2(x + 26, y + 66), stage == 0 ? Color.OrangeRed : Color.White, 1.35f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"LOCKER CAPACITY: {slots} SLOTS", new Vector2(x + 26, y + 92), Color.LimeGreen, 1.4f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, _habCleaned ? "QUARTERS STATUS: CLEAN & PRESSURIZED" : $"QUARTERS: MESSY ({_habDebris.Count} DEBRIS LEFT)",
                new Vector2(x + 26, y + 118), _habCleaned ? Color.Cyan : Color.Orange, 1.3f);

            if (stage >= 3)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HAB FULLY UPGRADED!", new Vector2(x + 58, y + 190), Color.Cyan, 2f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "LUXURY LUNAR SUITE ACTIVE", new Vector2(x + 58, y + 225), Color.LimeGreen, 1.5f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "PRESS F TO CUSTOMIZE LAYOUT", new Vector2(x + 56, y + 260), Color.Gold, 1.3f);
            }
            else
            {
                var costs = GetHabUpgradeCosts(stage);
                string nextTitle = stage == 0
                    ? "REPAIR: SEAL DAMAGED HAB HULL"
                    : (stage == 1 ? "UPGRADE: TIER 2 (10x8 + 30 SLOTS + RUG)" : "UPGRADE: TIER 3 (12x9 + 45 SLOTS + PLANT)");
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, nextTitle, new Vector2(x + 26, y + 144), Color.Yellow, 1.2f);

                bool hasAnythingToGive = false;
                if (costs != null && hab != null)
                {
                    foreach (var cost in costs)
                    {
                        if (_player.Inventory.CountItem(cost.Key) > 0 && hab.GetContributed(cost.Key) < cost.Value)
                        {
                            hasAnythingToGive = true;
                            break;
                        }
                    }
                }

                Rectangle contributeBtn = new Rectangle(x + 55, y + 165, 270, 40);
                _spriteBatch.Draw(_pixelTexture, contributeBtn, hasAnythingToGive ? Color.Green : Color.Gray);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CONTRIBUTE", new Vector2(contributeBtn.X + 72, contributeBtn.Y + 12), Color.Black, 1.8f);

                int costY = y + 225;
                if (costs != null && hab != null)
                {
                    foreach (var cost in costs)
                    {
                        int contributed = hab.GetContributed(cost.Key);
                        bool fulfilled = contributed >= cost.Value;
                        Color cCol = fulfilled ? Color.LimeGreen : Color.Orange;
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"{cost.Key.ToUpper()}: {contributed}/{cost.Value}",
                            new Vector2(x + 48, costY - 8), cCol, 1.6f);

                        int barW = 280;
                        float prog = Math.Min(1f, (float)contributed / cost.Value);
                        _spriteBatch.Draw(_pixelTexture, new Rectangle(x + 48, costY + 16, barW, 6), Color.DarkGray);
                        _spriteBatch.Draw(_pixelTexture, new Rectangle(x + 48, costY + 16, (int)(barW * prog), 6), cCol);

                        costY += 36;
                    }
                }
            }
        }
    }
}
