using System;
using System.IO;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;

public class TestGDriveUpload
{
    private static string ExtractJsonValue(string json, string key)
    {
        var match = Regex.Match(json, "\"" + key + "\":\\s*\"([^\"]+)\"");
        return match.Success ? match.Groups[1].Value : "";
    }

    public static void Main()
    {
        string tokenJsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.json");
        string json = File.ReadAllText(tokenJsonPath);
        string clientId = ExtractJsonValue(json, "client_id");
        string clientSecret = ExtractJsonValue(json, "client_secret");
        string refreshToken = ExtractJsonValue(json, "refresh_token");

        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12

        // 1. Get access token
        Console.WriteLine("[*] Getting access token...");
        var req = (HttpWebRequest)WebRequest.Create("https://oauth2.googleapis.com/token");
        req.Method = "POST";
        req.ContentType = "application/x-www-form-urlencoded";

        string body = string.Format("client_id={0}&client_secret={1}&refresh_token={2}&grant_type=refresh_token",
            Uri.EscapeDataString(clientId),
            Uri.EscapeDataString(clientSecret),
            Uri.EscapeDataString(refreshToken));

        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        req.ContentLength = bodyBytes.Length;
        using (var s = req.GetRequestStream()) { s.Write(bodyBytes, 0, bodyBytes.Length); }

        string accessToken = "";
        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var reader = new StreamReader(resp.GetResponseStream()))
        {
            string resJson = reader.ReadToEnd();
            accessToken = ExtractJsonValue(resJson, "access_token");
        }

        Console.WriteLine("[+] Got Access Token!");

        // 2. Create test folder
        Console.WriteLine("[*] Creating folder 'GoatUploadTest' on Google Drive...");
        var folderReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/files");
        folderReq.Method = "POST";
        folderReq.ContentType = "application/json; charset=UTF-8";
        folderReq.Headers["Authorization"] = "Bearer " + accessToken;

        string folderBody = "{\"name\":\"GoatUploadTest\",\"mimeType\":\"application/vnd.google-apps.folder\"}";
        byte[] folderBytes = Encoding.UTF8.GetBytes(folderBody);
        folderReq.ContentLength = folderBytes.Length;
        using (var s = folderReq.GetRequestStream()) { s.Write(folderBytes, 0, folderBytes.Length); }

        string folderId = "";
        using (var resp = (HttpWebResponse)folderReq.GetResponse())
        using (var reader = new StreamReader(resp.GetResponseStream()))
        {
            string res = reader.ReadToEnd();
            folderId = ExtractJsonValue(res, "id");
        }

        Console.WriteLine("[SUCCESS] Folder created on Google Drive! ID: " + folderId);

        // 3. Upload test file into folder
        Console.WriteLine("[*] Uploading 'goat_test.txt' into 'GoatUploadTest'...");
        var initReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/upload/drive/v3/files?uploadType=resumable");
        initReq.Method = "POST";
        initReq.Headers["Authorization"] = "Bearer " + accessToken;
        initReq.ContentType = "application/json; charset=UTF-8";

        string metadata = "{\"name\":\"goat_test.txt\",\"parents\":[\"" + folderId + "\"]}";
        byte[] metaBytes = Encoding.UTF8.GetBytes(metadata);
        initReq.ContentLength = metaBytes.Length;
        using (var s = initReq.GetRequestStream()) { s.Write(metaBytes, 0, metaBytes.Length); }

        string uploadUri = "";
        using (var resp = (HttpWebResponse)initReq.GetResponse())
        {
            uploadUri = resp.Headers["Location"];
        }

        Console.WriteLine("[+] Initiated Resumable Upload session!");

        byte[] fileData = Encoding.UTF8.GetBytes("🐐 Hello from Goat Drive Native Resumable Upload!");
        var putReq = (HttpWebRequest)WebRequest.Create(uploadUri);
        putReq.Method = "PUT";
        putReq.ContentLength = fileData.Length;
        using (var s = putReq.GetRequestStream())
        {
            s.Write(fileData, 0, fileData.Length);
        }

        string fileId = "";
        using (var resp = (HttpWebResponse)putReq.GetResponse())
        using (var reader = new StreamReader(resp.GetResponseStream()))
        {
            string res = reader.ReadToEnd();
            fileId = ExtractJsonValue(res, "id");
        }

        Console.WriteLine("[SUCCESS] File uploaded to Google Drive! FileID: " + fileId);
    }
}
