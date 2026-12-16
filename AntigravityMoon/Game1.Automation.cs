using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AntigravityMoon
{
    public partial class Game1
    {
        // --- Automation, Drill, Bionic Bench & Wire State ---
        private bool _showDrillMenu = false;
        private bool _showBionicTechMenu = false;
        private bool _hasUnlockedDrill = false;

        private List<WireConnection> _wires = new List<WireConnection>();
        private Structure _wireSourceStructure = null;
        private Structure _hoveredWireStructure = null;

        private string _buildCategoryFilter = "ALL"; // "ALL", "CORE", "AUTOMATION", "COLONY"
        private string _statusToastText = "";
        private Color _statusToastColor = Color.Cyan;
        private float _statusToastTimer = 0f;

        private void ShowToast(string text, Color? color = null, float duration = 3.0f)
        {
            _statusToastText = text;
            _statusToastColor = color ?? Color.Cyan;
            _statusToastTimer = duration;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  STARTER RESOURCES, SPARSE RESPAWN, & MOB DROPS
        // ═══════════════════════════════════════════════════════════════════════

        private void SpawnStarterResources()
        {
            // Give the player a generous starter cluster around the landing site so they can get going,
            // while long-term surface respawns stay sparse (pushing exploration, mob hunting, and Drills).
            Vector2 shipCenter = new Vector2(_spaceshipPosition.X + 192, _spaceshipPosition.Y + 84);
            int rocksToSpawn = 18;
            int crystalsToSpawn = 10;

            void SpawnCluster(string type, int count)
            {
                int spawned = 0;
                for (int attempt = 0; attempt < count * 12 && spawned < count; attempt++)
                {
                    float dist = (float)(220 + _random.NextDouble() * 380);
                    float angle = (float)(_random.NextDouble() * Math.PI * 2);
                    Vector2 candidate = shipCenter + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * dist;
                    candidate.X = MathHelper.Clamp((int)(candidate.X / 32) * 32, 64, 6200);
                    candidate.Y = MathHelper.Clamp((int)(candidate.Y / 32) * 32, 64, 6200);

                    // Keep clear of spaceship bounds
                    Rectangle shipPad = new Rectangle((int)_spaceshipPosition.X - 30, (int)_spaceshipPosition.Y - 30, 444, 240);
                    if (shipPad.Contains(candidate)) continue;

                    int tx = (int)Math.Floor(candidate.X / TileMap.TileSize);
                    int ty = (int)Math.Floor(candidate.Y / TileMap.TileSize);
                    if (_tileMap.GetTile(tx, ty) == 2) continue; // Don't spawn on crater walls

                    bool clear = true;
                    foreach (var entity in _entityManager.GetEntities())
                    {
                        if (Vector2.Distance(entity.Position, candidate) < 42f)
                        {
                            clear = false;
                            break;
                        }
                    }
                    if (!clear) continue;

                    _entityManager.AddEntity(new Entity(candidate, type, true, true, true));
                    spawned++;
                }
            }

            SpawnCluster("Rock", rocksToSpawn);
            SpawnCluster("Crystal", crystalsToSpawn);
        }

        private void UpdateSparseResourceRespawn(float dt)
        {
            // Surface auto-respawn gets sparser as days progress so players explore, hunt mobs, or automate with Drills.
            float respawnInterval = _day <= 1 ? 45f : (_day == 2 ? 90f : 150f);
            _respawnTimer += dt;
            if (_respawnTimer < respawnInterval) return;
            _respawnTimer = 0f;

            // Count remaining harvestable surface Rocks & Crystals near base (within 1400px of spaceship)
            int nearbyResources = 0;
            Vector2 baseCenter = new Vector2(560, 284);
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity.Position.Y < -500_000) continue;
                if ((entity.Type == "Rock" || entity.Type == "Crystal") &&
                    Vector2.Distance(entity.Position, baseCenter) < 1400f)
                {
                    nearbyResources++;
                }
            }

            // Cap nearby surface respawns so the starting zone stays sparse once harvested
            int maxNearbyCap = _day <= 1 ? 14 : 8;
            if (nearbyResources >= maxNearbyCap) return;

            SpawnRandomEntity();
        }

        private void SpawnAlienLootDrops(Alien alien)
        {
            Vector2 basePos = alien.Position;
            bool inCave = basePos.Y < -500_000;

            void DropItem(string itemType, int offsetIndex)
            {
                float angle = offsetIndex * 1.45f + (float)(_random.NextDouble() * 0.5);
                float radius = 14f + (offsetIndex * 6f);
                Vector2 dropPos = basePos + new Vector2((float)Math.Cos(angle) * radius, (float)Math.Sin(angle) * radius);
                _entityManager.AddEntity(new Structure(dropPos, itemType, 32, 32));
            }

            int idx = 0;
            if (alien.Type == "the_destroyer")
            {
                int rocks = _random.Next(2, 4);
                int crystals = _random.Next(2, 4);
                int metals = _random.Next(1, 3);
                for (int r = 0; r < rocks; r++) DropItem("Rock", idx++);
                for (int c = 0; c < crystals; c++) DropItem("Crystal", idx++);
                for (int m = 0; m < metals; m++) DropItem("Metal", idx++);

                // Bonus cave biome ore drop
                if (inCave && _random.NextDouble() < 0.50)
                {
                    if (basePos.Y < -3_500_000) DropItem("Radioactive Slag", idx++);
                    else if (basePos.Y < -2_500_000) DropItem("Volcanic Ore", idx++);
                    else if (basePos.Y < -1_500_000) DropItem("Ice Crystal", idx++);
                }
            }
            else
            {
                // metro_alien
                int rocks = _random.Next(1, 3);
                int crystals = _random.Next(1, 3);
                for (int r = 0; r < rocks; r++) DropItem("Rock", idx++);
                for (int c = 0; c < crystals; c++) DropItem("Crystal", idx++);

                // Chance to drop Metal so fighting surface/cave mobs helps fuel Drills & upgrades
                if (_random.NextDouble() < 0.40)
                {
                    DropItem("Metal", idx++);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  WIRE NETWORK & DRILL AUTOMATION LOGIC
        // ═══════════════════════════════════════════════════════════════════════

        private Structure FindStructureById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Id == id)
                    return s;
            }
            return null;
        }

        private void RemoveWiresForStructure(string structureId)
        {
            if (string.IsNullOrEmpty(structureId)) return;
            _wires.RemoveAll(w => w.SourceId == structureId || w.TargetId == structureId);
            if (_wireSourceStructure != null && _wireSourceStructure.Id == structureId)
                _wireSourceStructure = null;
        }

        private bool IsValidWireSource(Structure s)
        {
            if (s == null) return false;
            return s.Type == "Reactor" || s.Type == "Drill" || s.Type == "Greenhouse" || s.Type == "HAB" || s.Type == "HAB Dome";
        }

        private bool IsValidWireTarget(Structure source, Structure target, out string wireType)
        {
            wireType = null;
            if (source == null || target == null || source.Id == target.Id) return false;

            if (source.Type == "Reactor" && target.Type == "Drill")
            {
                wireType = "Power";
                return true;
            }

            if (source.Type == "Greenhouse" && (target.Type == "HAB" || target.Type == "HAB Dome"))
            {
                wireType = "Oxygen";
                return true;
            }

            if ((source.Type == "HAB" || source.Type == "HAB Dome") && target.Type == "Greenhouse")
            {
                // Allow clicking HAB -> Greenhouse too (normalizes to Greenhouse -> HAB oxygen pipe)
                wireType = "Oxygen";
                return true;
            }

            if (source.Type == "Drill")
            {
                if (target.Type == "Reactor")
                {
                    // Allow clicking Drill -> Reactor too (convenient! normalizes to Reactor -> Drill power wire)
                    wireType = "Power";
                    return true;
                }
                if (target.Type == "Spaceship" ||
                    target.Type == "HAB" || target.Type == "HAB Dome" ||
                    target.Type == "Greenhouse" || target.Type == "Workbench" ||
                    target.Type == "Bionic Tech")
                {
                    wireType = "Material";
                    return true;
                }
            }
            return false;
        }

        private bool IsHabConnectedToGreenhouse()
        {
            foreach (var wire in _wires)
            {
                if (wire.WireType != "Oxygen") continue;
                var src = FindStructureById(wire.SourceId);
                var dst = FindStructureById(wire.TargetId);
                if (src != null && dst != null &&
                    ((src.Type == "Greenhouse" && (dst.Type == "HAB" || dst.Type == "HAB Dome")) ||
                     (dst.Type == "Greenhouse" && (src.Type == "HAB" || src.Type == "HAB Dome"))))
                {
                    return true;
                }
            }
            return false;
        }

        private bool ToggleWireConnection(Structure a, Structure b)
        {
            if (!IsValidWireTarget(a, b, out string wireType)) return false;

            string srcId = a.Id;
            string dstId = b.Id;

            // Normalize Power wires so Source is always Reactor and Target is always Drill
            if (wireType == "Power" && a.Type == "Drill" && b.Type == "Reactor")
            {
                srcId = b.Id;
                dstId = a.Id;
            }
            // Normalize Oxygen pipes so Source is always Greenhouse and Target is always HAB
            else if (wireType == "Oxygen" && b.Type == "Greenhouse")
            {
                srcId = b.Id;
                dstId = a.Id;
            }

            var existing = _wires.Find(w => w.SourceId == srcId && w.TargetId == dstId && w.WireType == wireType);
            if (existing != null)
            {
                _wires.Remove(existing);
                ShowToast($"DISCONNECTED {wireType.ToUpper()} WIRE", Color.Orange);
                return true;
            }

            _wires.Add(new WireConnection
            {
                SourceId = srcId,
                TargetId = dstId,
                WireType = wireType,
                TransferTimer = 0f,
                PacketProgress = -1f
            });

            if (wireType == "Power")
                ShowToast("REACTOR POWER WIRE CONNECTED TO DRILL!", Color.Cyan);
            else if (wireType == "Oxygen")
                ShowToast("OXYGEN PIPE CONNECTED: GREENHOUSE -> HAB!", Color.LimeGreen, 3.5f);
            else
                ShowToast($"MATERIAL WIRE: DRILL -> {b.Type.ToUpper()}", Color.Gold);

            return true;
        }

        /// <summary>
        /// Returns all Drills wired with a Material wire into the specified crafting bench.
        /// </summary>
        private List<Structure> GetConnectedDrillsForBench(Structure bench)
        {
            var result = new List<Structure>();
            if (bench == null) return result;
            foreach (var wire in _wires)
            {
                if (wire.WireType == "Material" && wire.TargetId == bench.Id)
                {
                    var drill = FindStructureById(wire.SourceId);
                    if (drill != null && drill.Type == "Drill")
                        result.Add(drill);
                }
            }
            return result;
        }

        private int CountAvailableMaterial(Structure bench, string material)
        {
            int total = _player.Inventory.CountItem(material);
            if (bench != null)
            {
                foreach (var drill in GetConnectedDrillsForBench(bench))
                {
                    total += drill.GetDrillStoredAmount(material);
                }
            }
            return total;
        }

        private bool ConsumeAvailableMaterial(Structure bench, string material, int amount)
        {
            if (CountAvailableMaterial(bench, material) < amount) return false;

            int remaining = amount;
            // Pull from connected Drills first so automation saves player inventory!
            if (bench != null)
            {
                foreach (var drill in GetConnectedDrillsForBench(bench))
                {
                    if (remaining <= 0) break;
                    int taken = drill.TakeFromDrillStorage(material, remaining);
                    remaining -= taken;
                }
            }
            if (remaining > 0)
            {
                _player.Inventory.RemoveItems(material, remaining);
            }
            return true;
        }

        private void CheckDrillUnlock()
        {
            if (_hasUnlockedDrill) return;

            // Also unlock if player already owns a Drill
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Type == "Drill")
                {
                    _hasUnlockedDrill = true;
                    return;
                }
            }

            if (_player.Inventory.CountItem("Rock") >= 15 &&
                _player.Inventory.CountItem("Crystal") >= 10 &&
                _player.Inventory.CountItem("Metal") >= 5)
            {
                _hasUnlockedDrill = true;
                ShowToast("AUTO DRILL UNLOCKED IN BUILD MENU [B]!", Color.LimeGreen, 4.5f);
            }
        }

        private void UpdateAutomation(float dt)
        {
            if (_statusToastTimer > 0f)
                _statusToastTimer = Math.Max(0f, _statusToastTimer - dt);

            CheckDrillUnlock();

            // Build quick lookup of live structures
            Dictionary<string, Structure> byId = new Dictionary<string, Structure>();
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s)
                {
                    byId[s.Id] = s;
                    if (s.Type == "Drill")
                        s.IsReactorPowered = false; // Recalculate from active Power wires
                }
            }

            // Prune dangling wires & propagate Reactor power
            for (int i = _wires.Count - 1; i >= 0; i--)
            {
                var wire = _wires[i];
                if (!byId.TryGetValue(wire.SourceId, out var src) || !byId.TryGetValue(wire.TargetId, out var dst))
                {
                    _wires.RemoveAt(i);
                    continue;
                }

                if (wire.WireType == "Power" && src.Type == "Reactor" && dst.Type == "Drill")
                {
                    dst.IsReactorPowered = true;
                }
            }

            // Update all Drills
            foreach (var s in byId.Values)
            {
                if (s.Type == "Drill")
                {
                    s.UpdateDrill(dt, _random);
                }
            }

            // Process Material Wires
            foreach (var wire in _wires)
            {
                if (wire.WireType != "Material") continue;
                if (!byId.TryGetValue(wire.SourceId, out var drill) || !byId.TryGetValue(wire.TargetId, out var target))
                    continue;

                // Advance packet visual animation
                if (wire.PacketProgress >= 0f)
                {
                    wire.PacketProgress += dt * 1.4f;
                    if (wire.PacketProgress >= 1f)
                    {
                        wire.PacketProgress = -1f;
                        wire.PacketMaterial = null;
                    }
                }

                wire.TransferTimer += dt;
                if (wire.TransferTimer < 2.0f) continue;
                wire.TransferTimer = 0f;

                if (drill.GetDrillStoredCount() <= 0) continue;

                string transferred = TryTransferMaterialViaWire(drill, target);
                if (transferred != null)
                {
                    wire.PacketProgress = 0f;
                    wire.PacketMaterial = transferred;
                }
            }
        }

        private string TryTransferMaterialViaWire(Structure drill, Structure target)
        {
            if (target.Type == "Spaceship" && target.RepairStage < 4)
            {
                var costs = GetSpaceshipUpgradeCosts(target.RepairStage);
                if (costs == null) return null;
                foreach (var kvp in costs)
                {
                    int needed = kvp.Value - target.GetContributed(kvp.Key);
                    if (needed > 0 && drill.GetDrillStoredAmount(kvp.Key) > 0)
                    {
                        drill.TakeFromDrillStorage(kvp.Key, 1);
                        target.ContributeMaterial(kvp.Key, 1);
                        CheckStructureAutoUpgrade(target, costs);
                        return kvp.Key;
                    }
                }
            }
            else if (target.Type == "Colony Depot" && target.RepairStage < 3)
            {
                var costs = GetColonyUpgradeCosts(target.RepairStage);
                if (costs == null) return null;
                foreach (var kvp in costs)
                {
                    int needed = kvp.Value - target.GetContributed(kvp.Key);
                    if (needed > 0 && drill.GetDrillStoredAmount(kvp.Key) > 0)
                    {
                        drill.TakeFromDrillStorage(kvp.Key, 1);
                        target.ContributeMaterial(kvp.Key, 1);
                        CheckStructureAutoUpgrade(target, costs);
                        return kvp.Key;
                    }
                }
            }
            else if ((target.Type == "HAB" || target.Type == "HAB Dome") && target.RepairStage < 3)
            {
                var costs = GetHabUpgradeCosts(target.RepairStage);
                if (costs == null) return null;
                foreach (var kvp in costs)
                {
                    int needed = kvp.Value - target.GetContributed(kvp.Key);
                    if (needed > 0 && drill.GetDrillStoredAmount(kvp.Key) > 0)
                    {
                        drill.TakeFromDrillStorage(kvp.Key, 1);
                        target.ContributeMaterial(kvp.Key, 1);
                        CheckStructureAutoUpgrade(target, costs);
                        return kvp.Key;
                    }
                }
            }
            else if (target.Type == "Greenhouse")
            {
                // Auto-plant Corn (1 Crystal) or Potato (2 Rock) when Greenhouse queue is idle and not overflowing
                if (target.PlantedCount < 3 && target.ReadyCount < 15)
                {
                    if (drill.GetDrillStoredAmount("Crystal") >= 1)
                    {
                        drill.TakeFromDrillStorage("Crystal", 1);
                        var cornData = _crops.Find(c => c.Id == "Corn");
                        target.StartGrowing("Corn", cornData != null ? cornData.GrowthTime : 10f);
                        return "Crystal";
                    }
                    else if (drill.GetDrillStoredAmount("Rock") >= 2)
                    {
                        drill.TakeFromDrillStorage("Rock", 2);
                        var potData = _crops.Find(c => c.Id == "Potato");
                        target.StartGrowing("Potato", potData != null ? potData.GrowthTime : 10f);
                        return "Rock";
                    }
                }
            }
            return null;
        }

        private void CheckStructureAutoUpgrade(Structure target, Dictionary<string, int> costs)
        {
            foreach (var kvp in costs)
            {
                if (target.GetContributed(kvp.Key) < kvp.Value) return;
            }

            int prevStage = target.RepairStage;
            target.ClearContributions();
            target.UpgradeRepairStage();

            if (target.Type == "Spaceship")
            {
                ShowToast($"DRILL COMPLETED SPACESHIP STAGE {target.RepairStage}/4!", Color.Cyan, 4.5f);
            }
            else if (target.Type == "HAB" || target.Type == "HAB Dome")
            {
                OnHabUpgraded(target);
            }
            else if (target.Type == "Colony Depot")
            {
                if (prevStage == 0)
                {
                    var habDome = new Structure(new Vector2(target.Position.X - 140, target.Position.Y), "HAB Dome", 120, 120);
                    _entityManager.AddEntity(habDome);
                    ShowToast("COLONY DEPOT BUILT: HAB DOME!", Color.LimeGreen, 4.5f);
                }
                else if (prevStage == 1)
                {
                    var reactor = new Structure(new Vector2(target.Position.X + 180, target.Position.Y), "Reactor", 80, 80);
                    _entityManager.AddEntity(reactor);
                    ShowToast("COLONY DEPOT BUILT: REACTOR!", Color.LimeGreen, 4.5f);
                }
                else if (prevStage == 2)
                {
                    var defNode = new Structure(new Vector2(target.Position.X, target.Position.Y + 180), "Defense Node", 80, 80);
                    _entityManager.AddEntity(defNode);
                    ShowToast("COLONY DEPOT BUILT: DEFENSE NODE!", Color.LimeGreen, 4.5f);
                }
            }
        }

        private bool SimulateDrillsOvernight()
        {
            bool anyActive = false;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Type == "Drill" && s.IsDrillPowered && !s.IsDrillStorageFull)
                {
                    anyActive = true;
                    s.UpdateDrill(60f, _random);
                }
            }
            return anyActive;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  WORLD RENDERING: WIRES, WIRE PREVIEW, & DRILL OVERLAYS
        // ═══════════════════════════════════════════════════════════════════════

        private void DrawAutomationWorld(GameTime gameTime, Vector2 mouseWorldPos)
        {
            double t = gameTime.TotalGameTime.TotalSeconds;

            Dictionary<string, Structure> byId = new Dictionary<string, Structure>();
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s) byId[s.Id] = s;
            }

            // 1. Draw all active Wires
            foreach (var wire in _wires)
            {
                if (!byId.TryGetValue(wire.SourceId, out var src) || !byId.TryGetValue(wire.TargetId, out var dst))
                    continue;

                Vector2 p1 = src.GetCenter();
                Vector2 p2 = dst.GetCenter();

                bool isPower = wire.WireType == "Power";
                bool isOxygen = wire.WireType == "Oxygen";
                Color baseColor = isPower ? new Color(30, 190, 255)
                                : isOxygen ? new Color(75, 245, 175)
                                : new Color(255, 175, 45);
                Color outerGlow = baseColor * (_buildModeState == BuildModeState.Wiring ? 0.55f : 0.30f);

                // Outer glow & core line
                DrawLine(_spriteBatch, _pixelTexture, p1, p2, outerGlow, 6);
                DrawLine(_spriteBatch, _pixelTexture, p1, p2, baseColor * 0.9f, 2);

                // Animated energy / oxygen pulse moving from source -> target
                float pulsePos = (float)((t * (isPower ? 0.85 : (isOxygen ? 0.65 : 0.45))) % 1.0);
                Vector2 pulsePt = Vector2.Lerp(p1, p2, pulsePos);
                _spriteBatch.Draw(_pixelTexture, new Rectangle((int)pulsePt.X - 3, (int)pulsePt.Y - 3, 6, 6), isOxygen ? Color.LightCyan : Color.White);

                // Material transfer packet dot (brighter larger packet when transferring an item)
                if (!isPower && !isOxygen && wire.PacketProgress >= 0f)
                {
                    Vector2 pktPt = Vector2.Lerp(p1, p2, wire.PacketProgress);
                    Color pktColor = wire.PacketMaterial == "Crystal" ? Color.Cyan
                                   : wire.PacketMaterial == "Metal" ? Color.Silver
                                   : Color.Gold;
                    _spriteBatch.Draw(_pixelTexture, new Rectangle((int)pktPt.X - 5, (int)pktPt.Y - 5, 10, 10), Color.Black);
                    _spriteBatch.Draw(_pixelTexture, new Rectangle((int)pktPt.X - 4, (int)pktPt.Y - 4, 8, 8), pktColor);
                }

                // Endpoint nodes
                _spriteBatch.Draw(_pixelTexture, new Rectangle((int)p1.X - 4, (int)p1.Y - 4, 8, 8), baseColor);
                _spriteBatch.Draw(_pixelTexture, new Rectangle((int)p2.X - 4, (int)p2.Y - 4, 8, 8), baseColor);
            }

            // 2. Draw Wiring Mode Highlights & Live Drag Preview
            if (_buildModeState == BuildModeState.Wiring)
            {
                float pulse = 0.65f + (float)Math.Sin(t * 7.0) * 0.35f;

                foreach (var s in byId.Values)
                {
                    bool highlight = false;
                    Color hColor = Color.Cyan;

                    if (_wireSourceStructure == null)
                    {
                        if (IsValidWireSource(s))
                        {
                            highlight = true;
                            hColor = s.Type == "Reactor" ? Color.Cyan
                                   : (s.Type == "Greenhouse" || s.Type == "HAB" || s.Type == "HAB Dome") ? Color.LimeGreen
                                   : Color.Gold;
                        }
                    }
                    else
                    {
                        if (s.Id == _wireSourceStructure.Id)
                        {
                            highlight = true;
                            hColor = Color.White;
                        }
                        else if (IsValidWireTarget(_wireSourceStructure, s, out string wType))
                        {
                            highlight = true;
                            hColor = wType == "Power" ? Color.Cyan
                                   : wType == "Oxygen" ? Color.LimeGreen
                                   : Color.Gold;
                        }
                    }

                    if (highlight)
                    {
                        Rectangle b = s.GetBounds();
                        bool isHov = (_hoveredWireStructure != null && _hoveredWireStructure.Id == s.Id);
                        int pad = isHov ? 6 : 3;
                        DrawBorder(new Rectangle(b.X - pad, b.Y - pad, b.Width + pad * 2, b.Height + pad * 2), hColor * (isHov ? 1f : pulse), isHov ? 3 : 2);
                    }
                }

                if (_wireSourceStructure != null)
                {
                    Vector2 start = _wireSourceStructure.GetCenter();
                    Vector2 end = (_hoveredWireStructure != null && IsValidWireTarget(_wireSourceStructure, _hoveredWireStructure, out _))
                        ? _hoveredWireStructure.GetCenter()
                        : mouseWorldPos;
                    Color previewCol = _wireSourceStructure.Type == "Reactor" ? Color.Cyan
                                     : (_wireSourceStructure.Type == "Greenhouse" || _wireSourceStructure.Type == "HAB" || _wireSourceStructure.Type == "HAB Dome") ? Color.LimeGreen
                                     : Color.Gold;
                    DrawLine(_spriteBatch, _pixelTexture, start, end, previewCol * 0.85f, 3);
                    _spriteBatch.Draw(_pixelTexture, new Rectangle((int)end.X - 4, (int)end.Y - 4, 8, 8), Color.White);
                }
            }

            // 3. Draw Drill World Status Overlays
            foreach (var s in byId.Values)
            {
                if (s.Type != "Drill") continue;

                int barW = 52;
                int barH = 7;
                int barX = (int)s.Position.X + (s.Width - barW) / 2;
                int barY = (int)s.Position.Y - 14;

                if (s.IsDrillStorageFull)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "FULL", new Vector2(barX + 10, barY - 10), Color.Gold, 1);
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(barX, barY, barW, barH), Color.Gold);
                }
                else if (s.IsDrillPowered)
                {
                    float progress = MathHelper.Clamp(s.DrillProgressTimer / s.GetDrillInterval(), 0f, 1f);
                    Color fillCol = s.IsReactorPowered ? Color.Cyan : Color.LimeGreen;
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(barX - 1, barY - 1, barW + 2, barH + 2), Color.Black * 0.8f);
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(barX, barY, barW, barH), new Color(35, 40, 50));
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(barX, barY, (int)(barW * progress), barH), fillCol);

                    string pwrTag = s.IsReactorPowered ? $"MK{s.DrillLevel} PWR" : $"MK{s.DrillLevel} BIO";
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, pwrTag, new Vector2(barX, barY - 11), fillCol, 1);
                }
                else
                {
                    float blink = 0.55f + (float)Math.Sin(t * 5.0) * 0.45f;
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "NO PWR", new Vector2(barX + 4, barY - 4), Color.OrangeRed * blink, 1);
                }

                // Compact storage indicator below Drill
                int stored = s.GetDrillStoredCount();
                if (stored > 0)
                {
                    string stText = $"{stored}/{s.GetDrillCapacity()}";
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, stText, new Vector2(barX + 6, (int)s.Position.Y + s.Height + 2), Color.LightGray, 1);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  REVAMPED BUILD UI (BUILD / WIRE / EDIT)
        // ═══════════════════════════════════════════════════════════════════════

        private List<BuildRecipe> GetFilteredBuildRecipes()
        {
            if (_buildCategoryFilter == "ALL") return BuildCatalog.Recipes;
            return BuildCatalog.Recipes.FindAll(r => r.Category == _buildCategoryFilter);
        }

        private Rectangle GetBuildPanelRect()
        {
            int panelW = 310;
            int maxH = GraphicsDevice.Viewport.Height - 40;
            int panelH = Math.Min(maxH, 680);
            int panelX = 14;
            int panelY = Math.Max(20, (GraphicsDevice.Viewport.Height - panelH) / 2);
            return new Rectangle(panelX, panelY, panelW, panelH);
        }

        private void UpdateBuildUI(MouseState currentMouseState, KeyboardState currentKeyboardState)
        {
            // Toggle Build Menu with B
            if (currentKeyboardState.IsKeyDown(Keys.B) && !_prevKeyboardState.IsKeyDown(Keys.B))
            {
                if (_buildModeState == BuildModeState.None)
                {
                    _buildModeState = BuildModeState.Menu;
                    _showInventory = false;
                    _showWorkbenchMenu = false;
                    _showGreenhouseMenu = false;
                    _showSpaceshipMenu = false;
                    _showColonyMenu = false;
                    _showDrillMenu = false;
                    _showBionicTechMenu = false;
                    _showRadarMenu = false;
                    _showTechTreeMenu = false;
                }
                else
                {
                    _buildModeState = BuildModeState.None;
                }

                _showEditContextMenu = false;
                _wireSourceStructure = null;
                _hoveredWireStructure = null;
                _player.CancelBuild();
            }

            if (_buildModeState == BuildModeState.None) return;

            bool leftClicked = currentMouseState.LeftButton == ButtonState.Pressed && _prevMouseState.LeftButton == ButtonState.Released;
            bool rightClicked = currentMouseState.RightButton == ButtonState.Pressed && _prevMouseState.RightButton == ButtonState.Released;

            // Escape exits Wiring / Editing / Build Menu cleanly
            if (currentKeyboardState.IsKeyDown(Keys.Escape) && !_prevKeyboardState.IsKeyDown(Keys.Escape))
            {
                if (_wireSourceStructure != null)
                {
                    _wireSourceStructure = null;
                }
                else
                {
                    _buildModeState = BuildModeState.None;
                    _showEditContextMenu = false;
                    _player.CancelBuild();
                }
                return;
            }

            Rectangle panel = GetBuildPanelRect();
            bool mouseOverPanel = (_buildModeState == BuildModeState.Menu || _buildModeState == BuildModeState.Editing || _buildModeState == BuildModeState.Wiring)
                                  && panel.Contains(currentMouseState.Position);

            // Handle Build Panel Clicks (always available in Menu / Editing / Wiring)
            if (leftClicked && mouseOverPanel)
            {
                // Close [X] button
                Rectangle closeBtn = new Rectangle(panel.Right - 34, panel.Y + 10, 24, 24);
                if (closeBtn.Contains(currentMouseState.Position))
                {
                    _buildModeState = BuildModeState.None;
                    _wireSourceStructure = null;
                    _showEditContextMenu = false;
                    _player.CancelBuild();
                    return;
                }

                // Mode Switcher Bar: [BUILD] [WIRE] [EDIT]
                int modeY = panel.Y + 42;
                int modeBtnW = (panel.Width - 32) / 3;
                Rectangle buildModeBtn = new Rectangle(panel.X + 10, modeY, modeBtnW, 30);
                Rectangle wireModeBtn  = new Rectangle(panel.X + 16 + modeBtnW, modeY, modeBtnW, 30);
                Rectangle editModeBtn  = new Rectangle(panel.X + 22 + modeBtnW * 2, modeY, modeBtnW, 30);

                if (buildModeBtn.Contains(currentMouseState.Position))
                {
                    _buildModeState = BuildModeState.Menu;
                    _wireSourceStructure = null;
                    _showEditContextMenu = false;
                    _player.CancelBuild();
                    return;
                }
                if (wireModeBtn.Contains(currentMouseState.Position))
                {
                    _buildModeState = _buildModeState == BuildModeState.Wiring ? BuildModeState.Menu : BuildModeState.Wiring;
                    _wireSourceStructure = null;
                    _showEditContextMenu = false;
                    _player.CancelBuild();
                    return;
                }
                if (editModeBtn.Contains(currentMouseState.Position))
                {
                    _buildModeState = _buildModeState == BuildModeState.Editing ? BuildModeState.Menu : BuildModeState.Editing;
                    _wireSourceStructure = null;
                    _showEditContextMenu = false;
                    _player.CancelBuild();
                    return;
                }

                // Tech Tree shortcut button at panel footer
                Rectangle techBtn = new Rectangle(panel.X + 10, panel.Bottom - 36, panel.Width - 20, 28);
                if (techBtn.Contains(currentMouseState.Position))
                {
                    _buildModeState = BuildModeState.None;
                    _showTechTreeMenu = true;
                    return;
                }

                // Category Filter Tabs (only in Menu mode)
                if (_buildModeState == BuildModeState.Menu)
                {
                    string[] cats = { "ALL", "CORE", "AUTOMATION", "COLONY" };
                    int catY = panel.Y + 80;
                    int catW = (panel.Width - 26) / 4;
                    for (int c = 0; c < cats.Length; c++)
                    {
                        Rectangle catRect = new Rectangle(panel.X + 10 + c * (catW + 2), catY, catW, 24);
                        if (catRect.Contains(currentMouseState.Position))
                        {
                            _buildCategoryFilter = cats[c];
                            return;
                        }
                    }

                    // Building Cards
                    var list = GetFilteredBuildRecipes();
                    int listStartY = panel.Y + 112;
                    int cardH = 52;
                    int cardGap = 5;

                    for (int i = 0; i < list.Count; i++)
                    {
                        int cy = listStartY + i * (cardH + cardGap);
                        if (cy + cardH > panel.Bottom - 44) break;
                        Rectangle cardRect = new Rectangle(panel.X + 10, cy, panel.Width - 20, cardH);
                        if (cardRect.Contains(currentMouseState.Position))
                        {
                            var recipe = list[i];
                            bool locked = !IsBuildingUnlocked(recipe.Name);
                            if (locked)
                            {
                                _buildModeState = BuildModeState.None;
                                _showTechTreeMenu = true;
                                ShowToast($"UNLOCK {recipe.DisplayName} IN THE TECH TREE [T]!", Color.Gold, 3.0f);
                                return;
                            }

                            if (BuildCatalog.CanAfford(_player.Inventory, recipe.Name))
                            {
                                _selectedBuildStructure = recipe.Name;
                                _buildModeState = BuildModeState.Placing;
                                _player.StartPlacing(recipe.Name);
                            }
                            else
                            {
                                ShowToast($"NEED {BuildCatalog.FormatCostShort(recipe.Costs)}", Color.OrangeRed, 2.0f);
                            }
                            return;
                        }
                    }
                }
                return;
            }

            // --- WIRING MODE WORLD INTERACTION ---
            if (_buildModeState == BuildModeState.Wiring)
            {
                Vector2 mouseWorldPos = _camera.ScreenToWorld(new Vector2(currentMouseState.X, currentMouseState.Y));
                _hoveredWireStructure = null;
                if (!mouseOverPanel)
                {
                    foreach (var entity in _entityManager.GetEntities())
                    {
                        if (entity is Structure s && s.Type != "Rock" && s.Type != "Crystal" && s.Type != "Metal" && s.GetBounds().Contains(mouseWorldPos))
                        {
                            _hoveredWireStructure = s;
                            break;
                        }
                    }
                }

                if (rightClicked && !mouseOverPanel)
                {
                    if (_wireSourceStructure != null)
                        _wireSourceStructure = null;
                    else
                        _buildModeState = BuildModeState.Menu;
                }
                else if (leftClicked && !mouseOverPanel)
                {
                    if (_wireSourceStructure == null)
                    {
                        if (_hoveredWireStructure != null && IsValidWireSource(_hoveredWireStructure))
                        {
                            _wireSourceStructure = _hoveredWireStructure;
                        }
                        else if (_hoveredWireStructure != null)
                        {
                            ShowToast("CLICK A REACTOR, DRILL, OR GREENHOUSE TO START A WIRE", Color.Orange, 2.5f);
                        }
                    }
                    else
                    {
                        if (_hoveredWireStructure != null && _hoveredWireStructure.Id != _wireSourceStructure.Id)
                        {
                            if (ToggleWireConnection(_wireSourceStructure, _hoveredWireStructure))
                            {
                                _wireSourceStructure = null;
                            }
                            else
                            {
                                ShowToast("INVALID TARGET: WIRE REACTOR->DRILL OR DRILL->BUILDING", Color.OrangeRed, 2.5f);
                            }
                        }
                        else
                        {
                            _wireSourceStructure = null;
                        }
                    }
                }
            }
            else
            {
                _hoveredWireStructure = null;
            }

            // --- EDIT MODE INTERACTION ---
            if (_buildModeState == BuildModeState.Editing)
            {
                Vector2 mouseWorldPos = _camera.ScreenToWorld(new Vector2(currentMouseState.X, currentMouseState.Y));

                _hoveredEditStructure = null;
                if (!_showEditContextMenu && !mouseOverPanel)
                {
                    foreach (var entity in _entityManager.GetEntities())
                    {
                        if (entity is Structure s && s.Type != "Rock" && s.Type != "Crystal" && s.Type != "Metal" &&
                            s.Type != "Spaceship" && s.Type != "Colony Depot")
                        {
                            if (s.GetBounds().Contains(mouseWorldPos))
                            {
                                _hoveredEditStructure = s;
                                break;
                            }
                        }
                    }
                }

                if (_showEditContextMenu)
                {
                    if (leftClicked)
                    {
                        Rectangle moveRect = new Rectangle((int)_editContextMenuPos.X, (int)_editContextMenuPos.Y, 90, 26);
                        Rectangle deleteRect = new Rectangle((int)_editContextMenuPos.X, (int)_editContextMenuPos.Y + 26, 90, 26);

                        if (moveRect.Contains(currentMouseState.Position))
                        {
                            _player.StartMoving(_editTargetStructure);
                            _showEditContextMenu = false;
                        }
                        else if (deleteRect.Contains(currentMouseState.Position))
                        {
                            RemoveWiresForStructure(_editTargetStructure.Id);
                            _entityManager.RemoveEntity(_editTargetStructure);
                            _showEditContextMenu = false;
                        }
                        else
                        {
                            _showEditContextMenu = false;
                        }
                    }
                }
                else
                {
                    if (leftClicked && !mouseOverPanel && !_player.JustPlacedStructure && _hoveredEditStructure != null)
                    {
                        _editTargetStructure = _hoveredEditStructure;
                        _editContextMenuPos = new Vector2(currentMouseState.X, currentMouseState.Y);
                        _showEditContextMenu = true;
                    }
                }
            }
            else
            {
                _hoveredEditStructure = null;
            }

            // Placement Completion
            if (_buildModeState == BuildModeState.Placing)
            {
                if (!_player.IsPlacing)
                {
                    _buildModeState = BuildModeState.Menu;
                }
            }
        }

        private void DrawBuildUI(GameTime gameTime)
        {
            if (_buildModeState == BuildModeState.None) return;

            // Placing banner at top-center
            if (_buildModeState == BuildModeState.Placing)
            {
                string placeBanner = $"PLACING: {_selectedBuildStructure?.ToUpper()}   |   [LEFT-CLICK] PLACE   [R] ROTATE   [RIGHT-CLICK] CANCEL";
                int bw = 640;
                Rectangle bannerRect = new Rectangle((GraphicsDevice.Viewport.Width - bw) / 2, 130, bw, 32);
                _spriteBatch.Draw(_pixelTexture, bannerRect, new Color(14, 18, 28) * 0.92f);
                DrawBorder(bannerRect, Color.Cyan, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, placeBanner, new Vector2(bannerRect.X + 16, bannerRect.Y + 9), Color.Cyan, 1.3f);
                return;
            }

            Rectangle panel = GetBuildPanelRect();
            Point mousePt = Mouse.GetState().Position;

            // Panel body
            _spriteBatch.Draw(_pixelTexture, panel, new Color(14, 17, 26) * 0.95f);
            Color topAccent = _buildModeState == BuildModeState.Wiring ? Color.Gold
                            : _buildModeState == BuildModeState.Editing ? Color.DeepSkyBlue
                            : new Color(30, 170, 240);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(panel.X, panel.Y, panel.Width, 3), topAccent);
            DrawBorder(panel, new Color(55, 65, 88), 1);

            // Header
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "BUILD CONSOLE [B]", new Vector2(panel.X + 12, panel.Y + 12), Color.White, 1.9f);
            Rectangle closeBtn = new Rectangle(panel.Right - 34, panel.Y + 10, 24, 24);
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 7, closeBtn.Y + 4), Color.White, 1.6f);

            // Mode Switcher Buttons: [BUILD] [WIRE] [EDIT]
            int modeY = panel.Y + 42;
            int modeBtnW = (panel.Width - 32) / 3;
            Rectangle buildModeBtn = new Rectangle(panel.X + 10, modeY, modeBtnW, 30);
            Rectangle wireModeBtn  = new Rectangle(panel.X + 16 + modeBtnW, modeY, modeBtnW, 30);
            Rectangle editModeBtn  = new Rectangle(panel.X + 22 + modeBtnW * 2, modeY, modeBtnW, 30);

            void DrawModeBtn(Rectangle r, string label, bool active, Color activeCol)
            {
                _spriteBatch.Draw(_pixelTexture, r, active ? activeCol * 0.35f : new Color(26, 30, 42));
                DrawBorder(r, active ? activeCol : new Color(60, 68, 86), active ? 2 : 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, label, new Vector2(r.X + 14, r.Y + 8), active ? Color.White : Color.LightGray, 1.4f);
            }

            DrawModeBtn(buildModeBtn, "BUILD", _buildModeState == BuildModeState.Menu, Color.Cyan);
            DrawModeBtn(wireModeBtn,  "WIRE",  _buildModeState == BuildModeState.Wiring, Color.Gold);
            DrawModeBtn(editModeBtn,  "EDIT",  _buildModeState == BuildModeState.Editing, Color.DeepSkyBlue);

            if (_buildModeState == BuildModeState.Wiring)
            {
                int infoY = panel.Y + 86;
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "WIRE CONDUIT MODE", new Vector2(panel.X + 14, infoY), Color.Gold, 1.8f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "1. POWER WIRES (CYAN):", new Vector2(panel.X + 14, infoY + 32), Color.Cyan, 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Click REACTOR -> click DRILL\nto run Drill automatically.", new Vector2(panel.X + 14, infoY + 52), Color.LightGray, 1.15f);

                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "2. MATERIAL WIRES (GOLD):", new Vector2(panel.X + 14, infoY + 96), Color.Gold, 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Click DRILL -> SPACESHIP,\nHAB, GREENHOUSE,\nWORKBENCH, or BIONIC BENCH.", new Vector2(panel.X + 14, infoY + 116), Color.LightGray, 1.15f);

                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "3. OXYGEN PIPES (GREEN):", new Vector2(panel.X + 14, infoY + 178), Color.LimeGreen, 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Click GREENHOUSE -> click HAB\nto recharge O2 inside HAB!", new Vector2(panel.X + 14, infoY + 198), Color.LightGray, 1.15f);

                string status = _wireSourceStructure == null
                    ? "STEP 1: CLICK SOURCE\n(REACTOR, DRILL, GREENHOUSE)"
                    : $"SOURCE: {_wireSourceStructure.Type.ToUpper()}\nSTEP 2: CLICK TARGET\n(RIGHT-CLICK TO CANCEL)";
                Rectangle statusBox = new Rectangle(panel.X + 12, infoY + 250, panel.Width - 24, 68);
                _spriteBatch.Draw(_pixelTexture, statusBox, new Color(24, 28, 42));
                DrawBorder(statusBox, _wireSourceStructure == null ? Color.Cyan : Color.Gold, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, status, new Vector2(statusBox.X + 10, statusBox.Y + 10), Color.White, 1.25f);

                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"ACTIVE WIRES: {_wires.Count}", new Vector2(panel.X + 14, infoY + 332), Color.Cyan, 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "TIP: Re-wiring an existing pair\ndisconnects that wire.", new Vector2(panel.X + 14, infoY + 358), Color.Gray, 1.1f);
            }
            else if (_buildModeState == BuildModeState.Editing)
            {
                int infoY = panel.Y + 86;
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "EDIT STRUCTURES MODE", new Vector2(panel.X + 14, infoY), Color.DeepSkyBlue, 1.7f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Click any placed building to\nMOVE or DELETE it.\n\nPress [R] while moving to\nrotate fences or buildings.\n\nDeleting a building also\nremoves its attached wires.", new Vector2(panel.X + 14, infoY + 34), Color.LightGray, 1.2f);
            }
            else
            {
                // Category Filter Tabs
                string[] cats = { "ALL", "CORE", "AUTOMATION", "COLONY" };
                string[] catLabels = { "ALL", "CORE", "AUTO", "COLONY" };
                int catY = panel.Y + 80;
                int catW = (panel.Width - 26) / 4;
                for (int c = 0; c < cats.Length; c++)
                {
                    Rectangle catRect = new Rectangle(panel.X + 10 + c * (catW + 2), catY, catW, 24);
                    bool active = _buildCategoryFilter == cats[c];
                    _spriteBatch.Draw(_pixelTexture, catRect, active ? new Color(30, 85, 130) : new Color(22, 26, 36));
                    DrawBorder(catRect, active ? Color.Cyan : new Color(48, 55, 72), 1);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, catLabels[c], new Vector2(catRect.X + 8, catRect.Y + 6), active ? Color.White : Color.Gray, 1.15f);
                }

                // Building Cards
                var list = GetFilteredBuildRecipes();
                int listStartY = panel.Y + 112;
                int cardH = 52;
                int cardGap = 5;

                for (int i = 0; i < list.Count; i++)
                {
                    int cy = listStartY + i * (cardH + cardGap);
                    if (cy + cardH > panel.Bottom - 44) break;

                    var recipe = list[i];
                    Rectangle cardRect = new Rectangle(panel.X + 10, cy, panel.Width - 20, cardH);
                    bool locked = !IsBuildingUnlocked(recipe.Name);
                    bool canAfford = !locked && BuildCatalog.CanAfford(_player.Inventory, recipe.Name);
                    bool hovered = cardRect.Contains(mousePt);

                    Color cardBg = locked ? new Color(24, 20, 26)
                                 : canAfford ? (hovered ? new Color(30, 56, 78) : new Color(22, 34, 48))
                                 : new Color(22, 24, 32);
                    Color borderCol = locked ? new Color(110, 65, 45)
                                    : canAfford ? (hovered ? Color.Cyan : new Color(55, 135, 185))
                                    : new Color(50, 52, 65);

                    _spriteBatch.Draw(_pixelTexture, cardRect, cardBg);
                    DrawBorder(cardRect, borderCol, hovered && canAfford ? 2 : 1);

                    // Icon box
                    Rectangle iconRect = new Rectangle(cardRect.X + 6, cardRect.Y + 6, 40, 40);
                    _spriteBatch.Draw(_pixelTexture, iconRect, new Color(14, 16, 22));
                    if (_textures.ContainsKey(recipe.TextureKey))
                    {
                        _spriteBatch.Draw(_textures[recipe.TextureKey], iconRect, canAfford ? Color.White : Color.Gray * 0.45f);
                    }

                    // Title + Description + Cost
                    int tx = cardRect.X + 54;
                    Color titleCol = locked ? Color.Gold : (canAfford ? Color.White : Color.LightGray);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, recipe.DisplayName, new Vector2(tx, cardRect.Y + 4), titleCol, 1.35f);

                    if (locked)
                    {
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "LOCKED - TECH TREE [T]", new Vector2(tx, cardRect.Y + 21), Color.Orange, 1.0f);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, _techPoints > 0 ? "Click to spend Tech Point!" : "Level up via quests to unlock", new Vector2(tx, cardRect.Y + 36), _techPoints > 0 ? Color.LimeGreen : Color.Gray, 0.95f);
                    }
                    else
                    {
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, recipe.Description, new Vector2(tx, cardRect.Y + 20), new Color(155, 175, 195), 0.95f);
                        string costStr = BuildCatalog.FormatCostShort(recipe.Costs);
                        PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, costStr, new Vector2(tx, cardRect.Y + 35), canAfford ? Color.LimeGreen : Color.IndianRed, 1.1f);
                    }
                }
            }

            // Tech Tree Shortcut Button in Footer
            Rectangle techBtnRect = new Rectangle(panel.X + 10, panel.Bottom - 36, panel.Width - 20, 28);
            bool techHov = techBtnRect.Contains(mousePt);
            Color techBg = _techPoints > 0 ? (techHov ? new Color(90, 72, 24) : new Color(62, 50, 18)) : (techHov ? new Color(36, 46, 66) : new Color(24, 30, 44));
            _spriteBatch.Draw(_pixelTexture, techBtnRect, techBg);
            DrawBorder(techBtnRect, _techPoints > 0 ? Color.Gold : Color.Cyan, _techPoints > 0 ? 2 : 1);
            string techLabel = _techPoints > 0 ? $"TECH TREE [T]  ({_techPoints} PT READY!)" : "OPEN TECH TREE [T]";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, techLabel, new Vector2(techBtnRect.X + 26, techBtnRect.Y + 7), _techPoints > 0 ? Color.Gold : Color.Cyan, 1.25f);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  DRILL CONSOLE MENU
        // ═══════════════════════════════════════════════════════════════════════

        private void HandleDrillMenuClick(Vector2 mousePos)
        {
            if (_interactedStructure == null || _interactedStructure.Type != "Drill") return;
            var drill = _interactedStructure;

            int w = 520;
            int h = 470;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle rect = new Rectangle(x, y, w, h);

            Rectangle closeBtn = new Rectangle(rect.Right - 40, rect.Y + 10, 30, 30);
            if (closeBtn.Contains(mousePos) || !rect.Contains(mousePos))
            {
                _showDrillMenu = false;
                _interactedStructure = null;
                return;
            }

            // Add Bio-Fuel button
            Rectangle bioBtn = new Rectangle(rect.X + 24, rect.Y + 118, 225, 42);
            if (bioBtn.Contains(mousePos))
            {
                if (_player.Inventory.CountItem("Bio-Fuel") > 0)
                {
                    if (drill.AddBiofuel(Structure.BiofuelPerUnit))
                    {
                        _player.Inventory.RemoveItems("Bio-Fuel", 1);
                        ShowToast("LOADED +60S BIO-FUEL INTO DRILL!", Color.LimeGreen, 2.0f);
                    }
                    else
                    {
                        ShowToast("BIO-FUEL TANK IS FULL!", Color.Orange, 2.0f);
                    }
                }
                else
                {
                    ShowToast("CRAFT BIO-FUEL AT BIONIC TECH BENCH!", Color.Orange, 2.5f);
                }
                return;
            }

            // Connect Wire button (jumps straight into Wiring Mode from this Drill!)
            Rectangle wireBtn = new Rectangle(rect.X + 265, rect.Y + 118, 231, 42);
            if (wireBtn.Contains(mousePos))
            {
                _showDrillMenu = false;
                _buildModeState = BuildModeState.Wiring;
                _wireSourceStructure = drill;
                ShowToast("CLICK A REACTOR OR TARGET BUILDING TO WIRE!", Color.Gold, 3.0f);
                return;
            }

            // Storage Take buttons
            string[] storedKeys = { "Rock", "Crystal", "Metal", "Ice Crystal", "Volcanic Ore", "Radioactive Slag" };
            int rowIdx = 0;
            foreach (var mat in storedKeys)
            {
                int amt = drill.GetDrillStoredAmount(mat);
                if (amt <= 0) continue;

                int col = rowIdx % 2;
                int row = rowIdx / 2;
                Rectangle takeBtn = new Rectangle(rect.X + 24 + col * 242, rect.Y + 210 + row * 38, 230, 32);
                if (takeBtn.Contains(mousePos))
                {
                    int moved = 0;
                    for (int k = 0; k < amt; k++)
                    {
                        if (_player.Inventory.AddItem(mat))
                        {
                            drill.TakeFromDrillStorage(mat, 1);
                            moved++;
                        }
                        else
                        {
                            _inventoryFullTimer = 2.0f;
                            break;
                        }
                    }
                    if (moved > 0) ShowToast($"COLLECTED {moved}x {mat.ToUpper()}", Color.LimeGreen, 1.8f);
                    return;
                }
                rowIdx++;
            }

            // Collect All button
            Rectangle collectAllBtn = new Rectangle(rect.X + 24, rect.Y + 334, 225, 42);
            if (collectAllBtn.Contains(mousePos))
            {
                int totalMoved = 0;
                foreach (var mat in storedKeys)
                {
                    int amt = drill.GetDrillStoredAmount(mat);
                    for (int k = 0; k < amt; k++)
                    {
                        if (_player.Inventory.AddItem(mat))
                        {
                            drill.TakeFromDrillStorage(mat, 1);
                            totalMoved++;
                        }
                        else
                        {
                            _inventoryFullTimer = 2.0f;
                            break;
                        }
                    }
                }
                if (totalMoved > 0) ShowToast($"COLLECTED {totalMoved} ITEMS FROM DRILL!", Color.LimeGreen, 2.0f);
                return;
            }

            // Clear Wires button
            Rectangle clearWiresBtn = new Rectangle(rect.X + 265, rect.Y + 334, 231, 42);
            if (clearWiresBtn.Contains(mousePos))
            {
                int before = _wires.Count;
                RemoveWiresForStructure(drill.Id);
                if (_wires.Count < before) ShowToast("DISCONNECTED ALL DRILL WIRES", Color.Orange, 2.0f);
                return;
            }

            // Upgrade Drill button
            Rectangle upgradeBtn = new Rectangle(rect.X + 24, rect.Y + 392, 472, 54);
            if (upgradeBtn.Contains(mousePos) && drill.DrillLevel < 4)
            {
                var costs = Structure.GetDrillUpgradeCosts(drill.DrillLevel);
                if (costs != null)
                {
                    bool canAfford = true;
                    foreach (var kvp in costs)
                    {
                        int have = _player.Inventory.CountItem(kvp.Key) + drill.GetDrillStoredAmount(kvp.Key);
                        if (have < kvp.Value) { canAfford = false; break; }
                    }
                    if (canAfford)
                    {
                        foreach (var kvp in costs)
                        {
                            int need = kvp.Value;
                            int taken = drill.TakeFromDrillStorage(kvp.Key, need);
                            need -= taken;
                            if (need > 0) _player.Inventory.RemoveItems(kvp.Key, need);
                        }
                        drill.DrillLevel++;
                        ShowToast($"DRILL UPGRADED TO MK.{drill.DrillLevel}!", Color.Cyan, 3.0f);
                    }
                }
            }
        }

        private void DrawDrillMenu(GameTime gameTime)
        {
            if (!_showDrillMenu || _interactedStructure == null || _interactedStructure.Type != "Drill") return;
            var drill = _interactedStructure;

            int w = 520;
            int h = 470;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle rect = new Rectangle(x, y, w, h);

            _spriteBatch.Draw(_pixelTexture, rect, new Color(16, 20, 30) * 0.97f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, rect.Width, 3), Color.Gold);
            DrawBorder(rect, new Color(80, 140, 210), 2);

            // Header
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"AUTO DRILL  [MK.{drill.DrillLevel}]", new Vector2(rect.X + 24, rect.Y + 16), Color.White, 2.4f);
            Rectangle closeBtn = new Rectangle(rect.Right - 40, rect.Y + 10, 30, 30);
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 8, closeBtn.Y + 6), Color.White, 2);

            // Power & Speed status box
            string pwrStatus = drill.IsReactorPowered
                ? "POWER: REACTOR GRID (AUTOMATIC)"
                : (drill.BiofuelTimer > 0f ? $"POWER: BIO-FUEL ({(int)drill.BiofuelTimer}S LEFT)" : "POWER: OFFLINE (WIRE REACTOR OR ADD BIO-FUEL)");
            Color pwrColor = drill.IsReactorPowered ? Color.Cyan : (drill.BiofuelTimer > 0f ? Color.LimeGreen : Color.OrangeRed);

            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, pwrStatus, new Vector2(rect.X + 24, rect.Y + 56), pwrColor, 1.35f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"MINING RATE: 1 ORE / {drill.GetDrillInterval():0.#}S   |   STORAGE: {drill.GetDrillStoredCount()}/{drill.GetDrillCapacity()}",
                new Vector2(rect.X + 24, rect.Y + 78), Color.LightGray, 1.25f);

            // Live Mining Progress Bar
            Rectangle progBg = new Rectangle(rect.X + 24, rect.Y + 98, w - 48, 10);
            _spriteBatch.Draw(_pixelTexture, progBg, new Color(30, 35, 48));
            float prog = drill.IsDrillStorageFull ? 1f : MathHelper.Clamp(drill.DrillProgressTimer / drill.GetDrillInterval(), 0f, 1f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(progBg.X, progBg.Y, (int)(progBg.Width * prog), progBg.Height),
                drill.IsDrillStorageFull ? Color.Gold : pwrColor);

            // Bio-Fuel Button
            int bioCount = _player.Inventory.CountItem("Bio-Fuel");
            Rectangle bioBtn = new Rectangle(rect.X + 24, rect.Y + 118, 225, 42);
            _spriteBatch.Draw(_pixelTexture, bioBtn, bioCount > 0 ? new Color(30, 110, 50) : new Color(40, 44, 52));
            DrawBorder(bioBtn, bioCount > 0 ? Color.LimeGreen : Color.Gray, 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"LOAD BIO-FUEL ({bioCount})", new Vector2(bioBtn.X + 10, bioBtn.Y + 7), Color.White, 1.35f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "+60s off-grid power", new Vector2(bioBtn.X + 10, bioBtn.Y + 25), Color.LightGreen, 1.0f);

            // Connect Wire Button
            int connectedCount = _wires.FindAll(wr => wr.SourceId == drill.Id || wr.TargetId == drill.Id).Count;
            Rectangle wireBtn = new Rectangle(rect.X + 265, rect.Y + 118, 231, 42);
            _spriteBatch.Draw(_pixelTexture, wireBtn, new Color(90, 70, 20));
            DrawBorder(wireBtn, Color.Gold, 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"CONNECT WIRE ({connectedCount})", new Vector2(wireBtn.X + 12, wireBtn.Y + 7), Color.White, 1.35f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Route ore or Reactor power", new Vector2(wireBtn.X + 12, wireBtn.Y + 25), Color.Gold, 1.0f);

            // Storage Section
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "BUILT-IN STORAGE (CLICK ITEM TO COLLECT):", new Vector2(rect.X + 24, rect.Y + 178), Color.Cyan, 1.35f);
            Rectangle storageBox = new Rectangle(rect.X + 20, rect.Y + 202, w - 40, 124);
            _spriteBatch.Draw(_pixelTexture, storageBox, new Color(10, 13, 20));
            DrawBorder(storageBox, new Color(45, 55, 75), 1);

            string[] storedKeys = { "Rock", "Crystal", "Metal", "Ice Crystal", "Volcanic Ore", "Radioactive Slag" };
            int rowIdx = 0;
            foreach (var mat in storedKeys)
            {
                int amt = drill.GetDrillStoredAmount(mat);
                if (amt <= 0) continue;

                int col = rowIdx % 2;
                int row = rowIdx / 2;
                Rectangle takeBtn = new Rectangle(rect.X + 24 + col * 242, rect.Y + 210 + row * 38, 230, 32);
                _spriteBatch.Draw(_pixelTexture, takeBtn, new Color(28, 36, 52));
                DrawBorder(takeBtn, new Color(70, 100, 145), 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"{mat.ToUpper()}: x{amt}", new Vector2(takeBtn.X + 10, takeBtn.Y + 9), Color.White, 1.25f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "TAKE", new Vector2(takeBtn.Right - 46, takeBtn.Y + 9), Color.LimeGreen, 1.15f);
                rowIdx++;
            }

            if (rowIdx == 0)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Storage empty — power the Drill to begin mining.", new Vector2(storageBox.X + 22, storageBox.Y + 50), Color.Gray, 1.25f);
            }

            // Collect All + Clear Wires buttons
            Rectangle collectAllBtn = new Rectangle(rect.X + 24, rect.Y + 334, 225, 42);
            bool hasLoot = drill.GetDrillStoredCount() > 0;
            _spriteBatch.Draw(_pixelTexture, collectAllBtn, hasLoot ? new Color(25, 95, 135) : new Color(40, 44, 52));
            DrawBorder(collectAllBtn, hasLoot ? Color.Cyan : Color.Gray, 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COLLECT ALL", new Vector2(collectAllBtn.X + 52, collectAllBtn.Y + 13), Color.White, 1.5f);

            Rectangle clearWiresBtn = new Rectangle(rect.X + 265, rect.Y + 334, 231, 42);
            _spriteBatch.Draw(_pixelTexture, clearWiresBtn, connectedCount > 0 ? new Color(110, 40, 40) : new Color(40, 44, 52));
            DrawBorder(clearWiresBtn, connectedCount > 0 ? Color.IndianRed : Color.Gray, 1);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CLEAR WIRES", new Vector2(clearWiresBtn.X + 52, clearWiresBtn.Y + 13), Color.White, 1.5f);

            // Upgrade Button
            Rectangle upgradeBtn = new Rectangle(rect.X + 24, rect.Y + 392, 472, 54);
            if (drill.DrillLevel < 4)
            {
                var costs = Structure.GetDrillUpgradeCosts(drill.DrillLevel);
                bool canUpgrade = true;
                foreach (var kvp in costs)
                {
                    if (_player.Inventory.CountItem(kvp.Key) + drill.GetDrillStoredAmount(kvp.Key) < kvp.Value)
                    {
                        canUpgrade = false;
                        break;
                    }
                }
                _spriteBatch.Draw(_pixelTexture, upgradeBtn, canUpgrade ? new Color(25, 85, 155) : new Color(36, 40, 50));
                DrawBorder(upgradeBtn, canUpgrade ? Color.Cyan : Color.Gray, 2);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"UPGRADE TO MK.{drill.DrillLevel + 1} (FASTER MINING & MORE STORAGE)",
                    new Vector2(upgradeBtn.X + 14, upgradeBtn.Y + 8), Color.White, 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"COST: {BuildCatalog.FormatCostShort(costs)}",
                    new Vector2(upgradeBtn.X + 14, upgradeBtn.Y + 29), canUpgrade ? Color.LimeGreen : Color.OrangeRed, 1.25f);
            }
            else
            {
                _spriteBatch.Draw(_pixelTexture, upgradeBtn, new Color(80, 62, 18));
                DrawBorder(upgradeBtn, Color.Gold, 2);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "DRILL AT MAX LEVEL (MK.4 — 1 ORE / 2S)", new Vector2(upgradeBtn.X + 58, upgradeBtn.Y + 18), Color.Gold, 1.5f);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  BIONIC TECH BENCH MENU (CORN -> BIO-FUEL & BIO-ENHANCEMENTS)
        // ═══════════════════════════════════════════════════════════════════════

        private void HandleBionicTechMenuClick(Vector2 mousePos)
        {
            if (_interactedStructure == null || _interactedStructure.Type != "Bionic Tech") return;

            int w = 560;
            int h = 410;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle rect = new Rectangle(x, y, w, h);

            Rectangle closeBtn = new Rectangle(rect.Right - 40, rect.Y + 10, 30, 30);
            if (closeBtn.Contains(mousePos) || !rect.Contains(mousePos))
            {
                _showBionicTechMenu = false;
                _interactedStructure = null;
                return;
            }

            Rectangle bioBasicBtn   = new Rectangle(rect.X + 26, rect.Y + 90,  w - 52, 74);
            Rectangle bioRefinedBtn = new Rectangle(rect.X + 26, rect.Y + 178, w - 52, 74);
            Rectangle bioGelBtn     = new Rectangle(rect.X + 26, rect.Y + 266, w - 52, 74);

            // 1. Bio-Fuel (2 Corn -> 1 Bio-Fuel)
            if (bioBasicBtn.Contains(mousePos))
            {
                if (_player.Inventory.CountItem("Corn") >= 2)
                {
                    if (_player.Inventory.CanAddItem("Bio-Fuel"))
                    {
                        _player.Inventory.RemoveItems("Corn", 2);
                        _player.Inventory.AddItem("Bio-Fuel", 1);
                        ShowToast("CRAFTED 1x BIO-FUEL!", Color.LimeGreen, 2.0f);
                    }
                    else _inventoryFullTimer = 2.0f;
                }
            }
            // 2. Refined Bio-Fuel Batch (3 Corn + 1 Crystal -> 3 Bio-Fuel; Crystal can come from wired Drill!)
            else if (bioRefinedBtn.Contains(mousePos))
            {
                if (_player.Inventory.CountItem("Corn") >= 3 && CountAvailableMaterial(_interactedStructure, "Crystal") >= 1)
                {
                    if (_player.Inventory.CanAddItem("Bio-Fuel"))
                    {
                        _player.Inventory.RemoveItems("Corn", 3);
                        ConsumeAvailableMaterial(_interactedStructure, "Crystal", 1);
                        _player.Inventory.AddItem("Bio-Fuel", 3);
                        ShowToast("SYNTHESIZED 3x BIO-FUEL!", Color.LimeGreen, 2.0f);
                    }
                    else _inventoryFullTimer = 2.0f;
                }
            }
            // 3. Bio-Vitality Infusion (2 Corn + 1 Potato -> Full Health, Oxygen, Hunger + 120s Buff)
            else if (bioGelBtn.Contains(mousePos))
            {
                if (_player.Inventory.CountItem("Corn") >= 2 && _player.Inventory.CountItem("Potato") >= 1)
                {
                    _player.Inventory.RemoveItems("Corn", 2);
                    _player.Inventory.RemoveItems("Potato", 1);
                    _player.SleepRestore();
                    _player.AddBuff(30, 30, 120f);
                    ShowToast("BIO-INFUSION APPLIED: FULL STATS + 30% O2/HUNGER BUFF!", Color.Cyan, 3.0f);
                }
            }
        }

        private void DrawBionicTechMenu(GameTime gameTime)
        {
            if (!_showBionicTechMenu || _interactedStructure == null || _interactedStructure.Type != "Bionic Tech") return;

            int w = 560;
            int h = 410;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle rect = new Rectangle(x, y, w, h);

            _spriteBatch.Draw(_pixelTexture, rect, new Color(15, 24, 22) * 0.97f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(rect.X, rect.Y, rect.Width, 3), Color.LimeGreen);
            DrawBorder(rect, new Color(50, 195, 110), 2);

            // Title & Close
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "BIONIC TECH BENCH", new Vector2(rect.X + 24, rect.Y + 16), Color.LimeGreen, 2.4f);
            Rectangle closeBtn = new Rectangle(rect.Right - 40, rect.Y + 10, 30, 30);
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 8, closeBtn.Y + 6), Color.White, 2);

            int wiredDrills = GetConnectedDrillsForBench(_interactedStructure).Count;
            string subText = wiredDrills > 0
                ? $"BIO-SYNTHESIS LAB   |   WIRED TO {wiredDrills} DRILL(S)  |  CORN: {_player.Inventory.CountItem("Corn")}"
                : $"PROCESS LUNAR CORN INTO BIO-FUEL FOR DRILLS   |   CORN: {_player.Inventory.CountItem("Corn")}";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, subText, new Vector2(rect.X + 24, rect.Y + 54), Color.LightGreen, 1.25f);

            int cornHave = _player.Inventory.CountItem("Corn");
            int potHave  = _player.Inventory.CountItem("Potato");
            int crysHave = CountAvailableMaterial(_interactedStructure, "Crystal");

            // Recipe 1: Bio-Fuel
            Rectangle bioBasicBtn = new Rectangle(rect.X + 26, rect.Y + 90, w - 52, 74);
            bool canBasic = cornHave >= 2;
            _spriteBatch.Draw(_pixelTexture, bioBasicBtn, canBasic ? new Color(24, 72, 46) : new Color(34, 38, 42));
            DrawBorder(bioBasicBtn, canBasic ? Color.LimeGreen : Color.Gray, 1);
            if (_textures.ContainsKey("bio_fuel"))
                _spriteBatch.Draw(_textures["bio_fuel"], new Rectangle(bioBasicBtn.X + 10, bioBasicBtn.Y + 11, 52, 52), Color.White);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "SYNTHESIZE BIO-FUEL  (x1)", new Vector2(bioBasicBtn.X + 74, bioBasicBtn.Y + 10), Color.White, 1.6f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COST: 2 CORN   |   Powers any Drill for 60s without a Reactor", new Vector2(bioBasicBtn.X + 74, bioBasicBtn.Y + 34), canBasic ? Color.LightGreen : Color.IndianRed, 1.15f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"IN INVENTORY: {_player.Inventory.CountItem("Bio-Fuel")} BIO-FUEL", new Vector2(bioBasicBtn.X + 74, bioBasicBtn.Y + 52), Color.Cyan, 1.05f);

            // Recipe 2: Refined Bio-Fuel Batch
            Rectangle bioRefinedBtn = new Rectangle(rect.X + 26, rect.Y + 178, w - 52, 74);
            bool canRefined = cornHave >= 3 && crysHave >= 1;
            _spriteBatch.Draw(_pixelTexture, bioRefinedBtn, canRefined ? new Color(24, 72, 62) : new Color(34, 38, 42));
            DrawBorder(bioRefinedBtn, canRefined ? Color.Cyan : Color.Gray, 1);
            if (_textures.ContainsKey("bio_fuel"))
                _spriteBatch.Draw(_textures["bio_fuel"], new Rectangle(bioRefinedBtn.X + 10, bioRefinedBtn.Y + 11, 52, 52), Color.Gold);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "REFINED BIO-FUEL BATCH  (x3)", new Vector2(bioRefinedBtn.X + 74, bioRefinedBtn.Y + 10), Color.White, 1.6f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COST: 3 CORN, 1 CRYSTAL   |   High-yield Bio-Fuel (3x cells!)", new Vector2(bioRefinedBtn.X + 74, bioRefinedBtn.Y + 34), canRefined ? Color.LightGreen : Color.IndianRed, 1.15f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, wiredDrills > 0 ? "Can draw Crystals directly from wired Drills!" : "Tip: Wire a Drill here to supply Crystals automatically", new Vector2(bioRefinedBtn.X + 74, bioRefinedBtn.Y + 52), Color.Gold, 1.0f);

            // Recipe 3: Bio-Vitality Infusion
            Rectangle bioGelBtn = new Rectangle(rect.X + 26, rect.Y + 266, w - 52, 74);
            bool canGel = cornHave >= 2 && potHave >= 1;
            _spriteBatch.Draw(_pixelTexture, bioGelBtn, canGel ? new Color(30, 58, 92) : new Color(34, 38, 42));
            DrawBorder(bioGelBtn, canGel ? Color.CornflowerBlue : Color.Gray, 1);
            if (_textures.ContainsKey("corn"))
                _spriteBatch.Draw(_textures["corn"], new Rectangle(bioGelBtn.X + 10, bioGelBtn.Y + 11, 52, 52), Color.White);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "BIO-VITALITY INFUSION", new Vector2(bioGelBtn.X + 74, bioGelBtn.Y + 10), Color.White, 1.6f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COST: 2 CORN, 1 POTATO   |   Restores HP/O2/Hunger + 30% Buff", new Vector2(bioGelBtn.X + 74, bioGelBtn.Y + 34), canGel ? Color.LightGreen : Color.IndianRed, 1.15f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"POTATOES: {potHave}", new Vector2(bioGelBtn.X + 74, bioGelBtn.Y + 52), Color.LightGray, 1.05f);

            // Footer
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "Click a Drill to load Bio-Fuel, or wire a Reactor for permanent power.", new Vector2(rect.X + 24, rect.Bottom - 34), Color.Gray, 1.15f);
        }

        private void DrawStatusToast(GameTime gameTime)
        {
            if (_statusToastTimer <= 0f || string.IsNullOrEmpty(_statusToastText)) return;

            float alpha = Math.Min(1f, _statusToastTimer / 0.6f);
            int tw = Math.Max(360, _statusToastText.Length * 11 + 40);
            int th = 38;
            Rectangle box = new Rectangle((GraphicsDevice.Viewport.Width - tw) / 2, 168, tw, th);
            _spriteBatch.Draw(_pixelTexture, box, new Color(12, 16, 26) * (0.92f * alpha));
            DrawBorder(box, _statusToastColor * alpha, 2);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, _statusToastText, new Vector2(box.X + 18, box.Y + 11), _statusToastColor * alpha, 1.4f);
        }
    }
}
