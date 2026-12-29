using BruTile.Predefined;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AgGrade.Data
{
    /// <summary>
    /// Supplies the satellite images that are drawn under the map. Images are loaded and downloaded in the
    /// background, so the map never waits for them.
    /// Designed to fail silently when offline and automatically recover once connectivity returns.
    /// </summary>
    public sealed class BruTileBasemapLayer : IDisposable
    {
        public enum BasemapProviders
        {
            OpenStreetMap,
            SatelliteEsri
        }

        private readonly record struct TileKey(BasemapProviders Provider, int Zoom, int X, int Y);

        private sealed class CacheEntry
        {
            public required uint[] Pixels { get; init; }
            public DateTime LastAccessUtc { get; set; }
        }

        private const int MaxCacheTiles = 512;
        private const int MaxInflightRequests = 12;
        private const int MaxDiskLoads = 4;
        private const int MaxParentLevels = 6;
        private const int RetryDelaySeconds = 5;
        private const int MaxRetryTiles = 4096;
        private const int MinZoom = 0;
        private const int MaxZoomSatellite = 22;
        private const int MaxZoomOpenStreetMap = 19;
        private const double MaxWebMercatorLat = 85.05112878;

        private readonly BruTileZoomAdapter _zoomAdapter = new BruTileZoomAdapter();
        private readonly ConcurrentDictionary<TileKey, CacheEntry> _tileCache = new();
        private readonly ConcurrentDictionary<TileKey, byte> _inflight = new();
        private readonly HttpClient _httpClient;
        private readonly object _stateLock = new();
        private readonly ConcurrentDictionary<TileKey, DateTime> _retryUtc = new();
        private readonly SemaphoreSlim _diskSlots = new SemaphoreSlim(MaxDiskLoads);
        private readonly SemaphoreSlim _downloadSlots = new SemaphoreSlim(MaxInflightRequests);

        /// <summary>
        /// Called on a background thread when another image is ready to be drawn
        /// </summary>
        public event Action? OnTileLoaded;

        private bool _offlineMode;
        private int _failureCount;
        private DateTime _nextRetryUtc = DateTime.MinValue;
        private volatile bool _disposed;

        public BruTileBasemapLayer()
        {
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(4)
            };

            try
            {
                // Keep an explicit BruTile dependency in the add-on path.
                _ = KnownTileSources.Create();
            }
            catch
            {
            }
        }

        /// <summary>
        /// Gets the images for a frame. Images that are not available yet are requested, and until they
        /// arrive the matching part of a less detailed image is used if there is one
        /// </summary>
        /// <param name="view">Position of the map on the screen</param>
        /// <param name="provider">Images to use</param>
        /// <param name="basemapFolderPath">Folder to keep images in or null to not keep them</param>
        /// <returns>Images and their position on the screen</returns>
        public BasemapPatch GetPatch(MapView view, BasemapProviders provider, string? basemapFolderPath)
        {
            int providerMaxZoom = provider == BasemapProviders.OpenStreetMap ? MaxZoomOpenStreetMap : MaxZoomSatellite;
            int zoom = _zoomAdapter.SelectZoomLevel(view.ScaleFactor, GetLatitude(view), MinZoom, providerMaxZoom);
            double worldSizePx = Math.Pow(2.0, zoom) * BasemapPatch.TILE_SIZE;

            // position in the images at each node on the screen, in pixels from the corner of the world
            int nodeColumns = (view.Width + BasemapPatch.NODE_SPACING - 1) / BasemapPatch.NODE_SPACING + 1;
            int nodeRows = (view.Height + BasemapPatch.NODE_SPACING - 1) / BasemapPatch.NODE_SPACING + 1;
            double[] nodesX = new double[nodeColumns * nodeRows];
            double[] nodesY = new double[nodeColumns * nodeRows];
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;

            for (int row = 0; row < nodeRows; row++)
            {
                for (int column = 0; column < nodeColumns; column++)
                {
                    view.ToUtm(column * BasemapPatch.NODE_SPACING, row * BasemapPatch.NODE_SPACING, out double easting, out double northing);
                    UTM.ToLatLon(view.Tractor.Zone, view.Tractor.IsNorthernHemisphere, easting, northing, out double lat, out double lon);
                    LonLatToWorldPixel(lon, lat, worldSizePx, out double x, out double y);

                    int index = row * nodeColumns + column;
                    nodesX[index] = x;
                    nodesY[index] = y;
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }

            int lastTile = (1 << zoom) - 1;
            int firstX = Math.Clamp((int)(minX / BasemapPatch.TILE_SIZE), 0, lastTile);
            int firstY = Math.Clamp((int)(minY / BasemapPatch.TILE_SIZE), 0, lastTile);
            int endX = Math.Clamp((int)(maxX / BasemapPatch.TILE_SIZE), 0, lastTile);
            int endY = Math.Clamp((int)(maxY / BasemapPatch.TILE_SIZE), 0, lastTile);

            for (int i = 0; i < nodesX.Length; i++)
            {
                nodesX[i] -= (double)firstX * BasemapPatch.TILE_SIZE;
                nodesY[i] -= (double)firstY * BasemapPatch.TILE_SIZE;
            }

            BasemapPatch patch = new BasemapPatch(endX - firstX + 1, endY - firstY + 1, nodesX, nodesY, nodeColumns);

            List<TileKey> missingTiles = new List<TileKey>();
            for (int y = firstY; y <= endY; y++)
            {
                for (int x = firstX; x <= endX; x++)
                {
                    TileKey key = new TileKey(provider, zoom, x, y);
                    patch.Tiles[(y - firstY) * patch.Columns + (x - firstX)] = FindTile(key, out bool isExact);
                    if (!isExact) missingTiles.Add(key);
                }
            }

            // start with the images in the middle of the screen
            double middleX = (firstX + endX) / 2.0;
            double middleY = (firstY + endY) / 2.0;
            missingTiles.Sort((a, b) => (Math.Abs(a.X - middleX) + Math.Abs(a.Y - middleY)).CompareTo(Math.Abs(b.X - middleX) + Math.Abs(b.Y - middleY)));
            foreach (TileKey key in missingTiles)
            {
                RequestTile(key, basemapFolderPath);
            }

            // also get the images just outside of the screen, so they are ready when the tractor gets there
            for (int y = Math.Max(0, firstY - 1); y <= Math.Min(lastTile, endY + 1); y++)
            {
                for (int x = Math.Max(0, firstX - 1); x <= Math.Min(lastTile, endX + 1); x++)
                {
                    TileKey key = new TileKey(provider, zoom, x, y);
                    if (!_tileCache.ContainsKey(key)) RequestTile(key, basemapFolderPath);
                }
            }

            TrimCacheIfNeeded();
            return patch;
        }

        /// <summary>
        /// Gets the latitude of the tractor
        /// </summary>
        private static double GetLatitude(MapView view)
        {
            UTM.ToLatLon(view.Tractor.Zone, view.Tractor.IsNorthernHemisphere, view.Tractor.Easting, view.Tractor.Northing, out double lat, out _);
            return lat;
        }

        /// <summary>
        /// Finds an image in memory, or the part of a less detailed image that covers the same area
        /// </summary>
        private BasemapPatch.Tile FindTile(TileKey key, out bool isExact)
        {
            for (int level = 0; (level <= MaxParentLevels) && (level <= key.Zoom); level++)
            {
                TileKey parent = new TileKey(key.Provider, key.Zoom - level, key.X >> level, key.Y >> level);
                if (_tileCache.TryGetValue(parent, out CacheEntry? entry))
                {
                    entry.LastAccessUtc = DateTime.UtcNow;

                    int tilesPerParent = 1 << level;
                    isExact = level == 0;
                    return new BasemapPatch.Tile
                    {
                        Pixels = entry.Pixels,
                        Scale = 1F / tilesPerParent,
                        OffsetX = (key.X & (tilesPerParent - 1)) * (float)BasemapPatch.TILE_SIZE / tilesPerParent,
                        OffsetY = (key.Y & (tilesPerParent - 1)) * (float)BasemapPatch.TILE_SIZE / tilesPerParent
                    };
                }
            }

            isExact = false;
            return default;
        }

        /// <summary>
        /// Starts loading an image unless it is already being loaded or has just failed
        /// </summary>
        private void RequestTile(TileKey key, string? basemapFolderPath)
        {
            if (_retryUtc.TryGetValue(key, out DateTime retryUtc) && (DateTime.UtcNow < retryUtc)) return;
            if (!_inflight.TryAdd(key, 0)) return;

            _ = Task.Run(() => LoadTileAsync(key, basemapFolderPath));
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _tileCache.Clear();
            _inflight.Clear();
            _httpClient.Dispose();
        }

        private bool ShouldAttemptRequests()
        {
            lock (_stateLock)
            {
                if (!_offlineMode)
                {
                    return true;
                }

                return DateTime.UtcNow >= _nextRetryUtc;
            }
        }

        private async Task LoadTileAsync(TileKey key, string? basemapFolderPath)
        {
            bool isLoaded = false;
            try
            {
                uint[]? pixels;
                await _diskSlots.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (_disposed) return;
                    pixels = TryLoadTileFromDisk(key, basemapFolderPath);
                }
                finally
                {
                    _diskSlots.Release();
                }

                pixels ??= await FetchTileAsync(key, basemapFolderPath).ConfigureAwait(false);

                if ((pixels != null) && !_disposed)
                {
                    _tileCache[key] = new CacheEntry
                    {
                        Pixels = pixels,
                        LastAccessUtc = DateTime.UtcNow
                    };
                    isLoaded = true;
                }
            }
            catch
            {
                // Silent fail-soft behavior by design.
            }
            finally
            {
                if (isLoaded)
                {
                    _retryUtc.TryRemove(key, out _);
                }
                else
                {
                    _retryUtc[key] = DateTime.UtcNow.AddSeconds(RetryDelaySeconds);
                }
                _inflight.TryRemove(key, out _);
            }

            if (isLoaded) OnTileLoaded?.Invoke();
        }

        /// <summary>
        /// Downloads an image and keeps a copy of it on disk
        /// </summary>
        /// <returns>Pixels or null if it could not be downloaded</returns>
        private async Task<uint[]?> FetchTileAsync(TileKey key, string? basemapFolderPath)
        {
            await _downloadSlots.WaitAsync().ConfigureAwait(false);
            try
            {
                // checked after waiting because an earlier download may have failed
                if (_disposed || !ShouldAttemptRequests()) return null;

                byte[]? tileBytes = await DownloadTileAsync(key).ConfigureAwait(false);
                if (tileBytes == null || tileBytes.Length == 0)
                {
                    RegisterFailure();
                    return null;
                }

                uint[] pixels = DecodeTile(tileBytes);
                SaveTileToDisk(tileBytes, key, basemapFolderPath);
                RegisterSuccess();
                return pixels;
            }
            catch
            {
                RegisterFailure();
                return null;
            }
            finally
            {
                _downloadSlots.Release();
            }
        }

        /// <summary>
        /// Converts an image file to pixels
        /// </summary>
        private static uint[] DecodeTile(byte[] tileBytes)
        {
            using MemoryStream ms = new MemoryStream(tileBytes);
            using Bitmap decoded = new Bitmap(ms);
            return MapFrame.CopyPixels(decoded, BasemapPatch.TILE_SIZE, BasemapPatch.TILE_SIZE);
        }

        private async Task<byte[]?> DownloadTileAsync(TileKey key)
        {
            string? directUrl = BuildTileUrl(key.Provider, key.Zoom, key.X, key.Y);
            if (string.IsNullOrWhiteSpace(directUrl))
            {
                return null;
            }

            using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, directUrl);
            req.Headers.UserAgent.ParseAdd("AgGrade/1.0");
            using HttpResponseMessage res = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                return null;
            }

            return await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }

        private static string BuildTileUrl(BasemapProviders provider, int zoom, int x, int y)
        {
            if (provider == BasemapProviders.OpenStreetMap)
            {
                return $"https://services.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{zoom}/{y}/{x}";
            }

            return $"https://services.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{zoom}/{y}/{x}";
        }

        private static string ProviderFolderName(BasemapProviders provider)
        {
            return provider == BasemapProviders.OpenStreetMap ? "OpenStreetMap" : "SatelliteEsri";
        }

        private static string? BuildDiskTilePath(TileKey key, string? basemapFolderPath)
        {
            if (string.IsNullOrWhiteSpace(basemapFolderPath))
            {
                return null;
            }

            string providerFolder = Path.Combine(basemapFolderPath, ProviderFolderName(key.Provider));
            return Path.Combine(providerFolder, key.Zoom.ToString(), key.X.ToString(), $"{key.Y}.tile");
        }

        private static uint[]? TryLoadTileFromDisk(TileKey key, string? basemapFolderPath)
        {
            string? tilePath = BuildDiskTilePath(key, basemapFolderPath);
            if (string.IsNullOrWhiteSpace(tilePath) || !File.Exists(tilePath))
            {
                return null;
            }

            try
            {
                return DecodeTile(File.ReadAllBytes(tilePath));
            }
            catch
            {
                // Ignore corrupt/unreadable files and continue fail-soft.
                return null;
            }
        }

        private static void SaveTileToDisk(byte[] tileBytes, TileKey key, string? basemapFolderPath)
        {
            string? tilePath = BuildDiskTilePath(key, basemapFolderPath);
            if (string.IsNullOrWhiteSpace(tilePath))
            {
                return;
            }

            try
            {
                string? parent = Path.GetDirectoryName(tilePath);
                if (string.IsNullOrWhiteSpace(parent))
                {
                    return;
                }

                Directory.CreateDirectory(parent);
                string tempFile = tilePath + ".tmp";
                File.WriteAllBytes(tempFile, tileBytes);
                File.Move(tempFile, tilePath, true);
            }
            catch
            {
                // Disk persistence must never break rendering.
            }
        }

        private void RegisterSuccess()
        {
            lock (_stateLock)
            {
                _offlineMode = false;
                _failureCount = 0;
                _nextRetryUtc = DateTime.MinValue;
            }
        }

        private void RegisterFailure()
        {
            lock (_stateLock)
            {
                _offlineMode = true;
                _failureCount = Math.Min(_failureCount + 1, 8);
                int delaySeconds = Math.Min(30, 1 << _failureCount);
                _nextRetryUtc = DateTime.UtcNow.AddSeconds(delaySeconds);
            }
        }

        /// <summary>
        /// Converts a location to its position in an image of the whole world
        /// </summary>
        private static void LonLatToWorldPixel(double lon, double lat, double worldSizePx, out double x, out double y)
        {
            lat = Math.Max(-MaxWebMercatorLat, Math.Min(MaxWebMercatorLat, lat));
            double latRad = lat * Math.PI / 180.0;
            x = (lon + 180.0) / 360.0 * worldSizePx;
            y = (1.0 - Math.Log(Math.Tan(latRad) + (1.0 / Math.Cos(latRad))) / Math.PI) / 2.0 * worldSizePx;
        }

        private void TrimCacheIfNeeded()
        {
            if (_retryUtc.Count > MaxRetryTiles) _retryUtc.Clear();

            if (_tileCache.Count <= MaxCacheTiles)
            {
                return;
            }

            List<KeyValuePair<TileKey, CacheEntry>> snapshot = new List<KeyValuePair<TileKey, CacheEntry>>(_tileCache);
            snapshot.Sort((a, b) => a.Value.LastAccessUtc.CompareTo(b.Value.LastAccessUtc));

            int removeCount = _tileCache.Count - MaxCacheTiles;
            for (int i = 0; i < removeCount && i < snapshot.Count; i++)
            {
                _tileCache.TryRemove(snapshot[i].Key, out _);
            }
        }
    }
}
