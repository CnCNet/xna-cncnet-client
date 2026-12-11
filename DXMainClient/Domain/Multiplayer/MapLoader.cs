using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

using ClientCore;
using ClientCore.Caching;
using ClientCore.Extensions;

using Microsoft.Xna.Framework.Graphics;

using Rampastring.Tools;
using Rampastring.XNAUI;

using SixLabors.ImageSharp;

namespace DTAClient.Domain.Multiplayer
{
    public enum MapChangeType
    {
        Added,
        Updated,
        Removed
    }

    public class MapLoader : IDisposable
    {
        private const string CUSTOM_MAPS_DIRECTORY = "Maps/Custom";

        private const int CurrentCustomMapCacheVersion = 7;

        private static string GetCustomMapCacheFileName(int version) => version == 1 ? "custom_map_cache" : $"custom_map_cache_v{version}";

        private static readonly string CUSTOM_MAPS_CACHE = SafePath.CombineFilePath(ProgramConstants.ClientUserFilesPath, GetCustomMapCacheFileName(CurrentCustomMapCacheVersion));
        private static readonly IReadOnlyList<string> LEGACY_CUSTOM_MAP_CACHE_FILES = Enumerable.Range(0, CurrentCustomMapCacheVersion)
            .Select(version => SafePath.CombineFilePath(ProgramConstants.ClientUserFilesPath, GetCustomMapCacheFileName(version)))
            .ToList();

        private const string MultiMapsSection = "MultiMaps";
        private const string GameModesSection = "GameModes";
        private const string GameModeAliasesSection = "GameModeAliases";
        private readonly JsonSerializerOptions jsonSerializerOptions = new JsonSerializerOptions { IncludeFields = true };
        private MapFileWatcher mapFileWatcher;
        private readonly object mapModificationLock = new object();
        private const int _mapChangeRetryCount = 3;

        private readonly Lazy<MapTileDataCache> tileDataCache = new(() => MapTileDataCache.Load(
            AutoMapOverlayDefinition.ParseSection(ClientConfiguration.Instance.GetAutoMapOverlaysSection())));

        // Mutable buffer used only during the initial map-loading pass. After
        // LoadMapsInternalAsync publishes the first snapshot, it is set to null
        // and every subsequent update goes through ReplaceGameModeSnapshot under
        // mapModificationLock.
        // TODO: Consider refactoring this MapLoader class into two classes, one for initial loading and one for runtime updates, to avoid having this mutable state that is only used during initialization.
        private List<GameMode> _initialGameModes = [];

        private sealed class Snapshot
        {
            public IReadOnlyList<GameMode> GameModes { get; }
            public IReadOnlyGameModeMapCollection GameModeMaps { get; }

            public Snapshot(IReadOnlyList<GameMode> gameModes, IReadOnlyGameModeMapCollection gameModeMaps)
            {
                GameModes = gameModes;
                GameModeMaps = gameModeMaps;
            }
        }

        private volatile Snapshot _snapshot = new Snapshot(Array.Empty<GameMode>(), new GameModeMapCollection(Array.Empty<GameMode>()));

        /// <summary>
        /// List of game modes.
        /// </summary>
        public IReadOnlyList<GameMode> GameModes => _snapshot.GameModes;

        public IReadOnlyGameModeMapCollection GameModeMaps => _snapshot.GameModeMaps;

        /// <summary>
        /// An event that is fired when the maps have been loaded.
        /// </summary>
        public event EventHandler MapLoadingComplete;

        /// <summary>
        /// Fired when a map file is added, updated, or removed.
        /// </summary>
        public event EventHandler<MapChangedEventArgs> MapChanged;

        /// <summary>
        /// A list of game mode aliases.
        /// Every game mode entry that exists in this dictionary will get
        /// replaced by the game mode entries of the value string array
        /// when map is added to game mode map lists.
        /// </summary>
        private Dictionary<string, string[]> GameModeAliases = new Dictionary<string, string[]>();

        private Dictionary<string, string> _translatedMapNames = new();

        /// <summary>
        /// A dictionary of translated map names. Used to look up the 
        /// translated name of a map without knowing the ID of the map.
        /// </summary>
        public IReadOnlyDictionary<string, string> TranslatedMapNames => _translatedMapNames;

        /// <summary>
        /// List of gamemodes allowed to be used on custom maps in order for them to display in map list.
        /// </summary>
        private string[] AllowedGameModes = ClientConfiguration.Instance.AllowedCustomGameModes.Split(',');

