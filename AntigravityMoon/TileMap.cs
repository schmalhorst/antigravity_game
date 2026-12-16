using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace AntigravityMoon
{
    public class TileMap
    {
        public const int TileSize = 64;
        public const int ChunkSize = 16; // 16x16 tiles per chunk

        // Tile types:
        // 0 = Dust/Moon ground
        // 1 = Rock
        // 2 = Crater
        // 3 = Tunnel Entrance (door to the cave)
        // 4 = Tunnel Interior (cave floor)
        // 5 = Tunnel Wall (solid cave border)
        // 6 = Cave Exit (Rope to surface)

        // Event for spawning entities when chunks are generated
        public event Action<Vector2, string> OnSpawnEntity;

        // All known tunnel entrance world positions (populated during generation)
        public List<Vector2> TunnelEntrances { get; } = new List<Vector2>();

        // The radius around an entrance considered "inside" the tunnel
        public const float TunnelEntranceRadius = 80f;

        private class Chunk
        {
            public int[,] Tiles;
            public bool[,] Explored;

            public Chunk()
            {
                Tiles = new int[ChunkSize, ChunkSize];
                Explored = new bool[ChunkSize, ChunkSize];
            }
        }

        private Dictionary<Point, Chunk> _chunks = new Dictionary<Point, Chunk>();
        private Random _random;

        // Track the last tunnel entrance world position for spacing enforcement
        private Vector2 _lastTunnelPos = Vector2.Zero;
        private bool _firstTunnelPlaced = false;

        public TileMap()
        {
            _random = new Random();
        }

        private Point GetChunkCoord(int tileX, int tileY)
        {
            return new Point(
                tileX >= 0 ? tileX / ChunkSize : (tileX - ChunkSize + 1) / ChunkSize,
                tileY >= 0 ? tileY / ChunkSize : (tileY - ChunkSize + 1) / ChunkSize
            );
        }

        private Chunk GetOrGenerateChunk(Point chunkCoord)
        {
            if (!_chunks.ContainsKey(chunkCoord))
            {
                _chunks[chunkCoord] = GenerateChunk(chunkCoord);
            }
            return _chunks[chunkCoord];
        }

        private Chunk GenerateChunk(Point chunkCoord)
        {
            Chunk chunk = new Chunk();

            // Use chunk coordinates as seed for deterministic generation
            int seed = chunkCoord.X * 1000 + chunkCoord.Y;
            Random chunkRandom = new Random(seed);

            // Define craters list
            var craters = new (int X, int Y, int Radius)[]
            {
                (16, 16, 5),   // Starter Crater near starting spaceship/colony
                (45, 25, 6),
                (20, 65, 5),
                (70, 75, 7)
            };

            for (int x = 0; x < ChunkSize; x++)
            {
                for (int y = 0; y < ChunkSize; y++)
                {
                    int worldTileX = chunkCoord.X * ChunkSize + x;
                    int worldTileY = chunkCoord.Y * ChunkSize + y;

                    double roll = chunkRandom.NextDouble();
                    int tileVal = 0;
                    if (roll < 0.05) tileVal = 2;       // 5% Crater
                    else if (roll < 0.15) tileVal = 1;  // 10% Rock

                    // Overwrite with custom craters
                    foreach (var crater in craters)
                    {
                        float dist = (float)Math.Sqrt(Math.Pow(worldTileX - crater.X, 2) + Math.Pow(worldTileY - crater.Y, 2));
                        if (dist < crater.Radius)
                        {
                            if (dist >= crater.Radius - 1.1f)
                            {
                                tileVal = 2; // Crater rim wall (solid/black)
                            }
                            else
                            {
                                tileVal = 0; // Flat dust floor inside crater (walkable)
                            }
                        }
                    }

                    chunk.Tiles[x, y] = tileVal;
                }
            }

            // --- UNDERGROUND BIOME ---
            if (chunkCoord.Y < -500)
            {
                // Determine cave biome and resource type based on Y chunk coordinate
                string resourceType = "Metal";
                bool isVolcanic = false;
                if (chunkCoord.Y <= -3500)
                {
                    resourceType = "Radioactive Slag";
                }
                else if (chunkCoord.Y <= -2500)
                {
                    resourceType = "Volcanic Ore";
                    isVolcanic = true;
                }
                else if (chunkCoord.Y <= -1500)
                {
                    resourceType = "Ice Crystal";
                }
                else
                {
                    resourceType = "Metal";
                }

                // Fill entirely with floor, border with walls.
                for (int x = 0; x < ChunkSize; x++)
                {
                    for (int y = 0; y < ChunkSize; y++)
                    {
                        if (x == 0 || x == ChunkSize - 1 || y == 0 || y == ChunkSize - 1)
                        {
                            chunk.Tiles[x, y] = 5; // Wall
                        }
                        else
                        {
                            chunk.Tiles[x, y] = 4; // Floor
                            if (isVolcanic && chunkRandom.NextDouble() < 0.10)
                            {
                                chunk.Tiles[x, y] = 7; // Lava
                            }
                        }
                    }
                }
                
                // Add an exit rope in the middle
                chunk.Tiles[ChunkSize / 2, ChunkSize / 2] = 6;
                
                // Spawn resources
                int count = chunkRandom.Next(6, 12);
                for (int i = 0; i < count; i++)
                {
                    int rx = chunkRandom.Next(2, ChunkSize - 2);
                    int ry = chunkRandom.Next(2, ChunkSize - 2);
                    if ((rx != ChunkSize / 2 || ry != ChunkSize / 2) && chunk.Tiles[rx, ry] != 7) // don't spawn on rope or lava
                    {
                        Vector2 spawnPos = new Vector2((chunkCoord.X * ChunkSize + rx) * TileSize + TileSize / 2, (chunkCoord.Y * ChunkSize + ry) * TileSize + TileSize / 2);
                        OnSpawnEntity?.Invoke(spawnPos, resourceType);
                    }
                }

                // Spawn cave mobs (1 to 2 mobs per cave room on open floor)
                int mobCount = chunkRandom.Next(1, 3);
                for (int m = 0; m < mobCount; m++)
                {
                    int mx = chunkRandom.Next(2, ChunkSize - 2);
                    int my = chunkRandom.Next(2, ChunkSize - 2);
                    if ((mx != ChunkSize / 2 || my != ChunkSize / 2) && chunk.Tiles[mx, my] == 4) // only on cave floor
                    {
                        Vector2 mobPos = new Vector2((chunkCoord.X * ChunkSize + mx) * TileSize + TileSize / 2, (chunkCoord.Y * ChunkSize + my) * TileSize + TileSize / 2);
                        string mobType = chunkRandom.NextDouble() < 0.65 ? "the_destroyer" : "metro_alien";
                        OnSpawnEntity?.Invoke(mobPos, mobType);
                    }
                }
                
                return chunk;
            }

            // Clear starting area if this is the center chunk
            if (chunkCoord.X == 0 && chunkCoord.Y == 0)
            {
                for (int x = 0; x < ChunkSize; x++)
                    for (int y = 0; y < ChunkSize; y++)
                        chunk.Tiles[x, y] = 0;
            }

            // --- Fixed Cave Entrance Placement & Resource Spawning ---
            for (int x = 0; x < ChunkSize; x++)
            {
                for (int y = 0; y < ChunkSize; y++)
                {
                    int worldTileX = chunkCoord.X * ChunkSize + x;
                    int worldTileY = chunkCoord.Y * ChunkSize + y;
                    Vector2 worldPos = new Vector2(worldTileX * TileSize + TileSize / 2, worldTileY * TileSize + TileSize / 2);

                    // Check if this tile is a fixed cave entrance
                    bool isEntrance = false;
                    if ((worldTileX == 15 && worldTileY == 45) ||
                        (worldTileX == 75 && worldTileY == 20) ||
                        (worldTileX == 20 && worldTileY == 80) ||
                        (worldTileX == 80 && worldTileY == 80))
                    {
                        chunk.Tiles[x, y] = 3; // Tunnel entrance
                        isEntrance = true;
                        
                        Vector2 entrancePos = new Vector2(worldTileX * TileSize, worldTileY * TileSize);
                        if (!TunnelEntrances.Contains(entrancePos))
                        {
                            TunnelEntrances.Add(entrancePos);
                        }
                    }

                    if (!isEntrance)
                    {
                        // Don't spawn outside surface map boundaries
                        if (worldTileX < 0 || worldTileX >= 100 || worldTileY < 0 || worldTileY >= 100)
                            continue;

                        // Don't spawn items too close to start location / spaceship hub / depot hub
                        if (Vector2.Distance(worldPos, new Vector2(560, 284)) < 350f)
                            continue;
                        if (Vector2.Distance(worldPos, new Vector2(1200, 600)) < 250f)
                            continue;

                        // Check if it's inside one of our custom craters:
                        bool insideCrater = false;
                        bool insideStarterCrater = false;
                        for (int cIdx = 0; cIdx < craters.Length; cIdx++)
                        {
                            var crater = craters[cIdx];
                            float dist = (float)Math.Sqrt(Math.Pow(worldTileX - crater.X, 2) + Math.Pow(worldTileY - crater.Y, 2));
                            if (dist < crater.Radius - 1.1f) // inside floor
                            {
                                insideCrater = true;
                                if (cIdx == 0) insideStarterCrater = true;
                                break;
                            }
                        }

                        if (insideStarterCrater)
                        {
                            // Starter crater has plenty of initial rocks & crystals to get started
                            double spawnRoll = chunkRandom.NextDouble();
                            if (spawnRoll < 0.24) OnSpawnEntity?.Invoke(worldPos, "Rock");
                            else if (spawnRoll < 0.31) OnSpawnEntity?.Invoke(worldPos, "Crystal");
                            else if (spawnRoll < 0.32) OnSpawnEntity?.Invoke(worldPos, "metro_alien");
                        }
                        else if (insideCrater)
                        {
                            // Distant craters reward exploration with denser clusters & alien guards
                            double spawnRoll = chunkRandom.NextDouble();
                            if (spawnRoll < 0.14) OnSpawnEntity?.Invoke(worldPos, "Rock");
                            else if (spawnRoll < 0.19) OnSpawnEntity?.Invoke(worldPos, "Crystal");
                            else if (spawnRoll < 0.22) OnSpawnEntity?.Invoke(worldPos, "metro_alien");
                        }
                        else
                        {
                            // Open surface becomes sparse so players explore, hunt mobs, or build Drills
                            if (chunk.Tiles[x, y] != 2)
                            {
                                double spawnRoll = chunkRandom.NextDouble();
                                if (spawnRoll < 0.0065) OnSpawnEntity?.Invoke(worldPos, "Rock");
                                else if (spawnRoll < 0.0095) OnSpawnEntity?.Invoke(worldPos, "Crystal");
                                else if (spawnRoll < 0.0135) OnSpawnEntity?.Invoke(worldPos, "metro_alien");
                            }
                        }
                    }
                }
            }

            return chunk;
        }


        public void Explore(Vector2 position, float radius)
        {
            int centerTileX = (int)Math.Floor(position.X / TileSize);
            int centerTileY = (int)Math.Floor(position.Y / TileSize);
            int radiusInTiles = (int)(radius / TileSize);

            for (int x = centerTileX - radiusInTiles; x <= centerTileX + radiusInTiles; x++)
            {
                for (int y = centerTileY - radiusInTiles; y <= centerTileY + radiusInTiles; y++)
                {
                    if (Vector2.Distance(new Vector2(x * TileSize, y * TileSize), position) <= radius)
                    {
                        // Ensure explored coordinates stay inside bounds on surface
                        if (y >= -500 * ChunkSize && (x < 0 || x >= 100 || y < 0 || y >= 100))
                            continue;

                        Point chunkCoord = GetChunkCoord(x, y);
                        Chunk chunk = GetOrGenerateChunk(chunkCoord);

                        int localX = x >= 0 ? x % ChunkSize : (ChunkSize - 1) - ((-x - 1) % ChunkSize);
                        int localY = y >= 0 ? y % ChunkSize : (ChunkSize - 1) - ((-y - 1) % ChunkSize);

                        chunk.Explored[localX, localY] = true;
                    }
                }
            }
        }

        public int GetTile(int x, int y)
        {
            Point chunkCoord = GetChunkCoord(x, y);
            
            // Underground rooms bypass 100x100 grid constraints
            if (chunkCoord.Y < -500)
            {
                Chunk chunk = GetOrGenerateChunk(chunkCoord);
                int localX = x >= 0 ? x % ChunkSize : (ChunkSize - 1) - ((-x - 1) % ChunkSize);
                int localY = y >= 0 ? y % ChunkSize : (ChunkSize - 1) - ((-y - 1) % ChunkSize);
                return chunk.Tiles[localX, localY];
            }

            // Surface boundary check
            if (x < 0 || x >= 100 || y < 0 || y >= 100)
            {
                return 2; // Crater (solid)
            }

            {
                Chunk chunk = GetOrGenerateChunk(chunkCoord);
                int localX = x >= 0 ? x % ChunkSize : (ChunkSize - 1) - ((-x - 1) % ChunkSize);
                int localY = y >= 0 ? y % ChunkSize : (ChunkSize - 1) - ((-y - 1) % ChunkSize);
                return chunk.Tiles[localX, localY];
            }
        }

        /// <summary>
        /// Returns true if player is standing on Cave Floor (Tile 4) or Tunnel Entrance (Tile 3)
        /// </summary>
        public bool IsInsideTunnel(Vector2 worldPos)
        {
            int tileX = (int)Math.Floor(worldPos.X / TileSize);
            int tileY = (int)Math.Floor(worldPos.Y / TileSize);
            
            int tile = GetTile(tileX, tileY);
            return tile == 4 || tile == 3;
        }

        public bool IsExplored(int x, int y)
        {
            Point chunkCoord = GetChunkCoord(x, y);
            if (chunkCoord.Y >= -500 && (x < 0 || x >= 100 || y < 0 || y >= 100))
            {
                return false;
            }

            if (!_chunks.ContainsKey(chunkCoord)) return false;

            Chunk chunk = _chunks[chunkCoord];
            int localX = x >= 0 ? x % ChunkSize : (ChunkSize - 1) - ((-x - 1) % ChunkSize);
            int localY = y >= 0 ? y % ChunkSize : (ChunkSize - 1) - ((-y - 1) % ChunkSize);

            return chunk.Explored[localX, localY];
        }

        public void Draw(SpriteBatch spriteBatch, Dictionary<string, Texture2D> textures, Texture2D pixelTexture, Rectangle cameraViewRect, double totalSeconds = 0)
        {
            int startTileX = (int)Math.Floor((float)cameraViewRect.Left / TileSize) - 1;
            int endTileX   = (int)Math.Floor((float)cameraViewRect.Right / TileSize) + 1;
            int startTileY = (int)Math.Floor((float)cameraViewRect.Top / TileSize) - 1;
            int endTileY   = (int)Math.Floor((float)cameraViewRect.Bottom / TileSize) + 1;

            for (int x = startTileX; x <= endTileX; x++)
            {
                for (int y = startTileY; y <= endTileY; y++)
                {
                    int tileType = GetTile(x, y);
                    bool explored = IsExplored(x, y);

                    Color color;
                    bool isDarkSide = x > 32000;

                    Texture2D tileTex = textures.ContainsKey("moon_ground") ? textures["moon_ground"] : pixelTexture;

                    if (tileType == 3) // Tunnel Entrance
                    {
                        color = Color.White; // Draw without tint
                        if (textures.ContainsKey("cave_entrance"))
                            tileTex = textures["cave_entrance"];
                    }
                    else if (tileType == 4) // Cave Floor
                    {
                        color = new Color(50, 40, 40); // Darker floor
                        tileTex = pixelTexture;
                    }
                    else if (tileType == 5) // Cave Wall (solid)
                    {
                        color = new Color(20, 15, 15); // Almost black walls
                        tileTex = pixelTexture;
                    }
                    else if (tileType == 6) // Cave Exit (Rope / Hole)
                    {
                        color = new Color(130, 100, 70); // Brownish rope look
                        tileTex = pixelTexture;
                    }
                    else if (isDarkSide)
                    {
                        if (tileType == 0) color = new Color(20, 0, 40);
                        else if (tileType == 1) color = new Color(60, 20, 80);
                        else color = Color.Black;
                        tileTex = pixelTexture;
                    }
                    else
                    {
                        if (tileType == 0) { color = Color.Gray; }
                        else if (tileType == 1) { color = Color.DarkGray * 0.25f; tileTex = pixelTexture; }
                        else { color = Color.Black; tileTex = pixelTexture; } // Crater
                    }

                    if (!explored)
                    {
                        color = Color.Multiply(color, 0.3f);
                    }

                    if (tileType == 3)
                    {
                        // Draw cave entrance 2x larger, centered over the tile
                        spriteBatch.Draw(tileTex, new Rectangle(x * TileSize - TileSize / 1, y * TileSize - TileSize / 1, TileSize * 1, TileSize * 1), color);
                    }
                    else
                    {
                        spriteBatch.Draw(tileTex, new Rectangle(x * TileSize, y * TileSize, TileSize, TileSize), color);
                    }
                }
            }
        }

        public List<SaveData.ExploredChunkData> GetExploredChunks()
        {
            List<SaveData.ExploredChunkData> savedChunks = new List<SaveData.ExploredChunkData>();
            foreach (var kvp in _chunks)
            {
                Chunk chunk = kvp.Value;
                bool hasExplored = false;
                List<bool> tiles = new List<bool>();

                for (int x = 0; x < ChunkSize; x++)
                {
                    for (int y = 0; y < ChunkSize; y++)
                    {
                        if (chunk.Explored[x, y]) hasExplored = true;
                        tiles.Add(chunk.Explored[x, y]);
                    }
                }

                if (hasExplored)
                {
                    savedChunks.Add(new SaveData.ExploredChunkData
                    {
                        X = kvp.Key.X,
                        Y = kvp.Key.Y,
                        Tiles = tiles
                    });
                }
            }
            return savedChunks;
        }

        public void LoadExploredChunks(List<SaveData.ExploredChunkData> savedChunks)
        {
            foreach (var data in savedChunks)
            {
                Point chunkCoord = new Point(data.X, data.Y);
                Chunk chunk = GetOrGenerateChunk(chunkCoord);

                int i = 0;
                for (int x = 0; x < ChunkSize; x++)
                {
                    for (int y = 0; y < ChunkSize; y++)
                    {
                        if (i < data.Tiles.Count)
                        {
                            chunk.Explored[x, y] = data.Tiles[i];
                            i++;
                        }
                    }
                }
            }
        }
    }
}
