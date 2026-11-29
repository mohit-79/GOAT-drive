using System;
using System.IO;
using System.Text;
using System.Net;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32;

public class DriveItemInfo
{
    public string Id;
    public string Name;
    public bool IsFolder;
    public long Size;
}

public class CloudFolderEntry
{
    public string Name;
    public string OriginalPath;
    public string CloudFolderId;
    public string Type;
}

public class DeviceBackupProfile
{
    public string DeviceName;
    public string Updated;
    public List<CloudFolderEntry> Folders = new List<CloudFolderEntry>();
}

public class GoogleDriveClient
{
    private string _clientId;
    private string _clientSecret;
    private string _refreshToken;
    private string _accessToken;
    private DateTime _tokenExpiry = DateTime.MinValue;

    public GoogleDriveClient(string tokenJsonPath)
    {
        if (File.Exists(tokenJsonPath))
        {
            string json = File.ReadAllText(tokenJsonPath);
            _clientId = ExtractJsonValue(json, "client_id");
            _clientSecret = ExtractJsonValue(json, "client_secret");
            _refreshToken = ExtractJsonValue(json, "refresh_token");
            _accessToken = ExtractJsonValue(json, "token");
        }
    }

    public static string ExtractJsonValue(string json, string key)
    {
        var match = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
        if (!match.Success) return "";
        string val = match.Groups[1].Value;
        return val.Replace("\\\\", "\\").Replace("\\\"", "\"").Replace("\\/", "/");
    }

