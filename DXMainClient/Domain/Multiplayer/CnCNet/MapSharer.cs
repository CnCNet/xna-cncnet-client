using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using Rampastring.Tools;
using ClientCore;
using System.IO.Compression;
using System.Linq;
using ClientCore.Extensions;

namespace DTAClient.Domain.Multiplayer.CnCNet
{
    /// <summary>
    /// Handles sharing maps.
    /// </summary>
    public static class MapSharer
    {
        public static event EventHandler<MapEventArgs> MapUploadFailed;

        public static event EventHandler<MapEventArgs> MapUploadComplete;

        public static event EventHandler<MapEventArgs> MapUploadStarted;

        public static event EventHandler<SHA1EventArgs> MapDownloadFailed;

        public static event EventHandler<SHA1EventArgs> MapDownloadComplete;

        public static event EventHandler<SHA1EventArgs> MapDownloadStarted;

        private volatile static List<string> MapDownloadQueue = new List<string>();
        private static readonly Dictionary<string, string> MapDownloadNames = new Dictionary<string, string>();
        private volatile static List<Map> MapUploadQueue = new List<Map>();
        private volatile static List<string> UploadedMaps = new List<string>();

        private static readonly object locker = new object();

        private const int DOWNLOAD_TIMEOUT = 100000; // In milliseconds
        private const int UPLOAD_TIMEOUT = 100000; // In milliseconds
        private const int MAX_MAP_ARCHIVE_FILE_COUNT = 4; // Maximum number of files inside a downloaded map's zip archive
        private const long MAX_MAP_ARCHIVE_UNCOMPRESSED_SIZE = 64L * 1024 * 1024; // In bytes, total of all files once extracted

        private const int SHA1_HASH_SIZE_IN_BYTES = 20; // Same as SHA1.HashSizeInBytes, which is only available from .NET 7

        /// <summary>
        /// Returns true if the string is a hex-encoded SHA1 hash, making it safe in file paths and URLs.
        /// </summary>
        public static bool IsValidSHA1(string sha1) =>
            sha1 != null && sha1.Length == 2 * SHA1_HASH_SIZE_IN_BYTES && sha1.All(Uri.IsHexDigit);

        /// <summary>
        /// Returns true if the map with the given SHA1 has already been successfully uploaded.
        /// </summary>
        /// <param name="sha1">The SHA1 of the map.</param>
        public static bool IsMapUploaded(string sha1)
        {
            lock (locker)
            {
                return UploadedMaps.Contains(sha1);
            }
        }

        /// <summary>
        /// Adds a map into the CnCNet map upload queue.
        /// </summary>
        /// <param name="map">The map.</param>
        /// <param name="myGame">The short name of the game that is being played (DTA, TI, MO, etc).</param>
        public static void UploadMap(Map map, string myGame)
        {
            lock (locker)
            {
                if (UploadedMaps.Contains(map.SHA1) || MapUploadQueue.Contains(map))
                {
                    Logger.Log("MapSharer: Already uploading map " + map.BaseFilePath + " - returning.");
                    return;
                }

                MapUploadQueue.Add(map);

                if (MapUploadQueue.Count == 1)
                {
                    ParameterizedThreadStart pts = new ParameterizedThreadStart(Upload);
                    Thread thread = new Thread(pts);
                    object[] mapAndGame = new object[2];
                    mapAndGame[0] = map;
                    mapAndGame[1] = myGame.ToLower();
                    thread.Start(mapAndGame);
                }
            }
        }

        private static void Upload(object mapAndGame)
        {
            object[] mapGameArray = (object[])mapAndGame;

            Map map = (Map)mapGameArray[0];
            string myGameId = (string)mapGameArray[1];

            while (map != null)
            {
                UploadSingle(map, myGameId);

                lock (locker)
                {
                    MapUploadQueue.Remove(map);
                    map = MapUploadQueue.Count > 0 ? MapUploadQueue[0] : null;
                }

                if (map != null)
                    Logger.Log("MapSharer: There are additional maps in the queue.");
            }
        }

