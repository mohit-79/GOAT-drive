using System;
using System.IO;
using System.Net;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

public static class AutoStartHelper
{
    private const string RUN_KEY = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string APP_NAME = "GoatDrive";

    public static bool IsEnabled()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RUN_KEY, false))
            {
                if (key == null) return false;
                object val = key.GetValue(APP_NAME);
                return val != null;
            }
        }
        catch { return false; }
    }

    public static void SetEnabled(bool enable)
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RUN_KEY, true))
            {
                if (key == null) return;
                if (enable)
                {
                    string exePath = Application.ExecutablePath;
                    key.SetValue(APP_NAME, "\"" + exePath + "\"");
                }
                else
                {
                    key.DeleteValue(APP_NAME, false);
                }
            }
        }
        catch {}
    }
}

public class GoatTray : Form
{
    private bool _allowVisible = false;
    private NotifyIcon _trayIcon;
    private ContextMenuStrip _trayMenu;
    private ToolStripMenuItem _menuAutoStart;
    private CheckBox _chkAutoStart;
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
        this.Size = new Size(360, 480);
        this.BackColor = Color.FromArgb(32, 33, 36);
        this.ForeColor = Color.White;
        this.TopMost = true;

        // Auto-start Menu Item
        _menuAutoStart = new ToolStripMenuItem("🚀 Start on Windows Sign-in");
        _menuAutoStart.CheckOnClick = true;
        _menuAutoStart.Checked = AutoStartHelper.IsEnabled();
        _menuAutoStart.CheckedChanged += (s, e) =>
        {
            AutoStartHelper.SetEnabled(_menuAutoStart.Checked);
            if (_chkAutoStart != null && _chkAutoStart.Checked != _menuAutoStart.Checked)
            {
                _chkAutoStart.Checked = _menuAutoStart.Checked;
            }
        };

        // Tray Menu
        _trayMenu = new ContextMenuStrip();
        _trayMenu.BackColor = Color.FromArgb(40, 42, 45);
        _trayMenu.ForeColor = Color.White;
        _trayMenu.RenderMode = ToolStripRenderMode.System;

