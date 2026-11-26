using System;
using System.IO;
using System.Text;
using System.Net;
using System.Text.RegularExpressions;

public class TestGDriveDownload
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

        Console.WriteLine("[*] Refreshing Google Drive Token in C#...");
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12

        var req = (HttpWebRequest)WebRequest.Create("https://oauth2.googleapis.com/token");
        req.Method = "POST";
        req.ContentType = "application/x-www-form-urlencoded";

        string body = string.Format("client_id={0}&client_secret={1}&refresh_token={2}&grant_type=refresh_token",
            Uri.EscapeDataString(clientId),
            Uri.EscapeDataString(clientSecret),
            Uri.EscapeDataString(refreshToken));

        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        req.ContentLength = bodyBytes.Length;
        using (var stream = req.GetRequestStream())
        {
            stream.Write(bodyBytes, 0, bodyBytes.Length);
        }

        string accessToken = "";
        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var reader = new StreamReader(resp.GetResponseStream()))
        {
            string resJson = reader.ReadToEnd();
            accessToken = ExtractJsonValue(resJson, "access_token");
        }

        Console.WriteLine("[+] Got access token! Length: " + accessToken.Length);

        // Download CBSE Results 2024.pdf
        string fileId = "1Ht3xXoGf3_TpBsmcur-IJQ9CPNJsb_B3";
        Console.WriteLine("[*] Downloading fileId: " + fileId);

        var getReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/files/" + fileId + "?alt=media");
        getReq.Method = "GET";
        getReq.Headers["Authorization"] = "Bearer " + accessToken;

        byte[] data;
        using (var resp = (HttpWebResponse)getReq.GetResponse())
        using (var ms = new MemoryStream())
        {
            resp.GetResponseStream().CopyTo(ms);
            data = ms.ToArray();
        }

        Console.WriteLine("[+] Downloaded " + data.Length + " bytes!");
        string header = Encoding.ASCII.GetString(data, 0, Math.Min(10, data.Length));
        Console.WriteLine("[+] Header: " + header);
    }
}