    public string GetValidToken()
    {
        if (DateTime.UtcNow < _tokenExpiry && !string.IsNullOrEmpty(_accessToken))
        {
            return _accessToken;
        }

        try
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12
            var req = (HttpWebRequest)WebRequest.Create("https://oauth2.googleapis.com/token");
            req.Method = "POST";
            req.ContentType = "application/x-www-form-urlencoded";

            string body = string.Format("client_id={0}&client_secret={1}&refresh_token={2}&grant_type=refresh_token",
                Uri.EscapeDataString(_clientId),
                Uri.EscapeDataString(_clientSecret),
                Uri.EscapeDataString(_refreshToken));

            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            req.ContentLength = bodyBytes.Length;
            using (var stream = req.GetRequestStream())
            {
                stream.Write(bodyBytes, 0, bodyBytes.Length);
            }

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream()))
            {
                string resJson = reader.ReadToEnd();
                string newToken = ExtractJsonValue(resJson, "access_token");
                if (!string.IsNullOrEmpty(newToken))
                {
                    _accessToken = newToken;
                    _tokenExpiry = DateTime.UtcNow.AddMinutes(50);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] Token refresh failed: " + ex.Message);
        }

        return _accessToken;
    }

    public delegate void TransferProgressCallback(long sent, long total, int percent, string speed);

    private static long _bytesWindow = 0;
    private static DateTime _lastSpeedCheck = DateTime.UtcNow;
    private static string _currentSpeedText = "0 KB/s";
    private static readonly object _speedLock = new object();

    public static void RecordBytesTransferred(long count)
    {
        lock (_speedLock)
        {
            _bytesWindow += count;
            var now = DateTime.UtcNow;
            double elapsed = (now - _lastSpeedCheck).TotalSeconds;
            if (elapsed >= 0.4)
            {
                double bytesPerSec = _bytesWindow / elapsed;
                if (bytesPerSec >= 1024 * 1024)
                {
                    _currentSpeedText = string.Format("{0:0.0} MB/s", bytesPerSec / (1024.0 * 1024.0));
                }
                else if (bytesPerSec >= 1024)
                {
                    _currentSpeedText = string.Format("{0:0} KB/s", bytesPerSec / 1024.0);
                }
                else
                {
                    _currentSpeedText = string.Format("{0:0} B/s", bytesPerSec);
                }
                _bytesWindow = 0;
                _lastSpeedCheck = now;
            }
        }
    }

    public static string GetCurrentSpeedString()
    {
        lock (_speedLock)
        {
            if ((DateTime.UtcNow - _lastSpeedCheck).TotalSeconds > 2.0)
            {
                _currentSpeedText = "0 KB/s";
                _bytesWindow = 0;
                _lastSpeedCheck = DateTime.UtcNow;
            }
            return _currentSpeedText;
        }
    }

    public byte[] DownloadFile(string fileId, TransferProgressCallback onProgress = null)
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12

            string url = "https://www.googleapis.com/drive/v3/files/" + fileId + "?alt=media";
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Headers["Authorization"] = "Bearer " + token;

            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var ms = new MemoryStream())
                {
                    long totalLen = resp.ContentLength;
                    byte[] buffer = new byte[65536];
                    int read;
                    long totalRead = 0;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (SyncStateManager.IsPaused()) throw new OperationCanceledException("Sync paused by user");
                        ms.Write(buffer, 0, read);
                        totalRead += read;
                        RecordBytesTransferred(read);
                        if (onProgress != null && totalLen > 0)
                        {
                            int pct = (int)((totalRead * 100) / totalLen);
                            onProgress(totalRead, totalLen, pct, GetCurrentSpeedString());
                        }
                    }
                    return ms.ToArray();
                }
            }
            catch (WebException wex)
            {
                var httpResp = wex.Response as HttpWebResponse;
                if (httpResp != null && (int)httpResp.StatusCode == 403)
                {
                    string exportUrl = "https://www.googleapis.com/drive/v3/files/" + fileId + "/export?mimeType=application/pdf";
                    var exportReq = (HttpWebRequest)WebRequest.Create(exportUrl);
                    exportReq.Method = "GET";
                    exportReq.Headers["Authorization"] = "Bearer " + token;

                    using (var resp = (HttpWebResponse)exportReq.GetResponse())
                    using (var ms = new MemoryStream())
                    {
                        resp.GetResponseStream().CopyTo(ms);
                        return ms.ToArray();
                    }
                }
                throw;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] DownloadFile error for " + fileId + ": " + ex.Message);
            return null;
        }
    }

    public string CreateFolder(string folderName, string parentId = "root")
    {
        try
        {
            string parent = string.IsNullOrEmpty(parentId) ? "root" : parentId;

            // 1. Check if folder already exists in this parent to prevent duplicates!
            string existingId = FindFolder(folderName, parent);
            if (!string.IsNullOrEmpty(existingId))
            {
                return existingId;
            }

            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12

            var req = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/files");
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.Method = "POST";
            req.ContentType = "application/json; charset=UTF-8";
            req.Headers["Authorization"] = "Bearer " + token;

            string parentPart = (parent == "root") ? "" : ",\"parents\":[\"" + parent + "\"]";
            string body = "{\"name\":\"" + folderName + "\",\"mimeType\":\"application/vnd.google-apps.folder\"" + parentPart + "}";
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
            req.ContentLength = bodyBytes.Length;
            using (var s = req.GetRequestStream()) { s.Write(bodyBytes, 0, bodyBytes.Length); }

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream()))
            {
                string res = reader.ReadToEnd();
                return ExtractJsonValue(res, "id");
            }
        }
        catch (WebException wex)
        {
            var httpResp = wex.Response as HttpWebResponse;
            if (httpResp != null && (int)httpResp.StatusCode == 403)
            {
                return "FORBIDDEN_PARENT";
            }
            return "";
        }
        catch
        {
            return "";
        }
    }

    public string UploadFile(string filePath, string parentId = "root", TransferProgressCallback onProgress = null)
    {
        try
        {
            string parent = string.IsNullOrEmpty(parentId) ? "root" : parentId;
            string fileName = Path.GetFileName(filePath);

            // 1. Check if file already exists in this folder to prevent duplicates!
            string existingFileId = FindFile(fileName, parent);
            if (!string.IsNullOrEmpty(existingFileId))
            {
                bool updated = UpdateFile(existingFileId, filePath, onProgress);
                return updated ? existingFileId : "";
            }

            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12
            var fi = new FileInfo(filePath);
            long fileLength = fi.Length;

            var initReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable");
            initReq.Timeout = 20000;
            initReq.ReadWriteTimeout = 20000;
            initReq.Method = "POST";
            initReq.Headers["Authorization"] = "Bearer " + token;
            initReq.ContentType = "application/json; charset=UTF-8";

            string parentPart = (parent == "root") ? "" : ",\"parents\":[\"" + parent + "\"]";
            string metadata = "{\"name\":\"" + fileName + "\"" + parentPart + "}";
            byte[] metaBytes = Encoding.UTF8.GetBytes(metadata);
            initReq.ContentLength = metaBytes.Length;
            using (var s = initReq.GetRequestStream()) { s.Write(metaBytes, 0, metaBytes.Length); }

            string uploadUri = "";
            using (var resp = (HttpWebResponse)initReq.GetResponse())
            {
                uploadUri = resp.Headers["Location"];
            }

            if (string.IsNullOrEmpty(uploadUri)) return "";

            var putReq = (HttpWebRequest)WebRequest.Create(uploadUri);
            putReq.Timeout = 60000;
            putReq.ReadWriteTimeout = 60000;
            putReq.Method = "PUT";
            putReq.ContentLength = fileLength;
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var s = putReq.GetRequestStream())
            {
                byte[] buffer = new byte[65536];
                int bytesRead;
                long totalSent = 0;
                while ((bytesRead = fs.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (SyncStateManager.IsPaused()) throw new OperationCanceledException("Sync paused by user");
                    s.Write(buffer, 0, bytesRead);
                    totalSent += bytesRead;
                    RecordBytesTransferred(bytesRead);
                    if (onProgress != null && fileLength > 0)
                    {
                        int pct = (int)((totalSent * 100) / fileLength);
                        onProgress(totalSent, fileLength, pct, GetCurrentSpeedString());
                    }
                }
            }

            using (var resp = (HttpWebResponse)putReq.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream()))
            {
                string res = reader.ReadToEnd();
                return ExtractJsonValue(res, "id");
            }
        }
        catch (WebException wex)
        {
            var httpResp = wex.Response as HttpWebResponse;
            if (httpResp != null && (int)httpResp.StatusCode == 403)
            {
                return "FORBIDDEN_PARENT";
            }
            return "";
        }
        catch
        {
            return "";
        }
    }

    public bool UpdateFile(string fileId, string filePath, TransferProgressCallback onProgress = null)
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12
            var fi = new FileInfo(filePath);
            long fileLength = fi.Length;

            var initReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/upload/drive/v3/files/" + fileId + "?uploadType=resumable");
            initReq.Timeout = 20000;
            initReq.ReadWriteTimeout = 20000;
            initReq.Method = "PATCH";
            initReq.Headers["Authorization"] = "Bearer " + token;
            initReq.ContentType = "application/json; charset=UTF-8";
            initReq.ContentLength = 0;

            string uploadUri = "";
            using (var resp = (HttpWebResponse)initReq.GetResponse())
            {
                uploadUri = resp.Headers["Location"];
            }

            if (string.IsNullOrEmpty(uploadUri)) return false;

            var putReq = (HttpWebRequest)WebRequest.Create(uploadUri);
            putReq.Timeout = 60000;
            putReq.ReadWriteTimeout = 60000;
            putReq.Method = "PUT";
            putReq.ContentLength = fileLength;
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var s = putReq.GetRequestStream())
            {
                byte[] buffer = new byte[65536];
                int bytesRead;
                long totalSent = 0;
                while ((bytesRead = fs.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (SyncStateManager.IsPaused()) throw new OperationCanceledException("Sync paused by user");
                    s.Write(buffer, 0, bytesRead);
                    totalSent += bytesRead;
                    RecordBytesTransferred(bytesRead);
                    if (onProgress != null && fileLength > 0)
                    {
                        int pct = (int)((totalSent * 100) / fileLength);
                        onProgress(totalSent, fileLength, pct, GetCurrentSpeedString());
                    }
                }
            }

            using (var resp = (HttpWebResponse)putReq.GetResponse())
            {
                return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] UpdateFile error for " + fileId + ": " + ex.Message);
            return false;
        }
    }

    public bool MoveFile(string fileId, string oldParentId, string newParentId)
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string url = string.Format("https://www.googleapis.com/drive/v3/files/{0}?addParents={1}&removeParents={2}",
                fileId,
                Uri.EscapeDataString(newParentId),
                Uri.EscapeDataString(oldParentId));

            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.Method = "PATCH";
            req.Headers["Authorization"] = "Bearer " + token;
            req.ContentType = "application/json; charset=UTF-8";
            req.ContentLength = 0;

            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] MoveFile error for " + fileId + ": " + ex.Message);
            return false;
        }
    }

    public bool TrashItem(string fileId)
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string url = "https://www.googleapis.com/drive/v3/files/" + fileId;

            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.Method = "PATCH";
            req.Headers["Authorization"] = "Bearer " + token;
            req.ContentType = "application/json; charset=UTF-8";

            byte[] body = Encoding.UTF8.GetBytes("{\"trashed\": true}");
            req.ContentLength = body.Length;
            using (var stream = req.GetRequestStream())
            {
                stream.Write(body, 0, body.Length);
            }

            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] TrashItem error for " + fileId + ": " + ex.Message);
            return false;
        }
    }

    public string FindFile(string fileName, string parentId = null)
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string query = "name = '" + fileName.Replace("'", "\\'") + "' and trashed = false";
            if (!string.IsNullOrEmpty(parentId))
            {
                query += " and '" + parentId + "' in parents";
            }
            string url = "https://www.googleapis.com/drive/v3/files?q=" + Uri.EscapeDataString(query) + "&fields=files(id,name)&pageSize=1";
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Headers["Authorization"] = "Bearer " + token;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream()))
            {
                string json = reader.ReadToEnd();
                return ExtractJsonValue(json, "id");
            }
        }
        catch { return ""; }
    }

    public string FindFolder(string folderName, string parentId = "root")
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string parent = string.IsNullOrEmpty(parentId) ? "root" : parentId;
            string query = "name = '" + folderName.Replace("'", "\\'") + "' and mimeType = 'application/vnd.google-apps.folder' and '" + parent + "' in parents and trashed = false";
            string url = "https://www.googleapis.com/drive/v3/files?q=" + Uri.EscapeDataString(query) + "&fields=files(id,name)&pageSize=1";
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Headers["Authorization"] = "Bearer " + token;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream()))
            {
                string json = reader.ReadToEnd();
                return ExtractJsonValue(json, "id");
            }
        }
        catch { return ""; }
    }

    public string GetTextFileContent(string fileId)
    {
        byte[] bytes = DownloadFile(fileId);
        if (bytes == null || bytes.Length == 0) return "";
        return Encoding.UTF8.GetString(bytes);
    }

    public bool SaveTextFileContent(string fileName, string textContent)
    {
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            byte[] data = Encoding.UTF8.GetBytes(textContent);

            string existingId = FindFile(fileName);
            if (!string.IsNullOrEmpty(existingId))
            {
                // Simple PATCH upload
                string url = "https://www.googleapis.com/upload/drive/v3/files/" + existingId + "?uploadType=media";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "PATCH";
                req.Headers["Authorization"] = "Bearer " + token;
                req.ContentType = "application/json; charset=UTF-8";
                req.ContentLength = data.Length;
                using (var s = req.GetRequestStream()) { s.Write(data, 0, data.Length); }
                using (var resp = (HttpWebResponse)req.GetResponse()) { return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300; }
            }
            else
            {
                // Multipart POST upload
                string boundary = "-------" + Guid.NewGuid().ToString("N");
                string metadata = "{\"name\":\"" + fileName + "\"}";

                string header = "\r\n--" + boundary + "\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n" + metadata +
                                "\r\n--" + boundary + "\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n";
                string footer = "\r\n--" + boundary + "--\r\n";

                byte[] headerBytes = Encoding.UTF8.GetBytes(header);
                byte[] footerBytes = Encoding.UTF8.GetBytes(footer);

                var req = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart");
                req.Method = "POST";
                req.Headers["Authorization"] = "Bearer " + token;
                req.ContentType = "multipart/related; boundary=" + boundary;
                req.ContentLength = headerBytes.Length + data.Length + footerBytes.Length;

                using (var s = req.GetRequestStream())
                {
                    s.Write(headerBytes, 0, headerBytes.Length);
                    s.Write(data, 0, data.Length);
                    s.Write(footerBytes, 0, footerBytes.Length);
                }

                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("SaveTextFileContent error: " + ex.Message);
            return false;
        }
    }

    public List<DriveItemInfo> ListFolderContents(string folderId)
    {
        var list = new List<DriveItemInfo>();
        try
        {
            string token = GetValidToken();
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            string query = string.Format("'{0}' in parents and trashed = false", folderId);
            string url = "https://www.googleapis.com/drive/v3/files?q=" + Uri.EscapeDataString(query) + "&pageSize=500&fields=files(id,name,mimeType,size)";
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Headers["Authorization"] = "Bearer " + token;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream()))
            {
                string json = reader.ReadToEnd();
                var matches = Regex.Matches(json, "\\{[^\\{\\}]*\"id\"\\s*:\\s*\"([^\"]+)\"[^\\{\\}]*\\}");
                foreach (Match m in matches)
                {
                    string block = m.Value;
                    string id = ExtractJsonValue(block, "id");
                    string name = ExtractJsonValue(block, "name");
                    string mime = ExtractJsonValue(block, "mimeType");
                    string sizeStr = ExtractJsonValue(block, "size");
                    long sz = 0;
                    long.TryParse(sizeStr, out sz);

                    bool isDir = mime == "application/vnd.google-apps.folder";
                    list.Add(new DriveItemInfo { Id = id, Name = name, IsFolder = isDir, Size = sz });
                }
            }
        }
        catch {}
        return list;
    }

    public int DownloadFolderRecursive(string folderId, string localTargetDir, Action<string, int, int> progressCallback = null)
    {
        int count = 0;
        try
        {
            if (!Directory.Exists(localTargetDir))
            {
                Directory.CreateDirectory(localTargetDir);
            }

            var items = ListFolderContents(folderId);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                string targetPath = Path.Combine(localTargetDir, item.Name);

                if (item.IsFolder)
                {
                    count += DownloadFolderRecursive(item.Id, targetPath, progressCallback);
                }
                else
                {
                    if (progressCallback != null)
                    {
                        progressCallback(item.Name, i + 1, items.Count);
                    }

                    byte[] data = DownloadFile(item.Id);
                    if (data != null)
                    {
                        File.WriteAllBytes(targetPath, data);
                        count++;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error downloading folder: " + ex);
        }
        return count;
    }
}

public static class CloudBackupManifestManager
{
    private const string MANIFEST_FILE_NAME = "goat_devices_manifest.json";

    public static Dictionary<string, DeviceBackupProfile> LoadFromCloud(GoogleDriveClient client)
    {
        var dict = new Dictionary<string, DeviceBackupProfile>(StringComparer.OrdinalIgnoreCase);
        string fileId = client.FindFile(MANIFEST_FILE_NAME);
        if (string.IsNullOrEmpty(fileId)) return dict;

        string json = client.GetTextFileContent(fileId);
        if (string.IsNullOrEmpty(json)) return dict;

        try
        {
            var deviceMatches = Regex.Matches(json, "\"([^\"]+)\"\\s*:\\s*\\{\\s*\"updated\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"folders\"\\s*:\\s*\\[([^\\]]*)\\]\\s*\\}");
            foreach (Match dm in deviceMatches)
            {
                string devName = dm.Groups[1].Value;
                string updated = dm.Groups[2].Value;
                string foldersBlock = dm.Groups[3].Value;

                var profile = new DeviceBackupProfile
                {
                    DeviceName = devName,
                    Updated = updated
                };

                var folderMatches = Regex.Matches(foldersBlock, "\\{[^\\{\\}]*\"name\"\\s*:\\s*\"([^\"]+)\"[^\\{\\}]*\"originalPath\"\\s*:\\s*\"([^\"]+)\"[^\\{\\}]*\"cloudFolderId\"\\s*:\\s*\"([^\"]+)\"[^\\{\\}]*\\}");
                foreach (Match fm in folderMatches)
                {
                    profile.Folders.Add(new CloudFolderEntry
                    {
                        Name = fm.Groups[1].Value,
                        OriginalPath = fm.Groups[2].Value.Replace("\\\\", "\\"),
                        CloudFolderId = fm.Groups[3].Value
                    });
                }

                dict[devName] = profile;
            }
        }
        catch {}

        return dict;
    }

    public static bool SaveDeviceBackup(GoogleDriveClient client, string deviceName, List<CloudFolderEntry> currentFolders)
    {
        var allDevices = LoadFromCloud(client);
        allDevices[deviceName] = new DeviceBackupProfile
        {
            DeviceName = deviceName,
            Updated = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
            Folders = currentFolders
        };

        var sb = new StringBuilder();
        sb.AppendLine("{");
        int devIndex = 0;
        foreach (var kvp in allDevices)
        {
            var dev = kvp.Value;
            sb.AppendFormat("  \"{0}\": {{\n", dev.DeviceName);
            sb.AppendFormat("    \"updated\": \"{0}\",\n", dev.Updated);
            sb.AppendLine("    \"folders\": [");
            for (int i = 0; i < dev.Folders.Count; i++)
            {
                var f = dev.Folders[i];
                string origEsc = f.OriginalPath.Replace("\\", "\\\\");
                sb.AppendFormat("      {{\"name\": \"{0}\", \"originalPath\": \"{1}\", \"cloudFolderId\": \"{2}\"}}", f.Name, origEsc, f.CloudFolderId);
                if (i < dev.Folders.Count - 1) sb.Append(",");
                sb.AppendLine();
            }
            sb.AppendLine("    ]");
            sb.Append("  }");
            if (devIndex < allDevices.Count - 1) sb.Append(",");
            sb.AppendLine();
            devIndex++;
        }
        sb.AppendLine("}");

        return client.SaveTextFileContent(MANIFEST_FILE_NAME, sb.ToString());
    }
}

public class SyncStateSnapshot
{
    public string BuildVersion = "v2.5.0-PROD";
    public string BuildTimestamp = "2026-11-29 19:00 IST";
    public bool IsSyncing = false;
    public bool IsPaused = false;
    public string TransferSpeedText = "0 KB/s";
    public string CurrentOpCode = "SYS-IDLE";
    public string CurrentOperationText = "All files up to date";
    public string CurrentItem = "";
    public long ItemBytesTransferred = 0;
    public long ItemTotalBytes = 0;
    public int ItemProgressPercent = 0;
    public int ProgressPercent = 100;
    public int ProcessedCount = 0;
    public int TotalCount = 0;
    public List<string> RecentActivities = new List<string>();
    public List<string> QueuedItems = new List<string>();
    public string LastUpdated = "";
}

public static class SyncStateManager
{
    private static readonly object _lock = new object();
    private static string GetStateFilePath()
    {
        return Path.Combine(AccountManager.GetAppBaseDir(), "sync_state.json");
    }

    public static bool IsPaused()
    {
        try
        {
            string stateFile = GetStateFilePath();
            if (File.Exists(stateFile))
            {
                string json = File.ReadAllText(stateFile, Encoding.UTF8);
                return json.IndexOf("\"isPaused\": true", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        catch {}
        return false;
    }

    public static bool SetPaused(bool paused)
    {
        lock (_lock)
        {
            try
            {
                var snap = LoadState();
                snap.IsPaused = paused;
                if (paused)
                {
                    snap.IsSyncing = false;
                    snap.TransferSpeedText = "0 KB/s";
                    snap.CurrentOperationText = "⏸️ Syncing Paused by User (Bandwidth saved)";
                    snap.CurrentOpCode = "SYS-PAUSED";
                }
                else
                {
                    snap.CurrentOperationText = "Resuming sync...";
                    snap.CurrentOpCode = "SYS-RESUME";
                }

                WriteSnapshot(snap);
                return true;
            }
            catch {}
            return false;
        }
    }

    public static bool TogglePause()
    {
        bool cur = IsPaused();
        SetPaused(!cur);
        return !cur;
    }

    public static void UpdateState(
        bool isSyncing, 
        string currentOp, 
        string currentItem, 
        int percent, 
        int processed, 
        int total, 
        string newActivity = null,
        string opCode = null,
        string speed = null,
        long itemTransferred = 0,
        long itemTotal = 0,
        int itemPercent = 0,
        List<string> queuedItems = null)
    {
        try
        {
            lock (_lock)
            {
                var snapshot = LoadState();

                // If paused, do not let background routines override paused state with syncing = true
                if (snapshot.IsPaused && isSyncing)
                {
                    return;
                }

                snapshot.IsSyncing = isSyncing;
                snapshot.CurrentOperationText = currentOp ?? (isSyncing ? "Syncing..." : "All files up to date");
                snapshot.CurrentItem = currentItem ?? "";
                snapshot.ProgressPercent = Math.Max(0, Math.Min(100, percent));
                snapshot.ProcessedCount = processed;
                snapshot.TotalCount = total;
                snapshot.LastUpdated = DateTime.UtcNow.ToString("HH:mm:ss 'UTC'");
                if (!string.IsNullOrEmpty(opCode)) snapshot.CurrentOpCode = opCode;
                snapshot.TransferSpeedText = !string.IsNullOrEmpty(speed) ? speed : (isSyncing ? GoogleDriveClient.GetCurrentSpeedString() : "0 KB/s");
                snapshot.ItemBytesTransferred = itemTransferred;
                snapshot.ItemTotalBytes = itemTotal;
                snapshot.ItemProgressPercent = itemPercent;
                if (queuedItems != null) snapshot.QueuedItems = queuedItems;

                if (!string.IsNullOrEmpty(newActivity))
                {
                    snapshot.RecentActivities.Insert(0, newActivity);
                    if (snapshot.RecentActivities.Count > 10)
                    {
                        snapshot.RecentActivities.RemoveAt(snapshot.RecentActivities.Count - 1);
                    }
                }

                WriteSnapshot(snapshot);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] SyncStateManager write error: " + ex.Message);
        }
    }

    private static void WriteSnapshot(SyncStateSnapshot snapshot)
    {
        try
        {
            string stateFile = GetStateFilePath();
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendFormat("  \"buildVersion\": \"{0}\",\n", EscapeJson(snapshot.BuildVersion));
            sb.AppendFormat("  \"buildTimestamp\": \"{0}\",\n", EscapeJson(snapshot.BuildTimestamp));
            sb.AppendFormat("  \"isSyncing\": {0},\n", snapshot.IsSyncing ? "true" : "false");
            sb.AppendFormat("  \"isPaused\": {0},\n", snapshot.IsPaused ? "true" : "false");
            sb.AppendFormat("  \"transferSpeedText\": \"{0}\",\n", EscapeJson(snapshot.TransferSpeedText));
            sb.AppendFormat("  \"currentOpCode\": \"{0}\",\n", EscapeJson(snapshot.CurrentOpCode));
            sb.AppendFormat("  \"currentOperationText\": \"{0}\",\n", EscapeJson(snapshot.CurrentOperationText));
            sb.AppendFormat("  \"currentItem\": \"{0}\",\n", EscapeJson(snapshot.CurrentItem));
            sb.AppendFormat("  \"itemBytesTransferred\": {0},\n", snapshot.ItemBytesTransferred);
            sb.AppendFormat("  \"itemTotalBytes\": {0},\n", snapshot.ItemTotalBytes);
            sb.AppendFormat("  \"itemProgressPercent\": {0},\n", snapshot.ItemProgressPercent);
            sb.AppendFormat("  \"progressPercent\": {0},\n", snapshot.ProgressPercent);
            sb.AppendFormat("  \"processedCount\": {0},\n", snapshot.ProcessedCount);
            sb.AppendFormat("  \"totalCount\": {0},\n", snapshot.TotalCount);
            sb.AppendFormat("  \"lastUpdated\": \"{0}\",\n", EscapeJson(snapshot.LastUpdated));
            
            sb.AppendLine("  \"recentActivities\": [");
            for (int i = 0; i < snapshot.RecentActivities.Count; i++)
            {
                sb.AppendFormat("    \"{0}\"", EscapeJson(snapshot.RecentActivities[i]));
                if (i < snapshot.RecentActivities.Count - 1) sb.Append(",");
                sb.AppendLine();
            }
            sb.AppendLine("  ],");

            sb.AppendLine("  \"queuedItems\": [");
            for (int i = 0; i < snapshot.QueuedItems.Count; i++)
            {
                sb.AppendFormat("    \"{0}\"", EscapeJson(snapshot.QueuedItems[i]));
                if (i < snapshot.QueuedItems.Count - 1) sb.Append(",");
                sb.AppendLine();
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");

            try
            {
                if (File.Exists(stateFile))
                {
                    var attr = File.GetAttributes(stateFile);
                    if ((attr & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0)
                    {
                        File.SetAttributes(stateFile, FileAttributes.Normal);
                    }
                }
            }
            catch {}

            File.WriteAllText(stateFile, sb.ToString(), Encoding.UTF8);
        }
        catch {}
    }

    public static SyncStateSnapshot LoadState()
    {
        var snap = new SyncStateSnapshot();
        try
        {
            string stateFile = GetStateFilePath();
            if (File.Exists(stateFile))
            {
                string json = File.ReadAllText(stateFile, Encoding.UTF8);
                snap.IsSyncing = json.Contains("\"isSyncing\": true");
                snap.IsPaused = json.Contains("\"isPaused\": true");
                string bVer = GoogleDriveClient.ExtractJsonValue(json, "buildVersion");
                if (!string.IsNullOrEmpty(bVer)) snap.BuildVersion = bVer;
                string bTime = GoogleDriveClient.ExtractJsonValue(json, "buildTimestamp");
                if (!string.IsNullOrEmpty(bTime)) snap.BuildTimestamp = bTime;
                string spd = GoogleDriveClient.ExtractJsonValue(json, "transferSpeedText");
                if (!string.IsNullOrEmpty(spd)) snap.TransferSpeedText = spd;
                string opc = GoogleDriveClient.ExtractJsonValue(json, "currentOpCode");
                if (!string.IsNullOrEmpty(opc)) snap.CurrentOpCode = opc;
                snap.CurrentOperationText = GoogleDriveClient.ExtractJsonValue(json, "currentOperationText");
                snap.CurrentItem = GoogleDriveClient.ExtractJsonValue(json, "currentItem");
                snap.LastUpdated = GoogleDriveClient.ExtractJsonValue(json, "lastUpdated");

                var mPct = Regex.Match(json, "\"progressPercent\"\\s*:\\s*(\\d+)");
                if (mPct.Success) { int val; if (int.TryParse(mPct.Groups[1].Value, out val)) snap.ProgressPercent = val; }

                var mProc = Regex.Match(json, "\"processedCount\"\\s*:\\s*(\\d+)");
                if (mProc.Success) { int val; if (int.TryParse(mProc.Groups[1].Value, out val)) snap.ProcessedCount = val; }

                var mTot = Regex.Match(json, "\"totalCount\"\\s*:\\s*(\\d+)");
                if (mTot.Success) { int val; if (int.TryParse(mTot.Groups[1].Value, out val)) snap.TotalCount = val; }

                var mItemTrans = Regex.Match(json, "\"itemBytesTransferred\"\\s*:\\s*(\\d+)");
                if (mItemTrans.Success) { long val; if (long.TryParse(mItemTrans.Groups[1].Value, out val)) snap.ItemBytesTransferred = val; }

                var mItemTot = Regex.Match(json, "\"itemTotalBytes\"\\s*:\\s*(\\d+)");
                if (mItemTot.Success) { long val; if (long.TryParse(mItemTot.Groups[1].Value, out val)) snap.ItemTotalBytes = val; }

                var mItemPct = Regex.Match(json, "\"itemProgressPercent\"\\s*:\\s*(\\d+)");
                if (mItemPct.Success) { int val; if (int.TryParse(mItemPct.Groups[1].Value, out val)) snap.ItemProgressPercent = val; }

                var actBlock = Regex.Match(json, "\"recentActivities\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (actBlock.Success)
                {
                    var items = Regex.Matches(actBlock.Groups[1].Value, "\"([^\"]+)\"");
                    foreach (Match m in items)
                    {
                        snap.RecentActivities.Add(m.Groups[1].Value.Replace("\\\"", "\""));
                    }
                }

                var qBlock = Regex.Match(json, "\"queuedItems\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (qBlock.Success)
                {
                    var qItems = Regex.Matches(qBlock.Groups[1].Value, "\"([^\"]+)\"");
                    foreach (Match m in qItems)
                    {
                        snap.QueuedItems.Add(m.Groups[1].Value.Replace("\\\"", "\""));
                    }
                }
            }
        }
        catch {}
        return snap;
    }

    private static string EscapeJson(string str)
    {
        if (str == null) return "";
        while (str.Contains(@"\\"))
        {
            str = str.Replace(@"\\", @"\");
        }
        return str.Replace(@"\", @"\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ");
    }
}

// ========================================================================
// MULTI-ACCOUNT PROFILE & MANAGER
// ========================================================================
public class AccountProfile
{
    public string Email { get; set; }
    public string DisplayName { get; set; }
    public string TokenFile { get; set; }
    public string SettingsFile { get; set; }
    public string ManifestFile { get; set; }
    public string SyncRoot { get; set; }
    public bool IsActive { get; set; }
    public string QuotaDisplay { get; set; }
    public int QuotaPercent { get; set; }

    public AccountProfile()
    {
        Email = "";
        DisplayName = "";
        TokenFile = "token.json";
        SettingsFile = "synced_folders.json";
        ManifestFile = "manifest.tsv";
        SyncRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Goat Drive");
        IsActive = false;
        QuotaDisplay = "";
        QuotaPercent = 0;
    }

    public string SafeFileNamePrefix()
    {
        if (string.IsNullOrEmpty(Email)) return "default";
        return Regex.Replace(Email, @"[^a-zA-Z0-9_]", "_").ToLowerInvariant();
    }
}

public class AccountManager
{
    private static readonly object _lock = new object();

    public static string GetAppBaseDir()
    {
        try
        {
            string loc = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (!string.IsNullOrEmpty(loc))
            {
                string dir = Path.GetDirectoryName(loc);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) return dir;
            }
        }
        catch {}
        return AppDomain.CurrentDomain.BaseDirectory;
    }

    private static string GetAccountsFilePath()
    {
        return Path.Combine(GetAppBaseDir(), "accounts.json");
    }

    public static List<AccountProfile> LoadAccounts()
    {
        lock (_lock)
        {
            var list = new List<AccountProfile>();
            try
            {
                string accountsFile = GetAccountsFilePath();
                if (File.Exists(accountsFile))
                {
                    string json = File.ReadAllText(accountsFile, Encoding.UTF8);
                    string activeEmail = GoogleDriveClient.ExtractJsonValue(json, "activeEmail");

                    var matches = Regex.Matches(json, @"\{[^{}]*""email""[^{}]*\}");
                    foreach (Match m in matches)
                    {
                        string block = m.Value;
                        string email = GoogleDriveClient.ExtractJsonValue(block, "email");
                        if (string.IsNullOrEmpty(email)) continue;

                        var acc = new AccountProfile
                        {
                            Email = email,
                            DisplayName = GoogleDriveClient.ExtractJsonValue(block, "displayName"),
                            TokenFile = GoogleDriveClient.ExtractJsonValue(block, "tokenFile"),
                            SettingsFile = GoogleDriveClient.ExtractJsonValue(block, "settingsFile"),
                            ManifestFile = GoogleDriveClient.ExtractJsonValue(block, "manifestFile"),
                            SyncRoot = GoogleDriveClient.ExtractJsonValue(block, "syncRoot"),
                            QuotaDisplay = GoogleDriveClient.ExtractJsonValue(block, "quotaDisplay"),
                            IsActive = (!string.IsNullOrEmpty(activeEmail) && email.Equals(activeEmail, StringComparison.OrdinalIgnoreCase))
                        };

                        var mPct = Regex.Match(block, @"""quotaPercent""\s*:\s*(\d+)");
                        if (mPct.Success) { int p; if (int.TryParse(mPct.Groups[1].Value, out p)) acc.QuotaPercent = p; }

                        if (string.IsNullOrEmpty(acc.DisplayName)) acc.DisplayName = email;
                        if (string.IsNullOrEmpty(acc.TokenFile)) acc.TokenFile = "token_" + acc.SafeFileNamePrefix() + ".json";
                        if (string.IsNullOrEmpty(acc.SettingsFile)) acc.SettingsFile = "synced_folders_" + acc.SafeFileNamePrefix() + ".json";
                        if (string.IsNullOrEmpty(acc.ManifestFile)) acc.ManifestFile = "manifest_" + acc.SafeFileNamePrefix() + ".tsv";
                        if (string.IsNullOrEmpty(acc.SyncRoot)) acc.SyncRoot = GetDefaultSyncRoot(acc.Email);

                        list.Add(acc);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[-] AccountManager.LoadAccounts error: " + ex.Message);
            }

            if (list.Count == 0)
            {
                list = AutoSeedPrimaryAccount();
            }

            if (list.Count > 0 && !list.Exists(a => a.IsActive))
            {
                list[0].IsActive = true;
            }

            return list;
        }
    }

    private static List<AccountProfile> AutoSeedPrimaryAccount()
    {
        var list = new List<AccountProfile>();
        string baseDir = GetAppBaseDir();
        string tokenPath = Path.Combine(baseDir, "token.json");

        string email = "mohitharjani79@gmail.com";
        string name = "Mohit Harjani";

        if (File.Exists(tokenPath))
        {
            try
            {
                var client = new GoogleDriveClient(tokenPath);
                string token = client.GetValidToken();
                if (!string.IsNullOrEmpty(token))
                {
                    var req = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/about?fields=user");
                    req.Method = "GET";
                    req.Headers["Authorization"] = "Bearer " + token;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var reader = new StreamReader(resp.GetResponseStream()))
                    {
                        string rJson = reader.ReadToEnd();
                        string apiEmail = GoogleDriveClient.ExtractJsonValue(rJson, "emailAddress");
                        string apiName = GoogleDriveClient.ExtractJsonValue(rJson, "displayName");
                        if (!string.IsNullOrEmpty(apiEmail)) email = apiEmail;
                        if (!string.IsNullOrEmpty(apiName)) name = apiName;
                    }
                }
            }
            catch {}
        }

        var primary = new AccountProfile
        {
            Email = email,
            DisplayName = name,
            IsActive = true
        };

        string prefix = primary.SafeFileNamePrefix();
        primary.TokenFile = "token_" + prefix + ".json";
        primary.SettingsFile = "synced_folders_" + prefix + ".json";
        primary.ManifestFile = "manifest_" + prefix + ".tsv";
        primary.SyncRoot = GetDefaultSyncRoot(primary.Email);

        string accTokenPath = Path.Combine(baseDir, primary.TokenFile);
        if (File.Exists(tokenPath) && !File.Exists(accTokenPath))
        {
            try { File.Copy(tokenPath, accTokenPath, true); } catch {}
        }

        string oldSettings = Path.Combine(baseDir, "synced_folders.json");
        string accSettings = Path.Combine(baseDir, primary.SettingsFile);
        if (File.Exists(oldSettings) && !File.Exists(accSettings))
        {
            try { File.Copy(oldSettings, accSettings, true); } catch {}
        }

        string oldManifest = Path.Combine(baseDir, "manifest.tsv");
        string accManifest = Path.Combine(baseDir, primary.ManifestFile);
        if (File.Exists(oldManifest) && !File.Exists(accManifest))
        {
            try { File.Copy(oldManifest, accManifest, true); } catch {}
        }

        list.Add(primary);
        SaveAccounts(list);
        return list;
    }

    public static void SaveAccounts(List<AccountProfile> list)
    {
        lock (_lock)
        {
            try
            {
                string activeEmail = "";
                var active = list.Find(a => a.IsActive);
                if (active != null) activeEmail = active.Email;
                else if (list.Count > 0) { list[0].IsActive = true; activeEmail = list[0].Email; }

                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendFormat("  \"activeEmail\": \"{0}\",\n", EscapeJson(activeEmail));
                sb.AppendLine("  \"accounts\": [");
                for (int i = 0; i < list.Count; i++)
                {
                    var a = list[i];
                    sb.AppendLine("    {");
                    sb.AppendFormat("      \"email\": \"{0}\",\n", EscapeJson(a.Email));
                    sb.AppendFormat("      \"displayName\": \"{0}\",\n", EscapeJson(a.DisplayName));
                    sb.AppendFormat("      \"tokenFile\": \"{0}\",\n", EscapeJson(a.TokenFile));
                    sb.AppendFormat("      \"settingsFile\": \"{0}\",\n", EscapeJson(a.SettingsFile));
                    sb.AppendFormat("      \"manifestFile\": \"{0}\",\n", EscapeJson(a.ManifestFile));
                    sb.AppendFormat("      \"syncRoot\": \"{0}\",\n", EscapeJson(a.SyncRoot));
                    sb.AppendFormat("      \"quotaDisplay\": \"{0}\",\n", EscapeJson(a.QuotaDisplay));
                    sb.AppendFormat("      \"quotaPercent\": {0},\n", a.QuotaPercent);
                    sb.AppendFormat("      \"isActive\": {0}\n", a.IsActive ? "true" : "false");
                    sb.Append("    }");
                    if (i < list.Count - 1) sb.Append(",");
                    sb.AppendLine();
                }
                sb.AppendLine("  ]");
                sb.AppendLine("}");

                File.WriteAllText(GetAccountsFilePath(), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[-] AccountManager.SaveAccounts error: " + ex.Message);
            }
        }
    }

    public static AccountProfile GetActiveAccount()
    {
        var accounts = LoadAccounts();
        var active = accounts.Find(a => a.IsActive);
        if (active != null) return active;
        if (accounts.Count > 0) return accounts[0];
        return new AccountProfile { Email = "mohitharjani79@gmail.com", DisplayName = "Mohit Harjani", IsActive = true };
    }

    public static bool SwitchActiveAccount(string email)
    {
        lock (_lock)
        {
            var accounts = LoadAccounts();
            var target = accounts.Find(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (target == null) return false;

            var currentActive = accounts.Find(a => a.IsActive);
            string baseDir = GetAppBaseDir();
            if (currentActive != null)
            {
                string activeToken = Path.Combine(baseDir, "token.json");
                string accToken = Path.Combine(baseDir, currentActive.TokenFile);
                if (File.Exists(activeToken)) { try { File.Copy(activeToken, accToken, true); } catch {} }

                string activeSettings = Path.Combine(baseDir, "synced_folders.json");
                string accSettings = Path.Combine(baseDir, currentActive.SettingsFile);
                if (File.Exists(activeSettings)) { try { File.Copy(activeSettings, accSettings, true); } catch {} }

                string activeManifest = Path.Combine(baseDir, "manifest.tsv");
                string accManifest = Path.Combine(baseDir, currentActive.ManifestFile);
                if (File.Exists(activeManifest)) { try { File.Copy(activeManifest, accManifest, true); } catch {} }

                currentActive.IsActive = false;
            }

            target.IsActive = true;

            string targetToken = Path.Combine(baseDir, target.TokenFile);
            string stdToken = Path.Combine(baseDir, "token.json");
            if (File.Exists(targetToken)) { try { File.Copy(targetToken, stdToken, true); } catch {} }

            string targetSettings = Path.Combine(baseDir, target.SettingsFile);
            string stdSettings = Path.Combine(baseDir, "synced_folders.json");
            if (File.Exists(targetSettings)) { try { File.Copy(targetSettings, stdSettings, true); } catch {} }
            else
            {
                string def = "{\n  \"desktop\": false,\n  \"documents\": false,\n  \"pictures\": false,\n  \"customFolders\": []\n}";
                try { File.WriteAllText(targetSettings, def, Encoding.UTF8); File.WriteAllText(stdSettings, def, Encoding.UTF8); } catch {}
            }

            string targetManifest = Path.Combine(baseDir, target.ManifestFile);
            string stdManifest = Path.Combine(baseDir, "manifest.tsv");
            if (File.Exists(targetManifest)) { try { File.Copy(targetManifest, stdManifest, true); } catch {} }
            else
            {
                try
                {
                    File.WriteAllText(targetManifest, "LocalRelPath\tCloudFileId\tMd5Checksum\tFileSize\tLastModifiedUtc\tStatus\n", Encoding.UTF8);
                    File.WriteAllText(stdManifest, "LocalRelPath\tCloudFileId\tMd5Checksum\tFileSize\tLastModifiedUtc\tStatus\n", Encoding.UTF8);
                }
                catch {}
            }

            SaveAccounts(accounts);
            return true;
        }
    }

    public static bool AddAccount(string email, string displayName, string tokenJsonContent, string customSyncRoot = null)
    {
        lock (_lock)
        {
            var accounts = LoadAccounts();
            var existing = accounts.Find(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            string baseDir = GetAppBaseDir();

            if (existing != null)
            {
                existing.DisplayName = string.IsNullOrEmpty(displayName) ? existing.DisplayName : displayName;
                File.WriteAllText(Path.Combine(baseDir, existing.TokenFile), tokenJsonContent, Encoding.UTF8);
                SaveAccounts(accounts);
                return true;
            }

            var newProfile = new AccountProfile
            {
                Email = email,
                DisplayName = string.IsNullOrEmpty(displayName) ? email : displayName,
                IsActive = false
            };
            string prefix = newProfile.SafeFileNamePrefix();
            newProfile.TokenFile = "token_" + prefix + ".json";
            newProfile.SettingsFile = "synced_folders_" + prefix + ".json";
            newProfile.ManifestFile = "manifest_" + prefix + ".tsv";
            newProfile.SyncRoot = !string.IsNullOrEmpty(customSyncRoot) ? customSyncRoot : GetDefaultSyncRoot(newProfile.Email);

            File.WriteAllText(Path.Combine(baseDir, newProfile.TokenFile), tokenJsonContent, Encoding.UTF8);

            string defSettings = "{\n  \"desktop\": false,\n  \"documents\": false,\n  \"pictures\": false,\n  \"customFolders\": []\n}";
            File.WriteAllText(Path.Combine(baseDir, newProfile.SettingsFile), defSettings, Encoding.UTF8);
            File.WriteAllText(Path.Combine(baseDir, newProfile.ManifestFile), "LocalRelPath\tCloudFileId\tMd5Checksum\tFileSize\tLastModifiedUtc\tStatus\n", Encoding.UTF8);

            accounts.Add(newProfile);
            SaveAccounts(accounts);
            RegisterAllExplorerDrives();
            return true;
        }
    }

    public static bool RemoveAccount(string email)
    {
        lock (_lock)
        {
            var accounts = LoadAccounts();
            if (accounts.Count <= 1) return false;
            var target = accounts.Find(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (target == null) return false;
            if (target.IsActive)
            {
                var another = accounts.Find(a => !a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
                if (another != null) SwitchActiveAccount(another.Email);
            }

            accounts.RemoveAll(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            SaveAccounts(accounts);
            UnregisterExplorerDrive(email);
            RegisterAllExplorerDrives();
            return true;
        }
    }

    public static void UpdateAccountQuota(string email, string quotaDisplay, int quotaPercent)
    {
        lock (_lock)
        {
            var accounts = LoadAccounts();
            var target = accounts.Find(a => a.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            if (target != null)
            {
                target.QuotaDisplay = quotaDisplay;
                target.QuotaPercent = quotaPercent;
                SaveAccounts(accounts);
            }
        }
    }

    public static string GetAccountClsid(string email)
    {
        if (string.IsNullOrEmpty(email)) return "{7B89745C-46C1-4D69-8089-B6E7DDF0C782}";
        using (var md5 = MD5.Create())
        {
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(email.ToLowerInvariant().Trim()));
            var sb = new StringBuilder();
            for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("X2"));
            string h = sb.ToString();
            return string.Format("{{{0}-{1}-{2}-{3}-{4}}}",
                h.Substring(0, 8),
                h.Substring(8, 4),
                h.Substring(12, 4),
                h.Substring(16, 4),
                h.Substring(20, 12));
        }
    }

    public static string GetDefaultSyncRoot(string email)
    {
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(email)) return Path.Combine(userHome, "Goat Drive");
        return Path.Combine(userHome, "Goat Drive (" + email.Trim() + ")");
    }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);

    private const int SHCNE_ASSOCCHANGED = 0x08000000;
    private const string SHELL_FOLDER_SHORTCUT_CLSID = "{0E5AAE11-A475-4c5b-AB00-C66DE400274E}";

    public static void RegisterAllExplorerDrives()
    {
        try
        {
            var accounts = LoadAccounts();
            string baseDir = GetAppBaseDir();
            string iconPath = Path.Combine(baseDir, "goat.ico");

            // Clean up legacy single-drive CLSID from NameSpace
            try
            {
                using (var nsKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace", true))
                {
                    if (nsKey != null) nsKey.DeleteSubKeyTree("{7B89745C-46C1-4D69-8089-B6E7DDF0C782}", false);
                }
            }
            catch {}

            foreach (var acc in accounts)
            {
                if (string.IsNullOrEmpty(acc.Email)) continue;

                string clsid = GetAccountClsid(acc.Email);
                string syncRoot = acc.SyncRoot;
                if (string.IsNullOrEmpty(syncRoot))
                {
                    syncRoot = GetDefaultSyncRoot(acc.Email);
                    acc.SyncRoot = syncRoot;
                }

                if (!Directory.Exists(syncRoot))
                {
                    try { Directory.CreateDirectory(syncRoot); } catch {}
                }

                string displayName = "Goat Drive (" + acc.Email + ")";
                string clsidSubKey = @"Software\Classes\CLSID\" + clsid;

                // 1. Base CLSID Key
                using (var k = Registry.CurrentUser.CreateSubKey(clsidSubKey))
                {
                    if (k != null)
                    {
                        k.SetValue("", displayName, RegistryValueKind.String);
                        k.SetValue("System.IsPinnedToNameSpaceTree", 1, RegistryValueKind.DWord);
                        k.SetValue("SortOrderIndex", 66, RegistryValueKind.DWord);
                    }
                }

                // 2. DefaultIcon
                using (var k = Registry.CurrentUser.CreateSubKey(clsidSubKey + @"\DefaultIcon"))
                {
                    if (k != null && File.Exists(iconPath))
                    {
                        k.SetValue("", iconPath + ",0", RegistryValueKind.String);
                    }
                }

                // 3. InProcServer32
                using (var k = Registry.CurrentUser.CreateSubKey(clsidSubKey + @"\InProcServer32"))
                {
                    if (k != null)
                    {
                        k.SetValue("", @"%SystemRoot%\system32\shell32.dll", RegistryValueKind.ExpandString);
                    }
                }

                // 4. Instance Definition
                using (var k = Registry.CurrentUser.CreateSubKey(clsidSubKey + @"\Instance"))
                {
                    if (k != null)
                    {
                        k.SetValue("CLSID", SHELL_FOLDER_SHORTCUT_CLSID, RegistryValueKind.String);
                    }
                }
                using (var k = Registry.CurrentUser.CreateSubKey(clsidSubKey + @"\Instance\InitPropertyBag"))
                {
                    if (k != null)
                    {
                        k.SetValue("Attributes", 17, RegistryValueKind.DWord);
                        k.SetValue("TargetFolderPath", syncRoot, RegistryValueKind.ExpandString);
                    }
                }

                // 5. ShellFolder Flags
                using (var k = Registry.CurrentUser.CreateSubKey(clsidSubKey + @"\ShellFolder"))
                {
                    if (k != null)
                    {
                        k.SetValue("Attributes", unchecked((int)0xF080004D), RegistryValueKind.DWord);
                        k.SetValue("FolderValueFlags", 40, RegistryValueKind.DWord);
                    }
                }

                // 6. Pin to Explorer Desktop NameSpace
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\" + clsid))
                {
                    if (k != null)
                    {
                        k.SetValue("", displayName, RegistryValueKind.String);
                    }
                }

                // 7. Hide on Desktop icon area (sidebar only)
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel"))
                {
                    if (k != null)
                    {
                        k.SetValue(clsid, 1, RegistryValueKind.DWord);
                    }
                }

                // 8. Storage Provider Registration
                string syncEngineSubKey = @"Software\SyncEngines\Providers\GoatDrive\" + acc.SafeFileNamePrefix();
                using (var k = Registry.CurrentUser.CreateSubKey(syncEngineSubKey))
                {
                    if (k != null)
                    {
                        k.SetValue("DisplayNameResource", displayName, RegistryValueKind.String);
                        if (File.Exists(iconPath)) k.SetValue("IconResource", iconPath + ",0", RegistryValueKind.String);
                        k.SetValue("Version", "1", RegistryValueKind.String);
                    }
                }
                using (var k = Registry.CurrentUser.CreateSubKey(syncEngineSubKey + @"\Personal"))
                {
                    if (k != null)
                    {
                        k.SetValue("MountPoint", syncRoot, RegistryValueKind.String);
                        k.SetValue("LibraryType", "personal", RegistryValueKind.String);
                    }
                }
            }

            SaveAccounts(accounts);

            try
            {
                SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch {}
        }
        catch (Exception ex)
        {
            Console.WriteLine("[-] RegisterAllExplorerDrives error: " + ex.Message);
        }
    }

    public static void UnregisterExplorerDrive(string email)
    {
        try
        {
            string clsid = GetAccountClsid(email);
            using (var nsKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace", true))
            {
                if (nsKey != null) nsKey.DeleteSubKeyTree(clsid, false);
            }
            using (var clsidKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID", true))
            {
                if (clsidKey != null) clsidKey.DeleteSubKeyTree(clsid, false);
            }
            try
            {
                SHChangeNotify(SHCNE_ASSOCCHANGED, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch {}
        }
        catch {}
    }

    private static string EscapeJson(string str)
    {
        if (str == null) return "";
        while (str.Contains(@"\\"))
        {
            str = str.Replace(@"\\", @"\");
        }
        return str.Replace(@"\", @"\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ");
    }
}
