// GTZ Launcher — лаунчер игры «Житомир».
// Собирается штатным компилятором .NET Framework (см. build_launcher.bat), никаких зависимостей.
// Умеет: найти Unity, собрать игру (batchmode), запустить её с настройками экрана, открыть проект в Unity.
// Синтаксис C# 5 — чтобы компилировался встроенным в Windows csc.exe.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace GTZLauncher
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { } // TLS 1.2 для GitHub
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LauncherForm());
        }
    }

    class LauncherForm : Form
    {
        const string Version = "Етап 2 · живе місто";
        // Репозиторий GitHub, откуда лаунчер скачивает готовую игру (Releases). Можно переопределить в launcher.ini: repo=owner/name
        const string DefaultRepo = "q4zzyy-source/GTZ";
        const string GameZipName = "GTZ-Windows.zip";
        static readonly Color Pink = Color.FromArgb(255, 92, 158);
        static readonly Color Teal = Color.FromArgb(77, 242, 217);
        static readonly Color Deep = Color.FromArgb(30, 6, 45);

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        readonly float scale;
        string root, gameExe, unityExe, unityVersion, buildLog;
        Process buildProcess;
        bool playAfterBuild;
        readonly System.Windows.Forms.Timer logTimer = new System.Windows.Forms.Timer();
        string repo, latestTag, latestZipUrl, installedDir, appDataDir;
        bool isDevFolder, checking, downloading, playAfterCheck;
        WebClient downloader;
        readonly List<RectangleF> skyline = new List<RectangleF>();
        readonly List<PointF> windows = new List<PointF>();

        Button btnPlay, btnBuild, btnUnity, btnFolder;
        ComboBox cmbRes;
        CheckBox chkFull, chkClose;
        Label lblStatus, lblUnity, btnClose, btnMin;
        ProgressBar progress;

        static readonly string[] ResNames = { "Як на екрані", "1280 × 720", "1600 × 900", "1920 × 1080", "2560 × 1440" };
        static readonly int[,] ResValues = { { 0, 0 }, { 1280, 720 }, { 1600, 900 }, { 1920, 1080 }, { 2560, 1440 } };

        static readonly string[] News = {
            "v0.4: справжній Житомир з OpenStreetMap",
            "7000+ реальних будинків, 800+ справжніх вулиць",
            "Тетерів і Кам'янка, парки й ліси на своїх місцях",
            "Нова карта (M) з масштабом — більше не порожня",
            "Авто: колісні арки, диски, двері, номери AM",
            "Люди: коліна й лікті, різні зачіски та кепки",
            "v0.3: нова графіка, пост-обробка, інтерфейс",
            "Лаунчер сам оновлює гру — Unity не потрібен",
        };

        int S(float v) { return (int)Math.Round(v * scale); }

        public LauncherForm()
        {
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;
            Text = "GTZ — Житомир";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(1000), S(600));
            DoubleBuffered = true;
            BackColor = Deep;
            Icon = MakeIcon();

            var rnd = new Random(1884);
            float x = 0;
            while (x < 1000)
            {
                float w = rnd.Next(26, 70), h = rnd.Next(40, 190);
                skyline.Add(new RectangleF(x, 600 - h, w, h));
                for (float wy = 600 - h + 10; wy < 590; wy += 16)
                    for (float wx = x + 6; wx < x + w - 8; wx += 12)
                        if (rnd.NextDouble() < 0.33) windows.Add(new PointF(wx, wy));
                x += w + rnd.Next(0, 6);
            }

            BuildControls();
            MouseDown += DragWindow;

            root = FindProjectRoot();
            isDevFolder = Directory.Exists(Path.Combine(root, "Assets"));
            appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GTZ");
            installedDir = Path.Combine(appDataDir, "Game");
            LoadSettings();
            btnBuild.Visible = btnUnity.Visible = isDevFolder;
            btnFolder.Left = isDevFolder ? S(368) : S(60);
            RefreshState();
            Shown += delegate { CheckUpdates(false); };

            logTimer.Interval = 1000;
            logTimer.Tick += delegate { UpdateBuildStatus(); };
        }

        // ------------------------------------------------------------ UI

        Font F(float size, FontStyle st) { return new Font("Segoe UI", size, st, GraphicsUnit.Point); }

        Button MakeButton(string text, Color back, Color fore, float size, Rectangle r)
        {
            var b = new Button();
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.25f);
            b.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(back, 0.1f);
            b.BackColor = back;
            b.ForeColor = fore;
            b.Font = F(size, FontStyle.Bold);
            b.Bounds = r;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            Controls.Add(b);
            return b;
        }

        Label MakeLabel(string text, Color c, float size, FontStyle st, Rectangle r)
        {
            var l = new Label();
            l.Text = text;
            l.ForeColor = c;
            l.BackColor = Color.Transparent;
            l.Font = F(size, st);
            l.Bounds = r;
            Controls.Add(l);
            return l;
        }

        void BuildControls()
        {
            btnPlay = MakeButton("ГРАТИ", Pink, Color.White, 22, new Rectangle(S(60), S(360), S(300), S(76)));
            btnPlay.Click += delegate { Play(); };

            btnBuild = MakeButton("Зібрати гру", Color.FromArgb(70, 40, 100), Color.White, 10, new Rectangle(S(60), S(452), S(140), S(36)));
            btnBuild.Click += delegate { StartBuild(false); };
            btnUnity = MakeButton("Відкрити в Unity", Color.FromArgb(70, 40, 100), Color.White, 10, new Rectangle(S(208), S(452), S(152), S(36)));
            btnUnity.Click += delegate { OpenInUnity(); };
            btnFolder = MakeButton("Папка", Color.FromArgb(70, 40, 100), Color.White, 10, new Rectangle(S(368), S(452), S(80), S(36)));
            btnFolder.Click += delegate { OpenFolder(); };

            MakeLabel("Роздільність", Color.FromArgb(220, 220, 235), 9, FontStyle.Regular, new Rectangle(S(60), S(500), S(120), S(20)));
            cmbRes = new ComboBox();
            cmbRes.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRes.Items.AddRange(ResNames);
            cmbRes.Bounds = new Rectangle(S(60), S(520), S(160), S(24));
            cmbRes.Font = F(9, FontStyle.Regular);
            cmbRes.FlatStyle = FlatStyle.Flat;
            Controls.Add(cmbRes);

            chkFull = new CheckBox();
            chkFull.Text = "На весь екран";
            chkFull.ForeColor = Color.White;
            chkFull.BackColor = Color.Transparent;
            chkFull.Font = F(9, FontStyle.Regular);
            chkFull.Bounds = new Rectangle(S(236), S(520), S(130), S(24));
            Controls.Add(chkFull);

            chkClose = new CheckBox();
            chkClose.Text = "Закрити лаунчер після запуску";
            chkClose.ForeColor = Color.White;
            chkClose.BackColor = Color.Transparent;
            chkClose.Font = F(9, FontStyle.Regular);
            chkClose.Bounds = new Rectangle(S(372), S(520), S(230), S(24));
            Controls.Add(chkClose);

            progress = new ProgressBar();
            progress.Style = ProgressBarStyle.Marquee;
            progress.MarqueeAnimationSpeed = 30;
            progress.Bounds = new Rectangle(S(60), S(556), S(540), S(8));
            progress.Visible = false;
            Controls.Add(progress);

            lblStatus = MakeLabel("", Color.White, 9, FontStyle.Regular, new Rectangle(S(60), S(568), S(560), S(22)));
            lblUnity = MakeLabel("", Color.FromArgb(200, 200, 215), 8.5f, FontStyle.Regular, new Rectangle(S(640), S(568), S(340), S(22)));
            lblUnity.TextAlign = ContentAlignment.MiddleRight;

            btnClose = MakeLabel("✕", Color.White, 13, FontStyle.Regular, new Rectangle(S(958), S(6), S(34), S(30)));
            btnClose.TextAlign = ContentAlignment.MiddleCenter;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Click += delegate { Close(); };
            btnMin = MakeLabel("—", Color.White, 13, FontStyle.Regular, new Rectangle(S(922), S(6), S(34), S(30)));
            btnMin.TextAlign = ContentAlignment.MiddleCenter;
            btnMin.Cursor = Cursors.Hand;
            btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };

            cmbRes.SelectedIndexChanged += delegate { SaveSettings(); };
            chkFull.CheckedChanged += delegate { SaveSettings(); };
            chkClose.CheckedChanged += delegate { SaveSettings(); };
        }

        void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(scale, scale);
            var full = new RectangleF(0, 0, 1000, 600);

            using (var bg = new LinearGradientBrush(full, Color.FromArgb(38, 8, 62), Color.FromArgb(240, 95, 110), 75f))
            {
                var blend = new ColorBlend(3);
                blend.Colors = new[] { Color.FromArgb(28, 5, 48), Color.FromArgb(120, 30, 110), Color.FromArgb(250, 120, 100) };
                blend.Positions = new[] { 0f, 0.55f, 1f };
                bg.InterpolationColors = blend;
                g.FillRectangle(bg, full);
            }
            // солнце
            using (var sun = new LinearGradientBrush(new RectangleF(660, 330, 240, 240), Color.FromArgb(255, 220, 120), Color.FromArgb(255, 90, 140), 90f))
                g.FillEllipse(sun, 660, 330, 240, 240);
            using (var stripe = new SolidBrush(Color.FromArgb(150, 120, 30, 110)))
                for (int i = 0; i < 6; i++) g.FillRectangle(stripe, 650, 450 + i * 16, 260, 4 + i * 1.5f);
            // силуэт города
            using (var city = new SolidBrush(Color.FromArgb(235, 22, 6, 34)))
                foreach (var r in skyline) g.FillRectangle(city, r);
            using (var win = new SolidBrush(Color.FromArgb(160, 255, 200, 120)))
                foreach (var p in windows) g.FillRectangle(win, p.X, p.Y, 4, 6);
            // затемнение слева
            using (var shade = new LinearGradientBrush(new RectangleF(-2, 0, 704, 600), Color.FromArgb(200, 20, 4, 34), Color.FromArgb(0, 20, 4, 34), 0f))
                g.FillRectangle(shade, 0, 0, 699, 600);

            using (var f1 = new Font("Segoe UI", 13, FontStyle.Bold))
                g.DrawString("GTZ  ·  " + Version.ToUpper(), f1, new SolidBrush(Pink), 64, 60);
            using (var f2 = new Font("Segoe UI Black", 64, FontStyle.Italic))
            {
                g.DrawString("ЖИТОМИР", f2, new SolidBrush(Color.FromArgb(200, Pink)), 60, 96);
                g.DrawString("ЖИТОМИР", f2, Brushes.White, 54, 90);
            }
            using (var f3 = new Font("Segoe UI", 14, FontStyle.Bold))
                g.DrawString("В У Л И Ц І   П О Л І С С Я", f3, new SolidBrush(Teal), 64, 210);
            using (var f4 = new Font("Segoe UI", 10, FontStyle.Regular))
                g.DrawString("Відкритий світ · авто · розшук · поліція", f4, new SolidBrush(Color.FromArgb(210, 255, 255, 255)), 66, 246);

            // панель «Що нового»
            var panel = new RectangleF(640, 60, 320, 290);
            using (var path = Rounded(panel, 14))
            using (var pb = new SolidBrush(Color.FromArgb(150, 15, 3, 26)))
            {
                g.FillPath(pb, path);
                using (var pen = new Pen(Color.FromArgb(120, Pink), 1.5f)) g.DrawPath(pen, path);
            }
            using (var fh = new Font("Segoe UI", 12, FontStyle.Bold))
                g.DrawString("ЩО НОВОГО", fh, new SolidBrush(Teal), 660, 76);
            using (var fn = new Font("Segoe UI", 9.5f, FontStyle.Regular))
            {
                float y = 110;
                foreach (var n in News)
                {
                    g.FillEllipse(new SolidBrush(Pink), 662, y + 6, 6, 6);
                    g.DrawString(n, fn, Brushes.White, new RectangleF(676, y, 270, 36));
                    y += 33;
                }
            }
            using (var line = new SolidBrush(Pink)) g.FillRectangle(line, 0, 596, 1000, 4);
        }

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        static Icon MakeIcon()
        {
            try
            {
                var bmp = new Bitmap(32, 32);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var b = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(255, 92, 158), Color.FromArgb(90, 20, 120), 90f))
                        g.FillEllipse(b, 1, 1, 30, 30);
                    using (var f = new Font("Segoe UI Black", 15, FontStyle.Italic))
                        g.DrawString("Ж", f, Brushes.White, 4, 2);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
            catch { return null; }
        }

        // ------------------------------------------------------------ state

        static string FindProjectRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 4 && dir != null; i++)
            {
                if (Directory.Exists(Path.Combine(dir, "Assets")) && Directory.Exists(Path.Combine(dir, "ProjectSettings"))) return dir;
                var parent = Directory.GetParent(dir.TrimEnd('\\', '/'));
                dir = parent != null ? parent.FullName : null;
            }
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        bool HasRepo { get { return !string.IsNullOrEmpty(repo); } }
        string LocalBuildExe { get { return Path.Combine(root, "Build", "Windows", "GTZ.exe"); } }
        string InstalledVersionFile { get { return Path.Combine(installedDir, "version.txt"); } }

        string InstalledVersion
        {
            get
            {
                try { return File.Exists(InstalledVersionFile) ? File.ReadAllText(InstalledVersionFile).Trim() : null; }
                catch { return null; }
            }
        }

        static string FindExe(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return null;
                var files = Directory.GetFiles(dir, "GTZ.exe", SearchOption.AllDirectories);
                return files.Length > 0 ? files[0] : null;
            }
            catch { return null; }
        }

        void RefreshState()
        {
            buildLog = Path.Combine(root, "Build", "build.log");
            unityExe = isDevFolder ? FindUnity(out unityVersion) : null;
            string installed = FindExe(installedDir);
            string local = File.Exists(LocalBuildExe) ? LocalBuildExe : null;
            gameExe = HasRepo ? (installed ?? local) : (local ?? installed);

            if (isDevFolder) lblUnity.Text = unityExe != null ? "Unity " + unityVersion + " ✓" : "Unity не потрібен — гра завантажується з GitHub";
            else lblUnity.Text = HasRepo ? "Джерело: github.com/" + repo : "";
            btnUnity.Enabled = unityExe != null;
            btnBuild.Enabled = unityExe != null && buildProcess == null;
            if (buildProcess != null || downloading || checking) return;

            string iv = InstalledVersion;
            if (HasRepo)
            {
                if (installed == null && latestTag != null) SetStatus("Гру не встановлено. Натисніть «ГРАТИ» — лаунчер завантажить версію " + latestTag + ".");
                else if (installed == null) SetStatus("Гру не встановлено. Натисніть «ГРАТИ», щоб завантажити.");
                else if (latestTag != null && iv != latestTag) SetStatus("Доступне оновлення: " + (iv ?? "?") + " → " + latestTag + ". Натисніть «ГРАТИ».");
                else SetStatus("Гра готова" + (iv != null ? " · версія " + iv : "") + ".");
            }
            else if (gameExe != null) SetStatus("Гра готова. Збірка від " + File.GetLastWriteTime(gameExe).ToString("dd.MM.yyyy HH:mm"));
            else if (unityExe != null) SetStatus("Гру ще не зібрано — натисніть «ГРАТИ», лаунчер збере її через Unity.");
            else SetStatus("Джерело завантаження гри ще не налаштоване (див. README → «Публікація гри»).");
            btnPlay.Text = (HasRepo && (installed == null || (latestTag != null && iv != latestTag))) ? (installed == null ? "ЗАВАНТАЖИТИ" : "ОНОВИТИ") : "ГРАТИ";
        }

        void SetStatus(string s) { lblStatus.Text = s; }

        string ProjectUnityVersion()
        {
            try
            {
                string f = Path.Combine(root, "ProjectSettings", "ProjectVersion.txt");
                foreach (var line in File.ReadAllLines(f))
                    if (line.StartsWith("m_EditorVersion:")) return line.Substring(16).Trim();
            }
            catch { }
            return null;
        }

        string FindUnity(out string version)
        {
            var found = new List<KeyValuePair<string, string>>();
            var bases = new List<string>();
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            bases.Add(Path.Combine(pf, "Unity", "Hub", "Editor"));
            bases.Add(@"C:\Program Files\Unity\Hub\Editor");
            bases.Add(@"D:\Program Files\Unity\Hub\Editor");
            bases.Add(@"D:\Unity\Hub\Editor");
            try
            {
                string sec = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UnityHub", "secondaryInstallPath.json");
                if (File.Exists(sec))
                {
                    string p = File.ReadAllText(sec).Trim().Trim('"').Replace("\\\\", "\\");
                    if (p.Length > 0) bases.Add(p);
                }
            }
            catch { }
            foreach (var b in bases)
            {
                try
                {
                    if (!Directory.Exists(b)) continue;
                    foreach (var d in Directory.GetDirectories(b))
                    {
                        string exe = Path.Combine(d, "Editor", "Unity.exe");
                        if (File.Exists(exe)) found.Add(new KeyValuePair<string, string>(Path.GetFileName(d), exe));
                    }
                }
                catch { }
            }
            version = null;
            if (found.Count == 0) return null;
            string want = ProjectUnityVersion();
            foreach (var kv in found) if (kv.Key == want) { version = kv.Key; return kv.Value; }
            found.Sort(delegate (KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return CompareVersions(b.Key, a.Key); });
            version = found[0].Key;
            return found[0].Value;
        }

        static int CompareVersions(string a, string b)
        {
            var na = Regex.Matches(a, @"\d+");
            var nb = Regex.Matches(b, @"\d+");
            for (int i = 0; i < Math.Max(na.Count, nb.Count); i++)
            {
                long x = i < na.Count ? long.Parse(na[i].Value) : 0;
                long y = i < nb.Count ? long.Parse(nb[i].Value) : 0;
                if (x != y) return x.CompareTo(y);
            }
            return 0;
        }

        // ------------------------------------------------------------ settings

        string SettingsFile { get { return Path.Combine(appDataDir, "launcher.ini"); } }

        void LoadSettings()
        {
            int res = 0;
            bool full = true, close = true;
            repo = DefaultRepo;
            try
            {
                var files = new List<string> { SettingsFile, Path.Combine(root, "launcher.ini") };
                foreach (var file in files)
                {
                    if (!File.Exists(file)) continue;
                    foreach (var line in File.ReadAllLines(file))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                        if (k == "res") int.TryParse(v, out res);
                        if (k == "fullscreen") full = v == "1";
                        if (k == "close") close = v == "1";
                        if (k == "repo" && v.Length > 0) repo = v;
                    }
                }
            }
            catch { }
            cmbRes.SelectedIndex = Math.Max(0, Math.Min(res, ResNames.Length - 1));
            chkFull.Checked = full;
            chkClose.Checked = close;
        }

        void SaveSettings()
        {
            if (cmbRes == null || cmbRes.SelectedIndex < 0 || appDataDir == null) return;
            try
            {
                Directory.CreateDirectory(appDataDir);
                string text = "res=" + cmbRes.SelectedIndex + "\r\nfullscreen=" + (chkFull.Checked ? "1" : "0") + "\r\nclose=" + (chkClose.Checked ? "1" : "0") + "\r\n";
                if (HasRepo && repo != DefaultRepo) text += "repo=" + repo + "\r\n";
                File.WriteAllText(SettingsFile, text);
            }
            catch { }
        }

        // ------------------------------------------------------------ updates (GitHub Releases)

        WebClient NewClient()
        {
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "GTZ-Launcher";
            wc.Encoding = Encoding.UTF8;
            return wc;
        }

        void CheckUpdates(bool thenPlay)
        {
            if (!HasRepo || checking || downloading) return;
            checking = true;
            playAfterCheck = thenPlay;
            SetStatus("Перевіряю оновлення…");
            var wc = NewClient();
            wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            wc.DownloadStringCompleted += delegate (object sender, DownloadStringCompletedEventArgs e)
            {
                checking = false;
                if (e.Error == null)
                {
                    var tag = Regex.Match(e.Result, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    var url = Regex.Match(e.Result, "\"browser_download_url\"\\s*:\\s*\"([^\"]*" + Regex.Escape(GameZipName) + ")\"");
                    if (tag.Success && url.Success)
                    {
                        latestTag = tag.Groups[1].Value;
                        latestZipUrl = url.Groups[1].Value;
                    }
                }
                RefreshState();
                if (e.Error != null)
                    SetStatus(FindExe(installedDir) != null ? "Немає зв'язку з сервером оновлень — можна грати в встановлену версію." : "Не вдалося перевірити оновлення: " + e.Error.Message);
                else if (latestZipUrl == null)
                    SetStatus("На GitHub ще немає опублікованої збірки гри.");
                if (playAfterCheck) { playAfterCheck = false; Play(); }
                wc.Dispose();
            };
            try { wc.DownloadStringAsync(new Uri("https://api.github.com/repos/" + repo + "/releases/latest")); }
            catch (Exception ex) { checking = false; SetStatus("Помилка: " + ex.Message); }
        }

        void DownloadGame()
        {
            if (latestZipUrl == null || downloading) return;
            downloading = true;
            Directory.CreateDirectory(appDataDir);
            string zip = Path.Combine(appDataDir, "download.zip");
            downloader = NewClient();
            progress.Style = ProgressBarStyle.Continuous;
            progress.Value = 0;
            progress.Visible = true;
            btnPlay.Text = "…";
            btnPlay.Enabled = false;
            downloader.DownloadProgressChanged += delegate (object sender, DownloadProgressChangedEventArgs e)
            {
                progress.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
                string total = e.TotalBytesToReceive > 0 ? " / " + (e.TotalBytesToReceive / 1048576) + " МБ" : "";
                SetStatus("Завантаження " + latestTag + ": " + e.ProgressPercentage + "%  (" + (e.BytesReceived / 1048576) + total + ")");
            };
            downloader.DownloadFileCompleted += delegate (object sender, System.ComponentModel.AsyncCompletedEventArgs e)
            {
                downloader.Dispose();
                downloader = null;
                if (e.Cancelled || e.Error != null)
                {
                    FinishDownload(false, e.Error != null ? e.Error.Message : "скасовано");
                    return;
                }
                SetStatus("Розпаковую гру…");
                progress.Style = ProgressBarStyle.Marquee;
                string tag = latestTag;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err = null;
                    try { Install(zip, tag); }
                    catch (Exception ex) { err = ex.Message; }
                    BeginInvoke(new MethodInvoker(delegate { FinishDownload(err == null, err); }));
                });
            };
            try { downloader.DownloadFileAsync(new Uri(latestZipUrl), zip); }
            catch (Exception ex) { FinishDownload(false, ex.Message); }
        }

        void Install(string zip, string tag)
        {
            string tmp = Path.Combine(appDataDir, "Game_new");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            ZipFile.ExtractToDirectory(zip, tmp);
            File.WriteAllText(Path.Combine(tmp, "version.txt"), tag);
            if (Directory.Exists(installedDir)) Directory.Delete(installedDir, true);
            Directory.Move(tmp, installedDir);
            try { File.Delete(zip); } catch { }
        }

        void FinishDownload(bool ok, string error)
        {
            downloading = false;
            progress.Visible = false;
            btnPlay.Enabled = true;
            RefreshState();
            if (ok)
            {
                SetStatus("Гру встановлено: " + latestTag);
                LaunchGame();
            }
            else
            {
                SetStatus("Помилка завантаження: " + error);
                MessageBox.Show(this, "Не вдалося завантажити гру:\n" + error + "\n\nПеревірте інтернет і спробуйте ще раз." +
                    "\nЯкщо гра запущена — закрийте її перед оновленням.", "GTZ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------ actions

        void Play()
        {
            if (buildProcess != null || downloading) { SetStatus("Зачекайте…"); return; }
            if (checking) { playAfterCheck = true; return; }
            RefreshState();

            if (HasRepo)
            {
                string installed = FindExe(installedDir);
                if (latestTag == null && latestZipUrl == null && installed == null) { CheckUpdates(true); return; }
                bool needUpdate = latestZipUrl != null && (installed == null || InstalledVersion != latestTag);
                if (needUpdate) { DownloadGame(); return; }
                if (gameExe != null) { LaunchGame(); return; }
                MessageBox.Show(this, "На GitHub ще немає збірки гри. Спробуйте пізніше.", "GTZ", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (gameExe != null) { LaunchGame(); return; }
            if (unityExe != null)
            {
                var r = MessageBox.Show(this,
                    "Гру ще не зібрано.\n\nЛаунчер зараз збере її через Unity " + unityVersion + ". Перша збірка займає 5–20 хвилин.\n\nПочати?",
                    "GTZ — збірка", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r == DialogResult.Yes) StartBuild(true);
                return;
            }
            MessageBox.Show(this,
                "Джерело завантаження гри ще не налаштоване.\n\nРозробник має один раз опублікувати збірку на GitHub (див. README → «Публікація гри»), " +
                "після цього лаунчер сам завантажуватиме гру — Unity гравцям не потрібен.",
                "GTZ", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void LaunchGame()
        {
            if (gameExe == null || !File.Exists(gameExe)) { RefreshState(); if (gameExe == null) return; }
            var args = new StringBuilder();
            int i = Math.Max(0, cmbRes.SelectedIndex);
            if (ResValues[i, 0] > 0) args.Append("-screen-width " + ResValues[i, 0] + " -screen-height " + ResValues[i, 1] + " ");
            args.Append("-screen-fullscreen " + (chkFull.Checked ? "1" : "0"));
            if (!chkFull.Checked) args.Append(" -window-mode windowed");
            try
            {
                var psi = new ProcessStartInfo(gameExe, args.ToString());
                psi.WorkingDirectory = Path.GetDirectoryName(gameExe);
                Process.Start(psi);
                SetStatus("Гру запущено. Гарної гри!");
                if (chkClose.Checked) Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не вдалося запустити гру:\n" + ex.Message, "GTZ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void StartBuild(bool thenPlay)
        {
            if (unityExe == null || buildProcess != null) return;
            if (File.Exists(Path.Combine(root, "Temp", "UnityLockfile")) && Process.GetProcessesByName("Unity").Length > 0)
            {
                MessageBox.Show(this, "Схоже, проєкт відкритий у редакторі Unity.\nЗакрийте Unity або зберіть гру з меню редактора: GTZ → Зібрати гру (Windows).",
                    "GTZ — збірка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            playAfterBuild = thenPlay;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(buildLog));
                if (File.Exists(buildLog)) File.Delete(buildLog);
                string args = "-batchmode -quit -projectPath \"" + root.TrimEnd('\\') + "\" -buildTarget Win64 " +
                              "-executeMethod GTZ.EditorTools.BuildScript.BuildWindows -logFile \"" + buildLog + "\"";
                var psi = new ProcessStartInfo(unityExe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                buildProcess = new Process();
                buildProcess.StartInfo = psi;
                buildProcess.EnableRaisingEvents = true;
                buildProcess.Exited += delegate { BeginInvoke(new MethodInvoker(OnBuildFinished)); };
                buildProcess.Start();
                progress.Style = ProgressBarStyle.Marquee;
                progress.Visible = true;
                btnBuild.Enabled = false;
                btnPlay.Text = "ЗБІРКА…";
                SetStatus("Unity збирає гру… (перший раз — довго)");
                logTimer.Start();
            }
            catch (Exception ex)
            {
                buildProcess = null;
                MessageBox.Show(this, "Не вдалося запустити Unity:\n" + ex.Message, "GTZ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void UpdateBuildStatus()
        {
            if (buildProcess == null) return;
            string last = LastMeaningfulLogLine();
            if (last != null) SetStatus("Збірка: " + (last.Length > 80 ? last.Substring(0, 80) + "…" : last));
        }

        string LastMeaningfulLogLine()
        {
            try
            {
                if (!File.Exists(buildLog)) return null;
                string text;
                using (var fs = new FileStream(buildLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long start = Math.Max(0, fs.Length - 8192);
                    fs.Seek(start, SeekOrigin.Begin);
                    using (var sr = new StreamReader(fs, Encoding.UTF8)) text = sr.ReadToEnd();
                }
                var lines = text.Split('\n');
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string l = lines[i].Trim();
                    if (l.Length > 8 && !l.StartsWith("UnityEngine") && !l.StartsWith("(Filename")) return l;
                }
            }
            catch { }
            return null;
        }

        void OnBuildFinished()
        {
            int code = -1;
            try { code = buildProcess.ExitCode; } catch { }
            buildProcess = null;
            logTimer.Stop();
            progress.Visible = false;
            btnPlay.Text = "ГРАТИ";
            RefreshState();
            if (code == 0 && File.Exists(LocalBuildExe))
            {
                SetStatus("Збірку завершено!");
                gameExe = LocalBuildExe;
                if (playAfterBuild) LaunchGame();
            }
            else
            {
                SetStatus("Збірка не вдалася (код " + code + "). Дивіться Build\\build.log");
                var r = MessageBox.Show(this, "Збірка не вдалася. Відкрити лог?\n\nОстанній рядок:\n" + (LastMeaningfulLogLine() ?? "—"),
                    "GTZ — помилка збірки", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
                if (r == DialogResult.Yes && File.Exists(buildLog))
                {
                    try { Process.Start("notepad.exe", "\"" + buildLog + "\""); } catch { }
                }
            }
        }

        void OpenInUnity()
        {
            if (unityExe == null) return;
            try
            {
                Process.Start(unityExe, "-projectPath \"" + root.TrimEnd('\\') + "\"");
                SetStatus("Відкриваю проєкт у Unity " + unityVersion + "…");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "GTZ"); }
        }

        void OpenFolder()
        {
            string dir = gameExe != null ? Path.GetDirectoryName(gameExe) : (isDevFolder ? root : appDataDir);
            if (!Directory.Exists(dir)) dir = root;
            try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (buildProcess != null || downloading)
            {
                var r = MessageBox.Show(this, downloading ? "Йде завантаження гри. Перервати?" : "Йде збірка гри. Закрити лаунчер? (збірка продовжиться у фоні)", "GTZ",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (r != DialogResult.Yes) { e.Cancel = true; return; }
                if (downloader != null) try { downloader.CancelAsync(); } catch { }
            }
            SaveSettings();
            base.OnFormClosing(e);
        }
    }
}
