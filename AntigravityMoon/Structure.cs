using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AntigravityMoon
{
    public class WireConnection
    {
        public string SourceId { get; set; }
        public string TargetId { get; set; }
        public string WireType { get; set; } // "Power" (Reactor -> Drill) or "Material" (Drill -> Building)

        // Runtime animation/transfer state
        public float TransferTimer { get; set; } = 0f;
        public float PacketProgress { get; set; } = -1f; // 0..1 when a material packet is traveling
        public string PacketMaterial { get; set; } = null;
    }

    public class Structure : Entity
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public int Width { get; set; }
        public int Height { get; set; }

        // Farming
        public bool IsGrowing { get; private set; }
        public float GrowthTimer { get; private set; }
        public string CropType { get; private set; }
        public bool IsReadyToHarvest => ReadyCount > 0;
        public int PlantedCount { get; private set; }
        public int ReadyCount { get; private set; }
        public int MaxPlantedCount { get; private set; }

        // Repair System
        public int RepairStage { get; set; } = 0;

        // Incremental contribution tracking for upgrades
        public Dictionary<string, int> ContributedMaterials { get; set; } = new Dictionary<string, int>();

        // Automation Drill State
        public int DrillLevel { get; set; } = 1; // 1..4
        public float DrillProgressTimer { get; set; } = 0f;
        public float BiofuelTimer { get; set; } = 0f; // Remaining biofuel seconds
        public const float MaxBiofuelTime = 300f;
        public const float BiofuelPerUnit = 60f;
        public bool IsReactorPowered { get; set; } = false;
        public bool IsDrillPowered => IsReactorPowered || BiofuelTimer > 0f;
        public Dictionary<string, int> DrillStorage { get; set; } = new Dictionary<string, int>();

        public void ContributeMaterial(string material, int amount)
        {
            if (ContributedMaterials.ContainsKey(material))
                ContributedMaterials[material] += amount;
            else
                ContributedMaterials[material] = amount;
        }

        public int GetContributed(string material)
        {
            return ContributedMaterials.ContainsKey(material) ? ContributedMaterials[material] : 0;
        }

        public void ClearContributions()
        {
            ContributedMaterials.Clear();
        }

        public Structure(Vector2 position, string type, int width, int height)
            : base(position, type, false, false, true) // Default: Solid, Not Harvestable
        {
            Width = width;
            Height = height;

            // Loot / resource drop types should be harvestable and not solid
            if (type == "Rock" || type == "Crystal" || type == "Metal" ||
                type == "Ice Crystal" || type == "Volcanic Ore" || type == "Radioactive Slag")
            {
                IsHarvestable = true;
                IsSolid = false;
            }
        }

        public Vector2 GetCenter()
        {
            int w = Width > 0 ? Width : 32;
            int h = Height > 0 ? Height : 32;
            return new Vector2(Position.X + w / 2f, Position.Y + h / 2f);
        }

        public void UpgradeRepairStage()
        {
            RepairStage++;
        }

        // --- Drill Methods ---
        public float GetDrillInterval()
        {
            return DrillLevel switch
            {
                1 => 12.0f, // Slow at first
                2 => 7.0f,
                3 => 4.0f,
                _ => 2.0f   // Mk.IV max speed
            };
        }

        public int GetDrillCapacity()
        {
            return DrillLevel switch
            {
                1 => 20,
                2 => 40,
                3 => 75,
                _ => 120
            };
        }

        public static Dictionary<string, int> GetDrillUpgradeCosts(int currentLevel)
        {
            return currentLevel switch
            {
                1 => new Dictionary<string, int> { { "Rock", 15 }, { "Crystal", 10 }, { "Metal", 10 } },
                2 => new Dictionary<string, int> { { "Rock", 25 }, { "Crystal", 20 }, { "Metal", 15 }, { "Bio-Fuel", 2 } },
                3 => new Dictionary<string, int> { { "Rock", 40 }, { "Crystal", 30 }, { "Metal", 25 }, { "Bio-Fuel", 5 } },
                _ => null
            };
        }

        public int GetDrillStoredCount()
        {
            int total = 0;
            foreach (var kvp in DrillStorage) total += kvp.Value;
            return total;
        }

        public bool IsDrillStorageFull => GetDrillStoredCount() >= GetDrillCapacity();

        public int GetDrillStoredAmount(string material)
        {
            return DrillStorage.TryGetValue(material, out int amt) ? amt : 0;
        }

        public bool AddToDrillStorage(string material, int amount = 1)
        {
            int space = GetDrillCapacity() - GetDrillStoredCount();
            if (space <= 0) return false;
            int toAdd = Math.Min(space, amount);
            if (DrillStorage.ContainsKey(material))
                DrillStorage[material] += toAdd;
            else
                DrillStorage[material] = toAdd;
            return toAdd > 0;
        }

        public int TakeFromDrillStorage(string material, int amount = 1)
        {
            if (!DrillStorage.TryGetValue(material, out int have) || have <= 0) return 0;
            int taken = Math.Min(have, amount);
            int remaining = have - taken;
            if (remaining <= 0) DrillStorage.Remove(material);
            else DrillStorage[material] = remaining;
            return taken;
        }

        public bool AddBiofuel(float seconds = BiofuelPerUnit)
        {
            if (BiofuelTimer >= MaxBiofuelTime - 0.5f) return false;
            BiofuelTimer = Math.Min(MaxBiofuelTime, BiofuelTimer + seconds);
            return true;
        }

        public void UpdateDrill(float dt, Random rng)
        {
            if (Type != "Drill") return;
            if (!IsDrillPowered || IsDrillStorageFull) return;

            // Only burn biofuel when NOT connected to a Reactor
            float activeDt = dt;
            if (!IsReactorPowered)
            {
                activeDt = Math.Min(dt, BiofuelTimer);
                BiofuelTimer = Math.Max(0f, BiofuelTimer - dt);
                if (activeDt <= 0f) return;
            }

            DrillProgressTimer += activeDt;
            float interval = GetDrillInterval();

            while (DrillProgressTimer >= interval && !IsDrillStorageFull)
            {
                DrillProgressTimer -= interval;
                string mined = RollDrillResource(rng);
                AddToDrillStorage(mined, 1);
            }

            if (IsDrillStorageFull)
            {
                DrillProgressTimer = 0f;
            }
        }

        private string RollDrillResource(Random rng)
        {
            double roll = rng.NextDouble();
            if (DrillLevel <= 1)
            {
                if (roll < 0.65) return "Rock";
                if (roll < 0.90) return "Crystal";
                return "Metal";
            }
            else if (DrillLevel == 2)
            {
                if (roll < 0.50) return "Rock";
                if (roll < 0.80) return "Crystal";
                return "Metal";
            }
            else if (DrillLevel == 3)
            {
                if (roll < 0.40) return "Rock";
                if (roll < 0.70) return "Crystal";
                if (roll < 0.95) return "Metal";
                if (roll < 0.98) return "Ice Crystal";
                return "Volcanic Ore";
            }
            else
            {
                if (roll < 0.30) return "Rock";
                if (roll < 0.60) return "Crystal";
                if (roll < 0.90) return "Metal";
                if (roll < 0.94) return "Ice Crystal";
                if (roll < 0.97) return "Volcanic Ore";
                return "Radioactive Slag";
            }
        }

        public float MaxGrowthTimer { get; private set; } // The target time for a crop to grow

        public void StartGrowing(string crop, float maxGrowthTime = 10f)
        {
            if (PlantedCount == 0 && ReadyCount == 0) // Only reset if nothing is currently in the queue or ready
            {
                MaxPlantedCount = 0;
            }

            PlantedCount++;
            MaxPlantedCount++;
            CropType = crop;
            if (!IsGrowing)
            {
                IsGrowing = true;
                GrowthTimer = 0f;
                MaxGrowthTimer = maxGrowthTime;
            }
        }

        public void Update(float dt)
        {
            if (IsGrowing)
            {
                GrowthTimer += dt;
                if (GrowthTimer >= MaxGrowthTimer) // Dynamic growth time
                {
                    PlantedCount--;
                    ReadyCount++;

                    if (PlantedCount > 0)
                    {
                        GrowthTimer -= MaxGrowthTimer;
                    }
                    else
                    {
                        IsGrowing = false;
                        GrowthTimer = 0f;
                    }
                }
            }
        }

        public string Harvest()
        {
            if (ReadyCount > 0)
            {
                ReadyCount--;
                return CropType;
            }
            return null;
        }

        public override Rectangle GetBounds()
        {
            int w = Width > 0 ? Width : 32;
            int h = Height > 0 ? Height : 32;
            return new Rectangle((int)Position.X, (int)Position.Y, w, h);
        }

        public override void Draw(SpriteBatch spriteBatch, Texture2D texture, Vector2 mouseWorldPos)
        {
            Rectangle bounds = GetBounds();
            Color color = TintColor;

            if (color == Color.White)
            {
                if (Type == "Defense Node") color = Color.Orange;
            }

            if (Rotation != 0f && Type != "Fence")
            {
                Vector2 center = new Vector2(Position.X + Width / 2f, Position.Y + Height / 2f);
                spriteBatch.Draw(
                    texture,
                    new Rectangle((int)center.X, (int)center.Y, Width, Height),
                    null,
                    color,
                    Rotation,
                    new Vector2(texture.Width / 2f, texture.Height / 2f),
                    SpriteEffects.None,
                    0f
                );
            }
            else
            {
                spriteBatch.Draw(texture, bounds, color);
            }

            // Draw Label only if hovering
            if (bounds.Contains(mouseWorldPos) && !string.IsNullOrEmpty(Type))
            {
                string label = Type == "Drill" ? $"Drill Mk.{DrillLevel}"
                             : (Type == "HAB" && RepairStage == 0) ? "HAB (NEEDS REPAIR)"
                             : Type;
                PixelTextRenderer.DrawText(spriteBatch, texture, label, new Vector2(Position.X, Position.Y - 12), Color.White, 1);
            }
        }
    }
}
