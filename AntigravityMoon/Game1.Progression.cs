using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AntigravityMoon
{
    public partial class Game1
    {
        // --- Astronaut Leveling, XP & Tech Tree State ---
        private int _playerLevel = 1;
        private int _playerXp = 0;
        private int _techPoints = 0;
        private HashSet<string> _unlockedBuildings = new HashSet<string> { "Workbench", "Greenhouse", "Fence" };

        private bool _showTechTreeMenu = false;
        private bool _showRadarMenu = false;
        private bool _houstonContacted = false;

        private int _totalAliensKilled = 0;
        private int _totalDestroyersKilled = 0;

        private string _levelUpBannerText = "";
        private float _levelUpBannerTimer = 0f;

        // --- L.A.I.K.A. Suit Quests (Onboard AI) ---
        private HashSet<string> _completedLaikaQuests = new HashSet<string>();

        private class LaikaQuestDef
        {
            public string Id;
            public string Title;
            public string Description;
            public int XpReward;
        }

        private static readonly List<LaikaQuestDef> LaikaQuests = new List<LaikaQuestDef>
        {
            new LaikaQuestDef { Id = "laika_hab",        Title = "RESTORE THE HAB",       Description = "Clean debris & repair HAB hull",            XpReward = 80  },
            new LaikaQuestDef { Id = "laika_workbench",  Title = "CRAFTING STATION",      Description = "Build a Workbench (Press B)",               XpReward = 60  },
            new LaikaQuestDef { Id = "laika_greenhouse", Title = "BREATHABLE AIR",        Description = "Build a Greenhouse for crops & O2",         XpReward = 80  },
            new LaikaQuestDef { Id = "laika_o2pipe",     Title = "HAB O2 PIPELINE",       Description = "Wire Greenhouse -> HAB (B -> WIRE)",        XpReward = 90  },
            new LaikaQuestDef { Id = "laika_cave",       Title = "INTO THE LAVA TUBES",   Description = "Enter a lunar cave (Press E at cave)",      XpReward = 90  },
            new LaikaQuestDef { Id = "laika_defend",     Title = "HOSTILE ENCOUNTER",     Description = "Defeat 3 lunar aliens",                     XpReward = 100 },
            new LaikaQuestDef { Id = "laika_radar",      Title = "SIGNAL EARTH",          Description = "Unlock (T) & build a Radar Tower",          XpReward = 120 },
            new LaikaQuestDef { Id = "laika_ship",       Title = "LAUNCH READINESS",      Description = "Repair Spaceship to Stage 4/4",             XpReward = 300 }
        };

        // --- HOUSTON Colony Directives (Physical Radar Tower Comms!) ---
        private enum HoustonQuestStatus { Available = 0, Active = 1, Claimed = 2 }

        private class HoustonQuestState
        {
            public string Id;
            public string Title;
            public string Briefing;
            public string ObjectiveKind; // "KillAliens", "KillDestroyers", "BuildFences", "HabTier", "DrillAndReactor", "OutpostHabs"
            public int TargetCount;
            public int XpReward;
            public Dictionary<string, int> SupplyDrop;
            public HoustonQuestStatus Status = HoustonQuestStatus.Available;
            public int StartKills = 0;
            public int StartDestroyerKills = 0;
        }

        private List<HoustonQuestState> _houstonQuests = new List<HoustonQuestState>();
        private int _radarScrollOffset = 0;

        // --- Tech Tree Node Definitions ---
        private class TechNodeDef
        {
            public string BuildingName;
            public string DisplayName;
            public string ShortDesc;
            public int Tier; // 0 = Starter, 1..3 = Unlockable (1 Tech Point each)
            public string[] PrereqsAny; // Any one satisfied unlocks availability (empty = no prereq)
            public string[] PrereqsAll; // All must be unlocked (if set)
            public int ColIndex; // Layout column inside its tier
        }

        private static readonly List<TechNodeDef> TechTreeNodes = new List<TechNodeDef>
        {
            // Tier 0: Starter Blueprints (Free)
            new TechNodeDef { BuildingName = "Workbench",   DisplayName = "WORKBENCH",    ShortDesc = "Craft tools, suits & bags",   Tier = 0, ColIndex = 0 },
            new TechNodeDef { BuildingName = "Greenhouse",  DisplayName = "GREENHOUSE",   ShortDesc = "Grow crops & fresh O2",       Tier = 0, ColIndex = 1 },
            new TechNodeDef { BuildingName = "Fence",       DisplayName = "FENCE",        ShortDesc = "Perimeter defense walls",     Tier = 0, ColIndex = 2 },

            // Tier 1: Colony Foundations (1 Tech Point each)
            new TechNodeDef { BuildingName = "Radar",       DisplayName = "RADAR TOWER",  ShortDesc = "Contact Houston & quests!",   Tier = 1, ColIndex = 0 },
            new TechNodeDef { BuildingName = "Drill",       DisplayName = "AUTO DRILL",   ShortDesc = "Automated ore mining",        Tier = 1, ColIndex = 1 },
            new TechNodeDef { BuildingName = "Bionic Tech", DisplayName = "BIONIC BENCH", ShortDesc = "Refine Corn -> Bio-Fuel",     Tier = 1, ColIndex = 2 },

            // Tier 2: Colony Infrastructure (1 Tech Point each)
            new TechNodeDef { BuildingName = "HAB",         DisplayName = "OUTPOST HAB",  ShortDesc = "Build extra HABs anywhere",   Tier = 2, ColIndex = 0, PrereqsAll = new[] { "Radar" } },
            new TechNodeDef { BuildingName = "Reactor",     DisplayName = "REACTOR",      ShortDesc = "Infinite power for Drills",   Tier = 2, ColIndex = 1, PrereqsAny = new[] { "Drill", "Bionic Tech" } },

            // Tier 3: Advanced Lunar Tech (1 Tech Point each)
            new TechNodeDef { BuildingName = "Machinery",   DisplayName = "ROVER BAY",    ShortDesc = "Heavy lunar rover garage",    Tier = 3, ColIndex = 0, PrereqsAll = new[] { "HAB", "Reactor" } },
            new TechNodeDef { BuildingName = "WormHole",    DisplayName = "WORMHOLE",     ShortDesc = "Warp to the Dark Side",       Tier = 3, ColIndex = 1, PrereqsAll = new[] { "Radar", "Reactor" } },
        };

        private void InitDefaultHoustonQuests()
        {
            _houstonQuests = new List<HoustonQuestState>
            {
                new HoustonQuestState
                {
                    Id = "h_sweep1",
                    Title = "LANDING ZONE SWEEP",
                    Briefing = "Houston here! Telemetry shows hostile fauna near your sector. Clear 4 aliens.",
                    ObjectiveKind = "KillAliens",
                    TargetCount = 4,
                    XpReward = 130,
                    SupplyDrop = new Dictionary<string, int> { { "Metal", 5 }, { "Crystal", 5 } }
                },
                new HoustonQuestState
                {
                    Id = "h_perimeter",
                    Title = "PERIMETER SECURITY",
                    Briefing = "Mission Control protocol requires hardened camp walls. Have 6 Fences built.",
                    ObjectiveKind = "BuildFences",
                    TargetCount = 6,
                    XpReward = 120,
                    SupplyDrop = new Dictionary<string, int> { { "Rock", 12 }, { "Bio-Fuel", 2 } }
                },
                new HoustonQuestState
                {
                    Id = "h_hab2",
                    Title = "HAB EXPANSION CERT",
                    Briefing = "Upgrade your HAB quarters to Tier 2 so we can authorize deeper surface ops.",
                    ObjectiveKind = "HabTier",
                    TargetCount = 2,
                    XpReward = 170,
                    SupplyDrop = new Dictionary<string, int> { { "Metal", 8 }, { "Crystal", 8 } }
                },
                new HoustonQuestState
                {
                    Id = "h_automation",
                    Title = "AUTOMATED MINING GRID",
                    Briefing = "Construct an Auto Drill and a Reactor to kick off self-sustaining extraction.",
                    ObjectiveKind = "DrillAndReactor",
                    TargetCount = 2,
                    XpReward = 190,
                    SupplyDrop = new Dictionary<string, int> { { "Bio-Fuel", 4 }, { "Crystal", 10 } }
                },
                new HoustonQuestState
                {
                    Id = "h_destroyer",
                    Title = "APEX THREAT REMOVAL",
                    Briefing = "Deep-scan flagged heavy 'Destroyer' bio-signatures. Eliminate 4 Destroyers.",
                    ObjectiveKind = "KillDestroyers",
                    TargetCount = 4,
                    XpReward = 210,
                    SupplyDrop = new Dictionary<string, int> { { "Ice Crystal", 6 }, { "Metal", 10 } }
                },
                new HoustonQuestState
                {
                    Id = "h_outpost",
                    Title = "FORWARD OUTPOST",
                    Briefing = "Unlock Outpost HAB in your Tech Tree and build a 2nd HAB on the lunar surface.",
                    ObjectiveKind = "OutpostHabs",
                    TargetCount = 2,
                    XpReward = 200,
                    SupplyDrop = new Dictionary<string, int> { { "Rock", 15 }, { "Metal", 10 }, { "Bio-Fuel", 3 } }
                },
                new HoustonQuestState
                {
                    Id = "h_hab3",
                    Title = "LUXURY LUNAR SUITE",
                    Briefing = "Complete Tier 3 HAB certification for long-term lunar residency.",
                    ObjectiveKind = "HabTier",
                    TargetCount = 3,
                    XpReward = 250,
                    SupplyDrop = new Dictionary<string, int> { { "Volcanic Ore", 6 }, { "Ice Crystal", 6 } }
                },
                new HoustonQuestState
                {
                    Id = "h_exterminate",
                    Title = "SECTOR PACIFICATION",
                    Briefing = "Clear 10 more hostile aliens so Earth's orbital cargo drones can descend safely.",
                    ObjectiveKind = "KillAliens",
                    TargetCount = 10,
                    XpReward = 260,
                    SupplyDrop = new Dictionary<string, int> { { "Metal", 15 }, { "Bio-Fuel", 5 } }
                }
            };
        }

        private void ResetProgressionForNewGame()
        {
            _playerLevel = 1;
            _playerXp = 0;
            _techPoints = 0;
            _unlockedBuildings = new HashSet<string> { "Workbench", "Greenhouse", "Fence" };
            _showTechTreeMenu = false;
            _showRadarMenu = false;
            _houstonContacted = false;
            _totalAliensKilled = 0;
            _totalDestroyersKilled = 0;
            _completedLaikaQuests.Clear();
            _levelUpBannerText = "";
            _levelUpBannerTimer = 0f;
            _radarScrollOffset = 0;
            InitDefaultHoustonQuests();
        }

        private int GetXpForNextLevel(int level)
        {
            return 100 + (Math.Max(1, level) - 1) * 60;
        }

        private void AwardXp(int amount, string sourceLabel = null)
        {
            if (amount <= 0) return;
            _playerXp += amount;

            int levelsGained = 0;
            while (_playerXp >= GetXpForNextLevel(_playerLevel))
            {
                _playerXp -= GetXpForNextLevel(_playerLevel);
                _playerLevel++;
                _techPoints++;
                levelsGained++;
            }

            if (levelsGained > 0)
            {
                _levelUpBannerText = $"LEVEL UP!  ASTRONAUT LV.{_playerLevel}\n+{levelsGained} TECH POINT{(levelsGained > 1 ? "S" : "")}  -  PRESS [T] TO UNLOCK BUILDINGS!";
                _levelUpBannerTimer = 5.0f;
                ShowToast($"LEVEL UP! LV.{_playerLevel} (+{_techPoints} TECH PT - PRESS T)", Color.Gold, 4.5f);
            }
            else if (!string.IsNullOrEmpty(sourceLabel))
            {
                ShowToast($"+{amount} XP ({sourceLabel})", Color.Cyan, 2.8f);
            }
        }

        private bool IsBuildingUnlocked(string buildingName)
        {
            if (string.IsNullOrEmpty(buildingName)) return false;
            return _unlockedBuildings.Contains(buildingName);
        }

        private bool AreTechPrereqsMet(TechNodeDef node)
        {
            if (node.Tier == 0) return true;
            if (node.PrereqsAll != null && node.PrereqsAll.Length > 0)
            {
                foreach (var req in node.PrereqsAll)
                {
                    if (!_unlockedBuildings.Contains(req)) return false;
                }
            }
            if (node.PrereqsAny != null && node.PrereqsAny.Length > 0)
            {
                bool any = false;
                foreach (var req in node.PrereqsAny)
                {
                    if (_unlockedBuildings.Contains(req)) { any = true; break; }
                }
                if (!any) return false;
            }
            return true;
        }

        private bool TryUnlockTechNode(TechNodeDef node)
        {
            if (node == null || _unlockedBuildings.Contains(node.BuildingName)) return false;
            if (!AreTechPrereqsMet(node))
            {
                ShowToast("UNLOCK PREREQUISITE BUILDING FIRST!", Color.Orange, 2.5f);
                return false;
            }
            if (_techPoints <= 0)
            {
                ShowToast("NEED 1 TECH POINT (COMPLETE QUESTS TO LEVEL UP!)", Color.OrangeRed, 2.8f);
                return false;
            }

            _techPoints--;
            _unlockedBuildings.Add(node.BuildingName);
            if (node.BuildingName == "Drill") _hasUnlockedDrill = true;
            ShowToast($"BLUEPRINT UNLOCKED: {node.DisplayName}! (OPEN BUILD [B])", Color.LimeGreen, 3.8f);
            return true;
        }

        private void OnAlienDefeated(Alien alien)
        {
            _totalAliensKilled++;
            bool isDestroyer = alien != null && alien.Type == "the_destroyer";
            if (isDestroyer) _totalDestroyersKilled++;

            // Small combat XP reward
            AwardXp(isDestroyer ? 25 : 15, isDestroyer ? "DESTROYER" : "ALIEN");
        }

        private int CountStructuresOfType(string type)
        {
            int count = 0;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Type == type) count++;
            }
            return count;
        }

        private int CountHabStructures()
        {
            int count = 0;
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && (s.Type == "HAB" || s.Type == "HAB Dome")) count++;
            }
            return count;
        }

        private int GetSpaceshipStage()
        {
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Type == "Spaceship") return s.RepairStage;
            }
            return 1;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  L.A.I.K.A. SUIT AI QUEST PROGRESSION
        // ═══════════════════════════════════════════════════════════════════════

        private void UpdateProgression(float dt)
        {
            if (_levelUpBannerTimer > 0f)
                _levelUpBannerTimer = Math.Max(0f, _levelUpBannerTimer - dt);

            if (_houstonQuests.Count == 0) InitDefaultHoustonQuests();

            // Evaluate L.A.I.K.A. Suit Quests automatically
            CheckLaikaQuest("laika_hab",        _habCleaned && IsHabRepaired());
            CheckLaikaQuest("laika_workbench",  CountStructuresOfType("Workbench") >= 1);
            CheckLaikaQuest("laika_greenhouse", CountStructuresOfType("Greenhouse") >= 1);
            CheckLaikaQuest("laika_o2pipe",     IsHabConnectedToGreenhouse());
            CheckLaikaQuest("laika_cave",       _inTunnel);
            CheckLaikaQuest("laika_defend",     _totalAliensKilled >= 3);
            CheckLaikaQuest("laika_radar",      CountStructuresOfType("Radar") >= 1);
            CheckLaikaQuest("laika_ship",       GetSpaceshipStage() >= 4);
        }

        private void CheckLaikaQuest(string id, bool condition)
        {
            if (!condition || _completedLaikaQuests.Contains(id)) return;
            var def = LaikaQuests.Find(q => q.Id == id);
            if (def == null) return;

            _completedLaikaQuests.Add(id);
            AwardXp(def.XpReward, $"L.A.I.K.A.: {def.Title}");
        }

        private LaikaQuestDef GetCurrentLaikaQuest()
        {
            foreach (var q in LaikaQuests)
            {
                if (!_completedLaikaQuests.Contains(q.Id))
                    return q;
            }
            return null;
        }

        private string GetLaikaQuestProgressText(LaikaQuestDef q)
        {
            if (q == null) return "All L.A.I.K.A. survival protocols complete!";
            if (q.Id == "laika_hab")
            {
                if (_habDebris.Count > 0) return $"Clean HAB debris ({6 - _habDebris.Count}/6) & repair hull.";
                return "Repair HAB hull at HAB Terminal (6 R, 3 C).";
            }
            if (q.Id == "laika_defend") return $"Defeat lunar aliens ({Math.Min(_totalAliensKilled, 3)}/3).";
            if (q.Id == "laika_ship")   return $"Repair Spaceship core (Stage {GetSpaceshipStage()}/4).";
            return q.Description;
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  HOUSTON RADAR COMMS TERMINAL LOGIC
        // ═══════════════════════════════════════════════════════════════════════

        private int GetHoustonQuestProgress(HoustonQuestState q)
        {
            if (q == null) return 0;
            return q.ObjectiveKind switch
            {
                "KillAliens"      => Math.Max(0, _totalAliensKilled - q.StartKills),
                "KillDestroyers"  => Math.Max(0, _totalDestroyersKilled - q.StartDestroyerKills),
                "BuildFences"     => CountStructuresOfType("Fence"),
                "HabTier"         => _habLevel,
                "DrillAndReactor" => (CountStructuresOfType("Drill") >= 1 ? 1 : 0) + (CountStructuresOfType("Reactor") >= 1 ? 1 : 0),
                "OutpostHabs"     => CountHabStructures(),
                _                 => 0
            };
        }

        private bool IsHoustonQuestReadyToClaim(HoustonQuestState q)
        {
            return q != null && q.Status == HoustonQuestStatus.Active && GetHoustonQuestProgress(q) >= q.TargetCount;
        }

        private HoustonQuestState GetActiveHoustonQuest()
        {
            return _houstonQuests.Find(q => q.Status == HoustonQuestStatus.Active);
        }

        private bool DoesRadarHaveNotification()
        {
            if (!_houstonContacted) return true;
            foreach (var q in _houstonQuests)
            {
                if (IsHoustonQuestReadyToClaim(q)) return true;
            }
            // Also ping if Houston has available quests and none is currently active
            if (GetActiveHoustonQuest() == null && _houstonQuests.Exists(q => q.Status == HoustonQuestStatus.Available))
                return true;
            return false;
        }

        private void TriggerHoustonFirstContact()
        {
            _houstonContacted = true;
            _showRadarMenu = false;
            AwardXp(100, "CONTACTED EARTH");

            TriggerDialogue("HOUSTON (MISSION CONTROL)", new List<string>
            {
                "...kssshh... Wait - Flight, are you seeing this?! Live telemetry ping from Lunar Sector 4!",
                "Commander?! Is that REALLY you?! We lost your transponder on impact and thought we'd lost the ship!",
                "Whole floor just erupted down here - we're spinning up Colony Recovery immediately.",
                "Use this Radar Tower anytime to receive Houston Directives, earn XP for Tech Tree blueprints,\nand receive orbital Supply Drops!"
            });
        }

        private void ClaimHoustonQuest(HoustonQuestState q)
        {
            if (!IsHoustonQuestReadyToClaim(q)) return;
            q.Status = HoustonQuestStatus.Claimed;

            // Deliver orbital supply drop to inventory (overflow goes straight into HAB Storage Locker!)
            List<string> dropSummary = new List<string>();
            if (q.SupplyDrop != null)
            {
                EnsureHabInitialized();
                foreach (var kvp in q.SupplyDrop)
                {
                    int addedToInv = _player.Inventory.AddItemReturningAdded(kvp.Key, kvp.Value);
                    int rem = kvp.Value - addedToInv;
                    if (rem > 0) _habStorage.AddItemReturningAdded(kvp.Key, rem);
                    dropSummary.Add($"+{kvp.Value} {kvp.Key}");
                }
            }

            AwardXp(q.XpReward, $"HOUSTON: {q.Title}");
            string dropStr = dropSummary.Count > 0 ? $" | DROP: {string.Join(", ", dropSummary)}" : "";
            ShowToast($"HOUSTON DIRECTIVE COMPLETE! +{q.XpReward} XP{dropStr}", Color.LimeGreen, 4.5f);
        }

        private void HandleRadarMenuClick(Vector2 mousePos)
        {
            int w = 680;
            int h = 520;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle panel = new Rectangle(x, y, w, h);
            Rectangle closeBtn = new Rectangle(panel.Right - 42, panel.Y + 12, 30, 30);

            if (closeBtn.Contains(mousePos) || !panel.Contains(mousePos))
            {
                _showRadarMenu = false;
                _interactedStructure = null;
                return;
            }

            // First-contact "The Martian" screen!
            if (!_houstonContacted)
            {
                Rectangle pingBtn = new Rectangle(panel.Center.X - 180, panel.Y + 310, 360, 56);
                if (pingBtn.Contains(mousePos))
                {
                    TriggerHoustonFirstContact();
                }
                return;
            }

            // Houston Directive List (4 visible rows per page + page arrows)
            int visibleCount = 4;
            int cardStartY = panel.Y + 92;
            int cardH = 88;
            int cardGap = 8;

            // Pagination buttons
            int maxOffset = Math.Max(0, _houstonQuests.Count - visibleCount);
            Rectangle prevBtn = new Rectangle(panel.X + 24, panel.Bottom - 44, 110, 30);
            Rectangle nextBtn = new Rectangle(panel.Right - 134, panel.Bottom - 44, 110, 30);
            if (_radarScrollOffset > 0 && prevBtn.Contains(mousePos)) { _radarScrollOffset--; return; }
            if (_radarScrollOffset < maxOffset && nextBtn.Contains(mousePos)) { _radarScrollOffset++; return; }

            // Sort quests display: Ready to Claim -> Active -> Available -> Claimed
            var ordered = GetOrderedHoustonQuests();
            for (int i = 0; i < visibleCount; i++)
            {
                int idx = _radarScrollOffset + i;
                if (idx >= ordered.Count) break;

                var q = ordered[idx];
                int cy = cardStartY + i * (cardH + cardGap);
                Rectangle actionBtn = new Rectangle(panel.Right - 178, cy + 24, 146, 40);

                if (actionBtn.Contains(mousePos))
                {
                    if (q.Status == HoustonQuestStatus.Available)
                    {
                        // Allow up to 2 active Houston Directives at once
                        int activeCount = _houstonQuests.FindAll(hq => hq.Status == HoustonQuestStatus.Active).Count;
                        if (activeCount >= 2)
                        {
                            ShowToast("MAX 2 ACTIVE HOUSTON DIRECTIVES AT ONCE!", Color.Orange, 2.5f);
                            return;
                        }
                        q.Status = HoustonQuestStatus.Active;
                        q.StartKills = _totalAliensKilled;
                        q.StartDestroyerKills = _totalDestroyersKilled;
                        ShowToast($"ACCEPTED HOUSTON DIRECTIVE: {q.Title}", Color.LimeGreen, 3.0f);
                        return;
                    }
                    else if (IsHoustonQuestReadyToClaim(q))
                    {
                        ClaimHoustonQuest(q);
                        return;
                    }
                }
            }
        }

        private List<HoustonQuestState> GetOrderedHoustonQuests()
        {
            var list = new List<HoustonQuestState>(_houstonQuests);
            list.Sort((a, b) =>
            {
                int Rank(HoustonQuestState q)
                {
                    if (IsHoustonQuestReadyToClaim(q)) return 0;
                    if (q.Status == HoustonQuestStatus.Active) return 1;
                    if (q.Status == HoustonQuestStatus.Available) return 2;
                    return 3;
                }
                return Rank(a).CompareTo(Rank(b));
            });
            return list;
        }

        private void DrawRadarMenu(GameTime gameTime)
        {
            if (!_showRadarMenu) return;

            double t = gameTime.TotalGameTime.TotalSeconds;
            int w = 680;
            int h = 520;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle panel = new Rectangle(x, y, w, h);
            Point mousePt = Mouse.GetState().Position;

            _spriteBatch.Draw(_pixelTexture, GraphicsDevice.Viewport.Bounds, Color.Black * 0.55f);
            _spriteBatch.Draw(_pixelTexture, panel, new Color(10, 20, 18) * 0.97f);
            DrawBorder(panel, Color.LimeGreen, 2);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(panel.X, panel.Y, panel.Width, 4), Color.LimeGreen);

            // Header
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HOUSTON DEEP-SPACE COMMS", new Vector2(panel.X + 24, panel.Y + 16), Color.LimeGreen, 2.2f);
            string linkStr = _houstonContacted ? "SIGNAL: STRONG (EARTH UPLINK ONLINE)" : "SIGNAL: UNESTABLISHED (EARTH THINKS CREW LOST)";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, linkStr, new Vector2(panel.X + 24, panel.Y + 46), _houstonContacted ? Color.Cyan : Color.Orange, 1.25f);

            Rectangle closeBtn = new Rectangle(panel.Right - 42, panel.Y + 12, 30, 30);
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 9, closeBtn.Y + 6), Color.White, 1.8f);

            _spriteBatch.Draw(_pixelTexture, new Rectangle(panel.X + 20, panel.Y + 72, panel.Width - 40, 2), new Color(35, 95, 65));

            if (!_houstonContacted)
            {
                // Dramatic "The Martian" first-contact screen
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "RADAR ARRAY ALIGNED WITH EARTH", new Vector2(panel.X + 125, panel.Y + 115), Color.White, 1.9f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                    "Mission Control lost our ship's beacon during the crash.\nThey don't know anyone survived.\n\nSend a high-gain distress ping to let Houston know you're alive\nand unlock Colony Directives, XP rewards & Earth Supply Drops!",
                    new Vector2(panel.X + 52, panel.Y + 165), Color.LightGray, 1.35f);

                float pulse = 0.8f + 0.2f * (float)Math.Sin(t * 5.0);
                Rectangle pingBtn = new Rectangle(panel.Center.X - 180, panel.Y + 310, 360, 56);
                bool hov = pingBtn.Contains(mousePt);
                _spriteBatch.Draw(_pixelTexture, pingBtn, (hov ? Color.LimeGreen : new Color(30, 145, 85)) * pulse);
                DrawBorder(pingBtn, Color.White, 2);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "TRANSMIT SIGNAL TO EARTH",
                    new Vector2(pingBtn.X + 34, pingBtn.Y + 18), Color.Black, 1.8f);
                return;
            }

            // Directive Cards
            int visibleCount = 4;
            int cardStartY = panel.Y + 92;
            int cardH = 88;
            int cardGap = 8;
            var ordered = GetOrderedHoustonQuests();

            for (int i = 0; i < visibleCount; i++)
            {
                int idx = _radarScrollOffset + i;
                if (idx >= ordered.Count) break;

                var q = ordered[idx];
                int cy = cardStartY + i * (cardH + cardGap);
                Rectangle card = new Rectangle(panel.X + 22, cy, panel.Width - 44, cardH);

                bool ready = IsHoustonQuestReadyToClaim(q);
                bool active = q.Status == HoustonQuestStatus.Active;
                bool claimed = q.Status == HoustonQuestStatus.Claimed;

                Color cardBg = claimed ? new Color(18, 24, 24)
                             : ready ? new Color(22, 54, 38)
                             : active ? new Color(18, 34, 42)
                             : new Color(16, 26, 26);
                Color cardBorder = claimed ? new Color(45, 55, 55)
                                 : ready ? Color.LimeGreen
                                 : active ? Color.Cyan
                                 : new Color(45, 88, 70);

                _spriteBatch.Draw(_pixelTexture, card, cardBg);
                DrawBorder(card, cardBorder, ready ? 2 : 1);

                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, q.Title, new Vector2(card.X + 12, card.Y + 8), claimed ? Color.Gray : Color.White, 1.55f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, q.Briefing, new Vector2(card.X + 12, card.Y + 30), claimed ? Color.DarkGray : new Color(175, 205, 190), 1.05f);

                // Rewards line
                List<string> dropParts = new List<string>();
                if (q.SupplyDrop != null)
                {
                    foreach (var kvp in q.SupplyDrop) dropParts.Add($"{kvp.Value} {kvp.Key}");
                }
                string rewardStr = $"REWARD: +{q.XpReward} XP" + (dropParts.Count > 0 ? $"  |  DROP: {string.Join(", ", dropParts)}" : "");
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, rewardStr, new Vector2(card.X + 12, card.Y + 50), claimed ? Color.Gray : Color.Gold, 1.05f);

                // Live progress bar for active quests
                if (active)
                {
                    int prog = Math.Min(GetHoustonQuestProgress(q), q.TargetCount);
                    float pct = MathHelper.Clamp((float)prog / Math.Max(1, q.TargetCount), 0f, 1f);
                    Rectangle pBar = new Rectangle(card.X + 12, card.Y + 70, 260, 10);
                    _spriteBatch.Draw(_pixelTexture, pBar, new Color(22, 30, 36));
                    _spriteBatch.Draw(_pixelTexture, new Rectangle(pBar.X, pBar.Y, (int)(pBar.Width * pct), pBar.Height), ready ? Color.LimeGreen : Color.Cyan);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"{prog}/{q.TargetCount}", new Vector2(pBar.Right + 8, pBar.Y - 1), ready ? Color.LimeGreen : Color.White, 1.1f);
                }

                // Action Button
                Rectangle actionBtn = new Rectangle(panel.Right - 178, cy + 24, 146, 40);
                bool btnHov = actionBtn.Contains(mousePt);

                if (claimed)
                {
                    _spriteBatch.Draw(_pixelTexture, actionBtn, new Color(28, 38, 36));
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COMPLETED", new Vector2(actionBtn.X + 24, actionBtn.Y + 13), Color.Gray, 1.3f);
                }
                else if (ready)
                {
                    _spriteBatch.Draw(_pixelTexture, actionBtn, btnHov ? Color.Lime : Color.LimeGreen);
                    DrawBorder(actionBtn, Color.White, 2);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "CLAIM DROP!", new Vector2(actionBtn.X + 16, actionBtn.Y + 13), Color.Black, 1.45f);
                }
                else if (active)
                {
                    _spriteBatch.Draw(_pixelTexture, actionBtn, new Color(28, 60, 82));
                    DrawBorder(actionBtn, Color.Cyan, 1);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "IN PROGRESS", new Vector2(actionBtn.X + 14, actionBtn.Y + 13), Color.Cyan, 1.3f);
                }
                else
                {
                    _spriteBatch.Draw(_pixelTexture, actionBtn, btnHov ? new Color(46, 128, 86) : new Color(30, 92, 62));
                    DrawBorder(actionBtn, Color.LimeGreen, 1);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "ACCEPT", new Vector2(actionBtn.X + 38, actionBtn.Y + 13), Color.White, 1.5f);
                }
            }

            // Pagination footer
            int maxOffset = Math.Max(0, _houstonQuests.Count - visibleCount);
            Rectangle prevBtn = new Rectangle(panel.X + 24, panel.Bottom - 44, 110, 30);
            Rectangle nextBtn = new Rectangle(panel.Right - 134, panel.Bottom - 44, 110, 30);
            if (_radarScrollOffset > 0)
            {
                _spriteBatch.Draw(_pixelTexture, prevBtn, prevBtn.Contains(mousePt) ? new Color(45, 95, 70) : new Color(26, 56, 44));
                DrawBorder(prevBtn, Color.LimeGreen, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "< PREV", new Vector2(prevBtn.X + 24, prevBtn.Y + 8), Color.White, 1.3f);
            }
            if (_radarScrollOffset < maxOffset)
            {
                _spriteBatch.Draw(_pixelTexture, nextBtn, nextBtn.Contains(mousePt) ? new Color(45, 95, 70) : new Color(26, 56, 44));
                DrawBorder(nextBtn, Color.LimeGreen, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "NEXT >", new Vector2(nextBtn.X + 24, nextBtn.Y + 8), Color.White, 1.3f);
            }

            int activeCnt = _houstonQuests.FindAll(q => q.Status == HoustonQuestStatus.Active).Count;
            int doneCnt = _houstonQuests.FindAll(q => q.Status == HoustonQuestStatus.Claimed).Count;
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"ACTIVE: {activeCnt}/2   |   COMPLETED: {doneCnt}/{_houstonQuests.Count}",
                new Vector2(panel.Center.X - 135, panel.Bottom - 36), Color.LightGray, 1.25f);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  PROGRESSION TECH TREE UI ([T] KEY — SPEND TECH POINTS!)
        // ═══════════════════════════════════════════════════════════════════════

        private Rectangle GetTechNodeRect(TechNodeDef node, Rectangle panel)
        {
            int tierY = panel.Y + 96 + node.Tier * 108;
            int nodeW = 216;
            int nodeH = 74;
            int countInTier = node.Tier <= 1 ? 3 : 2;
            int gap = 24;
            int totalW = countInTier * nodeW + (countInTier - 1) * gap;
            int startX = panel.X + (panel.Width - totalW) / 2;
            return new Rectangle(startX + node.ColIndex * (nodeW + gap), tierY, nodeW, nodeH);
        }

        private void HandleTechTreeClick(Vector2 mousePos)
        {
            int w = 780;
            int h = 555;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle panel = new Rectangle(x, y, w, h);
            Rectangle closeBtn = new Rectangle(panel.Right - 42, panel.Y + 12, 30, 30);

            if (closeBtn.Contains(mousePos) || !panel.Contains(mousePos))
            {
                _showTechTreeMenu = false;
                return;
            }

            foreach (var node in TechTreeNodes)
            {
                Rectangle r = GetTechNodeRect(node, panel);
                if (r.Contains(mousePos))
                {
                    if (!_unlockedBuildings.Contains(node.BuildingName))
                    {
                        TryUnlockTechNode(node);
                    }
                    else
                    {
                        ShowToast($"{node.DisplayName} ALREADY UNLOCKED (PRESS B TO BUILD)", Color.Cyan, 2.2f);
                    }
                    return;
                }
            }
        }

        private void DrawTechTreeMenu(GameTime gameTime)
        {
            if (!_showTechTreeMenu) return;

            int w = 780;
            int h = 555;
            int x = (GraphicsDevice.Viewport.Width - w) / 2;
            int y = (GraphicsDevice.Viewport.Height - h) / 2;
            Rectangle panel = new Rectangle(x, y, w, h);
            Point mousePt = Mouse.GetState().Position;

            _spriteBatch.Draw(_pixelTexture, GraphicsDevice.Viewport.Bounds, Color.Black * 0.60f);
            _spriteBatch.Draw(_pixelTexture, panel, new Color(14, 18, 28) * 0.97f);
            DrawBorder(panel, Color.Gold, 2);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(panel.X, panel.Y, panel.Width, 4), Color.Gold);

            // Header
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "COLONY TECH TREE [T]", new Vector2(panel.X + 24, panel.Y + 14), Color.Gold, 2.2f);

            int nextXp = GetXpForNextLevel(_playerLevel);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                $"ASTRONAUT LV.{_playerLevel}  ({ _playerXp }/{nextXp} XP)   |   TECH POINTS AVAILABLE: {_techPoints}",
                new Vector2(panel.X + 24, panel.Y + 46), _techPoints > 0 ? Color.LimeGreen : Color.LightGray, 1.35f);

            Rectangle closeBtn = new Rectangle(panel.Right - 42, panel.Y + 12, 30, 30);
            _spriteBatch.Draw(_pixelTexture, closeBtn, Color.DarkRed);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "X", new Vector2(closeBtn.X + 9, closeBtn.Y + 6), Color.White, 1.8f);

            _spriteBatch.Draw(_pixelTexture, new Rectangle(panel.X + 20, panel.Y + 72, panel.Width - 40, 2), new Color(55, 65, 90));

            // Draw prerequisite connector lines underneath nodes
            Dictionary<string, Rectangle> nodeRects = new Dictionary<string, Rectangle>();
            foreach (var node in TechTreeNodes) nodeRects[node.BuildingName] = GetTechNodeRect(node, panel);

            foreach (var node in TechTreeNodes)
            {
                Rectangle dst = nodeRects[node.BuildingName];
                Vector2 dstTop = new Vector2(dst.Center.X, dst.Top);
                bool dstUnlocked = _unlockedBuildings.Contains(node.BuildingName);

                void DrawConn(string req)
                {
                    if (!nodeRects.TryGetValue(req, out Rectangle src)) return;
                    Vector2 srcBot = new Vector2(src.Center.X, src.Bottom);
                    bool srcUnlocked = _unlockedBuildings.Contains(req);
                    Color lineCol = (srcUnlocked && dstUnlocked) ? Color.LimeGreen : (srcUnlocked ? Color.Gold * 0.75f : new Color(60, 68, 86));
                    DrawLine(_spriteBatch, _pixelTexture, srcBot, dstTop, lineCol, 2);
                }

                if (node.PrereqsAll != null) foreach (var r in node.PrereqsAll) DrawConn(r);
                if (node.PrereqsAny != null) foreach (var r in node.PrereqsAny) DrawConn(r);
            }

            // Tier labels on the left margin
            string[] tierTags = { "T0", "T1", "T2", "T3" };
            for (int tIdx = 0; tIdx < 4; tIdx++)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, tierTags[tIdx],
                    new Vector2(panel.X + 14, panel.Y + 122 + tIdx * 108), new Color(110, 125, 155), 1.4f);
            }

            // Draw each Tech Node Card
            foreach (var node in TechTreeNodes)
            {
                Rectangle r = nodeRects[node.BuildingName];
                bool unlocked = _unlockedBuildings.Contains(node.BuildingName);
                bool prereqsMet = AreTechPrereqsMet(node);
                bool canBuy = !unlocked && prereqsMet && _techPoints > 0;
                bool hov = r.Contains(mousePt);

                Color bg = unlocked ? new Color(20, 52, 42)
                         : canBuy ? (hov ? new Color(68, 56, 22) : new Color(46, 40, 20))
                         : new Color(22, 24, 34);
                Color border = unlocked ? Color.LimeGreen
                             : canBuy ? (hov ? Color.White : Color.Gold)
                             : prereqsMet ? new Color(85, 92, 115) : new Color(48, 50, 65);

                _spriteBatch.Draw(_pixelTexture, r, bg);
                DrawBorder(r, border, (canBuy || unlocked) ? 2 : 1);

                // Building Icon
                var recipe = BuildCatalog.GetRecipe(node.BuildingName);
                Rectangle iconRect = new Rectangle(r.X + 8, r.Y + 15, 44, 44);
                _spriteBatch.Draw(_pixelTexture, iconRect, new Color(12, 16, 24));
                if (recipe != null && _textures.TryGetValue(recipe.TextureKey, out Texture2D tex))
                {
                    _spriteBatch.Draw(tex, iconRect, (unlocked || canBuy) ? Color.White : Color.Gray * 0.45f);
                }

                // Title & status
                int tx = r.X + 60;
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, node.DisplayName, new Vector2(tx, r.Y + 8), unlocked ? Color.LimeGreen : (canBuy ? Color.Gold : Color.LightGray), 1.3f);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, node.ShortDesc, new Vector2(tx, r.Y + 28), new Color(170, 185, 205), 0.95f);

                string badge = unlocked ? "UNLOCKED"
                             : canBuy ? "CLICK: UNLOCK (1 PT)"
                             : prereqsMet ? "COST: 1 TECH PT"
                             : "LOCKED (PREREQ)";
                Color badgeCol = unlocked ? Color.Cyan : (canBuy ? Color.LimeGreen : Color.OrangeRed);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, badge, new Vector2(tx, r.Y + 50), badgeCol, 1.05f);
            }

            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture,
                "Complete L.A.I.K.A. suit quests & Houston Radar directives to earn XP, level up & unlock blueprints!",
                new Vector2(panel.X + 52, panel.Bottom - 24), new Color(145, 165, 190), 1.15f);
        }

        // ═══════════════════════════════════════════════════════════════════════
        //  HUD WIDGETS: LEVEL/XP BAR, DUAL QUEST TRACKER, RADAR BEACON & LEVEL UP
        // ═══════════════════════════════════════════════════════════════════════

        private void DrawRadarWorldBeacons(GameTime gameTime)
        {
            if (!DoesRadarHaveNotification()) return;
            double t = gameTime.TotalGameTime.TotalSeconds;
            float bob = (float)Math.Sin(t * 5.0) * 4f;

            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && s.Type == "Radar")
                {
                    string tag = !_houstonContacted ? "PING EARTH!" : "HOUSTON MSG!";
                    int bw = tag.Length * 6 + 10;
                    int bx = (int)(s.Position.X + s.Width / 2f - bw / 2f);
                    int by = (int)(s.Position.Y - 24 + bob);

                    _spriteBatch.Draw(_pixelTexture, new Rectangle(bx, by, bw, 15), new Color(10, 28, 20) * 0.92f);
                    DrawBorder(new Rectangle(bx, by, bw, 15), Color.LimeGreen, 1);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, tag, new Vector2(bx + 5, by + 3), Color.LimeGreen, 1f);
                }
            }
        }

        private void DrawProgressionHud(GameTime gameTime)
        {
            double t = gameTime.TotalGameTime.TotalSeconds;

            // 1. Sleek Astronaut Level & XP Bar right above the bottom-center Quickbar (Minecraft style!)
            if (!_showInventory && _currentDialogueIndex < 0 && !_showHabStorageMenu && !_showRadarMenu && !_showTechTreeMenu)
            {
                int qTotalW = 5 * (48 + 4) + 4; // Matches DrawQuickbar width (264px)
                int xpW = qTotalW + 8;          // 272px — flush with Quickbar frame
                int xpH = 12;
                int xpX = (GraphicsDevice.Viewport.Width - xpW) / 2;
                int xpBarY = GraphicsDevice.Viewport.Height - 48 - 14 - 4 - xpH - 6; // Right above Quickbar
                int xpLabelY = xpBarY - 16;
                int nextXp = GetXpForNextLevel(_playerLevel);
                float xpPct = MathHelper.Clamp((float)_playerXp / Math.Max(1, nextXp), 0f, 1f);

                // Subtle dark backing behind label & bar so it stays crisp on any background
                _spriteBatch.Draw(_pixelTexture, new Rectangle(xpX - 2, xpLabelY - 3, xpW + 4, 34), Color.Black * 0.72f);
                DrawBorder(new Rectangle(xpX - 2, xpLabelY - 3, xpW + 4, 34), new Color(55, 62, 78), 1);

                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"LV.{_playerLevel} ({_playerXp}/{nextXp})", new Vector2(xpX + 4, xpLabelY), Color.Gold, 1.15f);
                if (_techPoints > 0)
                {
                    float pulse = 0.7f + 0.3f * (float)Math.Sin(t * 6.0);
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"[T] {_techPoints} PT!", new Vector2(xpX + xpW - 86, xpLabelY), Color.LimeGreen * pulse, 1.15f);
                }
                else
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "[T] TECH", new Vector2(xpX + xpW - 72, xpLabelY), Color.LightGray, 1.1f);
                }

                _spriteBatch.Draw(_pixelTexture, new Rectangle(xpX + 4, xpBarY, xpW - 8, xpH), new Color(32, 34, 44));
                _spriteBatch.Draw(_pixelTexture, new Rectangle(xpX + 4, xpBarY, (int)((xpW - 8) * xpPct), xpH), Color.Gold);
                DrawBorder(new Rectangle(xpX + 4, xpBarY, xpW - 8, xpH), new Color(95, 85, 40), 1);
            }

            // 2. Dual Mission Tracker HUD (top-right, below minimap if visible)
            int hudW = 430;
            int hudX = GraphicsDevice.Viewport.Width - hudW - 20;
            int hudY = 20;
            if (_showMinimap && !_inHab)
            {
                int mScale = _minimapSize == 1 ? MinimapScaleSmall : MinimapScaleLarge;
                int mMapHeight = 30 * 2 * mScale;
                hudY = 20 + mMapHeight + 16;
            }

            // Box A: L.A.I.K.A. Suit AI Quest (Cyan)
            var laikaQ = GetCurrentLaikaQuest();
            int laikaH = 66;
            _spriteBatch.Draw(_pixelTexture, new Rectangle(hudX, hudY, hudW, laikaH), Color.Black * 0.68f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(hudX, hudY, 4, laikaH), Color.Cyan);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "L.A.I.K.A. (SUIT AI)", new Vector2(hudX + 14, hudY + 8), Color.Cyan, 1.55f);
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"DAY {_day}", new Vector2(hudX + hudW - 88, hudY + 8), Color.Yellow, 1.55f);
            string laikaLine = laikaQ != null
                ? $"{GetLaikaQuestProgressText(laikaQ)} (+{laikaQ.XpReward} XP)"
                : "All survival protocols complete!";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, laikaLine, new Vector2(hudX + 14, hudY + 36), Color.White, 1.15f);

            // Box B: HOUSTON Directive (Green — appears once Radar is built!)
            bool hasRadar = CountStructuresOfType("Radar") >= 1;
            if (hasRadar || _houstonContacted)
            {
                int hY = hudY + laikaH + 8;
                int hH = 64;
                _spriteBatch.Draw(_pixelTexture, new Rectangle(hudX, hY, hudW, hH), new Color(8, 22, 16) * 0.78f);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(hudX, hY, 4, hH), Color.LimeGreen);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "HOUSTON (RADAR)", new Vector2(hudX + 14, hY + 8), Color.LimeGreen, 1.55f);

                string hLine;
                Color hLineCol = Color.White;
                if (!_houstonContacted)
                {
                    hLine = "Click your Radar Tower to signal Earth!";
                    hLineCol = Color.Yellow;
                }
                else
                {
                    var activeH = GetActiveHoustonQuest();
                    if (activeH != null)
                    {
                        int prog = Math.Min(GetHoustonQuestProgress(activeH), activeH.TargetCount);
                        bool ready = prog >= activeH.TargetCount;
                        hLine = ready
                            ? $"{activeH.Title}: READY! Claim at Radar!"
                            : $"{activeH.Title} ({prog}/{activeH.TargetCount}) +{activeH.XpReward} XP";
                        hLineCol = ready ? Color.LimeGreen : Color.White;
                    }
                    else
                    {
                        bool anyAvail = _houstonQuests.Exists(q => q.Status == HoustonQuestStatus.Available);
                        hLine = anyAvail ? "New directives waiting at your Radar Tower!" : "All Houston Directives complete!";
                        hLineCol = anyAvail ? Color.Yellow : Color.LightGray;
                    }
                }
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, hLine, new Vector2(hudX + 14, hY + 35), hLineCol, 1.15f);
            }

            // 3. Celebratory Level Up Banner (top-center)
            if (_levelUpBannerTimer > 0f && !_isSleeping && _currentDialogueIndex < 0)
            {
                int bw = 540;
                int bh = 74;
                int bx = (GraphicsDevice.Viewport.Width - bw) / 2;
                int by = 82;
                float fade = Math.Min(1f, _levelUpBannerTimer);
                _spriteBatch.Draw(_pixelTexture, new Rectangle(bx, by, bw, bh), new Color(18, 20, 32) * (0.92f * fade));
                DrawBorder(new Rectangle(bx, by, bw, bh), Color.Gold * fade, 2);
                string[] lines = _levelUpBannerText.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, lines[i],
                        new Vector2(bx + 24, by + 14 + i * 26), (i == 0 ? Color.Gold : Color.LimeGreen) * fade, i == 0 ? 1.8f : 1.3f);
                }
            }

            // 4. Modals
            DrawRadarMenu(gameTime);
            DrawTechTreeMenu(gameTime);
        }

        // Backwards-compatible migration when loading older saves without XP/TechTree data
        private void MigrateLegacyProgressionOnLoad()
        {
            if (_unlockedBuildings.Count == 0)
            {
                _unlockedBuildings.Add("Workbench");
                _unlockedBuildings.Add("Greenhouse");
                _unlockedBuildings.Add("Fence");
            }
            if (_hasUnlockedDrill) _unlockedBuildings.Add("Drill");

            // Unlock any building already placed in the save world
            foreach (var entity in _entityManager.GetEntities())
            {
                if (entity is Structure s && BuildCatalog.GetRecipe(s.Type) != null)
                {
                    _unlockedBuildings.Add(s.Type);
                }
            }

            if (_houstonQuests.Count == 0) InitDefaultHoustonQuests();
        }
    }
}
