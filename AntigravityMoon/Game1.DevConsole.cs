using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace AntigravityMoon
{
    public partial class Game1
    {
        // --- Admin / Dev Command Console ('/' key) ---
        private bool _showDevConsole = false;
        private bool _devConsoleJustOpened = false;
        private string _devConsoleInput = "";
        private readonly List<(string Text, Color Color)> _devConsoleLog = new List<(string, Color)>();
        private readonly List<string> _devCommandHistory = new List<string>();
        private int _devHistoryIndex = -1;

        // unlockAll toggle backup
        private bool _devUnlockAll = false;
        private HashSet<string> _savedUnlockedBuildingsBeforeDev = null;
        private bool _savedHasUnlockedDrillBeforeDev = false;

        private void InitDevConsole()
        {
            Window.TextInput += OnDevConsoleTextInput;
            _devConsoleLog.Add(("Admin Console ready. Type 'help' for commands.", Color.LightGray));
        }

        private void OnDevConsoleTextInput(object sender, TextInputEventArgs e)
        {
            if (!_showDevConsole) return;

            // Swallow the initial '/' character that opened the console on that same frame
            if (_devConsoleJustOpened)
            {
                _devConsoleJustOpened = false;
                if (e.Character == '/') return;
            }

            if (e.Character == '\b')
            {
                if (_devConsoleInput.Length > 0)
                    _devConsoleInput = _devConsoleInput.Substring(0, _devConsoleInput.Length - 1);
            }
            else if (e.Character == '\r' || e.Character == '\n' || e.Character == '\t' || e.Character == (char)27)
            {
                // Handled in UpdateDevConsole via keyboard state
            }
            else if (!char.IsControl(e.Character) && _devConsoleInput.Length < 64)
            {
                _devConsoleInput += e.Character;
            }
        }

        private void OpenDevConsole()
        {
            _showDevConsole = true;
            _devConsoleJustOpened = true;
            _devConsoleInput = "";
            _devHistoryIndex = -1;
        }

        private void AddDevLog(string msg, Color color)
        {
            _devConsoleLog.Add((msg, color));
            while (_devConsoleLog.Count > 8)
                _devConsoleLog.RemoveAt(0);
        }

        private void UpdateDevConsole(KeyboardState currentKeyboardState)
        {
            // Reset one-frame swallow guard if TextInput didn't fire for '/'
            _devConsoleJustOpened = false;

            if (currentKeyboardState.IsKeyDown(Keys.Escape) && !_prevKeyboardState.IsKeyDown(Keys.Escape))
            {
                _showDevConsole = false;
                return;
            }

            if (currentKeyboardState.IsKeyDown(Keys.Enter) && !_prevKeyboardState.IsKeyDown(Keys.Enter))
            {
                string cmd = _devConsoleInput.Trim();
                _devConsoleInput = "";
                _devHistoryIndex = -1;
                if (!string.IsNullOrEmpty(cmd))
                {
                    _devCommandHistory.Add(cmd);
                    AddDevLog($"> {cmd}", Color.White);
                    ExecuteDevCommand(cmd);
                }
                return;
            }

            // Up/Down command history navigation
            if (currentKeyboardState.IsKeyDown(Keys.Up) && !_prevKeyboardState.IsKeyDown(Keys.Up) && _devCommandHistory.Count > 0)
            {
                if (_devHistoryIndex < 0) _devHistoryIndex = _devCommandHistory.Count - 1;
                else if (_devHistoryIndex > 0) _devHistoryIndex--;
                _devConsoleInput = _devCommandHistory[_devHistoryIndex];
            }
            else if (currentKeyboardState.IsKeyDown(Keys.Down) && !_prevKeyboardState.IsKeyDown(Keys.Down) && _devCommandHistory.Count > 0)
            {
                if (_devHistoryIndex >= 0 && _devHistoryIndex < _devCommandHistory.Count - 1)
                {
                    _devHistoryIndex++;
                    _devConsoleInput = _devCommandHistory[_devHistoryIndex];
                }
                else
                {
                    _devHistoryIndex = -1;
                    _devConsoleInput = "";
                }
            }
        }

        private void ExecuteDevCommand(string raw)
        {
            string trimmed = raw.Trim();
            if (trimmed.StartsWith("/")) trimmed = trimmed.Substring(1).Trim();
            if (string.IsNullOrEmpty(trimmed)) return;

            string[] parts = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts[0].ToLowerInvariant();

            switch (cmd)
            {
                case "help":
                    AddDevLog("Commands: godMode | unlockAll | addRocks # | addCrystals # | addMetal #", Color.Cyan);
                    break;

                case "godmode":
                    _player.GodMode = !_player.GodMode;
                    if (_player.GodMode)
                    {
                        _player.SleepRestore();
                        AddDevLog("godMode ENABLED (Infinite HP, O2 & Hunger)", Color.LimeGreen);
                        ShowToast("GOD MODE: ON", Color.Gold, 2.5f);
                    }
                    else
                    {
                        AddDevLog("godMode DISABLED", Color.Orange);
                        ShowToast("GOD MODE: OFF", Color.Orange, 2.5f);
                    }
                    break;

                case "unlockall":
                    _devUnlockAll = !_devUnlockAll;
                    if (_devUnlockAll)
                    {
                        _savedUnlockedBuildingsBeforeDev = new HashSet<string>(_unlockedBuildings);
                        _savedHasUnlockedDrillBeforeDev = _hasUnlockedDrill;
                        foreach (var r in BuildCatalog.Recipes)
                            _unlockedBuildings.Add(r.Name);
                        _hasUnlockedDrill = true;
                        AddDevLog("unlockAll ENABLED (All Tech Tree & Build blueprints unlocked)", Color.LimeGreen);
                        ShowToast("UNLOCK ALL: ON", Color.Gold, 2.5f);
                    }
                    else
                    {
                        if (_savedUnlockedBuildingsBeforeDev != null)
                        {
                            _unlockedBuildings = new HashSet<string>(_savedUnlockedBuildingsBeforeDev);
                            _hasUnlockedDrill = _savedHasUnlockedDrillBeforeDev;
                            _savedUnlockedBuildingsBeforeDev = null;
                        }
                        AddDevLog("unlockAll DISABLED (Restored normal Tech Tree unlocks)", Color.Orange);
                        ShowToast("UNLOCK ALL: OFF", Color.Orange, 2.5f);
                    }
                    break;

                case "addrocks":
                case "addrock":
                    DevAddResource("Rock", parts);
                    break;

                case "addcrystals":
                case "addcrystal":
                    DevAddResource("Crystal", parts);
                    break;

                case "addmetal":
                case "addmetals":
                    DevAddResource("Metal", parts);
                    break;

                default:
                    AddDevLog($"Unknown command '{parts[0]}'. Type 'help' for list.", Color.OrangeRed);
                    break;
            }
        }

        private void DevAddResource(string itemName, string[] parts)
        {
            int amount = 10;
            if (parts.Length >= 2)
            {
                if (!int.TryParse(parts[1], out amount) || amount <= 0)
                {
                    AddDevLog($"Usage: add{itemName}s <positive number>", Color.OrangeRed);
                    return;
                }
                amount = Math.Min(amount, 999);
            }

            int addedInv = _player.Inventory.AddItemReturningAdded(itemName, amount);
            int remaining = amount - addedInv;
            int addedHab = 0;
            if (remaining > 0)
            {
                EnsureHabInitialized();
                addedHab = _habStorage.AddItemReturningAdded(itemName, remaining);
            }

            int totalAdded = addedInv + addedHab;
            if (totalAdded <= 0)
            {
                AddDevLog($"Inventory & HAB Locker are both full! Could not add {itemName}.", Color.OrangeRed);
            }
            else if (addedHab > 0)
            {
                AddDevLog($"Added +{addedInv} {itemName} to inventory, +{addedHab} to HAB Locker.", Color.LimeGreen);
                ShowToast($"+{totalAdded} {itemName.ToUpper()}", Color.LimeGreen, 2.0f);
            }
            else
            {
                AddDevLog($"Added +{addedInv} {itemName} to inventory.", Color.LimeGreen);
                ShowToast($"+{addedInv} {itemName.ToUpper()}", Color.LimeGreen, 2.0f);
            }
        }

        private void DrawDevConsole(GameTime gameTime)
        {
            // Subtle God Mode / UnlockAll status badges in top-center when active
            if (_player != null && (_player.GodMode || _devUnlockAll))
            {
                string tag = (_player.GodMode && _devUnlockAll) ? "[GOD MODE | UNLOCK ALL]"
                           : _player.GodMode ? "[GOD MODE]"
                           : "[UNLOCK ALL]";
                int tw = tag.Length * 7 + 16;
                Rectangle pill = new Rectangle(GraphicsDevice.Viewport.Width / 2 - tw / 2, 134, tw, 20);
                _spriteBatch.Draw(_pixelTexture, pill, new Color(40, 20, 10) * 0.85f);
                DrawBorder(pill, Color.Gold, 1);
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, tag, new Vector2(pill.X + 8, pill.Y + 4), Color.Gold, 1.1f);
            }

            if (!_showDevConsole) return;

            int w = 640;
            int logH = 162;
            int inputH = 34;
            int h = logH + inputH + 14;
            int x = 20;
            int y = GraphicsDevice.Viewport.Height - h - 20;

            Rectangle box = new Rectangle(x, y, w, h);
            _spriteBatch.Draw(_pixelTexture, box, new Color(8, 12, 18) * 0.94f);
            DrawBorder(box, Color.LimeGreen, 2);

            // Header
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, "ADMIN CONSOLE  [ENTER: RUN  |  ESC: CLOSE  |  UP/DN: HISTORY]",
                new Vector2(x + 10, y + 6), Color.LimeGreen, 1.1f);
            _spriteBatch.Draw(_pixelTexture, new Rectangle(x + 8, y + 22, w - 16, 1), new Color(40, 90, 60));

            // Recent log lines
            int lineY = y + 28;
            foreach (var entry in _devConsoleLog)
            {
                PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, entry.Text, new Vector2(x + 12, lineY), entry.Color, 1.15f);
                lineY += 17;
            }

            // Input bar
            Rectangle inputRect = new Rectangle(x + 8, y + h - inputH - 6, w - 16, inputH);
            _spriteBatch.Draw(_pixelTexture, inputRect, new Color(18, 26, 36));
            DrawBorder(inputRect, Color.Cyan, 1);

            bool blink = ((int)(gameTime.TotalGameTime.TotalSeconds * 2.5) % 2) == 0;
            string cursor = blink ? "_" : "";
            PixelTextRenderer.DrawText(_spriteBatch, _pixelTexture, $"/ {_devConsoleInput}{cursor}",
                new Vector2(inputRect.X + 10, inputRect.Y + 9), Color.White, 1.5f);
        }
    }
}
