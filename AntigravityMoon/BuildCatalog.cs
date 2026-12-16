using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace AntigravityMoon
{
    public class BuildRecipe
    {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string TextureKey { get; set; }
        public string Category { get; set; } // "CORE", "AUTOMATION", "COLONY"
        public string Description { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Dictionary<string, int> Costs { get; set; }
        public bool RequiresMaterialsUnlock { get; set; } = false;
    }

    public static class BuildCatalog
    {
        public static readonly List<BuildRecipe> Recipes = new List<BuildRecipe>
        {
            new BuildRecipe
            {
                Name = "Workbench",
                DisplayName = "WORKBENCH",
                TextureKey = "workbench",
                Category = "CORE",
                Description = "Craft gear, lasers & suits",
                Width = 40, Height = 40,
                Costs = new Dictionary<string, int> { { "Rock", 3 } }
            },
            new BuildRecipe
            {
                Name = "Greenhouse",
                DisplayName = "GREENHOUSE",
                TextureKey = "greenhouse",
                Category = "CORE",
                Description = "Grow crops & produce breathable O2",
                Width = 80, Height = 80,
                Costs = new Dictionary<string, int> { { "Rock", 2 }, { "Crystal", 1 } }
            },
            new BuildRecipe
            {
                Name = "Fence",
                DisplayName = "FENCE",
                TextureKey = "fence",
                Category = "CORE",
                Description = "Defend base (R to rotate)",
                Width = 40, Height = 40,
                Costs = new Dictionary<string, int> { { "Rock", 1 } }
            },
            new BuildRecipe
            {
                Name = "Drill",
                DisplayName = "AUTO DRILL",
                TextureKey = "drill",
                Category = "AUTOMATION",
                Description = "Mines ore; wire to buildings",
                Width = 80, Height = 80,
                Costs = new Dictionary<string, int> { { "Rock", 15 }, { "Crystal", 10 }, { "Metal", 5 } },
                RequiresMaterialsUnlock = true
            },
            new BuildRecipe
            {
                Name = "Bionic Tech",
                DisplayName = "BIONIC BENCH",
                TextureKey = "bionic_tech",
                Category = "AUTOMATION",
                Description = "Craft Bio-Fuel from Corn",
                Width = 80, Height = 80,
                Costs = new Dictionary<string, int> { { "Rock", 20 }, { "Crystal", 15 } }
            },
            new BuildRecipe
            {
                Name = "Reactor",
                DisplayName = "REACTOR",
                TextureKey = "reactor",
                Category = "AUTOMATION",
                Description = "Powers Drills automatically",
                Width = 80, Height = 80,
                Costs = new Dictionary<string, int> { { "Rock", 50 }, { "Crystal", 30 } }
            },
            new BuildRecipe
            {
                Name = "Radar",
                DisplayName = "RADAR",
                TextureKey = "radar",
                Category = "COLONY",
                Description = "Signals Earth for ship plans",
                Width = 80, Height = 80,
                Costs = new Dictionary<string, int> { { "Rock", 40 }, { "Crystal", 40 } }
            },
            new BuildRecipe
            {
                Name = "HAB",
                DisplayName = "HAB MODULE",
                TextureKey = "hab",
                Category = "COLONY",
                Description = "Enterable quarters, bed & storage",
                Width = 100, Height = 100,
                Costs = new Dictionary<string, int> { { "Rock", 60 }, { "Crystal", 20 } }
            },
            new BuildRecipe
            {
                Name = "Machinery",
                DisplayName = "MACHINERY",
                TextureKey = "machinery",
                Category = "COLONY",
                Description = "Heavy lunar rover bay",
                Width = 160, Height = 160,
                Costs = new Dictionary<string, int> { { "Rock", 80 }, { "Crystal", 40 } }
            },
            new BuildRecipe
            {
                Name = "WormHole",
                DisplayName = "WORMHOLE",
                TextureKey = "wormhole",
                Category = "COLONY",
                Description = "Warp to the Dark Side",
                Width = 80, Height = 80,
                Costs = new Dictionary<string, int> { { "Rock", 100 }, { "Crystal", 100 } }
            }
        };

        public static BuildRecipe GetRecipe(string name)
        {
            foreach (var r in Recipes)
            {
                if (r.Name == name) return r;
            }
            return null;
        }

        public static Point GetDimensions(string structureType)
        {
            if (structureType == "Spaceship") return new Point(384, 168);
            if (structureType == "Colony Depot") return new Point(160, 160);
            if (structureType == "HAB Dome") return new Point(120, 120);
            if (structureType == "Defense Node") return new Point(80, 80);

            var recipe = GetRecipe(structureType);
            if (recipe != null) return new Point(recipe.Width, recipe.Height);
            return new Point(80, 80);
        }

        public static bool CanAfford(Inventory inv, string structureType)
        {
            var recipe = GetRecipe(structureType);
            if (recipe == null || inv == null) return false;
            foreach (var kvp in recipe.Costs)
            {
                if (inv.CountItem(kvp.Key) < kvp.Value) return false;
            }
            return true;
        }

        public static bool ConsumeCosts(Inventory inv, string structureType)
        {
            if (!CanAfford(inv, structureType)) return false;
            var recipe = GetRecipe(structureType);
            foreach (var kvp in recipe.Costs)
            {
                inv.RemoveItems(kvp.Key, kvp.Value);
            }
            return true;
        }

        public static string FormatCostShort(Dictionary<string, int> costs)
        {
            if (costs == null || costs.Count == 0) return "";
            List<string> parts = new List<string>();
            foreach (var kvp in costs)
            {
                string abbrev = kvp.Key switch
                {
                    "Rock" => "R",
                    "Crystal" => "C",
                    "Metal" => "M",
                    "Bio-Fuel" => "BIO",
                    "Corn" => "CORN",
                    "Potato" => "POT",
                    "Ice Crystal" => "ICE",
                    "Volcanic Ore" => "VOLC",
                    "Radioactive Slag" => "SLAG",
                    _ => kvp.Key.ToUpper()
                };
                parts.Add($"{kvp.Value} {abbrev}");
            }
            return string.Join("  ", parts);
        }
    }
}
