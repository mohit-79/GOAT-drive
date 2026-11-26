using System;
using System.IO;
using System.Net;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;

public class GoatTray : Form
{
    private bool _allowVisible = false;
    private NotifyIcon _trayIcon;
    private ContextMenuStrip _trayMenu;
    private string _syncRoot;
    private System.Windows.Forms.Timer _pollTimer;

    private Label _lblName;
    private Label _lblEmail;
    private Label _lblQuota;
    private ProgressBar _quotaBar;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public GoatTray()
    {
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _syncRoot = Path.Combine(userHome, "Goat Drive");

        InitializeComponent();
        EnsureDaemonRunning();
        LoadAccountInfoAsync();

        _pollTimer = new System.Windows.Forms.Timer();
        _pollTimer.Interval = 45000;
        _pollTimer.Tick += (s, e) => LoadAccountInfoAsync();
        _pollTimer.Start();
    }

    protected override void SetVisibleCore(bool value)
    {
        base.SetVisibleCore(_allowVisible ? value : false);
    }

    private void InitializeComponent()
    {
        this.Text = "Goat Drive";
        this.FormBorderStyle = FormBorderStyle.None;
        this.StartPosition = FormStartPosition.Manual;
        this.ShowInTaskbar = false;
        this.Size = new Size(360, 410);
        this.BackColor = Color.FromArgb(32, 33, 36);
        this.ForeColor = Color.White;
        this.TopMost = true;

        // Tray Menu
        _trayMenu = new ContextMenuStrip();
        _trayMenu.BackColor = Color.FromArgb(40, 42, 45);
        _trayMenu.ForeColor = Color.White;
        _trayMenu.RenderMode = ToolStripRenderMode.System;

        _trayMenu.Items.Add("📁 Open Goat Drive", null, (s, e) => OpenGoatFolder());
        _trayMenu.Items.Add("🌐 Open Google Drive Web", null, (s, e) => OpenWebDrive());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("📊 Account & Quota", null, (s, e) => ToggleFlyout());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("❌ Exit Goat Drive", null, (s, e) => ExitApplication());

        // Tray Icon
        string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "goat.ico");
        Icon appIcon = File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;

