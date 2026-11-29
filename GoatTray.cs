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
    private Label _lblTitle;
    private Label _lblBuildVersion;
    private Label _lblStatus;
    private Panel _headerPanel;
    private Panel _syncCard;
    private Label _lblSyncDetail;
    private Label _lblSpeed;
    private ProgressBar _pbSyncProgress;
    private TreeView _tvQueueTree;
    private int _tickCount = 0;

    // Easter Egg State
    private string _secretKeyBuffer = "";
    private int _titleClickCount = 0;
    private DateTime _lastTitleClick = DateTime.MinValue;
    private int _quotaHeaderClicks = 0;
    private bool _infiniteStorageToggled = false;
    private string _savedQuotaText = "";

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    public GoatTray()
    {
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _syncRoot = Path.Combine(userHome, "Goat Drive");

        InitializeComponent();
        EnsureDaemonRunning();
        UpdateEngineStatusUi();
        LoadAccountInfoAsync();

        _pollTimer = new System.Windows.Forms.Timer();
        _pollTimer.Interval = 1000;
        _pollTimer.Tick += (s, e) =>
        {
            _tickCount++;
            UpdateEngineStatusUi();
            UpdateSyncStateUi();
            if (_tickCount % 10 == 0)
            {
                EnsureDaemonRunning();
                LoadAccountInfoAsync();
            }
        };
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
        this.Size = new Size(420, 715);
        this.BackColor = Color.FromArgb(32, 33, 36);
        this.ForeColor = Color.White;
        this.TopMost = true;
        this.KeyPreview = true;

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
        _trayMenu.Items.Add("📥 Restore Folders from Cloud...", null, (s, e) => ShowCloudRestoreDialog());
        _trayMenu.Items.Add("📊 Account & Storage Quota", null, (s, e) => ToggleFlyout());
        _trayMenu.Items.Add("⚡ Restart Sync Engine (GoatDaemon)", null, (s, e) => RestartDaemon());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("🐑 Compare with OneDrive...", null, (s, e) => EasterEggs.ShowOneDriveRoast());
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(_menuAutoStart);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add("❌ Exit Goat Drive", null, (s, e) => ExitApplication());

        // Easter Egg: Shift + Right Click triggers OneDrive Roast option in menu or pops up directly
        _trayMenu.Opening += (s, e) =>
        {
            bool shiftHeld = (Control.ModifierKeys & Keys.Shift) != 0 || (GetAsyncKeyState(0x10) & 0x8000) != 0;
            if (shiftHeld)
            {
                // Immediate Easter Egg popup when holding Shift!
                EasterEggs.ShowOneDriveRoast();
            }
        };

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
            else if (e.Button == MouseButtons.Middle)
            {
                EasterEggs.ShowOneDriveRoast();
            }
        };

        // 1. Header
        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 68,
            BackColor = Color.FromArgb(24, 25, 27)
        };

        _lblTitle = new Label
        {
            Text = "🐐 Goat Drive",
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(16, 10),
            Cursor = Cursors.Hand
        };

        _lblBuildVersion = new Label
        {
            Text = "v2.5.0-PROD • 2026-11-29 19:00 IST",
            Font = new Font("Segoe UI", 7.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(145, 150, 155),
            AutoSize = true,
            Location = new Point(185, 14)
        };

        // Easter Egg 1: Screaming Goat Bleat on triple-clicking logo
        _lblTitle.Click += (s, e) =>
        {
            if ((DateTime.Now - _lastTitleClick).TotalSeconds > 1.5) _titleClickCount = 0;
            _lastTitleClick = DateTime.Now;
            _titleClickCount++;
            if (_titleClickCount >= 3)
            {
                _titleClickCount = 0;
                EasterEggs.PlayGoatBleat();
                string orig = _lblTitle.Text;
                _lblTitle.Text = "🐐 BAAAH! (G.O.A.T.)";
                _lblTitle.ForeColor = Color.FromArgb(255, 215, 0);
                var t = new System.Windows.Forms.Timer { Interval = 2500 };
                t.Tick += (s2, e2) =>
                {
                    _lblTitle.Text = orig;
                    _lblTitle.ForeColor = Color.White;
                    t.Stop();
                    t.Dispose();
                };
                t.Start();
            }
        };

        _lblStatus = new Label
        {
            Text = "● Synced with Google Drive",
            Font = new Font("Segoe UI", 9, FontStyle.Regular),
            ForeColor = Color.FromArgb(52, 168, 83),
            AutoSize = true,
            Location = new Point(18, 38),
            Cursor = Cursors.Hand
        };
        _lblStatus.Click += (s, e) =>
        {
            if (Process.GetProcessesByName("GoatDaemon").Length == 0)
            {
                EnsureDaemonRunning();
                UpdateEngineStatusUi();
            }
            else
            {
                EasterEggs.ShowOneDriveRoast();
            }
        };

        _headerPanel.Controls.Add(_lblTitle);
        _headerPanel.Controls.Add(_lblBuildVersion);
        _headerPanel.Controls.Add(_lblStatus);
        this.Controls.Add(_headerPanel);

        // 2. Account Card
        var accountCard = new Panel
        {
            Location = new Point(15, 78),
            Size = new Size(390, 68),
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
            Location = new Point(15, 154),
            Size = new Size(390, 84),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        var lblQuotaHeader = new Label
        {
            Text = "Cloud Storage (Google Drive)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(200, 205, 210),
            AutoSize = true,
            Location = new Point(12, 10),
            Cursor = Cursors.Hand
        };
        lblQuotaHeader.Click += (s, e) =>
        {
            _quotaHeaderClicks++;
            if (_quotaHeaderClicks >= 5)
            {
                _quotaHeaderClicks = 0;
                using (var game = new GoatJumperGameForm())
                {
                    game.ShowDialog();
                }
            }
        };

        _lblQuota = new Label
        {
            Text = "22.75 GB of 400.0 GB used (5.7%)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(220, 225, 230),
            AutoSize = true,
            Location = new Point(12, 32),
            Cursor = Cursors.Hand
        };
        _lblQuota.Click += (s, e) => ToggleInfiniteStorage();

        _quotaBar = new ProgressBar
        {
            Location = new Point(12, 56),
            Size = new Size(366, 16),
            Value = 6,
            Maximum = 100,
            Cursor = Cursors.Hand
        };
        _quotaBar.Click += (s, e) => ToggleInfiniteStorage();

        quotaCard.Controls.Add(lblQuotaHeader);
        quotaCard.Controls.Add(_lblQuota);
        quotaCard.Controls.Add(_quotaBar);
        this.Controls.Add(quotaCard);

        // 3.5 Live Sync Activity Card (Expandable Hierarchy & Speed)
        _syncCard = new Panel
        {
            Location = new Point(15, 246),
            Size = new Size(390, 246),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        var lblSyncHeader = new Label
        {
            Text = "⚡ Live Sync Queue & Hierarchy",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(200, 205, 210),
            AutoSize = true,
            Location = new Point(12, 8)
        };

        _lblSpeed = new Label
        {
            Text = "0 KB/s",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(26, 115, 232),
            Size = new Size(130, 18),
            TextAlign = ContentAlignment.TopRight,
            Location = new Point(248, 8)
        };

        _lblSyncDetail = new Label
        {
            Text = "● All files up to date",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(52, 168, 83),
            AutoSize = true,
            Location = new Point(12, 28)
        };

        _pbSyncProgress = new ProgressBar
        {
            Location = new Point(12, 50),
            Size = new Size(366, 8),
            Style = ProgressBarStyle.Continuous,
            Maximum = 100,
            Value = 0,
            Visible = false
        };

        _tvQueueTree = new TreeView
        {
            Location = new Point(12, 64),
            Size = new Size(366, 170),
            BackColor = Color.FromArgb(32, 33, 36),
            ForeColor = Color.FromArgb(220, 225, 230),
            BorderStyle = BorderStyle.None,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ShowLines = true,
            ShowPlusMinus = true,
            ShowRootLines = true
        };

        _syncCard.Controls.Add(lblSyncHeader);
        _syncCard.Controls.Add(_lblSpeed);
        _syncCard.Controls.Add(_lblSyncDetail);
        _syncCard.Controls.Add(_pbSyncProgress);
        _syncCard.Controls.Add(_tvQueueTree);
        this.Controls.Add(_syncCard);

        // 4. Quick Actions (Folder / Web)
        var btnOpenFolder = CreateButton("📁 Open Folder", new Point(15, 500), new Size(190, 36), Color.FromArgb(55, 58, 62));
        btnOpenFolder.Click += (s, e) =>
        {
            HideFlyout();
            OpenGoatFolder();
        };
        this.Controls.Add(btnOpenFolder);

        var btnOpenWeb = CreateButton("🌐 Web View", new Point(215, 500), new Size(190, 36), Color.FromArgb(55, 58, 62));
        btnOpenWeb.Click += (s, e) =>
        {
            HideFlyout();
            OpenWebDrive();
        };
        this.Controls.Add(btnOpenWeb);

        // 5. Choose Folders to Sync (Auto-Backup)
        var btnChooseFolders = CreateButton("⚙️ Choose Folders to Sync...", new Point(15, 542), new Size(390, 36), Color.FromArgb(26, 115, 232));
        btnChooseFolders.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        btnChooseFolders.Click += (s, e) =>
        {
            HideFlyout();
            ShowFolderSyncDialog();
        };
        this.Controls.Add(btnChooseFolders);

        // 6. Restore Backed-Up Folders from Cloud
        var btnRestore = CreateButton("📥 Restore Folders from Cloud...", new Point(15, 584), new Size(390, 36), Color.FromArgb(46, 125, 50));
        btnRestore.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        btnRestore.Click += (s, e) =>
        {
            HideFlyout();
            ShowCloudRestoreDialog();
        };
        this.Controls.Add(btnRestore);

        // 7. Auto-start Checkbox in Flyout
        _chkAutoStart = new CheckBox
        {
            Text = "🚀 Start Goat Drive automatically on Windows sign-in",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(220, 225, 230),
            Location = new Point(18, 626),
            Size = new Size(385, 24),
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

        // 8. Refresh & Close Buttons
        var btnRefresh = CreateButton("🔄 Refresh Quota", new Point(15, 656), new Size(190, 36), Color.FromArgb(42, 45, 48));
        btnRefresh.Click += (s, e) => LoadAccountInfoAsync();
        this.Controls.Add(btnRefresh);

        var btnClose = CreateButton("Close", new Point(215, 656), new Size(190, 36), Color.FromArgb(42, 45, 48));
        btnClose.Click += (s, e) => HideFlyout();
        this.Controls.Add(btnClose);

        // Close on losing focus
        this.Deactivate += (s, e) => { HideFlyout(); };
    }

    // Easter Egg 2: VIP Mode Handler (type 'V' 'I' 'P' on keyboard while flyout is open)
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        if (key >= Keys.A && key <= Keys.Z)
        {
            _secretKeyBuffer += key.ToString().ToUpperInvariant();
            if (_secretKeyBuffer.Length > 10)
            {
                _secretKeyBuffer = _secretKeyBuffer.Substring(_secretKeyBuffer.Length - 10);
            }

            if (_secretKeyBuffer.EndsWith("VIP") || _secretKeyBuffer.EndsWith("GOAT"))
            {
                _secretKeyBuffer = "";
                TriggerGoldenGoatMode();
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void TriggerGoldenGoatMode()
    {
        try { System.Media.SystemSounds.Exclamation.Play(); } catch {}
        if (_headerPanel != null) _headerPanel.BackColor = Color.FromArgb(218, 165, 32);
        _lblTitle.Text = "👑 GOAT DRIVE: SUPREME GOLD";
        _lblTitle.ForeColor = Color.FromArgb(255, 235, 59);
        _lblStatus.Text = "● Status: Godlike Sync Speed Active (VIP)";
        _lblStatus.ForeColor = Color.FromArgb(255, 215, 0);
        _lblName.Text = "👑 Mohit Harjani (G.O.A.T. VIP)";
        _lblName.ForeColor = Color.FromArgb(255, 215, 0);
        this.BackColor = Color.FromArgb(26, 23, 16);

        MessageBox.Show(
            "🏆 GOLDEN G.O.A.T. VIP MODE UNLOCKED! 🏆\n\nYou typed 'VIP' on your keyboard!\nStatus: Maximum Sync Velocity Active.\nRAM Overhead: Still lighter than OneDrive.",
            "Goat Drive Supreme Gold Edition",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information
        );
    }

    private void ToggleInfiniteStorage()
    {
        if ((Control.ModifierKeys & Keys.Control) != 0 || (Control.ModifierKeys & Keys.Alt) != 0)
        {
            _infiniteStorageToggled = !_infiniteStorageToggled;
            if (_infiniteStorageToggled)
            {
                _savedQuotaText = _lblQuota.Text;
                _lblQuota.Text = "9,999,999 TB of 10,000,000 TB used (0.0001%) 🌌";
                _quotaBar.Value = 1;
            }
            else
            {
                if (!string.IsNullOrEmpty(_savedQuotaText)) _lblQuota.Text = _savedQuotaText;
            }
        }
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
        bool isAuto = AutoStartHelper.IsEnabled();
        if (_chkAutoStart != null) _chkAutoStart.Checked = isAuto;
        if (_menuAutoStart != null) _menuAutoStart.Checked = isAuto;

        UpdateSyncStateUi();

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

    private void UpdateSyncStateUi()
    {
        try
        {
            if (this.IsDisposed) return;
            var state = SyncStateManager.LoadState();
            MethodInvoker inv = delegate
            {
                if (!string.IsNullOrEmpty(state.BuildVersion))
                {
                    _lblBuildVersion.Text = string.Format("{0} • {1}", state.BuildVersion, state.BuildTimestamp);
                }

                _lblSpeed.Text = !string.IsNullOrEmpty(state.TransferSpeedText) ? state.TransferSpeedText : "0 KB/s";

                if (state.IsSyncing)
                {
                    string op = !string.IsNullOrEmpty(state.CurrentOperationText) ? state.CurrentOperationText : "Syncing changes...";
                    if (state.TotalCount > 0)
                    {
                        _lblSyncDetail.Text = string.Format("⚡ {0} ({1}/{2} • {3}%)", op, state.ProcessedCount, state.TotalCount, state.ProgressPercent);
                    }
                    else
                    {
                        _lblSyncDetail.Text = string.Format("⚡ {0} ({1}%)", op, state.ProgressPercent);
                    }
                    _lblSyncDetail.ForeColor = Color.FromArgb(26, 115, 232);
                    _pbSyncProgress.Visible = true;
                    _pbSyncProgress.Value = Math.Max(0, Math.Min(100, state.ProgressPercent));
                }
                else
                {
                    _lblSyncDetail.Text = "● All files up to date";
                    _lblSyncDetail.ForeColor = Color.FromArgb(52, 168, 83);
                    _pbSyncProgress.Visible = false;
                    _lblSpeed.Text = "0 KB/s";
                }

                PopulateQueueTree(state.QueuedItems, state.CurrentItem, state.RecentActivities);
            };
            if (this.InvokeRequired) this.BeginInvoke(inv); else inv();
        }
        catch {}
    }

    private void PopulateQueueTree(List<string> queuedItems, string currentItem, List<string> recentActs)
    {
        try
        {
            if ((queuedItems == null || queuedItems.Count == 0) && (recentActs == null || recentActs.Count == 0))
            {
                if (_tvQueueTree.Nodes.Count > 0 && _tvQueueTree.Nodes[0].Name == "idle") return;
                _tvQueueTree.BeginUpdate();
                _tvQueueTree.Nodes.Clear();
                var idleNode = _tvQueueTree.Nodes.Add("idle", "● All files up to date");
                idleNode.ForeColor = Color.FromArgb(52, 168, 83);
                _tvQueueTree.EndUpdate();
                return;
            }

            _tvQueueTree.BeginUpdate();

            if (_tvQueueTree.Nodes.Count > 0 && _tvQueueTree.Nodes[0].Name == "idle")
            {
                _tvQueueTree.Nodes.Clear();
            }

            if (queuedItems != null && queuedItems.Count > 0)
            {
                foreach (string raw in queuedItems)
                {
                    // raw: "PATH|OPCODE|PERCENT|STATUS|SIZE"
                    string[] parts = raw.Split('|');
                    if (parts.Length < 4) continue;
                    string relPath = parts[0].Replace("\\", "/");
                    string op = parts[1];
                    int pct = 0; int.TryParse(parts[2], out pct);
                    string status = parts[3];
                    long size = 0; if (parts.Length >= 5) long.TryParse(parts[4], out size);

                    string[] segments = relPath.Split('/');
                    TreeNodeCollection currentNodes = _tvQueueTree.Nodes;

                    for (int s = 0; s < segments.Length; s++)
                    {
                        string seg = segments[s];
                        bool isFile = (s == segments.Length - 1);
                        string key = string.Join("/", segments, 0, s + 1);

                        TreeNode[] matches = currentNodes.Find(key, false);
                        TreeNode node = matches.Length > 0 ? matches[0] : null;

                        if (node == null)
                        {
                            if (isFile)
                            {
                                string icon = (status == "Synced") ? "✅" : ((status == "Syncing") ? "⚡" : "⏳");
                                string text = string.Format("{0} [{1}] {2} ({3}%)", icon, op, seg, pct);
                                node = currentNodes.Add(key, text);
                                node.ForeColor = (status == "Synced") ? Color.FromArgb(52, 168, 83) : ((status == "Syncing") ? Color.FromArgb(66, 133, 244) : Color.FromArgb(200, 205, 210));
                            }
                            else
                            {
                                node = currentNodes.Add(key, "📁 " + seg);
                                node.ForeColor = Color.FromArgb(235, 235, 240);
                            }
                        }
                        else
                        {
                            if (isFile)
                            {
                                string icon = (status == "Synced") ? "✅" : ((status == "Syncing") ? "⚡" : "⏳");
                                node.Text = string.Format("{0} [{1}] {2} ({3}%)", icon, op, seg, pct);
                                node.ForeColor = (status == "Synced") ? Color.FromArgb(52, 168, 83) : ((status == "Syncing") ? Color.FromArgb(66, 133, 244) : Color.FromArgb(200, 205, 210));
                            }
                        }

                        if (!isFile)
                        {
                            currentNodes = node.Nodes;
                            if (status == "Syncing" || s == 0)
                            {
                                node.Expand();
                            }
                        }
                    }
                }
            }
            else if (recentActs != null && recentActs.Count > 0)
            {
                var histNode = _tvQueueTree.Nodes["history"];
                if (histNode == null)
                {
                    histNode = _tvQueueTree.Nodes.Add("history", "📜 Recent Synced Items");
                    histNode.ForeColor = Color.FromArgb(180, 185, 190);
                }
                histNode.Nodes.Clear();
                foreach (var act in recentActs)
                {
                    var n = histNode.Nodes.Add(act);
                    n.ForeColor = Color.FromArgb(210, 215, 220);
                }
                histNode.Expand();
            }

            _tvQueueTree.EndUpdate();
        }
        catch {}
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
            bool isAuto = AutoStartHelper.IsEnabled();
            if (_chkAutoStart != null) _chkAutoStart.Checked = isAuto;
            if (_menuAutoStart != null) _menuAutoStart.Checked = isAuto;
        }
    }

    private void ShowCloudRestoreDialog()
    {
        using (var dlg = new CloudRestoreForm())
        {
            dlg.ShowDialog();
        }
    }

    private void UpdateEngineStatusUi()
    {
        try
        {
            if (this.IsDisposed) return;
            bool isDaemonRunning = Process.GetProcessesByName("GoatDaemon").Length > 0;
            MethodInvoker inv = delegate
            {
                if (isDaemonRunning)
                {
                    if (_lblStatus.Text.StartsWith("⚠"))
                    {
                        _lblStatus.Text = "● Synced with Google Drive";
                        _lblStatus.ForeColor = Color.FromArgb(52, 168, 83);
                    }
                }
                else
                {
                    _lblStatus.Text = "⚠ Engine Offline - Click to Start";
                    _lblStatus.ForeColor = Color.FromArgb(251, 188, 4);
                }
            };
            if (this.InvokeRequired) this.BeginInvoke(inv); else inv();
        }
        catch {}
    }

    private void RestartDaemon()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("GoatDaemon"))
            {
                try { p.Kill(); } catch {}
            }
            Thread.Sleep(500);
            EnsureDaemonRunning();
            UpdateEngineStatusUi();
            MessageBox.Show("Goat Drive sync engine (GoatDaemon) has been restarted and is active!", "Goat Drive", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Error restarting GoatDaemon: " + ex.Message, "Goat Drive", MessageBoxButtons.OK, MessageBoxIcon.Error);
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

                var client = new GoogleDriveClient(tokenPath);
                string token = client.GetValidToken();
                if (string.IsNullOrEmpty(token)) return;

                var aboutReq = (HttpWebRequest)WebRequest.Create("https://www.googleapis.com/drive/v3/about?fields=user,storageQuota");
                aboutReq.Method = "GET";
                aboutReq.Headers["Authorization"] = "Bearer " + token;

                using (var aboutResp = (HttpWebResponse)aboutReq.GetResponse())
                using (var r = new StreamReader(aboutResp.GetResponseStream()))
                {
                    string aboutJson = r.ReadToEnd();
                    string name = GoogleDriveClient.ExtractJsonValue(aboutJson, "displayName");
                    string email = GoogleDriveClient.ExtractJsonValue(aboutJson, "emailAddress");
                    string limitStr = GoogleDriveClient.ExtractJsonValue(aboutJson, "limit");
                    string usageStr = GoogleDriveClient.ExtractJsonValue(aboutJson, "usage");

                    long limit = 0, usage = 0;
                    long.TryParse(limitStr, out limit);
                    long.TryParse(usageStr, out usage);

                    MethodInvoker updateAction = delegate
                    {
                        if (!string.IsNullOrEmpty(name)) _lblName.Text = name;
                        if (!string.IsNullOrEmpty(email)) _lblEmail.Text = email;

                        if (limit > 0 && !_infiniteStorageToggled)
                        {
                            double usedGb = (double)usage / (1024 * 1024 * 1024);
                            double limitGb = (double)limit / (1024 * 1024 * 1024);
                            double pctExact = (usedGb / limitGb) * 100.0;
                            int pct = (int)pctExact;

                            _lblQuota.Text = string.Format("{0:0.00} GB of {1:0.0} GB used ({2:0.0}%)", usedGb, limitGb, pctExact);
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
// EASTER EGGS HELPER CLASS
// ========================================================================
public static class EasterEggs
{
    // Plays custom audio (goat.wav / baah.wav) if present, or synthesizes a wobbling goat bleat!
    public static void PlayGoatBleat()
    {
        ThreadPool.QueueUserWorkItem((s) =>
        {
            try
            {
                // 1. Check if user provided a custom audio file (.wav)
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] customCandidates = new string[]
                {
                    Path.Combine(baseDir, "goat.wav"),
                    Path.Combine(baseDir, "baah.wav"),
                    Path.Combine(baseDir, "bleat.wav")
                };

                foreach (var candidate in customCandidates)
                {
                    if (File.Exists(candidate))
                    {
                        using (var customSp = new System.Media.SoundPlayer(candidate))
                        {
                            customSp.PlaySync();
                        }
                        return;
                    }
                }

                // 2. Fallback: Synthesizes a real wobbling goat bleat in memory!
                int sampleRate = 8000;
                double duration = 0.85;
                int numSamples = (int)(sampleRate * duration);
                byte[] pcm = new byte[numSamples];
                for (int i = 0; i < numSamples; i++)
                {
                    double t = (double)i / sampleRate;
                    // Frequency modulation wobbles like a real goat
                    double freq = 290 + 55 * Math.Sin(2 * Math.PI * 10 * t);
                    double val = Math.Sin(2 * Math.PI * freq * t);
                    // Tremolo amplitude modulation
                    val *= (0.7 + 0.3 * Math.Sin(2 * Math.PI * 18 * t));
                    pcm[i] = (byte)(128 + 120 * val);
                }
                using (var ms = new MemoryStream())
                using (var bw = new BinaryWriter(ms))
                {
                    bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                    bw.Write(36 + pcm.Length);
                    bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                    bw.Write(Encoding.ASCII.GetBytes("fmt "));
                    bw.Write(16);
                    bw.Write((short)1); // PCM
                    bw.Write((short)1); // Mono
                    bw.Write(sampleRate);
                    bw.Write(sampleRate);
                    bw.Write((short)1);
                    bw.Write((short)8);
                    bw.Write(Encoding.ASCII.GetBytes("data"));
                    bw.Write(pcm.Length);
                    bw.Write(pcm);
                    ms.Position = 0;
                    using (var sp = new System.Media.SoundPlayer(ms))
                    {
                        sp.PlaySync();
                    }
                }
            }
            catch {}
        });
    }

    public static void ShowOneDriveRoast()
    {
        MessageBox.Show(
            "🐑 GOAT DRIVE VS MICROSOFT ONEDRIVE BENCHMARK:\n\n" +
            "• RAM Usage: Goat Drive (18 MB) vs OneDrive (450 MB)\n" +
            "• Attitude: Goat Drive (🐐 Chill) vs OneDrive (Annoying personal vault popups)\n" +
            "• Zero-Byte Hydration: Handled natively in kernel via cldapi.dll\n" +
            "• Verdict: There is only one G.O.A.T. 🐐🔥",
            "Goat Drive vs OneDrive",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information
        );
    }

    public static void ShowMostWantedEasterEgg()
    {
        try { System.Media.SystemSounds.Beep.Play(); } catch {}
        MessageBox.Show(
            "🚨 BLACKLIST #1: GOAT DRIVE DETECTED! 🚨\n\n" +
            "• Vehicle: BMW M3 GTR (Sync Edition 🏎️💨)\n" +
            "• Bounty: $10,000,000\n" +
            "• Heat Level: 5 (Maximum Cloud Sync Speed)\n" +
            "• Status: Evading Microsoft OneDrive patrols at 220 MPH!",
            "Need for Speed: Most Wanted (Goat Edition)",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning
        );
    }
}

// ========================================================================
// RETRO ARCADE MINI-GAME: GOAT JUMPER
// ========================================================================
public class GoatJumperGameForm : Form
{
    private System.Windows.Forms.Timer _gameTimer;
    private int _goatY = 130;
    private int _goatX = 40;
    private double _velocityY = 0;
    private bool _isJumping = false;
    private int _cloudX = 380;
    private int _score = 0;
    private bool _gameOver = false;

    public GoatJumperGameForm()
    {
        this.Text = "🐐 Goat Jumper Arcade (Space to Jump!)";
        this.Size = new Size(420, 240);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.StartPosition = FormStartPosition.CenterScreen;
        this.BackColor = Color.FromArgb(20, 22, 25);
        this.DoubleBuffered = true;
        this.KeyPreview = true;

        this.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Up)
            {
                if (_gameOver)
                {
                    _gameOver = false;
                    _score = 0;
                    _cloudX = 380;
                    _goatY = 130;
                    _velocityY = 0;
                    _isJumping = false;
                }
                else if (!_isJumping)
                {
                    _velocityY = -11;
                    _isJumping = true;
                }
            }
        };

        _gameTimer = new System.Windows.Forms.Timer();
        _gameTimer.Interval = 33; // ~30 fps
        _gameTimer.Tick += GameLoop;
        _gameTimer.Start();

        this.FormClosing += (s, e) => { _gameTimer.Stop(); _gameTimer.Dispose(); };
    }

    private void GameLoop(object sender, EventArgs e)
    {
        if (!_gameOver)
        {
            // Physics
            if (_isJumping)
            {
                _goatY += (int)_velocityY;
                _velocityY += 1.2; // gravity
                if (_goatY >= 130)
                {
                    _goatY = 130;
                    _isJumping = false;
                    _velocityY = 0;
                }
            }

            // Move cloud obstacle
            _cloudX -= 7;
            if (_cloudX < -40)
            {
                _cloudX = 400;
                _score += 10;
            }

            // Collision check
            if (_cloudX >= _goatX && _cloudX <= _goatX + 25 && _goatY >= 115)
            {
                _gameOver = true;
                try { System.Media.SystemSounds.Hand.Play(); } catch {}
            }
        }

        this.Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;

        // Ground line
        using (var groundPen = new Pen(Color.FromArgb(52, 168, 83), 3))
        {
            g.DrawLine(groundPen, 0, 160, 420, 160);
        }

        // Draw Score
        using (var f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
        using (var b = new SolidBrush(Color.White))
        {
            g.DrawString("Score: " + _score, f, b, 15, 12);
            g.DrawString("Jump over OneDrive clouds! [SPACEBAR]", new Font("Segoe UI", 8f), new SolidBrush(Color.FromArgb(160, 165, 170)), 150, 14);
        }

        // Draw Goat
        using (var f = new Font("Segoe UI Emoji", 18f))
        {
            g.DrawString("🐐", f, Brushes.White, _goatX, _goatY - 10);
        }

        // Draw OneDrive Cloud Obstacle
        using (var f = new Font("Segoe UI Emoji", 16f))
        {
            g.DrawString("☁️", f, Brushes.White, _cloudX, 130);
        }

        if (_gameOver)
        {
            using (var f = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (var b = new SolidBrush(Color.FromArgb(234, 67, 53)))
            {
                g.DrawString("GAME OVER! Press SPACEBAR to retry.", f, b, 60, 70);
            }
        }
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

        // 2. Preset Folders Card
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
            Location = new Point(15, 10),
            Cursor = Cursors.Hand
        };
        // Easter Egg 4: Double-clicking custom folders triggers NFS Most Wanted Blacklist!
        lblCustom.DoubleClick += (s, e) => EasterEggs.ShowMostWantedEasterEgg();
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
        _lstCustomFolders.DoubleClick += (s, e) => EasterEggs.ShowMostWantedEasterEgg();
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

            // Cloud Manifest update in background
            ThreadPool.QueueUserWorkItem((state) =>
            {
                try
                {
                    string tokenPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.json");
                    var client = new GoogleDriveClient(tokenPath);
                    var list = new List<CloudFolderEntry>();
                    string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                    if (_chkDesktop.Checked)
                    {
                        string id = client.FindFile("Desktop");
                        if (string.IsNullOrEmpty(id)) id = client.CreateFolder("Desktop", "root");
                        list.Add(new CloudFolderEntry { Name = "Desktop", OriginalPath = Path.Combine(userHome, "Desktop"), CloudFolderId = id, Type = "Desktop" });
                    }
                    if (_chkDocuments.Checked)
                    {
                        string id = client.FindFile("Documents");
                        if (string.IsNullOrEmpty(id)) id = client.CreateFolder("Documents", "root");
                        list.Add(new CloudFolderEntry { Name = "Documents", OriginalPath = Path.Combine(userHome, "Documents"), CloudFolderId = id, Type = "Documents" });
                    }
                    if (_chkPictures.Checked)
                    {
                        string id = client.FindFile("Pictures");
                        if (string.IsNullOrEmpty(id)) id = client.CreateFolder("Pictures", "root");
                        list.Add(new CloudFolderEntry { Name = "Pictures", OriginalPath = Path.Combine(userHome, "Pictures"), CloudFolderId = id, Type = "Pictures" });
                    }
                    for (int i = 0; i < _lstCustomFolders.Items.Count; i++)
                    {
                        string orig = _lstCustomFolders.Items[i].ToString();
                        string fName = Path.GetFileName(orig.TrimEnd('\\', '/'));
                        if (!string.IsNullOrEmpty(fName))
                        {
                            string id = client.FindFile(fName);
                            if (string.IsNullOrEmpty(id)) id = client.CreateFolder(fName, "root");
                            list.Add(new CloudFolderEntry { Name = fName, OriginalPath = orig, CloudFolderId = id, Type = "Custom" });
                        }
                    }

                    if (list.Count > 0)
                    {
                        CloudBackupManifestManager.SaveDeviceBackup(client, Environment.MachineName, list);
                    }
                }
                catch {}
            });

            MessageBox.Show(
                "Settings updated successfully!\n\n• Synced folders: Saved locally and synced to Cloud Profile\n• Auto-start with Windows: " + (_chkAutoStart.Checked ? "ENABLED" : "DISABLED"),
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

// ========================================================================
// CLOUD BACKUP RESTORE FORM (RECOVER FOLDERS FROM CLOUD / OTHER DEVICES)
// ========================================================================
public class CloudRestoreForm : Form
{
    private ComboBox _cmbDevices;
    private CheckedListBox _clbFolders;
    private RadioButton _rbOriginal;
    private RadioButton _rbCustom;
    private TextBox _txtCustomDest;
    private Button _btnBrowse;
    private Button _btnRestore;
    private ProgressBar _pbRestore;
    private Label _lblStatus;
    private Dictionary<string, DeviceBackupProfile> _deviceProfiles;
    private GoogleDriveClient _client;

    public CloudRestoreForm()
    {
        string tokenPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "token.json");
        _client = new GoogleDriveClient(tokenPath);
        InitializeComponent();
        this.Shown += (s, e) => LoadCloudProfilesAsync();
    }

    private void InitializeComponent()
    {
        this.Text = "Goat Drive - Restore Backed-Up Folders from Cloud";
        this.Size = new Size(580, 620);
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
            Text = "📥 Restore Backed-Up Folders from Cloud",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(18, 12)
        };

        var lblSub = new Label
        {
            Text = "Recover folders backed up from other PCs (or this PC) directly from Google Drive.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(170, 175, 180),
            AutoSize = true,
            Location = new Point(20, 42)
        };

        pnlHeader.Controls.Add(lblHeader);
        pnlHeader.Controls.Add(lblSub);
        this.Controls.Add(pnlHeader);

        // 2. Device Selector
        var lblDev = new Label
        {
            Text = "Source Device Backup Profile:",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(220, 225, 230),
            Location = new Point(20, 92),
            AutoSize = true
        };
        this.Controls.Add(lblDev);

        _cmbDevices = new ComboBox
        {
            Location = new Point(20, 116),
            Size = new Size(415, 26),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Color.FromArgb(45, 47, 50),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
        };
        _cmbDevices.SelectedIndexChanged += (s, e) => OnDeviceSelected();
        this.Controls.Add(_cmbDevices);

        var btnRefreshDev = new Button
        {
            Text = "🔄 Refresh",
            Location = new Point(445, 115),
            Size = new Size(95, 28),
            BackColor = Color.FromArgb(60, 64, 67),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Cursor = Cursors.Hand
        };
        btnRefreshDev.FlatAppearance.BorderSize = 0;
        btnRefreshDev.Click += (s, e) => LoadCloudProfilesAsync();
        this.Controls.Add(btnRefreshDev);

        // 3. Folders Checked List Box Card
        var lblFolders = new Label
        {
            Text = "Select Folders to Download & Restore:",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(220, 225, 230),
            Location = new Point(20, 155),
            AutoSize = true
        };
        this.Controls.Add(lblFolders);

        _clbFolders = new CheckedListBox
        {
            Location = new Point(20, 180),
            Size = new Size(520, 150),
            BackColor = Color.FromArgb(45, 47, 50),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            CheckOnClick = true
        };
        this.Controls.Add(_clbFolders);

        // 4. Destination Options Card
        var pnlDest = new Panel
        {
            Location = new Point(20, 345),
            Size = new Size(520, 100),
            BackColor = Color.FromArgb(45, 47, 50)
        };

        _rbOriginal = new RadioButton
        {
            Text = "Restore to matching local folders (Desktop, Documents, or original paths)",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.White,
            Location = new Point(15, 10),
            Size = new Size(490, 24),
            Checked = true
        };
        _rbOriginal.CheckedChanged += (s, e) => ToggleDestControls();
        pnlDest.Controls.Add(_rbOriginal);

        _rbCustom = new RadioButton
        {
            Text = "Restore into custom destination folder:",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.White,
            Location = new Point(15, 38),
            Size = new Size(490, 24)
        };
        _rbCustom.CheckedChanged += (s, e) => ToggleDestControls();
        pnlDest.Controls.Add(_rbCustom);

        _txtCustomDest = new TextBox
        {
            Location = new Point(35, 66),
            Size = new Size(370, 24),
            BackColor = Color.FromArgb(32, 33, 36),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Enabled = false
        };
        pnlDest.Controls.Add(_txtCustomDest);

        _btnBrowse = new Button
        {
            Text = "Browse...",
            Location = new Point(415, 65),
            Size = new Size(85, 26),
            BackColor = Color.FromArgb(60, 64, 67),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8f, FontStyle.Regular),
            Enabled = false,
            Cursor = Cursors.Hand
        };
        _btnBrowse.FlatAppearance.BorderSize = 0;
        _btnBrowse.Click += (s, e) => BrowseCustomDest();
        pnlDest.Controls.Add(_btnBrowse);

        this.Controls.Add(pnlDest);

        // 5. Progress & Status
        _pbRestore = new ProgressBar
        {
            Location = new Point(20, 460),
            Size = new Size(520, 16),
            Maximum = 100,
            Value = 0
        };
        this.Controls.Add(_pbRestore);

        _lblStatus = new Label
        {
            Text = "Connecting to Google Drive to query backup profiles...",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(170, 175, 180),
            Location = new Point(20, 482),
            Size = new Size(520, 20)
        };
        this.Controls.Add(_lblStatus);

        // 6. Action Buttons
        _btnRestore = new Button
        {
            Text = "📥 Start Download & Restore",
            Location = new Point(290, 520),
            Size = new Size(160, 40),
            BackColor = Color.FromArgb(46, 125, 50),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _btnRestore.FlatAppearance.BorderSize = 0;
        _btnRestore.Click += (s, e) => StartRestoreAsync();
        this.Controls.Add(_btnRestore);

        var btnCancel = new Button
        {
            Text = "Close",
            Location = new Point(460, 520),
            Size = new Size(80, 40),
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

    private void ToggleDestControls()
    {
        bool isCustom = _rbCustom.Checked;
        _txtCustomDest.Enabled = isCustom;
        _btnBrowse.Enabled = isCustom;
    }

    private void BrowseCustomDest()
    {
        using (var fbd = new FolderBrowserDialog())
        {
            fbd.Description = "Select destination folder to restore into:";
            if (fbd.ShowDialog() == DialogResult.OK)
            {
                _txtCustomDest.Text = fbd.SelectedPath;
            }
        }
    }

    private void LoadCloudProfilesAsync()
    {
        _lblStatus.Text = "Connecting to Google Drive to query backup profiles...";
        _cmbDevices.Items.Clear();
        _clbFolders.Items.Clear();

        ThreadPool.QueueUserWorkItem((s) =>
        {
            try
            {
                _deviceProfiles = CloudBackupManifestManager.LoadFromCloud(_client);

                MethodInvoker action = delegate
                {
                    _cmbDevices.Items.Clear();
                    if (_deviceProfiles.Count == 0)
                    {
                        _lblStatus.Text = "No cloud device profiles found. Sync folders on any device first.";
                        return;
                    }

                    foreach (var kvp in _deviceProfiles)
                    {
                        string label = string.Format("💻 {0} (Backed up: {1})", kvp.Key, kvp.Value.Updated);
                        _cmbDevices.Items.Add(label);
                    }

                    if (_cmbDevices.Items.Count > 0)
                    {
                        _cmbDevices.SelectedIndex = 0;
                        OnDeviceSelected();
                        _lblStatus.Text = "Select folders and destination, then click 'Start Download & Restore'.";
                    }
                };

                if (!this.IsDisposed)
                {
                    if (this.InvokeRequired)
                    {
                        this.BeginInvoke(action);
                    }
                    else
                    {
                        action();
                    }
                }
            }
            catch (Exception ex)
            {
                MethodInvoker errAction = delegate
                {
                    _lblStatus.Text = "Error: " + ex.Message;
                };

                if (!this.IsDisposed)
                {
                    if (this.InvokeRequired)
                    {
                        this.BeginInvoke(errAction);
                    }
                    else
                    {
                        errAction();
                    }
                }
            }
        });
    }

    private void OnDeviceSelected()
    {
        _clbFolders.Items.Clear();
        if (_cmbDevices.SelectedIndex < 0 || _deviceProfiles == null) return;

        int idx = 0;
        foreach (var kvp in _deviceProfiles)
        {
            if (idx == _cmbDevices.SelectedIndex)
            {
                var profile = kvp.Value;
                foreach (var folder in profile.Folders)
                {
                    string label = string.Format("{0}  (Original: {1})", folder.Name, folder.OriginalPath);
                    _clbFolders.Items.Add(label, true);
                }
                break;
            }
            idx++;
        }
    }

    private void StartRestoreAsync()
    {
        if (_clbFolders.CheckedItems.Count == 0)
        {
            MessageBox.Show("Please select at least one folder to restore.", "Goat Drive", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_rbCustom.Checked && string.IsNullOrEmpty(_txtCustomDest.Text))
        {
            MessageBox.Show("Please choose a custom destination folder.", "Goat Drive", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        int selectedDevIdx = _cmbDevices.SelectedIndex;
        DeviceBackupProfile selectedProfile = null;
        int idx = 0;
        foreach (var kvp in _deviceProfiles)
        {
            if (idx == selectedDevIdx)
            {
                selectedProfile = kvp.Value;
                break;
            }
            idx++;
        }

        if (selectedProfile == null) return;

        var foldersToRestore = new List<CloudFolderEntry>();
        for (int i = 0; i < _clbFolders.Items.Count; i++)
        {
            if (_clbFolders.GetItemChecked(i))
            {
                foldersToRestore.Add(selectedProfile.Folders[i]);
            }
        }

        _btnRestore.Enabled = false;
        _cmbDevices.Enabled = false;
        _clbFolders.Enabled = false;

        bool useOriginal = _rbOriginal.Checked;
        string customPath = _txtCustomDest.Text;

        ThreadPool.QueueUserWorkItem((state) =>
        {
            int totalDownloaded = 0;
            string lastTargetDir = "";
            string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            for (int fIdx = 0; fIdx < foldersToRestore.Count; fIdx++)
            {
                var folderEntry = foldersToRestore[fIdx];
                string targetDir = "";

                if (useOriginal)
                {
                    if (folderEntry.Name.Equals("Desktop", StringComparison.OrdinalIgnoreCase))
                    {
                        targetDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    }
                    else if (folderEntry.Name.Equals("Documents", StringComparison.OrdinalIgnoreCase))
                    {
                        targetDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    }
                    else if (folderEntry.Name.Equals("Pictures", StringComparison.OrdinalIgnoreCase))
                    {
                        targetDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                    }
                    else
                    {
                        string root = Path.GetPathRoot(folderEntry.OriginalPath);
                        if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
                        {
                            targetDir = folderEntry.OriginalPath;
                        }
                        else
                        {
                            targetDir = Path.Combine(userHome, folderEntry.Name);
                        }
                    }
                }
                else
                {
                    targetDir = Path.Combine(customPath, folderEntry.Name);
                }

                lastTargetDir = targetDir;

                this.BeginInvoke(new MethodInvoker(delegate
                {
                    _lblStatus.Text = string.Format("Restoring folder {0}/{1}: {2}...", fIdx + 1, foldersToRestore.Count, folderEntry.Name);
                    _pbRestore.Value = (int)(((double)(fIdx) / foldersToRestore.Count) * 100);
                }));

                int downloadedInFolder = _client.DownloadFolderRecursive(folderEntry.CloudFolderId, targetDir, (fileName, curr, total) =>
                {
                    this.BeginInvoke(new MethodInvoker(delegate
                    {
                        _lblStatus.Text = string.Format("Downloading: {0} ({1}/{2})...", fileName, curr, total);
                    }));
                });

                totalDownloaded += downloadedInFolder;
            }

            this.BeginInvoke(new MethodInvoker(delegate
            {
                _pbRestore.Value = 100;
                _lblStatus.Text = string.Format("Done! Restored {0} files successfully.", totalDownloaded);
                _btnRestore.Enabled = true;
                _cmbDevices.Enabled = true;
                _clbFolders.Enabled = true;

                var res = MessageBox.Show(
                    string.Format("Restore Complete!\n\nSuccessfully downloaded and restored {0} files from your cloud backup.\n\nWould you like to open the restored location now?", totalDownloaded),
                    "Goat Drive",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );

                if (res == DialogResult.Yes && !string.IsNullOrEmpty(lastTargetDir) && Directory.Exists(lastTargetDir))
                {
                    Process.Start("explorer.exe", lastTargetDir);
                }

                this.Close();
            }));
        });
    }
}
