using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace AntigravityMoon
{
    [Serializable]
    public class SaveData
    {
        public float PlayerX { get; set; }
        public float PlayerY { get; set; }
        public float Oxygen { get; set; }
        public float Hunger { get; set; }
        public int BackpackLevel { get; set; }
        public int SuitLevel { get; set; }
        public int StoryState { get; set; }
        public int Day { get; set; } = 1;
        public string EquippedLantern { get; set; }
        public string EquippedLaser { get; set; }
        public string EquippedSuit { get; set; }
        public string EquippedAccessory { get; set; }
        public string EquippedBag { get; set; }
        public bool HasUnlockedDrill { get; set; }
        public List<InventoryItemData> Inventory { get; set; } = new List<InventoryItemData>();
        public List<StructureData> Structures { get; set; } = new List<StructureData>();
        public List<WireConnectionData> Wires { get; set; } = new List<WireConnectionData>();
        public List<ExploredChunkData> Explored { get; set; } = new List<ExploredChunkData>();

        // HAB Interior & Storage State
        public bool InHab { get; set; }
        public float HabReturnX { get; set; }
        public float HabReturnY { get; set; }
        public int HabLevel { get; set; } = 1;
        public bool HabCleaned { get; set; }
        public bool HabDebrisInitialized { get; set; }
        public bool HasSleptInHabBed { get; set; }
        public string RespawnHabId { get; set; }

        // Progression, XP, Tech Tree & Quests (L.A.I.K.A. + Houston Radar)
        public int PlayerLevel { get; set; } = 1;
        public int PlayerXp { get; set; } = 0;
        public int TechPoints { get; set; } = 0;
        public List<string> UnlockedBuildings { get; set; } = new List<string>();
        public bool HoustonContacted { get; set; }
        public int TotalAliensKilled { get; set; }
        public int TotalDestroyersKilled { get; set; }
        public List<string> CompletedLaikaQuests { get; set; } = new List<string>();
        public List<HoustonQuestSaveData> HoustonQuests { get; set; } = new List<HoustonQuestSaveData>();

        public struct HoustonQuestSaveData
        {
            public string Id { get; set; }
            public int Status { get; set; } // 0 = Available, 1 = Active, 2 = Completed/Claimed
            public int StartKills { get; set; }
            public int StartDestroyerKills { get; set; }
        }
        public List<HabDebrisData> HabDebris { get; set; } = new List<HabDebrisData>();
        public List<InventoryItemData> HabStorage { get; set; } = new List<InventoryItemData>();
        public List<HabFurnitureData> HabFurniture { get; set; } = new List<HabFurnitureData>();

        public struct HabDebrisData
        {
            public string Kind { get; set; }
            public string RewardItem { get; set; }
            public int TileX { get; set; }
            public int TileY { get; set; }
        }

        public struct HabFurnitureData
        {
            public string Type { get; set; }
            public int TileX { get; set; }
            public int TileY { get; set; }
            public int WidthTiles { get; set; }
            public int HeightTiles { get; set; }
            public bool IsSolid { get; set; }
        }

        public struct ExploredChunkData
        {
            public int X { get; set; }
            public int Y { get; set; }
            public List<bool> Tiles { get; set; }
        }

        public struct InventoryItemData
        {
            public string Name { get; set; }
            public int Count { get; set; }
            public int X { get; set; }
            public int Y { get; set; }
        }

        public struct StructureData
        {
            public string Id { get; set; }
            public string Type { get; set; }
            public float X { get; set; }
            public float Y { get; set; }
            public int RepairStage { get; set; }
            public Dictionary<string, int> ContributedMaterials { get; set; }
            public float Rotation { get; set; }
            public int DrillLevel { get; set; }
            public float BiofuelTimer { get; set; }
            public Dictionary<string, int> DrillStorage { get; set; }
        }

        public struct WireConnectionData
        {
            public string SourceId { get; set; }
            public string TargetId { get; set; }
            public string WireType { get; set; }
        }
    }
}