        _trayIcon = new NotifyIcon();
        _trayIcon.Text = "Goat Drive - Up to date (Mohit Harjani)";
        _trayIcon.Icon = appIcon;
        _trayIcon.ContextMenuStrip = _trayMenu;
        _trayIcon.Visible = true;
        _trayIcon.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ToggleFlyout();
            }
        };

        // 1. Header
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 65,
            BackColor = Color.FromArgb(24, 25, 27)
        };

        var lblTitle = new Label
        {
            Text = "🐐 Goat Drive",
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(16, 10)
        };

        var lblStatus = new Label
        {
            Text = "● Synced with Google Drive",
            Font = new Font("Segoe UI", 9, FontStyle.Regular),
            ForeColor = Color.FromArgb(52, 168, 83),
            AutoSize = true,
            Location = new Point(18, 38)
        };

        header.Controls.Add(lblTitle);
        header.Controls.Add(lblStatus);
        this.Controls.Add(header);

        // 2. Account Card
        var accountCard = new Panel
        {
            Location = new Point(15, 80),
            Size = new Size(330, 72),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        _lblName = new Label
        {
            Text = "Mohit Harjani",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(12, 12)
        };

        _lblEmail = new Label
        {
            Text = "mohitharjani79@gmail.com",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(170, 175, 180),
            AutoSize = true,
            Location = new Point(12, 38)
        };

        accountCard.Controls.Add(_lblName);
        accountCard.Controls.Add(_lblEmail);
        this.Controls.Add(accountCard);

        // 3. Storage Quota Card
        var quotaCard = new Panel
        {
            Location = new Point(15, 165),
            Size = new Size(330, 92),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        var lblQuotaHeader = new Label
        {
            Text = "Cloud Storage (Google Drive)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(200, 205, 210),
            AutoSize = true,
            Location = new Point(12, 10)
        };

        _lblQuota = new Label
        {
            Text = "22.7 GB of 400 GB used (5.7%)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(220, 225, 230),
            AutoSize = true,
            Location = new Point(12, 32)
        };

        _quotaBar = new ProgressBar
        {
            Location = new Point(12, 56),
            Size = new Size(306, 16),
            Value = 6,
            Maximum = 100
        };

        quotaCard.Controls.Add(lblQuotaHeader);
        quotaCard.Controls.Add(_lblQuota);
        quotaCard.Controls.Add(_quotaBar);
        this.Controls.Add(quotaCard);

        // 4. Quick Action Buttons
        var btnOpenFolder = CreateButton("📁 Open Folder", new Point(15, 272), new Size(160, 42), Color.FromArgb(55, 58, 62));
        btnOpenFolder.Click += (s, e) =>
        {
            HideFlyout();
            OpenGoatFolder();
        };
        this.Controls.Add(btnOpenFolder);

        var btnOpenWeb = CreateButton("🌐 Web View", new Point(185, 272), new Size(160, 42), Color.FromArgb(55, 58, 62));
        btnOpenWeb.Click += (s, e) =>
        {
            HideFlyout();
            OpenWebDrive();
        };
        this.Controls.Add(btnOpenWeb);

        var btnRefresh = CreateButton("🔄 Refresh Quota", new Point(15, 324), new Size(160, 38), Color.FromArgb(42, 45, 48));
        btnRefresh.Click += (s, e) => LoadAccountInfoAsync();
        this.Controls.Add(btnRefresh);

        var btnClose = CreateButton("Close", new Point(185, 324), new Size(160, 38), Color.FromArgb(42, 45, 48));
        btnClose.Click += (s, e) => HideFlyout();
        this.Controls.Add(btnClose);

        // Close on losing focus
        this.Deactivate += (s, e) => { HideFlyout(); };
    }

    private Button CreateButton(string text, Point loc, Size size, Color bg)
    {
        var btn = new Button
        {
            Text = text,
            Location = loc,
            Size = size,
            BackColor = bg,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    public void ToggleFlyout()
    {
        if (this.Visible)
        {
            HideFlyout();
        }
        else
        {
            ShowFlyout();
        }
    }

    public void ShowFlyout()
    {
        var workingArea = Screen.PrimaryScreen.WorkingArea;
        this.Location = new Point(workingArea.Right - this.Width - 16, workingArea.Bottom - this.Height - 16);
        _allowVisible = true;
        SetVisibleCore(true);
        this.Activate();
        SetForegroundWindow(this.Handle);
    }

    public void HideFlyout()
    {
        _allowVisible = false;
        SetVisibleCore(false);
    }

    private void OpenGoatFolder()
    {
        try { if (Directory.Exists(_syncRoot)) Process.Start("explorer.exe", _syncRoot); } catch {}
    }

    private void OpenWebDrive()
    {
        try { Process.Start("https://drive.google.com"); } catch {}
    }

    private void EnsureDaemonRunning()
    {
        try
        {
            var running = Process.GetProcessesByName("GoatDaemon");
            if (running.Length == 0)
            {
                string daemonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GoatDaemon.exe");
                if (File.Exists(daemonPath))
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = daemonPath,
                        CreateNoWindow = true,
                        UseShellExecute = false,
                        WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
                    };
                    Process.Start(psi);
                }
            }
        }
        catch {}
    }

    public void LoadAccountInfoAsync()
    {
        ThreadPool.QueueUserWorkItem((state) =>
        {
            try
            {
                string tokenPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.json");
                if (!File.Exists(tokenPath)) return;

                string json = File.ReadAllText(tokenPath);
                string clientId = ExtractJson(json, "client_id");
                string clientSecret = ExtractJson(json, "client_secret");
                string refreshToken = ExtractJson(json, "refresh_token");

                if (string.IsNullOrEmpty(refreshToken)) return;

                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // Tls12
                var req = (HttpWebRequest)WebRequest.Create("https://oauth2.googleapis.com/token");
                req.Method = "POST";
                req.ContentType = "application/x-www-form-urlencoded";

                string postData = string.Format(
                    "client_id={0}&client_secret={1}&refresh_token={2}&grant_type=refresh_token",
                    Uri.EscapeDataString(clientId),
                    Uri.EscapeDataString(clientSecret),
                    Uri.EscapeDataString(refreshToken)
                );
                byte[] dataBytes = Encoding.UTF8.GetBytes(postData);
                req.ContentLength = dataBytes.Length;
                using (var s = req.GetRequestStream()) { s.Write(dataBytes, 0, dataBytes.Length); }

                string accessToken = "";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var r = new StreamReader(resp.GetResponseStream()))
                {
                    accessToken = ExtractJson(r.ReadToEnd(), "access_token");
                }

                if (string.IsNullOrEmpty(accessToken)) return;

                var aboutReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/about?fields=user,storageQuota");
                aboutReq.Method = "GET";
                aboutReq.Headers["Authorization"] = "Bearer " + accessToken;

                using (var aboutResp = (HttpWebResponse)aboutReq.GetResponse())
                using (var r = new StreamReader(aboutResp.GetResponseStream()))
                {
                    string aboutJson = r.ReadToEnd();
                    string name = ExtractJson(aboutJson, "displayName");
                    string email = ExtractJson(aboutJson, "emailAddress");
                    string limitStr = ExtractJson(aboutJson, "limit");
                    string usageStr = ExtractJson(aboutJson, "usage");

                    long limit = 0, usage = 0;
                    long.TryParse(limitStr, out limit);
                    long.TryParse(usageStr, out usage);

                    MethodInvoker updateAction = delegate
                    {
                        if (!string.IsNullOrEmpty(name)) _lblName.Text = name;
                        if (!string.IsNullOrEmpty(email)) _lblEmail.Text = email;

                        if (limit > 0)
                        {
                            double usedGb = (double)usage / (1024 * 1024 * 1024);
                            double limitGb = (double)limit / (1024 * 1024 * 1024);
                            int pct = (int)((usedGb / limitGb) * 100);

                            _lblQuota.Text = string.Format("{0:0.1} GB of {1:0.0} GB used ({2}%)", usedGb, limitGb, pct);
                            _quotaBar.Value = Math.Min(100, Math.Max(0, pct));
                        }
                    };

                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke(updateAction);
                    }
                    else
                    {
                        updateAction();
                    }
                }
            }
            catch {}
        });
    }

    private string ExtractJson(string json, string key)
    {
        string pattern = "\"" + key + "\"\\s*:\\s*\"?([^,\"}]+)\"?";
        var match = System.Text.RegularExpressions.Regex.Match(json, pattern);
        return match.Success ? match.Groups[1].Value.Trim() : "";
    }

    private void ExitApplication()
    {
        _trayIcon.Visible = false;
        try
        {
            var procs = Process.GetProcessesByName("GoatDaemon");
            foreach (var p in procs)
            {
                try { p.Kill(); } catch {}
            }
        }
        catch {}

        Application.Exit();
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [STAThread]
    public static void Main()
    {
        var consoleHwnd = GetConsoleWindow();
        if (consoleHwnd != IntPtr.Zero)
        {
            ShowWindow(consoleHwnd, 0); // SW_HIDE
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new GoatTray());
    }
}