        private static void UploadSingle(Map map, string myGameId)
        {
            MapUploadStarted?.Invoke(null, new MapEventArgs(map));

            Logger.Log("MapSharer: Starting upload of " + map.BaseFilePath);

            if (string.IsNullOrWhiteSpace(ClientConfiguration.Instance.CnCNetMapDBUploadURL))
            {
                Logger.Log("MapSharer: Upload URL is not configured.");
                MapUploadFailed?.Invoke(null, new MapEventArgs(map));
                return;
            }

            string message = MapUpload(ClientConfiguration.Instance.CnCNetMapDBUploadURL, map, myGameId, out bool success);

            if (success)
            {
                lock (locker)
                {
                    UploadedMaps.Add(map.SHA1);
                }

                MapUploadComplete?.Invoke(null, new MapEventArgs(map));

                Logger.Log("MapSharer: Uploading map " + map.BaseFilePath + " completed succesfully.");
            }
            else
            {
                MapUploadFailed?.Invoke(null, new MapEventArgs(map));

                Logger.Log("MapSharer: Uploading map " + map.BaseFilePath + " failed! Returned message: " + message);
            }
        }

        private static string MapUpload(string _URL, Map map, string gameName, out bool success)
        {
            FileInfo zipFile = SafePath.GetFile(ProgramConstants.GamePath, "Maps", "Custom", FormattableString.Invariant($"{map.SHA1}.zip"));

            if (zipFile.Exists) zipFile.Delete();

            string mapFileName = $"{map.SHA1}.{ClientConfiguration.Instance.MapFileExtension}";

            File.Copy(SafePath.CombineFilePath(map.CompleteFilePath), SafePath.CombineFilePath(ProgramConstants.GamePath, mapFileName));

            CreateZipFile(mapFileName, zipFile.FullName);

            try
            {
                SafePath.DeleteFileIfExists(ProgramConstants.GamePath, mapFileName);
            }
            catch { }

            // Upload the file to the URI. 
            // The 'UploadFile(uriString,fileName)' method implicitly uses HTTP POST method. 

            try
            {
                using (FileStream stream = zipFile.Open(FileMode.Open))
                {
                    List<FileToUpload> files = new List<FileToUpload>();
                    //{
                    //    new FileToUpload
                    //    {
                    //        Name = "file",
                    //        Filename = Path.GetFileName(zipFile),
                    //        ContentType = "mapZip",
                    //        Stream = stream
                    //    };
                    //};

                    FileToUpload file = new FileToUpload()
                    {
                        Name = "file",
                        Filename = zipFile.Name,
                        ContentType = "mapZip",
                        Stream = stream
                    };

                    files.Add(file);

                    byte[] responseArray = UploadFiles(_URL, files, gameName.ToLower());
                    string response = Encoding.UTF8.GetString(responseArray);

                    if (!response.Contains("Upload succeeded!"))
                    {
                        success = false;
                        return response;
                    }
                    Logger.Log("MapSharer: Upload response: " + response);

                    //MessageBox.Show((response));

                    success = true;
                    return String.Empty;
                }
            }
            catch (Exception ex)
            {
                success = false;
                return ex.Message;
            }
        }

        private static byte[] UploadFiles(string address, List<FileToUpload> files, string gameName)
        {
            using var content = new MultipartFormDataContent();

            content.Add(new StringContent(gameName), "game");

            foreach (FileToUpload file in files)
            {
                var streamContent = new StreamContent(file.Stream);
                streamContent.Headers.TryAddWithoutValidation("Content-Type", file.ContentType);
                content.Add(streamContent, file.Name, file.Filename);
            }

            return new TimedHttpClient(UPLOAD_TIMEOUT).Post(address, content);
        }

        private static void CreateZipFile(string file, string zipName)
        {
            using var zipFileStream = new FileStream(zipName, FileMode.CreateNew, FileAccess.Write);
            using var archive = new ZipArchive(zipFileStream, ZipArchiveMode.Create);
            archive.CreateEntryFromFile(SafePath.CombineFilePath(ProgramConstants.GamePath, file), file);
        }