        public const int MapPreviewCacheCapacity = 100;

        private readonly IMapPreviewCacheManager mapPreviewCacheManager = new MapPreviewCacheManager(capacity: MapPreviewCacheCapacity);

        public MapLoader() { }

        public void Initialize()
        {
            MapLoadingComplete += (sender, args) => StartMapFileWatcher();
        }

        /// <summary>
        /// Sets up file watching for maps.
        /// </summary>
        public void StartMapFileWatcher()
        {
            if (mapFileWatcher != null)
                return;

            string customMapsPath = SafePath.CombineDirectoryPath(ProgramConstants.GamePath, CUSTOM_MAPS_DIRECTORY);

            mapFileWatcher = new MapFileWatcher(customMapsPath, ClientConfiguration.Instance.MapFileExtension);
            mapFileWatcher.MapFileChanged += OnMapFileChanged;
            mapFileWatcher.StartWatching();
        }

        /// <summary>
        /// Asynchronously loads maps based on INI info as well as those in the custom maps directory.
        /// </summary>
        public Task LoadMapsAsync() => Task.Run(LoadMapsInternalAsync);

        private async Task LoadMapsInternalAsync()
        {
            Logger.Log("MapLoader: Map loading task started.");
            var stopwatch = Stopwatch.StartNew();

            string mpMapsPath = SafePath.CombineFilePath(ProgramConstants.GamePath, ClientConfiguration.Instance.MPMapsIniPath);

            Logger.Log($"MapLoader: Loading maps from {mpMapsPath}.");

            IniFile mpMapsIni = new IniFile(mpMapsPath);

            LoadGameModes(mpMapsIni);
            LoadGameModeAliases(mpMapsIni);
            // LoadMultiMapsAsync and LoadCustomMapsAsync both modify the game mode map collection. We intend to keep the collection non-thread-safe for performance, so the two methods must not be called simultaneously.
            await LoadMultiMapsAsync(mpMapsIni);
            await LoadCustomMapsAsync();

            tileDataCache.Value.RemoveUnused();
            tileDataCache.Value.Save();

            Logger.Log("MapLoader: Post-processing game mode map collections.");
            PublishSnapshot(_initialGameModes);
            _initialGameModes = null;

            // Clean up any name-based favorite entries after migration (legacy: changed from name to sha1)
            CleanupMigratedFavorites();

            stopwatch.Stop();

            Logger.Log($"MapLoader: Map loading complete. Total time: {stopwatch.ElapsedMilliseconds} ms");
            MapLoadingComplete?.Invoke(this, EventArgs.Empty);
        }

        private async void OnMapFileChanged(object sender, MapFileEventArgs e)
        {
            switch (e.ChangeType)
            {
                case WatcherChangeTypes.Created:
                    await HandleMapFileAdded(e.FilePath);
                    break;
                case WatcherChangeTypes.Changed:
                    await HandleMapFileChanged(e.FilePath);
                    break;
                case WatcherChangeTypes.Deleted:
                    await HandleMapFileDeleted(e.FilePath);
                    break;
            }
        }

        private async Task HandleMapFileAdded(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                    return;

                string baseFilePath = GetBaseFilePathFromFullPath(filePath);
                if (string.IsNullOrEmpty(baseFilePath))
                    return;

                // If, for instance, the file was just extracted, the program that created it may still
                // have a lock on the file. Retry a couple of times.
                Map map = null;
                bool success = false;

                for (int attempt = 0; attempt < _mapChangeRetryCount; attempt++)
                {
                    try
                    {
                        map = new Map(baseFilePath, true);
                        if (map.InitializeFromCustomMap())
                        {
                            success = true;
                            break;
                        }
                    }
                    catch (IOException)
                    {
                        if (attempt < _mapChangeRetryCount - 1)
                            await Task.Delay(100);
                        else
                            throw;
                    }
                }

                if (success && map != null)
                {
                    tileDataCache.Value.Apply(map);
                    tileDataCache.Value.Save();

                    lock (mapModificationLock)
                    {
                        List<GameMode> gameModeSnapshot = CloneGameModeSnapshot();

                        if (IsMapAlreadyLoaded(map.SHA1, gameModeSnapshot))
                            return;

                        AddMapToGameModes(map, gameModeSnapshot, true);
                        ReplaceGameModeSnapshot(gameModeSnapshot);

                        Logger.Log($"MapLoader: Added new map {map.Name} from {filePath}");
                        MapChanged?.Invoke(this, new MapChangedEventArgs(map, MapChangeType.Added));
                    }
                }
                else
                {
                    Logger.Log($"MapLoader: Failed to load map info from {filePath}");
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"MapLoader: Error adding map from {filePath}: {ex.Message}");
            }
        }