        _trayMenu.Items.Add("📁 Open Goat Drive", null, (s, e) => OpenGoatFolder());
        _trayMenu.Items.Add("🌐 Open Google Drive Web", null, (s, e) => OpenWebDrive());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("⚙️ Choose Folders to Sync...", null, (s, e) => ShowFolderSyncDialog());
        _trayMenu.Items.Add("📊 Account & Storage Quota", null, (s, e) => ToggleFlyout());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_menuAutoStart);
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

        // 4. Action Buttons
        var btnOpenFolder = CreateButton("📁 Open Folder", new Point(15, 270), new Size(160, 38), Color.FromArgb(55, 58, 62));
        btnOpenFolder.Click += (s, e) =>
        {
            HideFlyout();
            OpenGoatFolder();
        };
        this.Controls.Add(btnOpenFolder);

        var btnOpenWeb = CreateButton("🌐 Web View", new Point(185, 270), new Size(160, 38), Color.FromArgb(55, 58, 62));
        btnOpenWeb.Click += (s, e) =>
        {
            HideFlyout();
            OpenWebDrive();
        };
        this.Controls.Add(btnOpenWeb);

        // 5. Choose Folders to Sync Button (Full Width, Accent)
        var btnChooseFolders = CreateButton("⚙️ Choose Folders to Sync...", new Point(15, 316), new Size(330, 40), Color.FromArgb(26, 115, 232));
        btnChooseFolders.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        btnChooseFolders.Click += (s, e) =>
        {
            HideFlyout();
            ShowFolderSyncDialog();
        };
        this.Controls.Add(btnChooseFolders);

        // 6. Auto-start Checkbox in Flyout
        _chkAutoStart = new CheckBox
        {
            Text = "🚀 Start Goat Drive automatically on Windows sign-in",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(220, 225, 230),
            Location = new Point(18, 366),
            Size = new Size(325, 24),
            Checked = AutoStartHelper.IsEnabled(),
            Cursor = Cursors.Hand
        };
        _chkAutoStart.CheckedChanged += (s, e) =>
        {
            AutoStartHelper.SetEnabled(_chkAutoStart.Checked);
            if (_menuAutoStart != null && _menuAutoStart.Checked != _chkAutoStart.Checked)
            {
                _menuAutoStart.Checked = _chkAutoStart.Checked;
            }
        };
        this.Controls.Add(_chkAutoStart);

        // 7. Refresh & Close Buttons
        var btnRefresh = CreateButton("🔄 Refresh Quota", new Point(15, 402), new Size(160, 36), Color.FromArgb(42, 45, 48));
        btnRefresh.Click += (s, e) => LoadAccountInfoAsync();
        this.Controls.Add(btnRefresh);

        var btnClose = CreateButton("Close", new Point(185, 402), new Size(160, 36), Color.FromArgb(42, 45, 48));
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
        // Sync autostart state before showing
        bool isAuto = AutoStartHelper.IsEnabled();
        if (_chkAutoStart != null) _chkAutoStart.Checked = isAuto;
        if (_menuAutoStart != null) _menuAutoStart.Checked = isAuto;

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

    private void ShowFolderSyncDialog()
    {
        using (var dlg = new FolderSyncForm())
        {
            dlg.ShowDialog();
            // Refresh auto-start checkbox state
            bool isAuto = AutoStartHelper.IsEnabled();
            if (_chkAutoStart != null) _chkAutoStart.Checked = isAuto;
            if (_menuAutoStart != null) _menuAutoStart.Checked = isAuto;
        }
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

// ========================================================================
// FOLDER SYNC & BACKUP CONFIGURATION FORM (ONEDRIVE-STYLE FOLDER CHOOSER)
// ========================================================================
public class FolderSyncForm : Form
{
    private CheckBox _chkDesktop;
    private CheckBox _chkDocuments;
    private CheckBox _chkPictures;
    private CheckBox _chkAutoStart;
    private ListBox _lstCustomFolders;
    private string _settingsPath;

    public FolderSyncForm()
    {
        _settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "synced_folders.json");
        InitializeComponent();
        LoadSettings();
    }

    private void InitializeComponent()
    {
        this.Text = "Goat Drive - Choose Folders to Sync & Settings";
        this.Size = new Size(520, 600);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.StartPosition = FormStartPosition.CenterScreen;
        this.BackColor = Color.FromArgb(32, 33, 36);
        this.ForeColor = Color.White;

        // 1. Header
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 75,
            BackColor = Color.FromArgb(24, 25, 27)
        };

        var lblHeader = new Label
        {
            Text = "📁 Choose Folders to Sync",
            Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 12)
        };

        var lblSub = new Label
        {
            Text = "Selected folders automatically sync to Goat Drive & Cloud without manual copy-pasting.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(170, 175, 180),
            AutoSize = true,
            Location = new Point(20, 42)
        };

        pnlHeader.Controls.Add(lblHeader);
        pnlHeader.Controls.Add(lblSub);
        this.Controls.Add(pnlHeader);

        // 2. Preset Folders Card (Desktop, Documents, Pictures)
        var pnlPresets = new Panel
        {
            Location = new Point(20, 95),
            Size = new Size(465, 130),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        var lblPresets = new Label
        {
            Text = "Standard PC Folders (Auto-Backup):",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(220, 225, 230),
            AutoSize = true,
            Location = new Point(15, 10)
        };
        pnlPresets.Controls.Add(lblPresets);

        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        _chkDesktop = new CheckBox
        {
            Text = "🖥️  Desktop (" + Path.Combine(userHome, "Desktop") + ")",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 36)
        };
        pnlPresets.Controls.Add(_chkDesktop);

        _chkDocuments = new CheckBox
        {
            Text = "📄  Documents (" + Path.Combine(userHome, "Documents") + ")",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 64)
        };
        pnlPresets.Controls.Add(_chkDocuments);

        _chkPictures = new CheckBox
        {
            Text = "🖼️  Pictures (" + Path.Combine(userHome, "Pictures") + ")",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 92)
        };
        pnlPresets.Controls.Add(_chkPictures);

        this.Controls.Add(pnlPresets);

        // 3. Custom Folders Card
        var pnlCustom = new Panel
        {
            Location = new Point(20, 238),
            Size = new Size(465, 185),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        var lblCustom = new Label
        {
            Text = "Custom Folders to Sync:",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(220, 225, 230),
            AutoSize = true,
            Location = new Point(15, 10)
        };
        pnlCustom.Controls.Add(lblCustom);

        _lstCustomFolders = new ListBox
        {
            Location = new Point(15, 34),
            Size = new Size(435, 105),
            BackColor = Color.FromArgb(32, 33, 36),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };
        pnlCustom.Controls.Add(_lstCustomFolders);

        var btnAddFolder = new Button
        {
            Text = "➕ Add Folder...",
            Location = new Point(15, 146),
            Size = new Size(130, 30),
            BackColor = Color.FromArgb(60, 64, 67),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btnAddFolder.FlatAppearance.BorderSize = 0;
        btnAddFolder.Click += (s, e) => AddCustomFolder();
        pnlCustom.Controls.Add(btnAddFolder);

        var btnRemoveFolder = new Button
        {
            Text = "➖ Remove",
            Location = new Point(155, 146),
            Size = new Size(110, 30),
            BackColor = Color.FromArgb(60, 64, 67),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btnRemoveFolder.FlatAppearance.BorderSize = 0;
        btnRemoveFolder.Click += (s, e) => RemoveSelectedFolder();
        pnlCustom.Controls.Add(btnRemoveFolder);

        this.Controls.Add(pnlCustom);

        // 4. General Settings (Auto-start)
        var pnlGeneral = new Panel
        {
            Location = new Point(20, 435),
            Size = new Size(465, 52),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        _chkAutoStart = new CheckBox
        {
            Text = "🚀 Start Goat Drive automatically when I sign in to Windows",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 14),
            Checked = AutoStartHelper.IsEnabled(),
            Cursor = Cursors.Hand
        };
        pnlGeneral.Controls.Add(_chkAutoStart);
        this.Controls.Add(pnlGeneral);

        // 5. Bottom Controls (Save & Cancel)
        var btnSave = new Button
        {
            Text = "💾 Save & Apply",
            Location = new Point(230, 505),
            Size = new Size(150, 38),
            BackColor = Color.FromArgb(26, 115, 232),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Click += (s, e) => SaveAndApply();
        this.Controls.Add(btnSave);

        var btnCancel = new Button
        {
            Text = "Cancel",
            Location = new Point(390, 505),
            Size = new Size(95, 38),
            BackColor = Color.FromArgb(50, 52, 55),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btnCancel.FlatAppearance.BorderSize = 0;
        btnCancel.Click += (s, e) => this.Close();
        this.Controls.Add(btnCancel);
    }

    private void AddCustomFolder()
    {
        using (var fbd = new FolderBrowserDialog())
        {
            fbd.Description = "Select a folder on your PC to sync with Goat Drive:";
            if (fbd.ShowDialog() == DialogResult.OK && !string.IsNullOrEmpty(fbd.SelectedPath))
            {
                if (!_lstCustomFolders.Items.Contains(fbd.SelectedPath))
                {
                    _lstCustomFolders.Items.Add(fbd.SelectedPath);
                }
            }
        }
    }

    private void RemoveSelectedFolder()
    {
        if (_lstCustomFolders.SelectedIndex >= 0)
        {
            _lstCustomFolders.Items.RemoveAt(_lstCustomFolders.SelectedIndex);
        }
    }

    private void LoadSettings()
    {
        if (!File.Exists(_settingsPath)) return;

        try
        {
            string content = File.ReadAllText(_settingsPath);
            _chkDesktop.Checked = content.IndexOf("\"desktop\": true", StringComparison.OrdinalIgnoreCase) >= 0;
            _chkDocuments.Checked = content.IndexOf("\"documents\": true", StringComparison.OrdinalIgnoreCase) >= 0;
            _chkPictures.Checked = content.IndexOf("\"pictures\": true", StringComparison.OrdinalIgnoreCase) >= 0;

            var match = Regex.Match(content, "\"customFolders\"\\s*:\\s*\\[([^\\]]*)\\]");
            if (match.Success)
            {
                string arrayContent = match.Groups[1].Value;
                var folderMatches = Regex.Matches(arrayContent, "\"([^\"]+)\"");
                foreach (Match fm in folderMatches)
                {
                    string f = fm.Groups[1].Value.Replace("\\\\", "\\");
                    if (!string.IsNullOrEmpty(f) && !_lstCustomFolders.Items.Contains(f))
                    {
                        _lstCustomFolders.Items.Add(f);
                    }
                }
            }
        }
        catch {}
    }

    private void SaveAndApply()
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine(string.Format("  \"desktop\": {0},", _chkDesktop.Checked ? "true" : "false"));
            sb.AppendLine(string.Format("  \"documents\": {0},", _chkDocuments.Checked ? "true" : "false"));
            sb.AppendLine(string.Format("  \"pictures\": {0},", _chkPictures.Checked ? "true" : "false"));
            sb.AppendLine("  \"customFolders\": [");

            for (int i = 0; i < _lstCustomFolders.Items.Count; i++)
            {
                string folderPath = _lstCustomFolders.Items[i].ToString().Replace("\\", "\\\\");
                sb.Append("    \"" + folderPath + "\"");
                if (i < _lstCustomFolders.Items.Count - 1) sb.Append(",");
                sb.AppendLine();
            }

            sb.AppendLine("  ]");
            sb.AppendLine("}");

            File.WriteAllText(_settingsPath, sb.ToString(), Encoding.UTF8);

            // Apply auto-start preference
            AutoStartHelper.SetEnabled(_chkAutoStart.Checked);

            MessageBox.Show(
                "Settings updated successfully!\n\n• Synced folders: Saved\n• Auto-start with Windows: " + (_chkAutoStart.Checked ? "ENABLED" : "DISABLED"),
                "Goat Drive",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            this.Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Failed to save settings: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