        private static string ExtractZipFile(string zipFile, string destDir)
        {
            using ZipArchive zipArchive = ZipFile.OpenRead(zipFile);

            if (zipArchive.Entries.Count > MAX_MAP_ARCHIVE_FILE_COUNT)
            {
                throw new InvalidDataException($"The map archive contains more than {MAX_MAP_ARCHIVE_FILE_COUNT} files.");
            }

            if (zipArchive.Entries.Sum(entry => entry.Length) > MAX_MAP_ARCHIVE_UNCOMPRESSED_SIZE)
            {
                throw new InvalidDataException($"The map archive is larger than {MAX_MAP_ARCHIVE_UNCOMPRESSED_SIZE} bytes when extracted.");
            }

            // The sizes checked above come from the archive's headers, which .NET Framework does not
            // check against the real data, so count the bytes actually written as well.
            string destRoot = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var writtenFiles = new List<string>();
            long bytesLeft = MAX_MAP_ARCHIVE_UNCOMPRESSED_SIZE;
            byte[] buffer = new byte[81920];

            try
            {
                foreach (ZipArchiveEntry entry in zipArchive.Entries)
                {
                    string destPath = Path.GetFullPath(Path.Combine(destRoot, entry.FullName));

                    if (!destPath.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
                        throw new IOException($"The map archive entry {entry.FullName} is outside the destination directory.");

                    // Directory entries have no name
                    if (entry.Name.Length == 0)
                    {
                        Directory.CreateDirectory(destPath);
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destPath));

                    using Stream input = entry.Open();
                    using var output = new FileStream(destPath, FileMode.CreateNew, FileAccess.Write);
                    writtenFiles.Add(destPath);

                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        bytesLeft -= read;
                        if (bytesLeft < 0)
                            throw new InvalidDataException($"The map archive is larger than {MAX_MAP_ARCHIVE_UNCOMPRESSED_SIZE} bytes when extracted.");

                        output.Write(buffer, 0, read);
                    }
                }
            }
            catch
            {
                foreach (string file in writtenFiles)
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception ex)
                    {
                        Logger.Log("MapSharer: Failed to delete " + file + ": " + ex.Message);
                    }
                }