        private async Task HandleMapFileChanged(string filePath)
        {
            try
            {
                string baseFilePath = GetBaseFilePathFromFullPath(filePath);
                if (string.IsNullOrEmpty(baseFilePath))
                    return;

                // If editing a map, the program that saved the new version may still
                // have a lock on the file. Retry a couple of times.
                Map newMap = null;
                bool success = false;

                for (int attempt = 0; attempt < _mapChangeRetryCount; attempt++)
                {
                    try
                    {
                        newMap = new Map(baseFilePath, true);
                        if (newMap.InitializeFromCustomMap())
                        {
                            success = true;
                            break;
                        }
                    }
                    catch (IOException)
                    {
                        if (attempt < _mapChangeRetryCount - 1)
                            await Task.Delay(100);
                        else
                            throw;
                    }
                }

                if (success && newMap != null)
                {
                    tileDataCache.Value.Apply(newMap);
                    tileDataCache.Value.Save();

                    lock (mapModificationLock)
                    {
                        List<GameMode> gameModeSnapshot = CloneGameModeSnapshot();
                        string oldSHA1 = FindMapSHA1ByFilePath(baseFilePath, gameModeSnapshot);

                        if (!string.IsNullOrEmpty(oldSHA1))
                        {
                            if (oldSHA1 != newMap.SHA1)
                            {
                                // SHA1 changed, remove old and add new
                                RemoveMapBySHA1(oldSHA1, gameModeSnapshot);
                                AddMapToGameModes(newMap, gameModeSnapshot, true);
                                ReplaceGameModeSnapshot(gameModeSnapshot);

                                Logger.Log($"MapLoader: Updated map {newMap.Name} from {filePath} (SHA1 changed: {oldSHA1} -> {newMap.SHA1})");
                                MapChanged?.Invoke(this, new MapChangedEventArgs(newMap, MapChangeType.Updated, oldSHA1));
                            }
                            else
                            {
                                Logger.Log($"MapLoader: Map file {filePath} changed but SHA1 remained the same ({newMap.SHA1})");
                            }
                        }
                        else
                        {
                            // Map not found, treat as new
                            Logger.Log($"MapLoader: Changed event for unknown map {filePath}, treating as new");
                            AddMapToGameModes(newMap, gameModeSnapshot, true);
                            ReplaceGameModeSnapshot(gameModeSnapshot);
                            MapChanged?.Invoke(this, new MapChangedEventArgs(newMap, MapChangeType.Added));
                        }
                    }
                }
                else
                {
                    Logger.Log($"MapLoader: Failed to reload map info from {filePath}");
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"MapLoader: Error updating map from {filePath}: {ex.Message}");
            }
        }

