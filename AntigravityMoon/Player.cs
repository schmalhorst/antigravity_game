using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AntigravityMoon
{
    public enum DeathCause
    {
        None,
        Oxygen,
        Hunger,
        Alien
    }

    public class Player
    {
        public Vector2 Position { get; set; }
        public Inventory Inventory { get; private set; }
        private float _speed = 200f;
        private Vector2 _velocity = Vector2.Zero;
        private Entity _heldEntity; // For antigravity tool
        
        public event Action OnInventoryFull;
        
        // Build Mode
        public bool IsBuildMode { get; private set; }
        private string _selectedStructure = "Greenhouse"; // Default

        private bool _prevBuildKeyPressed = false;
        private Vector2 _currentMouseWorldPos;
        private MouseState _prevMouseState;
        private float _currentPlacementRotation = 0f;
        private KeyboardState _prevKeyboardState;

        public float Hunger { get; set; } = 100f;
        public float Health { get; private set; } = 100f;
        public float Oxygen { get; set; } = 100f;
        public DeathCause LastDeathCause { get; private set; } = DeathCause.None;
        public bool IsDead { get; private set; } = false;
        public bool IsInPressurizedHab { get; set; } = false;
        public bool GodMode { get; set; } = false;
        private float _hungerDecayRate = 3.0f; // Per second
        private float _oxygenDecayRate = 0.5f; // Per second (200s supply)
        private Vector2 _spawnPoint;

        // Astronaut Animation State
        private float _animTime = 0f;
        private float _walkPhase = 0f;
        private bool _isMoving = false;
        private bool _facingLeft = false;
        private float _dustTimer = 0f;

        private struct DustPuff
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public float Life;
            public float MaxLife;
        }
        private readonly List<DustPuff> _dustPuffs = new List<DustPuff>();

        public int SuitLevel { get; set; } = 1;
        public string EquippedSuit { get; set; } = "Standard EVA Suit";
        public string EquippedLaser { get; set; } = "Basic Mining Laser";
        public string EquippedLantern { get; set; } = null;
        public string EquippedAccessory { get; set; } = null;
        public string EquippedBag { get; set; } = null;

        public bool HasSpaceBag => !string.IsNullOrEmpty(EquippedBag) || Inventory.UpgradeLevel > 0;
        public bool HasLantern => EquippedLantern != null || Inventory.CountItem("Lantern") > 0;
        public bool HasHeatShield => EquippedAccessory == "Heat Shield" || Inventory.CountItem("Heat Shield") > 0 || (EquippedSuit != null && (EquippedSuit.Contains("Reinforced") || EquippedSuit.Contains("Radiation")));
        public bool HasRadShield => EquippedAccessory == "Rad Shield" || EquippedSuit == "Radiation Suit" || (SuitLevel >= 3) || Inventory.CountItem("Rad Shield") > 0;
        public int RadiationProtectionPercentage => (EquippedSuit == "Radiation Suit" || HasRadShield) ? 100 : (SuitLevel >= 2 ? 50 : 0);
        public int HeatProtectionPercentage => (HasHeatShield || SuitLevel >= 2) ? 100 : 0;
        public float LaserDamage => EquippedLaser == "Plasma Laser" ? 35f : (EquippedLaser == "Pulse Laser" ? 20f : 10f);
        public Color LaserColor => EquippedLaser == "Plasma Laser" ? Color.MediumPurple : (EquippedLaser == "Pulse Laser" ? Color.LimeGreen : Color.Cyan);

        public class ActiveBuff
        {
            public int HungerPercentage { get; set; }
            public int OxygenPercentage { get; set; }
            public float TimeRemaining { get; set; }
        }

        private List<ActiveBuff> _activeBuffs = new List<ActiveBuff>();

        public Player(Vector2 startPosition)
        {
            _spawnPoint = startPosition;
            Position = startPosition;
            Inventory = new Inventory();
        }

        // Build System
        public bool IsPlacing { get; private set; }
        private string _structureToPlace;
        
        // Edit Mode
        private Structure _movingStructure;
        public bool IsMoving => _movingStructure != null;
        public bool JustPlacedStructure { get; private set; }

        public void StartPlacing(string structureType)
        {
            IsPlacing = true;
            _structureToPlace = structureType;
            _heldEntity = null;
            _prevBuildKeyPressed = true; // Prevent immediate placement from menu click
            JustPlacedStructure = false;
            _currentPlacementRotation = 0f;
        }

        public void StartMoving(Structure structure)
        {
            _movingStructure = structure;
            _movingStructure.Position = new Vector2(-1000, -1000); // Hide original by moving it far away
            _prevBuildKeyPressed = true; // Prevent immediate drop from menu click
            JustPlacedStructure = false;
        }

        public void CancelBuild()
        {
            IsPlacing = false;
            _structureToPlace = null;
            _heldEntity = null;
            if (_movingStructure != null)
            {
                 // Simplest: Just drop it at current mouse pos snapped.
                 int x = ((int)_currentMouseWorldPos.X / 40) * 40;
                 int y = ((int)_currentMouseWorldPos.Y / 40) * 40;
                 _movingStructure.Position = new Vector2(x, y);
                 _movingStructure = null;
             }
        }

        public void Update(GameTime gameTime, EntityManager entityManager, Camera camera, TileMap tileMap, bool allowInput)
        {
            JustPlacedStructure = false; // Reset every frame
            var kstate = Keyboard.GetState();
            var mstate = Mouse.GetState();
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            // Determine biome based on Y coordinate
            bool inIceCaves = Position.Y < -1_500_000 && Position.Y > -2_500_000;
            bool inVolcanicCaves = Position.Y < -2_500_000 && Position.Y > -3_500_000;
            bool inRadioactiveCaves = Position.Y < -3_500_000;

            // Buff Tick
            for (int i = _activeBuffs.Count - 1; i >= 0; i--)
            {
                _activeBuffs[i].TimeRemaining -= dt;
                if (_activeBuffs[i].TimeRemaining <= 0)
                {
                    _activeBuffs.RemoveAt(i);
                }
            }

            // Movement input
            Vector2 movement = Vector2.Zero;
            if (kstate.IsKeyDown(Keys.W)) movement.Y -= 1;
            if (kstate.IsKeyDown(Keys.S)) movement.Y += 1;
            if (kstate.IsKeyDown(Keys.A)) movement.X -= 1;
            if (kstate.IsKeyDown(Keys.D)) movement.X += 1;

            Vector2 targetVelocity = Vector2.Zero;
            if (movement != Vector2.Zero)
            {
                movement.Normalize();
                targetVelocity = movement * _speed;
            }

            if (inIceCaves)
            {
                // Slippery slide movement physics
                float accelRate = (movement != Vector2.Zero) ? 300f : 150f;
                if (_velocity.X < targetVelocity.X) _velocity.X = Math.Min(_velocity.X + accelRate * dt, targetVelocity.X);
                else if (_velocity.X > targetVelocity.X) _velocity.X = Math.Max(_velocity.X - accelRate * dt, targetVelocity.X);

                if (_velocity.Y < targetVelocity.Y) _velocity.Y = Math.Min(_velocity.Y + accelRate * dt, targetVelocity.Y);
                else if (_velocity.Y > targetVelocity.Y) _velocity.Y = Math.Max(_velocity.Y - accelRate * dt, targetVelocity.Y);
            }
            else
            {
                _velocity = targetVelocity;
            }

            // Decays & Hazards Check
            bool hasHeatShield = HasHeatShield;
            bool hasRadShield = HasRadShield;

            // GodMode keeps all survival stats topped up
            if (GodMode)
            {
                Health = 100f;
                Hunger = 100f;
                Oxygen = 100f;
            }

            // Hunger Decay (Volcanic heat accelerates it, carrying/equipped Heat Shield or Reinforced Suit negates it)
            if (!GodMode && (movement != Vector2.Zero || (inVolcanicCaves && !hasHeatShield)))
            {
                float currentHungerDecayRate = _hungerDecayRate * (1.0f - (GetTotalHungerBuff() / 100f));
                if (inVolcanicCaves && !hasHeatShield)
                {
                    currentHungerDecayRate *= 3f;
                }
                Hunger -= currentHungerDecayRate * dt;
                if (Hunger <= 0)
                {
                    Hunger = 0;
                    LastDeathCause = DeathCause.Hunger;
                    Die();
                }
            }

            // Radioactive Damage (Hazard resistance reduces/negates damage)
            if (inRadioactiveCaves)
            {
                if (RadiationProtectionPercentage < 100)
                {
                    float radDamageMultiplier = (100 - RadiationProtectionPercentage) / 100f;
                    TakeDamage(5f * radDamageMultiplier * dt);
                }
            }

            // Lava Tile Check (Standing on tile 7 deals 15% damage/sec)
            int centerTileX = (int)Math.Floor((Position.X + 20) / TileMap.TileSize);
            int centerTileY = (int)Math.Floor((Position.Y + 20) / TileMap.TileSize);
            if (tileMap.GetTile(centerTileX, centerTileY) == 7)
            {
                TakeDamage(15f * dt);
            }

            // Process movement & collision
            Vector2 prevPosBeforeMove = Position;
            if (_velocity != Vector2.Zero)
            {
                Vector2 nextPos = Position + _velocity * dt;
                bool collision = false;
                Rectangle playerRect = new Rectangle((int)nextPos.X, (int)nextPos.Y, 40, 40);

                int minTileX = (int)Math.Floor(nextPos.X / TileMap.TileSize);
                int maxTileX = (int)Math.Floor((nextPos.X + 39) / TileMap.TileSize);
                int minTileY = (int)Math.Floor(nextPos.Y / TileMap.TileSize);
                int maxTileY = (int)Math.Floor((nextPos.Y + 39) / TileMap.TileSize);

                for (int tx = minTileX; tx <= maxTileX && !collision; tx++)
                {
                    for (int ty = minTileY; ty <= maxTileY && !collision; ty++)
                    {
                        int tileType = tileMap.GetTile(tx, ty);
                        if (tileType == 2 || tileType == 5) // Crater or Cave Wall
                        {
                            Rectangle obstacleRect = new Rectangle(tx * TileMap.TileSize, ty * TileMap.TileSize, TileMap.TileSize, TileMap.TileSize);
                            if (playerRect.Intersects(obstacleRect))
                            {
                                collision = true;
                            }
                        }
                    }
                }

                if (!collision)
                {
                    foreach (var entity in entityManager.GetEntities())
                    {
                        if (entity.IsSolid)
                        {
                            Rectangle entityRect = entity.GetBounds();
                            if (playerRect.Intersects(entityRect))
                            {
                                collision = true;
                                break;
                            }
                        }
                    }
                }

                if (!collision)
                {
                    Position = nextPos;
                }
                else
                {
                    _velocity = Vector2.Zero; // Stop sliding on solid walls
                }
            }

            // Update Astronaut Walk & Dust Animation
            UpdateAnimation(dt, Position - prevPosBeforeMove, spawnDust: true);

            // Hard clamp player boundaries (Surface vs Cave room)
            bool isUnderground = Position.Y < -500_000;
            if (isUnderground)
            {
                int chunkX = (int)Math.Floor(Position.X / 1024f);
                int chunkY = (int)Math.Floor(Position.Y / 1024f);

                float minX = chunkX * 1024f + 64f;
                float maxX = chunkX * 1024f + 1024f - 64f - 40f;
                float minY = chunkY * 1024f + 64f;
                float maxY = chunkY * 1024f + 1024f - 64f - 40f;

                Position = new Vector2(
                    MathHelper.Clamp(Position.X, minX, maxX),
                    MathHelper.Clamp(Position.Y, minY, maxY)
                );
            }
            else
            {
                Position = new Vector2(
                    MathHelper.Clamp(Position.X, 0f, 6400f - 40f),
                    MathHelper.Clamp(Position.Y, 0f, 6400f - 40f)
                );
            }

            // Convert Mouse to World Coordinates
            Vector2 mousePos = camera.ScreenToWorld(new Vector2(mstate.X, mstate.Y));
            _currentMouseWorldPos = mousePos;

            if (allowInput)
            {
                if (kstate.IsKeyDown(Keys.R) && !_prevKeyboardState.IsKeyDown(Keys.R))
                {
                    if (IsPlacing)
                    {
                        _currentPlacementRotation = (_currentPlacementRotation + (float)(Math.PI / 2)) % (float)(Math.PI * 2);
                    }
                    else if (_movingStructure != null)
                    {
                        _movingStructure.Rotation = (_movingStructure.Rotation + (float)(Math.PI / 2)) % (float)(Math.PI * 2);
                    }
                }

                if (IsPlacing)
                {
                    HandlePlacement(mstate, entityManager, mousePos);
                }
                else if (_movingStructure != null)
                {
                    HandleMoving(mstate, mousePos);
                }
                else
                {
                    HandleInput(mstate, entityManager, mousePos);
                }
            }

            _prevMouseState = mstate;
            _prevKeyboardState = kstate;

            // Oxygen Decay (Paused inside pressurized HAB or GodMode; Ice caves double oxygen decay rate)
            if (!IsInPressurizedHab && !GodMode)
            {
                float currentOxygenDecayRate = _oxygenDecayRate * (1.0f - (GetTotalOxygenBuff() / 100f));
                if (inIceCaves)
                {
                    currentOxygenDecayRate *= 2f;
                }
                Oxygen -= currentOxygenDecayRate * dt;
                if (Oxygen <= 0)
                {
                    Oxygen = 0;
                    LastDeathCause = DeathCause.Oxygen;
                    Die();
                }
            }
        }

        public void UpdateInsideHab(GameTime gameTime, Rectangle roomBounds, List<Rectangle> solidObstacles, bool allowMovement)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            var kstate = Keyboard.GetState();

            // Still tick active food buffs while inside
            for (int i = _activeBuffs.Count - 1; i >= 0; i--)
            {
                _activeBuffs[i].TimeRemaining -= dt;
                if (_activeBuffs[i].TimeRemaining <= 0)
                    _activeBuffs.RemoveAt(i);
            }

            Vector2 prevPos = Position;
            Vector2 movement = Vector2.Zero;
            if (allowMovement)
            {
                if (kstate.IsKeyDown(Keys.W)) movement.Y -= 1;
                if (kstate.IsKeyDown(Keys.S)) movement.Y += 1;
                if (kstate.IsKeyDown(Keys.A)) movement.X -= 1;
                if (kstate.IsKeyDown(Keys.D)) movement.X += 1;
            }

            if (movement != Vector2.Zero)
            {
                movement.Normalize();
                Vector2 delta = movement * (_speed * 0.85f) * dt;

                // Try X then Y for smooth wall/furniture sliding
                Vector2 tryX = new Vector2(Position.X + delta.X, Position.Y);
                Rectangle rectX = new Rectangle((int)tryX.X + 4, (int)tryX.Y + 10, 32, 28);
                bool hitX = rectX.Left < roomBounds.Left || rectX.Right > roomBounds.Right;
                if (!hitX && solidObstacles != null)
                {
                    foreach (var obs in solidObstacles)
                    {
                        if (rectX.Intersects(obs)) { hitX = true; break; }
                    }
                }
                if (!hitX) Position = tryX;

                Vector2 tryY = new Vector2(Position.X, Position.Y + delta.Y);
                Rectangle rectY = new Rectangle((int)tryY.X + 4, (int)tryY.Y + 10, 32, 28);
                bool hitY = rectY.Top < roomBounds.Top || rectY.Bottom > roomBounds.Bottom;
                if (!hitY && solidObstacles != null)
                {
                    foreach (var obs in solidObstacles)
                    {
                        if (rectY.Intersects(obs)) { hitY = true; break; }
                    }
                }
                if (!hitY) Position = tryY;
            }

            Position = new Vector2(
                MathHelper.Clamp(Position.X, roomBounds.Left, roomBounds.Right - 40),
                MathHelper.Clamp(Position.Y, roomBounds.Top, roomBounds.Bottom - 40)
            );

            UpdateAnimation(dt, Position - prevPos, spawnDust: false);
            _prevKeyboardState = kstate;
        }

        private void UpdateAnimation(float dt, Vector2 movedDelta, bool spawnDust)
        {
            _animTime += dt;
            bool movingNow = movedDelta.LengthSquared() > 0.01f;
            _isMoving = movingNow;

            if (movedDelta.X < -0.05f) _facingLeft = true;
            else if (movedDelta.X > 0.05f) _facingLeft = false;

            if (movingNow)
            {
                _walkPhase += dt * 10.5f;
                if (spawnDust)
                {
                    _dustTimer -= dt;
                    if (_dustTimer <= 0f)
                    {
                        _dustTimer = 0.14f;
                        Vector2 backDir = movedDelta;
                        if (backDir.LengthSquared() > 0.001f) backDir.Normalize();
                        _dustPuffs.Add(new DustPuff
                        {
                            Position = new Vector2(Position.X + 20f - backDir.X * 8f, Position.Y + 37f),
                            Velocity = -backDir * 18f + new Vector2(0, -10f),
                            Life = 0.35f,
                            MaxLife = 0.35f
                        });
                    }
                }
            }
            else
            {
                // Smoothly settle walk phase back toward neutral
                _walkPhase = 0f;
            }

            for (int i = _dustPuffs.Count - 1; i >= 0; i--)
            {
                var p = _dustPuffs[i];
                p.Position += p.Velocity * dt;
                p.Life -= dt;
                if (p.Life <= 0f)
                    _dustPuffs.RemoveAt(i);
                else
                    _dustPuffs[i] = p;
            }
        }

        private void HandlePlacement(MouseState mstate, EntityManager entityManager, Vector2 mousePos)
        {
            if (mstate.LeftButton == ButtonState.Pressed && !_prevBuildKeyPressed) // Simple debounce check
            {
                // Place structure
                // Snap to grid (40x40)
                int x = ((int)mousePos.X / 40) * 40;
                int y = ((int)mousePos.Y / 40) * 40;
                Vector2 pos = new Vector2(x, y);

                Point dims = BuildCatalog.GetDimensions(_structureToPlace);
                int placeW = dims.X;
                int placeH = dims.Y;
                Rectangle buildRect = new Rectangle((int)pos.X, (int)pos.Y, placeW, placeH);

                // Check if space is clear (simple check)
                bool clear = true;
                foreach (var entity in entityManager.GetEntities())
                {
                    if (entity.GetBounds().Intersects(buildRect))
                    {
                        clear = false;
                        break;
                    }
                }

                if (clear)
                {
                    if (BuildCatalog.ConsumeCosts(Inventory, _structureToPlace))
                    {
                        var newStructure = new Structure(pos, _structureToPlace, placeW, placeH);
                        newStructure.Rotation = _currentPlacementRotation;
                        if (_structureToPlace == "HAB") newStructure.RepairStage = 1; // Newly built HABs start repaired
                        entityManager.AddEntity(newStructure);
                        IsPlacing = false; // Finish placing
                    }
                }
            }
            
            // Cancel with Right Click
            if (mstate.RightButton == ButtonState.Pressed)
            {
                IsPlacing = false;
            }
            
            _prevBuildKeyPressed = mstate.LeftButton == ButtonState.Pressed;
        }

        private void HandleMoving(MouseState mstate, Vector2 mousePos)
        {
            // Ghost follows cursor (visuals handled in Draw)
            
            // Place with Left Click (Debounced)
            if (mstate.LeftButton == ButtonState.Pressed && !_prevBuildKeyPressed)
            {
                // Snap to grid
                int x = ((int)mousePos.X / 40) * 40;
                int y = ((int)mousePos.Y / 40) * 40;
                _movingStructure.Position = new Vector2(x, y);
                
                _movingStructure = null;
                JustPlacedStructure = true;
            }
            
            _prevBuildKeyPressed = mstate.LeftButton == ButtonState.Pressed;
        }

        private void HandleInput(MouseState mstate, EntityManager entityManager, Vector2 mousePos)
        {
            // Left Click: Harvest
            if (mstate.LeftButton == ButtonState.Pressed)
            {
                Entity target = null;
                foreach (var entity in entityManager.GetEntities())
                {
                    if (entity.GetBounds().Contains(mousePos) && entity.IsHarvestable)
                    {
                        target = entity;
                        break;
                    }
                }

                if (target != null)
                {
                    if (Inventory.AddItem(target.Type))
                    {
                        entityManager.RemoveEntity(target);
                    }
                    else
                    {
                        // Inventory Full
                        OnInventoryFull?.Invoke();
                    }
                }
            }
        }

        public void Draw(SpriteBatch spriteBatch, Texture2D playerTexture, Dictionary<string, Texture2D> textures, Texture2D shadowTexture = null, bool insideHab = false)
        {
            // Draw footstep lunar dust puffs (exterior only)
            if (!insideHab && textures != null && textures.ContainsKey("Pixel"))
            {
                Texture2D px = textures["Pixel"];
                foreach (var puff in _dustPuffs)
                {
                    float alpha = Math.Clamp(puff.Life / puff.MaxLife, 0f, 1f);
                    int sz = (int)(2 + (1f - alpha) * 4);
                    spriteBatch.Draw(px, new Rectangle((int)puff.Position.X - sz / 2, (int)puff.Position.Y - sz / 2, sz, sz), Color.LightGray * (alpha * 0.65f));
                }
            }

            // Compute low-gravity lunar walk animation (hop, waddle tilt, squash & stretch, alternating boot frames)
            float bobY = 0f;
            float tilt = 0f;
            float scaleX = 1f;
            float scaleY = 1f;
            Texture2D drawTex = playerTexture;

            if (_isMoving)
            {
                float hop = (float)Math.Abs(Math.Sin(_walkPhase));
                bobY = -hop * (insideHab ? 3.5f : 5.5f);
                tilt = (float)Math.Sin(_walkPhase) * (insideHab ? 0.08f : 0.11f);
                // Squash slightly at step contact, stretch slightly at hop apex
                scaleX = 1f + (0.5f - hop) * 0.10f;
                scaleY = 1f + (hop - 0.5f) * 0.10f;

                if (textures != null)
                {
                    bool stepA = Math.Sin(_walkPhase) >= 0;
                    string stepKey = stepA ? "astronaut_step1" : "astronaut_step2";
                    if (textures.ContainsKey(stepKey))
                        drawTex = textures[stepKey];
                }
            }
            else
            {
                // Subtle idle breathing
                float breath = (float)Math.Sin(_animTime * 2.6f);
                scaleX = 1f - breath * 0.02f;
                scaleY = 1f + breath * 0.025f;
            }

            // Soft ground shadow under boots (shrinks slightly during hop)
            float shadowScale = 1f - (-bobY / 28f);
            int shadowW = (int)(30 * shadowScale);
            int shadowH = (int)(11 * shadowScale);
            Rectangle shadowRect = new Rectangle((int)(Position.X + 20 - shadowW / 2f), (int)(Position.Y + 33), shadowW, shadowH);
            if (shadowTexture != null)
                spriteBatch.Draw(shadowTexture, shadowRect, Color.Black * 0.42f);
            else if (textures != null && textures.ContainsKey("Pixel"))
                spriteBatch.Draw(textures["Pixel"], shadowRect, Color.Black * 0.28f);

            // Draw animated player centered at 40x40 footprint
            int drawW = (int)Math.Round(40f * scaleX);
            int drawH = (int)Math.Round(40f * scaleY);
            Vector2 drawCenter = new Vector2(Position.X + 20f, Position.Y + 40f - drawH / 2f + bobY);
            SpriteEffects flip = _facingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

            spriteBatch.Draw(
                drawTex,
                new Rectangle((int)drawCenter.X, (int)drawCenter.Y, drawW, drawH),
                null,
                Color.White,
                tilt,
                new Vector2(drawTex.Width / 2f, drawTex.Height / 2f),
                flip,
                0f
            );
            
            // Draw Build Ghost (Placing OR Moving)
            if (IsPlacing || _movingStructure != null)
            {
                int x = ((int)_currentMouseWorldPos.X / 40) * 40;
                int y = ((int)_currentMouseWorldPos.Y / 40) * 40;
                
                string structureType = IsPlacing ? _structureToPlace : _movingStructure.Type;
                Point ghostDims = BuildCatalog.GetDimensions(structureType);
                int w = ghostDims.X;
                int h = ghostDims.Y;

                Texture2D ghostTexture = playerTexture; // Fallback
                string key = structureType.ToLower().Replace(" ", "_").Replace("-", "_");
                if (textures != null && textures.ContainsKey(key))
                {
                    ghostTexture = textures[key];
                }

                float rot = IsPlacing ? _currentPlacementRotation : _movingStructure.Rotation;
                float drawRot = rot;
                if (structureType == "Fence")
                {
                    drawRot = 0f;
                    if (System.Math.Abs(rot - (float)System.Math.PI / 2) < 0.01f || System.Math.Abs(rot - 3 * (float)System.Math.PI / 2) < 0.01f)
                    {
                        if (textures != null && textures.ContainsKey("fence_vertical"))
                        {
                            ghostTexture = textures["fence_vertical"];
                        }
                    }
                }

                Vector2 center = new Vector2(x + w / 2f, y + h / 2f);

                if (_movingStructure != null)
                {
                     // Draw glow outline for moving structure
                     float pulse = 1.0f + (float)Math.Sin(DateTime.Now.TimeOfDay.TotalSeconds * 6) * 0.2f;
                     Color glowColor = Color.DeepSkyBlue * pulse;

                     spriteBatch.Draw(
                         ghostTexture,
                         new Rectangle((int)center.X, (int)center.Y, w + 8, h + 8),
                         null,
                         glowColor * 0.5f,
                         drawRot,
                         new Vector2(ghostTexture.Width / 2f, ghostTexture.Height / 2f),
                         SpriteEffects.None,
                         0f
                     );
                }

                spriteBatch.Draw(
                    ghostTexture,
                    new Rectangle((int)center.X, (int)center.Y, w, h),
                    null,
                    Color.White * 0.5f,
                    drawRot,
                    new Vector2(ghostTexture.Width / 2f, ghostTexture.Height / 2f),
                    SpriteEffects.None,
                    0f
                );
            }
        }
        public void Eat(float amount)
        {
            Hunger += amount;
            if (Hunger > 100f) Hunger = 100f;
        }

        private void Die()
        {
            IsDead = true;
        }

        public void SetSpawnPoint(Vector2 spawnPoint)
        {
            _spawnPoint = spawnPoint;
        }

        public void DoRespawn(Vector2? respawnPosition = null)
        {
            if (respawnPosition.HasValue)
            {
                _spawnPoint = respawnPosition.Value;
            }
            Respawn();
            IsDead = false;
        }

        public void RefillOxygen()
        {
            Oxygen = 100f;
        }

        public void SleepRestore()
        {
            Health = 100f;
            Oxygen = 100f;
            Hunger = 100f;
        }

        public void TakeDamage(float amount)
        {
            if (GodMode) return;
            Health -= amount;
            if (Health <= 0)
            {
                Health = 0;
                LastDeathCause = DeathCause.Alien;
                Die();
            }
        }

        public int GetTotalHungerBuff()
        {
            int total = 0;
            foreach (var buff in _activeBuffs) total += buff.HungerPercentage;
            return total;
        }

        public int GetTotalOxygenBuff()
        {
            int total = 0;
            foreach (var buff in _activeBuffs) total += buff.OxygenPercentage;
            return total;
        }

        public void AddBuff(int hungerReward, int oxygenReward, float duration)
        {
            if (hungerReward == 0 && oxygenReward == 0) return;

            // If at max capacity based on SuitLevel, remove the buff with shortest remaining time
            if (_activeBuffs.Count >= SuitLevel)
            {
                ActiveBuff shortest = _activeBuffs[0];
                foreach (var buff in _activeBuffs)
                {
                    if (buff.TimeRemaining < shortest.TimeRemaining)
                        shortest = buff;
                }
                _activeBuffs.Remove(shortest);
            }

            _activeBuffs.Add(new ActiveBuff
            {
                HungerPercentage = hungerReward,
                OxygenPercentage = oxygenReward,
                TimeRemaining = duration
            });
        }

        private void Respawn()
        {
            Position = _spawnPoint;
            Inventory.Clear();
            Hunger = 100f;
            Health = 100f;
            Oxygen = 100f;
            LastDeathCause = DeathCause.None;
        }

        // Equipment System Methods
        public bool IsEquippable(string item)
        {
            if (string.IsNullOrEmpty(item)) return false;
            return item == "Lantern" ||
                   item == "Basic Mining Laser" || item == "Pulse Laser" || item == "Plasma Laser" ||
                   item == "Standard EVA Suit" || item == "Reinforced Suit" || item == "Radiation Suit" ||
                   item == "Heat Shield" || item == "Rad Shield" ||
                   item == "Space Bag" || item == "Advanced Space Bag";
        }

        public string GetEquipSlotForItem(string item)
        {
            if (item == "Lantern") return "Lantern";
            if (item == "Basic Mining Laser" || item == "Pulse Laser" || item == "Plasma Laser") return "Laser";
            if (item == "Standard EVA Suit" || item == "Reinforced Suit" || item == "Radiation Suit") return "Suit";
            if (item == "Heat Shield" || item == "Rad Shield") return "Accessory";
            if (item == "Space Bag" || item == "Advanced Space Bag") return "Bag";
            return null;
        }

        public bool EquipItemFromInventory(int gridX, int gridY)
        {
            string item = Inventory.GetItem(gridX, gridY);
            if (string.IsNullOrEmpty(item) || !IsEquippable(item)) return false;

            string slot = GetEquipSlotForItem(item);
            string previousItem = null;

            switch (slot)
            {
                case "Lantern":
                    previousItem = EquippedLantern;
                    EquippedLantern = item;
                    break;
                case "Laser":
                    previousItem = (EquippedLaser != "Basic Mining Laser") ? EquippedLaser : null;
                    EquippedLaser = item;
                    break;
                case "Suit":
                    previousItem = (EquippedSuit != "Standard EVA Suit") ? EquippedSuit : null;
                    EquippedSuit = item;
                    if (item == "Radiation Suit") SuitLevel = Math.Max(SuitLevel, 3);
                    else if (item == "Reinforced Suit") SuitLevel = Math.Max(SuitLevel, 2);
                    else SuitLevel = 1;
                    break;
                case "Accessory":
                    previousItem = EquippedAccessory;
                    EquippedAccessory = item;
                    break;
                case "Bag":
                    previousItem = EquippedBag;
                    EquippedBag = item;
                    if (item == "Advanced Space Bag")
                    {
                        Inventory.SetUpgradeLevel(2);
                    }
                    else
                    {
                        Inventory.SetUpgradeLevel(1);
                    }
                    break;
                default:
                    return false;
            }

            // Remove 1 copy of the item from the inventory slot
            Inventory.RemoveItem(gridX, gridY);

            // If there was an existing non-default item equipped, put it back into inventory
            if (previousItem != null)
            {
                if (Inventory.GetItem(gridX, gridY) == null)
                {
                    Inventory.SetItem(gridX, gridY, previousItem, 1);
                }
                else
                {
                    Inventory.AddItem(previousItem);
                }
            }

            return true;
        }

        public bool UnequipSlot(string slot)
        {
            string unequipped = null;
            switch (slot)
            {
                case "Lantern":
                    if (EquippedLantern != null)
                    {
                        unequipped = EquippedLantern;
                        if (!Inventory.CanAddItem(unequipped)) return false;
                        Inventory.AddItem(unequipped);
                        EquippedLantern = null;
                        return true;
                    }
                    break;
                case "Accessory":
                    if (EquippedAccessory != null)
                    {
                        unequipped = EquippedAccessory;
                        if (!Inventory.CanAddItem(unequipped)) return false;
                        Inventory.AddItem(unequipped);
                        EquippedAccessory = null;
                        return true;
                    }
                    break;
                case "Laser":
                    if (EquippedLaser != null && EquippedLaser != "Basic Mining Laser")
                    {
                        unequipped = EquippedLaser;
                        if (!Inventory.CanAddItem(unequipped)) return false;
                        Inventory.AddItem(unequipped);
                        EquippedLaser = "Basic Mining Laser";
                        return true;
                    }
                    break;
                case "Suit":
                    if (EquippedSuit != null && EquippedSuit != "Standard EVA Suit")
                    {
                        unequipped = EquippedSuit;
                        if (!Inventory.CanAddItem(unequipped)) return false;
                        Inventory.AddItem(unequipped);
                        EquippedSuit = "Standard EVA Suit";
                        SuitLevel = 1;
                        return true;
                    }
                    break;
                case "Bag":
                    if (EquippedBag != null)
                    {
                        if (!Inventory.IsStorageEmpty()) return false;
                        unequipped = EquippedBag;
                        if (!Inventory.CanAddItem(unequipped)) return false;
                        Inventory.AddItem(unequipped);
                        EquippedBag = null;
                        Inventory.SetUpgradeLevel(0);
                        return true;
                    }
                    break;
            }
            return false;
        }
    }
}