                throw;
            }

            return zipArchive.Entries.FirstOrDefault()?.Name;
        }

        public static void DownloadMap(string sha1, string myGame, string mapName)
        {
            if (!IsValidSHA1(sha1))
            {
                Logger.Log("MapSharer: Refusing to download a map with an invalid SHA1: " + sha1);
                return;
            }

            lock (locker)
            {
                if (MapDownloadQueue.Contains(sha1))
                {
                    Logger.Log("MapSharer: Map " + sha1 + " already exists in the download queue.");
                    return;
                }

                MapDownloadQueue.Add(sha1);
                MapDownloadNames[sha1] = mapName;

                if (MapDownloadQueue.Count == 1)
                {
                    object[] details = new object[3];
                    details[0] = sha1;
                    details[1] = myGame.ToLower();
                    details[2] = mapName;

                    ParameterizedThreadStart pts = new ParameterizedThreadStart(Download);
                    Thread thread = new Thread(pts);
                    thread.Start(details);
                }
            }
        }

        private static void Download(object details)
        {
            object[] sha1AndGame = (object[])details;
            string sha1 = (string)sha1AndGame[0];
            string myGameId = (string)sha1AndGame[1];
            string mapName = (string)sha1AndGame[2];

            while (sha1 != null)
            {
                DownloadSingle(sha1, myGameId, mapName);

                lock (locker)
                {
                    MapDownloadQueue.Remove(sha1);
                    MapDownloadNames.Remove(sha1);
                    sha1 = MapDownloadQueue.Count > 0 ? MapDownloadQueue[0] : null;

                    if (sha1 != null)
                        mapName = MapDownloadNames[sha1];
                }

                if (sha1 != null)
                    Logger.Log("MapSharer: Continuing custom map downloads.");
            }
        }

        private static void DownloadSingle(string sha1, string myGameId, string mapName)
        {
            Logger.Log("MapSharer: Preparing to download map " + sha1 + " with name: " + mapName);

            bool success;

            try
            {
                Logger.Log("MapSharer: MapDownloadStarted");
                MapDownloadStarted?.Invoke(null, new SHA1EventArgs(sha1, mapName));
            }
            catch (Exception ex)
            {
                Logger.Log("MapSharer: ERROR " + ex.ToString());
            }

            string mapPath = DownloadMain(sha1, myGameId, mapName, out success);

            if (success)
            {
                Logger.Log("MapSharer: Download of map " + sha1 + " completed succesfully.");
                MapDownloadComplete?.Invoke(null, new SHA1EventArgs(sha1, mapName));
            }
            else
            {
                Logger.Log("MapSharer: Download of map " + sha1 + "failed! Reason: " + mapPath);
                MapDownloadFailed?.Invoke(null, new SHA1EventArgs(sha1, mapName));
            }
        }

        public static string GetMapFileName(string sha1, string mapName)
            => mapName.ToWin32FileName() + "_" + sha1;

        private static string DownloadMain(string sha1, string myGame, string mapName, out bool success)
        {
            try
            {
                string customMapsDirectory = SafePath.CombineDirectoryPath(ProgramConstants.GamePath, "Maps", "Custom");
                string mapFileName = GetMapFileName(sha1, mapName);

                FileInfo destinationFile = SafePath.GetFile(customMapsDirectory, FormattableString.Invariant($"{mapFileName}.zip"));

                // This string is up here so we can check that there isn't already a .map file for this download.
                // This prevents the client from crashing when trying to rename the unzipped file to a duplicate filename.
                FileInfo newFile = SafePath.GetFile(customMapsDirectory, FormattableString.Invariant($"{mapFileName}.{ClientConfiguration.Instance.MapFileExtension}"));

                try
                {
                    destinationFile.Delete();
                }
                catch (Exception ex)
                {
                    Logger.Log($"MapSharer: Failed to delete existing zip file: {ex.Message}");
                }

                try
                {
                    newFile.Delete();
                }
                catch (Exception ex)
                {
                    Logger.Log($"MapSharer: Failed to delete existing map file: {ex.Message}");
                }

                if (string.IsNullOrWhiteSpace(ClientConfiguration.Instance.CnCNetMapDBDownloadURL))
                {
                    success = false;
                    Logger.Log("MapSharer: Download URL is not configured.");
                    return null;
                }

                string url = string.Format(CultureInfo.InvariantCulture, "{0}/{1}/{2}.zip", ClientConfiguration.Instance.CnCNetMapDBDownloadURL, myGame, sha1);

                try
                {
                    Logger.Log($"MapSharer: Downloading URL: {url}");
                    new TimedHttpClient(DOWNLOAD_TIMEOUT).DownloadFile(url, destinationFile.FullName);
                }
                catch (Exception ex)
                {
                    success = false;
                    return ex.Message;
                }

                destinationFile.Refresh();

                if (!destinationFile.Exists)
                {
                    success = false;
                    return null;
                }

                string extractedFile;

                try
                {
                    extractedFile = ExtractZipFile(destinationFile.FullName, customMapsDirectory);
                }
                catch (Exception ex)
                {
                    Logger.Log($"MapSharer: Failed to extract map: {ex.Message}");
                    success = false;
                    return ex.Message;
                }

                if (String.IsNullOrEmpty(extractedFile))
                {
                    success = false;
                    return null;
                }

                try
                {
                    destinationFile.Delete();
                }
                catch (Exception ex)
                {
                    Logger.Log($"MapSharer: Failed to delete zip file after extraction: {ex.Message}");
                }

                success = true;
                return extractedFile;
            }
            catch (Exception ex)
            {
                Logger.Log($"MapSharer: Map download failed with exception: {ex.Message}");
                success = false;
                return ex.Message;
            }
        }

        class FileToUpload
        {
            public FileToUpload()
            {
                ContentType = "application/octet-stream";
            }

            public string Name { get; set; }
            public string Filename { get; set; }
            public string ContentType { get; set; }
            public Stream Stream { get; set; }
        }
    }
}