        private async Task HandleMapFileDeleted(string filePath)
        {
            try
            {
                string baseFilePath = GetBaseFilePathFromFullPath(filePath);
                if (string.IsNullOrEmpty(baseFilePath))
                    return;

                tileDataCache.Value.Remove(baseFilePath);
                tileDataCache.Value.Save();

                lock (mapModificationLock)
                {
                    List<GameMode> gameModeSnapshot = CloneGameModeSnapshot();
                    string mapSHA1 = FindMapSHA1ByFilePath(baseFilePath, gameModeSnapshot);

                    if (!string.IsNullOrEmpty(mapSHA1))
                    {
                        var removedMap = FindMapBySHA1(mapSHA1, gameModeSnapshot);
                        RemoveMapBySHA1(mapSHA1, gameModeSnapshot);
                        ReplaceGameModeSnapshot(gameModeSnapshot);

                        Logger.Log($"MapLoader: Removed map from {filePath}");
                        if (removedMap != null)
                            MapChanged?.Invoke(this, new MapChangedEventArgs(removedMap, MapChangeType.Removed));
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"MapLoader: Error removing map from {filePath}: {ex.Message}");
            }
        }

        /// <summary>
        /// Converts a full file path to the base file path used by the map system.
        /// C:\YR\Maps\Custom\abc123.map > Maps\Custom\abc123
        /// </summary>
        private string GetBaseFilePathFromFullPath(string fullPath)
        {
            try
            {
                string gamePathNormalized = Path.GetFullPath(ProgramConstants.GamePath);
                string fullPathNormalized = Path.GetFullPath(fullPath);

                if (!fullPathNormalized.StartsWith(gamePathNormalized, StringComparison.OrdinalIgnoreCase))
                    return null;

                string relativePath = fullPathNormalized.Substring(gamePathNormalized.Length);
                if (relativePath.StartsWith(Path.DirectorySeparatorChar.ToString())
                    || relativePath.StartsWith(Path.AltDirectorySeparatorChar.ToString()))
                {
                    relativePath = relativePath.Substring(1);
                }

                string baseFilePath = relativePath.Substring(0, relativePath.Length - Path.GetExtension(relativePath).Length);

                return baseFilePath.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');
            }
            catch (Exception ex)
            {
                Logger.Log($"MapLoader: Error converting file path {fullPath}: {ex.Message}");
                return null;
            }
        }

        private static bool IsMapAlreadyLoaded(string sha1, IEnumerable<GameMode> gameModes)
            => gameModes.SelectMany(gm => gm.Maps).Any(map => map.SHA1 == sha1);

        private static Map FindMapBySHA1(string sha1, IEnumerable<GameMode> gameModes)
            => gameModes.SelectMany(gm => gm.Maps).FirstOrDefault(map => map.SHA1 == sha1);

        private static string FindMapSHA1ByFilePath(string baseFilePath, IEnumerable<GameMode> gameModes)
            => gameModes.SelectMany(gm => gm.Maps).FirstOrDefault(map => !map.Official && map.BaseFilePath.Equals(baseFilePath, StringComparison.OrdinalIgnoreCase))?.SHA1;

        private static void RemoveMapBySHA1(string sha1, IEnumerable<GameMode> gameModes)
        {
            foreach (var gameMode in gameModes)
                gameMode.Maps.RemoveAll(map => map.SHA1 == sha1);
        }

        private void ReplaceGameModeSnapshot(List<GameMode> gameModes, bool removeEmptyGameModes = true) =>
            PublishSnapshot(gameModes, removeEmptyGameModes);

        private void PublishSnapshot(List<GameMode> gameModes, bool removeEmptyGameModes = true)
        {
            if (removeEmptyGameModes)
                gameModes.RemoveAll(g => g.Maps.Count < 1);

            _snapshot = new Snapshot(gameModes, new GameModeMapCollection(gameModes));
            MapPreviewGenerationService.Register(GameModeMaps.Select(item => item.Map));
        }

        private List<GameMode> CloneGameModeSnapshot() => GameModes.Select(gameMode => gameMode.Clone()).ToList();

        private async Task LoadMultiMapsAsync(IniFile mpMapsIni)
        {
            List<string> keys = mpMapsIni.GetSectionKeys(MultiMapsSection);

            if (keys == null)
            {
                Logger.Log("Loading multiplayer map list failed!!!");
                return;
            }

            Task<Map>[] tasks = keys.Select(key => Task.Run(() =>
            {
                try
                {
                    string mapFilePathValue = mpMapsIni.GetStringValue(MultiMapsSection, key, string.Empty);
                    string mapFilePath = SafePath.CombineFilePath(mapFilePathValue);
                    FileInfo mapFile = SafePath.GetFile(ProgramConstants.GamePath, FormattableString.Invariant($"{mapFilePath}.{ClientConfiguration.Instance.MapFileExtension}"));

                    if (!mapFile.Exists)
                    {
                        Logger.Log("Map " + mapFile.FullName + " doesn't exist!");
                        return null;
                    }

                    var map = new Map(mapFilePathValue, false);
                    if (!map.InitializeFromMpMapsINI(mpMapsIni))
                        return null;

                    tileDataCache.Value.Apply(map);

                    return map;
                }
                catch (Exception ex)
                {
                    Logger.Log($"Error loading map for key {key}: {ex}");
                    return null;
                }
            })).ToArray();

            Task waitMultiMapsTask = Task.WhenAll(tasks);
            while (await Task.WhenAny(waitMultiMapsTask, Task.Delay(1000)) != waitMultiMapsTask)
            {
                string message = "MapLoader: Waiting for the multiplayer map loading task to complete. Remaining files: " + tasks.Count(t => !t.IsCompleted) + ". Total: " + tasks.Length;
                Debug.WriteLine(message);
                Logger.Log(message);
            }

            await waitMultiMapsTask;

            foreach (Map map in tasks.Select(t => t.Result).Where(m => m != null))
            {
                AddMapToGameModes(map, _initialGameModes, false);
                _translatedMapNames[map.UntranslatedName] = map.Name;
            }
        }

        private void LoadGameModes(IniFile mpMapsIni)
        {
            var gameModes = mpMapsIni.GetSectionKeys(GameModesSection);
            if (gameModes != null)
            {
                foreach (string key in gameModes)
                {
                    string gameModeName = mpMapsIni.GetStringValue(GameModesSection, key, string.Empty);
                    if (!string.IsNullOrEmpty(gameModeName))
                    {
                        GameMode gm = new GameMode(gameModeName);
                        _initialGameModes.Add(gm);
                    }
                }
            }
        }

        private void LoadGameModeAliases(IniFile mpMapsIni)
        {
            var gmAliases = mpMapsIni.GetSectionKeys(GameModeAliasesSection);

            if (gmAliases != null)
            {
                foreach (string key in gmAliases)
                {
                    GameModeAliases.Add(key, mpMapsIni.GetStringValue(GameModeAliasesSection, key, string.Empty).Split(
                        new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                }
            }
        }

        private async Task LoadCustomMapsAsync()
        {
            DirectoryInfo customMapsDirectory = SafePath.GetDirectory(ProgramConstants.GamePath, CUSTOM_MAPS_DIRECTORY);

            if (!customMapsDirectory.Exists)
            {
                Logger.Log($"Custom maps directory {customMapsDirectory} does not exist!");
                return;
            }

            Logger.Log("MapLoader: Loading custom maps...");

            // Load custom map cache from file system
            Stopwatch stopwatch = Stopwatch.StartNew();

            IEnumerable<FileInfo> mapFiles = customMapsDirectory.EnumerateFiles($"*.{ClientConfiguration.Instance.MapFileExtension}");

            // Note: using synchronous file I/O here saves a noticeable amount of latency compared to async.
            CustomMapCache customMapCache = LoadCustomMapCache();

            stopwatch.Stop();
            Logger.Log(FormattableString.Invariant($"MapLoader: Loaded custom map cache from file system in {stopwatch.ElapsedMilliseconds} ms"));

            // Process uncached custom maps.
            stopwatch.Restart();

            List<string> localMapPaths;
            {
                int mapFileExtensionWithDotLength = $".{ClientConfiguration.Instance.MapFileExtension}".Length;

                Task<string>[] tasks = mapFiles.Select(mapFile => Task.Run(() =>
                {
                    string baseFilePath = mapFile.FullName.Substring(ProgramConstants.GamePath.Length);
                    baseFilePath = baseFilePath.Substring(0, baseFilePath.Length - mapFileExtensionWithDotLength);

                    string normalizedPath = baseFilePath
                        .Replace(Path.DirectorySeparatorChar, '/')
                        .Replace(Path.AltDirectorySeparatorChar, '/');

                    Map map;
                    if (customMapCache.Items.TryGetValue(normalizedPath, out var cachedItem) && !cachedItem.IsOutdated())
                    {
                        map = cachedItem.Map;
                    }
                    else
                    {
                        // Not in cache or outdated
                        map = new Map(normalizedPath, true);
                        if (!map.InitializeFromCustomMap())
                            return normalizedPath;
                        customMapCache.Items[normalizedPath] = new CustomMapCache.Item(map);
                    }

                    tileDataCache.Value.Apply(map);

                    return normalizedPath;
                })).ToArray();

                Task waitCustomMapsTask = Task.WhenAll(tasks);
                while (await Task.WhenAny(waitCustomMapsTask, Task.Delay(1000)) != waitCustomMapsTask)
                {
                    string message = "MapLoader: Waiting for the custom map loading task to complete. Remaining files: " + tasks.Count(t => !t.IsCompleted) + ". Total: " + tasks.Length;
                    Debug.WriteLine(message);
                    Logger.Log(message);
                }

                await waitCustomMapsTask;

                localMapPaths = tasks.Select(t => t.Result).ToList();
            }

            stopwatch.Stop();
            Logger.Log(FormattableString.Invariant($"MapLoader: Processed uncached custom maps in {stopwatch.ElapsedMilliseconds} ms"));

            // Remove cached maps that no longer exist locally
            stopwatch.Restart();

            HashSet<string> missingMapPaths;
            {
                HashSet<string> cachedMapPaths = customMapCache.Items.Keys.ToHashSet();
                cachedMapPaths.ExceptWith(localMapPaths);
                missingMapPaths = cachedMapPaths;
            }

            foreach (string missingPath in missingMapPaths)
                customMapCache.Items.TryRemove(missingPath, out _);

            stopwatch.Stop();
            Logger.Log(FormattableString.Invariant($"MapLoader: Removed outdated maps from cache in {stopwatch.ElapsedMilliseconds} ms"));

            // Save custom map cache
            stopwatch.Restart();
            CacheCustomMaps(customMapCache);
            stopwatch.Stop();
            Logger.Log(FormattableString.Invariant($"MapLoader: Saved custom map cache to disk in {stopwatch.ElapsedMilliseconds} ms"));

            foreach (Map map in customMapCache.Items.Values.Select(item => item.Map))
            {
                AddMapToGameModes(map, _initialGameModes, false);
            }

            Logger.Log("MapLoader: Custom maps loaded.");
        }

        /// <summary>
        /// Save cache of custom maps.
        /// </summary>
        /// <param name="customMapCache">Custom maps to cache</param>
        private void CacheCustomMaps(CustomMapCache customMapCache)
        {
            var jsonData = JsonSerializer.Serialize(customMapCache, jsonSerializerOptions);

            File.WriteAllText(CUSTOM_MAPS_CACHE, jsonData);
        }

        /// <summary>
        /// Load previously cached custom maps
        /// </summary>
        /// <returns></returns>
        private CustomMapCache LoadCustomMapCache()
        {
            // Delete any legacy cache files
            foreach (string legacyCacheFile in LEGACY_CUSTOM_MAP_CACHE_FILES.Where(File.Exists))
            {
                try
                {
                    File.Delete(legacyCacheFile);
                }
                catch (Exception ex)
                {
                    Logger.Log($"Failed to delete legacy custom map cache file {legacyCacheFile}: {ex.Message}");
                }
            }

            // Load current cache
            try
            {
                var jsonData = File.ReadAllText(CUSTOM_MAPS_CACHE);

                var customMapCache = JsonSerializer.Deserialize<CustomMapCache>(jsonData, jsonSerializerOptions);

                if (customMapCache?.Version != CurrentCustomMapCacheVersion)
                    return new CustomMapCache() { Version = CurrentCustomMapCacheVersion, Items = [] };

                foreach (CustomMapCache.Item customMap in customMapCache.Items.Values)
                    customMap.Map.AfterDeserialize(recalculateSHA: false);

                // Remove outdated items
                foreach (var mapPath in customMapCache.Items.Keys.ToList())
                {
                    if (customMapCache.Items[mapPath].IsOutdated())
                    {
                        customMapCache.Items.TryRemove(mapPath, out _);
                    }
                }

                return customMapCache;
            }
            catch (Exception)
            {
                return new CustomMapCache() { Version = CurrentCustomMapCacheVersion, Items = [] };
            }
        }

        /// <summary>
        /// Attempts to load a custom map.
        /// </summary>
        /// <param name="mapPath">The path to the map file relative to the game directory.</param>
        /// <param name="resultMessage">When method returns, contains a message reporting whether or not loading the map failed and how.</param>
        /// <returns>The map if loading it was successful, otherwise false.</returns>
        public Map LoadCustomMap(string mapPath, out string resultMessage)
        {
            Debug.Assert(!mapPath.EndsWith($".{ClientConfiguration.Instance.MapFileExtension}", StringComparison.InvariantCultureIgnoreCase), $"Unexpected map path {mapPath}. It should not end with the map extension.");

            if (mapPath != mapPath.ToWin32FileName())
            {
                Logger.Log("LoadCustomMap: Map " + FormattableString.Invariant($"{mapPath}.{ClientConfiguration.Instance.MapFileExtension}") + " contains WIN32API reserved characters!");

                // Return "map file does not exist" message to hide technical details towards users
                resultMessage = string.Format("Map file {0} doesn't exist!".L10N("Client:MapLoader:MapFileDoesNotExist"), FormattableString.Invariant($"{mapPath}.{ClientConfiguration.Instance.MapFileExtension}"));

                return null;
            }

            string customMapFilePath = SafePath.CombineFilePath(ProgramConstants.GamePath, FormattableString.Invariant($"{mapPath}.{ClientConfiguration.Instance.MapFileExtension}"));
            FileInfo customMapFile = SafePath.GetFile(customMapFilePath);

            if (!customMapFile.Exists)
            {
                Logger.Log("LoadCustomMap: Map " + customMapFile.FullName + " not found!");
                resultMessage = string.Format("Map file {0} doesn't exist!".L10N("Client:MapLoader:MapFileDoesNotExist"), customMapFile.Name);

                return null;
            }

            Logger.Log("LoadCustomMap: Loading custom map " + customMapFile.FullName);

            var map = new Map(mapPath, true);

            if (map.InitializeFromCustomMap())
            {
                tileDataCache.Value.Apply(map);
                tileDataCache.Value.Save();

                lock (mapModificationLock)
                {
                    List<GameMode> gameModeSnapshot = CloneGameModeSnapshot();

                    if (IsMapAlreadyLoaded(map.SHA1, gameModeSnapshot))
                    {
                        Logger.Log("LoadCustomMap: Custom map " + customMapFile.FullName + " is already loaded!");
                        resultMessage = string.Format("Map {0} is already loaded.".L10N("Client:MapLoader:MapAlreadyLoaded"), map.Name);

                        return null;
                    }

                    if (!AddMapToGameModes(map, gameModeSnapshot, true))
                    {
                        Logger.Log("LoadCustomMap: Map " + customMapFile.FullName + " was not added to any game mode.");
                        resultMessage = string.Format("Loading map {0} failed!".L10N("Client:MapLoader:MapLoadingFailed"), Path.GetFileNameWithoutExtension(customMapFile.Name));

                        return null;
                    }

                    ReplaceGameModeSnapshot(gameModeSnapshot);
                }

                Logger.Log("LoadCustomMap: Map " + customMapFile.FullName + " added successfully.");

                resultMessage = string.Format("Map {0} loaded successfully.".L10N("Client:MapLoader:MapLoadedSuccessfully"), map.Name);

                return map;
            }

            Logger.Log("LoadCustomMap: Loading map " + customMapFile.FullName + " failed!");
            resultMessage = string.Format("Loading map {0} failed!".L10N("Client:MapLoader:MapLoadingFailed"), Path.GetFileNameWithoutExtension(customMapFile.Name));

            return null;
        }

        public void DeleteCustomMap(GameModeMap gameModeMap)
        {
            Logger.Log("Deleting map " + gameModeMap.Map.UntranslatedName);
            File.Delete(gameModeMap.Map.CompleteFilePath);
            MapPreviewGenerationService.Remove(gameModeMap.Map);

            lock (mapModificationLock)
            {
                List<GameMode> gameModeSnapshot = CloneGameModeSnapshot();
                RemoveMapBySHA1(gameModeMap.Map.SHA1, gameModeSnapshot);
                ReplaceGameModeSnapshot(gameModeSnapshot);
            }
        }

        /// <summary>
        /// Adds map to all eligible game modes.
        /// </summary>
        /// <param name="map">Map to add.</param>
        /// <param name="gameModes">Game modes collection.</param>
        /// <param name="enableLogging">If set to true, a message for each game mode the map is added to is output to the log file.</param>
        /// <returns>True if the map was added to at least one game mode.</returns>
        private bool AddMapToGameModes(Map map, List<GameMode> gameModes, bool enableLogging)
        {
            bool added = false;

            foreach (string gameMode in map.GameModes)
            {
                if (!GameModeAliases.TryGetValue(gameMode, out string[] gameModeAliases))
                    gameModeAliases = new string[] { gameMode };

                foreach (string gameModeAlias in gameModeAliases)
                {
                    if (!map.Official && !(AllowedGameModes.Contains(gameMode) || AllowedGameModes.Contains(gameModeAlias)))
                        continue;

                    GameMode gm = gameModes.FirstOrDefault(g => g.Name == gameModeAlias);
                    if (gm == null)
                    {
                        gm = new GameMode(gameModeAlias);
                        gameModes.Add(gm);
                    }

                    // Custom maps can come from other players, so don't add one to a game mode in which it is invalid.
                    if (!map.Official && !new GameModeMap(gm, map).CheckIsValid())
                        continue;

                    gm.Maps.Add(map);
                    added = true;
                    if (enableLogging)
                        Logger.Log("AddMapToGameModes: Added map " + map.UntranslatedName + " to game mode " + gm.Name);
                }
            }

            return added;
        }

        /// <summary>
        /// Removes any name-based favorite entries that have been successfully migrated to SHA1.
        /// This runs after all maps have been processed to ensure complete migration.
        /// </summary>
        private void CleanupMigratedFavorites()
        {
            var favoriteMaps = UserINISettings.Instance.FavoriteMaps;
            if (favoriteMaps == null || !favoriteMaps.Any())
                return;

            var entriesToRemove = new List<string>();

            foreach (string favoriteKey in favoriteMaps)
            {
                string[] parts = favoriteKey.Split(':');
                if (parts.Length != 2)
                    continue;

                string mapName = parts[0];
                string gameModeName = parts[1];

                // Check if there's a corresponding SHA1-based entry for any map with this name
                var gameMode = GameModes.FirstOrDefault(gm => gm.Name == gameModeName);
                if (gameMode != null)
                {
                    bool hasMigratedVersion = gameMode.Maps
                        .Where(m => m.UntranslatedName == mapName)
                        .Any(m => favoriteMaps.Contains($"{m.SHA1}:{gameModeName}"));

                    if (hasMigratedVersion)
                        entriesToRemove.Add(favoriteKey);
                }
            }

            // Remove the name-based entries
            if (entriesToRemove.Any())
            {
                foreach (string entry in entriesToRemove)
                    favoriteMaps.Remove(entry);

                UserINISettings.Instance.WriteFavoriteMaps();
            }
        }

        public void PrefetchCachedPreviewImageFromMap(Map map)
        {
            if (map?.IsNonImmediatePreviewImageAvailable() ?? false)
            {
                _ = mapPreviewCacheManager.Request(map, out CacheLease<Image>? lease, addToQueue: true);
                lease?.Dispose();
            }
        }

        public Texture2D GetPreviewTextureFromMap(Map map, bool syncLoadOnCacheMiss = false)
        {
            if (map?.IsImmediatePreviewImageAvailable() ?? false)
                return AssetLoader.LoadTextureUncached(map.PreviewPath);

            using var cacheLease = GetCachedPreviewImageFromMap(map, syncLoadOnCacheMiss);

            if (cacheLease != null)
                return AssetLoader.TextureFromImage(cacheLease.Value);
            else
                return null;
        }

        /// <summary>
        /// Loads the generated preview when <paramref name="preferGenerated"/> is set and one is cached,
        /// otherwise the original preview.
        /// </summary>
        internal Texture2D GetPreviewTextureFromMap(Map map, bool syncLoadOnCacheMiss, bool preferGenerated, out bool isGenerated)
        {
            isGenerated = false;
            string generatedPath = map != null && preferGenerated ? MapPreviewGenerationService.CachedImagePath(map) : null;

            if (generatedPath != null)
            {
                try
                {
                    // Generated previews live in the cache folder, not in the asset search paths.
                    using Image image = Image.Load(generatedPath);
                    Texture2D texture = AssetLoader.TextureFromImage(image)
                        ?? throw new IOException("Cannot create texture from " + generatedPath);
                    isGenerated = true;
                    return texture;
                }
                catch (Exception e)
                {
                    Logger.Log("Cannot load generated map preview: " + e.Message);
                }
            }

            return GetPreviewTextureFromMap(map, syncLoadOnCacheMiss);
        }

        public CacheLease<Image> GetCachedPreviewImageFromMap(Map map, bool syncLoadOnCacheMiss = false)
        {
            if (map?.IsImmediatePreviewImageAvailable() ?? false)
            {
                Image image = map.GetImmediatePreviewImage();
                return CacheLease<Image>.CreateOwned(image, image.Dispose);
            }
            else if (map?.IsNonImmediatePreviewImageAvailable() ?? false)
            {
                if (mapPreviewCacheManager.Request(map, out CacheLease<Image> lease, syncComputeOnCacheMiss: syncLoadOnCacheMiss, addToQueue: true))
                    return lease;
                else
                    return null;
            }
            else
            {
                return null;
            }
        }

        public Map FindMapByHash(string mapHash) => GameModeMaps?.FindMapByHash(mapHash);

        public void Dispose() => mapPreviewCacheManager?.Dispose();
    }
}
