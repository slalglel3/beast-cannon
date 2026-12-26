using System.Text.Json;
using System.Text.Json.Serialization;
using BeastCannon.Core.Entities.Robots;
using BeastCannon.Core.Terrain;

namespace BeastCannon.Server;

public sealed class MapWaterBodyDef
{
    public string Id { get; set; } = string.Empty;
    public float MinX { get; set; }
    public float MaxX { get; set; }
    public float SurfaceY { get; set; }
}

public sealed class MapBoulderDef
{
    public string Id { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float Radius { get; set; } = 22f;
}

public sealed class MapTreeDef
{
    public string Id { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float TrunkHeight { get; set; } = 82f;
}

public sealed class MapBushDef
{
    public string Id { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float Radius { get; set; } = 32f;
}

public sealed class MapSpawnPointDef
{
    public float X { get; set; }
    public float Y { get; set; }
    public int TeamHint { get; set; }
}

public sealed class MapDefinition
{
    public string MapId { get; set; } = "emerald_cliff";
    public string DisplayName { get; set; } = "Emerald Coastal Cliff";
    public int Width { get; set; } = 1536;
    public int Height { get; set; } = 768;
    public int Seed { get; set; } = 1001;
    public float BaseWaterLevelY { get; set; } = 590f;
    public float TideAmplitude { get; set; } = 34f;
    public float AbyssY { get; set; } = 760f;
    public List<MapWaterBodyDef> WaterBodies { get; set; } = new();
    public List<MapBoulderDef> Boulders { get; set; } = new();
    public List<MapTreeDef> Trees { get; set; } = new();
    public List<MapBushDef> Bushes { get; set; } = new();
    public List<MapSpawnPointDef> SpawnPoints { get; set; } = new();

    public TerrainMapConfig ToTerrainConfig(int seedOverride) => new()
    {
        MapId = MapId,
        DisplayName = DisplayName,
        Width = Width,
        Height = Height,
        Seed = seedOverride,
        BaseWaterLevelY = BaseWaterLevelY,
        TideAmplitude = TideAmplitude,
        AbyssY = AbyssY
    };
}

/// <summary>
/// Loads shared JSON balance definitions (robots.json and maps/*.json) from SharedData/.
/// Falls back cleanly to built-in defaults if SharedData is missing.
/// </summary>
public sealed class SharedDataCatalog
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true) }
    };

    private readonly Dictionary<string, RobotDefinition> _robots = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MapDefinition> _maps = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, RobotDefinition> Robots => _robots;
    public IReadOnlyDictionary<string, MapDefinition> Maps => _maps;
    public string DataDir { get; }

    public SharedDataCatalog(string dataDir)
    {
        DataDir = dataDir;
        LoadRobots();
        LoadMaps();
    }

    public RobotDefinition GetRobotDefinition(string? robotId)
    {
        if (!string.IsNullOrWhiteSpace(robotId) && _robots.TryGetValue(robotId.Trim(), out var def))
            return def;
        if (_robots.TryGetValue("lion", out var lion))
            return lion;
        return new RobotDefinition { Id = string.IsNullOrWhiteSpace(robotId) ? "lion" : robotId.Trim() };
    }

    public MapDefinition GetMapDefinition(string? mapId)
    {
        if (!string.IsNullOrWhiteSpace(mapId) && _maps.TryGetValue(mapId.Trim(), out var map))
            return map;
        if (_maps.TryGetValue("emerald_cliff", out var fallback))
            return fallback;
        return BuildDefaultMap();
    }

    private void LoadRobots()
    {
        string path = Path.Combine(DataDir, "robots.json");
        if (!File.Exists(path))
            return;

        try
        {
            string json = File.ReadAllText(path);
            var list = JsonSerializer.Deserialize<List<RobotDefinition>>(json, JsonOptions);
            if (list == null) return;
            foreach (var def in list)
            {
                if (!string.IsNullOrWhiteSpace(def.Id))
                    _robots[def.Id] = def;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[SharedData] Failed to parse robots.json: {ex.Message}");
        }
    }

    private void LoadMaps()
    {
        string mapsDir = Path.Combine(DataDir, "maps");
        if (!Directory.Exists(mapsDir))
        {
            var def = BuildDefaultMap();
            _maps[def.MapId] = def;
            return;
        }

        foreach (string file in Directory.EnumerateFiles(mapsDir, "*.json"))
        {
            try
            {
                string json = File.ReadAllText(file);
                var map = JsonSerializer.Deserialize<MapDefinition>(json, JsonOptions);
                if (map != null && !string.IsNullOrWhiteSpace(map.MapId))
                    _maps[map.MapId] = map;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[SharedData] Failed to parse map {Path.GetFileName(file)}: {ex.Message}");
            }
        }

        if (_maps.Count == 0)
        {
            var def = BuildDefaultMap();
            _maps[def.MapId] = def;
        }
    }

    private static MapDefinition BuildDefaultMap() => new()
    {
        MapId = "emerald_cliff",
        DisplayName = "Emerald Coastal Cliff",
        Width = 1536,
        Height = 768,
        Seed = 1001,
        BaseWaterLevelY = 590f,
        TideAmplitude = 34f,
        AbyssY = 760f,
        WaterBodies = [new MapWaterBodyDef { Id = "central_sea", MinX = 520, MaxX = 1020, SurfaceY = 590 }],
        Boulders =
        [
            new MapBoulderDef { Id = "boulder_left", X = 360, Y = 290, Radius = 24 },
            new MapBoulderDef { Id = "boulder_right", X = 1165, Y = 310, Radius = 22 }
        ],
        Trees =
        [
            new MapTreeDef { Id = "tree_1", X = 160, Y = 320, TrunkHeight = 86 },
            new MapTreeDef { Id = "tree_2", X = 1360, Y = 335, TrunkHeight = 82 }
        ],
        Bushes =
        [
            new MapBushDef { Id = "bush_1", X = 290, Y = 315, Radius = 32 },
            new MapBushDef { Id = "bush_2", X = 1245, Y = 325, Radius = 32 }
        ],
        SpawnPoints =
        [
            new MapSpawnPointDef { X = 140, Y = 280, TeamHint = 0 },
            new MapSpawnPointDef { X = 240, Y = 270, TeamHint = 0 },
            new MapSpawnPointDef { X = 385, Y = 340, TeamHint = 0 },
            new MapSpawnPointDef { X = 660, Y = 540, TeamHint = 0 },
            new MapSpawnPointDef { X = 880, Y = 540, TeamHint = 1 },
            new MapSpawnPointDef { X = 1140, Y = 350, TeamHint = 1 },
            new MapSpawnPointDef { X = 1295, Y = 280, TeamHint = 1 },
            new MapSpawnPointDef { X = 1410, Y = 295, TeamHint = 1 }
        ]
    };
}
