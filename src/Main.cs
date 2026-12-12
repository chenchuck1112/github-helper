using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        try
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | (SecurityProtocolType)192;
            ServicePointManager.DefaultConnectionLimit = 32;
            ServicePointManager.Expect100Continue = false;
        }
        catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => MessageBox.Show(e.Exception.Message, "错误");
        Application.Run(new MainForm());
    }
}

class Mirror
{
    public string Name;
    public string Prefix;
    public bool Ok;
    public long Speed;
}

class MainForm : Form
{
    [System.Runtime.InteropServices.DllImport("psapi.dll")]
    static extern bool EmptyWorkingSet(IntPtr hProcess);

    TextBox txtRepo;
    ComboBox cbLang;
    TextBox txtUrl;
    CheckBox chkAuto;
    CheckBox chkAutoDL;
    Button btnTest;
    Button btnDL;
    Label lblDL;
    Label lblStatus;
    Label lblPing;
    Button btnCheck;
    ProgressBar bar;
    NotifyIcon ni;

    List<Mirror> mirrors = new List<Mirror>();
    bool busy;
    bool downloading;
    volatile bool cancelFlag;
    string lastClip = "";

    static readonly Color Ink = Color.FromArgb(36, 41, 47);
    static readonly Color SubC = Color.FromArgb(110, 120, 135);
    static readonly Color BgC = Color.FromArgb(246, 248, 251);
    static readonly Color CardC = Color.White;
    static readonly Color LineC = Color.FromArgb(208, 215, 222);
    static readonly Color BlueC = Color.FromArgb(31, 111, 235);

    public MainForm()
    {
        InitMirrors();

        Text = "GitHub 浏览助手";
        ClientSize = new Size(780, 606);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgC;
        Font = new Font("Microsoft YaHei UI", 9F);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { }

        Label title = new Label();
        title.Text = "GitHub 浏览助手";
        title.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
        title.ForeColor = Ink;
        title.SetBounds(26, 14, 460, 38);
        Controls.Add(title);

        Label sub = new Label();
        sub.Text = "复制链接自动下载 · 看代码、找热门项目 · 不用记网址";
        sub.ForeColor = SubC;
        sub.SetBounds(28, 52, 600, 20);
        Controls.Add(sub);

        Panel cardA = new Panel();
        cardA.BackColor = CardC;
        cardA.SetBounds(20, 80, 740, 172);
        Controls.Add(cardA);

        Label la1 = new Label();
        la1.Text = "仓库或关键词（例：torvalds/linux）";
        la1.ForeColor = SubC;
        la1.SetBounds(18, 10, 340, 18);
        cardA.Controls.Add(la1);

        txtRepo = new TextBox();
        txtRepo.SetBounds(18, 28, 704, 26);
        txtRepo.Font = new Font("Microsoft YaHei UI", 10F);
        cardA.Controls.Add(txtRepo);

        Label la2 = new Label();
        la2.Text = "语言";
        la2.ForeColor = SubC;
        la2.SetBounds(18, 64, 40, 18);
        cardA.Controls.Add(la2);

        cbLang = new ComboBox();
        cbLang.DropDownStyle = ComboBoxStyle.DropDownList;
        cbLang.SetBounds(18, 82, 150, 26);
        cbLang.Items.AddRange(new object[] { "全部语言", "C#", "C++", "Python", "JavaScript", "TypeScript", "Java", "Go", "Rust", "Lua", "Shell" });
        cbLang.SelectedIndex = 0;
        cardA.Controls.Add(cbLang);

        Button bLangHot = MkBtn("该语言热门", 180, 80, 116, false);
        bLangHot.Click += (s, e) => OpenLang();
        cardA.Controls.Add(bLangHot);

        Button bTrend = MkBtn("热门榜", 306, 80, 96, true);
        bTrend.Click += (s, e) => OpenUrl("https://github.com/trending");
        cardA.Controls.Add(bTrend);

        Button bDaily = MkBtn("每日热门", 412, 80, 104, false);
        bDaily.Click += (s, e) => OpenUrl("https://github.com/trending?since=daily");
        cardA.Controls.Add(bDaily);

        Button bSearch = MkBtn("搜索项目", 18, 122, 110, false);
        bSearch.Click += (s, e) => DoSearch();
        cardA.Controls.Add(bSearch);

        Button bRepo = MkBtn("打开仓库", 140, 122, 110, true);
        bRepo.Click += (s, e) => DoRepo();
        cardA.Controls.Add(bRepo);

        Button bCode = MkBtn("代码模式", 262, 122, 110, false);
        bCode.Click += (s, e) => DoCode();
        cardA.Controls.Add(bCode);

        btnCheck = MkBtn("检查连通", 384, 122, 110, false);
        btnCheck.Click += (s, e) => CheckAsync();
        cardA.Controls.Add(btnCheck);

        Button bGitee = MkBtn("打开 Gitee", 506, 122, 110, false);
        bGitee.Click += (s, e) => OpenUrl("https://gitee.com/explore");
        cardA.Controls.Add(bGitee);

        Panel cardB = new Panel();
        cardB.BackColor = CardC;
        cardB.SetBounds(20, 262, 740, 200);
        Controls.Add(cardB);

        Label lb1 = new Label();
        lb1.Text = "文件地址（复制 GitHub 链接后自动填入并下载）";
        lb1.ForeColor = SubC;
        lb1.SetBounds(18, 10, 460, 18);
        cardB.Controls.Add(lb1);

        txtUrl = new TextBox();
        txtUrl.SetBounds(18, 28, 704, 26);
        txtUrl.Font = new Font("Microsoft YaHei UI", 9F);
        cardB.Controls.Add(txtUrl);

        chkAuto = new CheckBox();
        chkAuto.Text = "自动识别剪贴板";
        chkAuto.SetBounds(18, 60, 150, 22);
        chkAuto.Checked = true;
        chkAuto.ForeColor = Ink;
        cardB.Controls.Add(chkAuto);

        chkAutoDL = new CheckBox();
        chkAutoDL.Text = "识别到文件链接后自动下载";
        chkAutoDL.SetBounds(172, 60, 240, 22);
        chkAutoDL.Checked = true;
        chkAutoDL.ForeColor = Ink;
        cardB.Controls.Add(chkAutoDL);

        btnTest = MkBtn("测速", 18, 88, 100, true);
        btnTest.Click += (s, e) => DoTest(false);
        cardB.Controls.Add(btnTest);

        btnDL = MkBtn("下载", 130, 88, 110, false);
        btnDL.BackColor = BlueC;
        btnDL.FlatAppearance.BorderSize = 0;
        btnDL.ForeColor = Color.White;
        btnDL.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
        btnDL.Click += (s, e) => OnDownloadClick();
        cardB.Controls.Add(btnDL);

        Button btnDir = MkBtn("打开目录", 252, 88, 110, false);
        btnDir.Click += (s, e) => OpenDir();
        cardB.Controls.Add(btnDir);

        bar = new ProgressBar();
        bar.SetBounds(18, 130, 704, 16);
        bar.Minimum = 0;
        bar.Maximum = 1000;
        cardB.Controls.Add(bar);

        lblDL = new Label();
        lblDL.Text = "把 GitHub 文件链接复制下来就行，会自动识别开下。";
        lblDL.ForeColor = SubC;
        lblDL.SetBounds(18, 154, 704, 20);
        cardB.Controls.Add(lblDL);

        Panel tip = new Panel();
        tip.BackColor = CardC;
        tip.SetBounds(20, 470, 740, 92);
        Controls.Add(tip);

        Label tips = new Label();
        tips.ForeColor = Color.FromArgb(90, 100, 115);
        tips.SetBounds(18, 12, 704, 72);
        tips.Text =
            "· 复制 release / archive / raw 链接后会自动测速并下载，文件存到 下载\\GitHub，中断可续传\r\n" +
            "· 最小化窗口会缩到托盘，后台继续监听剪贴板；托盘图标右键可显示窗口或退出\r\n" +
            "· 输入 owner/repo 点「打开仓库」，点「代码模式」用网页版 VS Code 读代码；打不开先点「检查连通」";
        tip.Controls.Add(tips);

        lblStatus = new Label();
        lblStatus.Text = "就绪";
        lblStatus.ForeColor = SubC;
        lblStatus.SetBounds(26, 574, 470, 20);
        Controls.Add(lblStatus);

        lblPing = new Label();
        lblPing.Text = "";
        lblPing.ForeColor = SubC;
        lblPing.TextAlign = ContentAlignment.MiddleRight;
        lblPing.SetBounds(500, 574, 254, 20);
        Controls.Add(lblPing);

        ni = new NotifyIcon();
        if (Icon != null) ni.Icon = Icon;
        ni.Text = "GitHub 浏览助手";
        ni.Visible = true;
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add("显示窗口", null, (s, e) => Restore());
        menu.Items.Add("打开下载目录", null, (s, e) => OpenDir());
        menu.Items.Add("检查连通", null, (s, e) => CheckAsync());
        menu.Items.Add("-");
        menu.Items.Add("退出", null, (s, e) => { ni.Visible = false; Close(); });
        ni.ContextMenuStrip = menu;
        ni.DoubleClick += (s, e) => Restore();

        Resize += (s, e) =>
        {
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                TrimMemory();
                try { ni.ShowBalloonTip(1500, "GitHub 浏览助手", "已缩到托盘，复制 GitHub 链接会自动识别。", ToolTipIcon.Info); }
                catch { }
            }
        };

        FormClosing += (s, e) =>
        {
            cancelFlag = true;
            ni.Visible = false;
        };

        System.Windows.Forms.Timer clip = new System.Windows.Forms.Timer();
        clip.Interval = 800;
        clip.Tick += (s, e) => OnClipTick();
        clip.Start();

        System.Windows.Forms.Timer trim = new System.Windows.Forms.Timer();
        trim.Interval = 20000;
        trim.Tick += (s, e) =>
        {
            trim.Stop();
            if (WindowState != FormWindowState.Minimized) TrimMemory();
        };
        trim.Start();

        KeyPreview = true;
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter && txtRepo.Focused)
            {
                DoRepo();
                e.Handled = true;
            }
        };
    }

    void Restore()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    void TrimMemory()
    {
        try { EmptyWorkingSet(Process.GetCurrentProcess().Handle); }
        catch { }
    }

    void InitMirrors()
    {
        string[,] list = {
            { "ghproxy.imciel.com", "https://ghproxy.imciel.com/" },
            { "gh.monlor.com",      "https://gh.monlor.com/" },
            { "ghproxy.net",        "https://ghproxy.net/" },
            { "gh-proxy.org",       "https://gh-proxy.org/" },
            { "gh-proxy.com",       "https://gh-proxy.com/" },
            { "ghpr.cc",            "https://ghpr.cc/" },
            { "ghfast.top",         "https://ghfast.top/" },
            { "gh.llkk.cc",         "https://gh.llkk.cc/" },
            { "hub.gitmirror.com",  "https://hub.gitmirror.com/" },
            { "ghproxy.cc",         "https://ghproxy.cc/" }
        };
        for (int i = 0; i < list.GetLength(0); i++)
        {
            Mirror m = new Mirror();
            m.Name = list[i, 0];
            m.Prefix = list[i, 1];
            mirrors.Add(m);
        }
    }

    Button MkBtn(string text, int x, int y, int w, bool primary)
    {
        Button b = new Button();
        b.Text = text;
        b.SetBounds(x, y, w, 32);
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = LineC;
        b.BackColor = primary ? Ink : CardC;
        b.ForeColor = primary ? Color.White : Ink;
        b.Cursor = Cursors.Hand;
        b.Font = new Font("Microsoft YaHei UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular);
        b.UseVisualStyleBackColor = false;
        return b;
    }

    void OpenUrl(string u)
    {
        try
        {
            Process.Start(u);
            lblStatus.Text = "已打开：" + u;
        }
        catch (Exception ex)
        {
            MessageBox.Show("打开失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void OpenDir()
    {
        string dir = DownloadDir();
        try
        {
            Directory.CreateDirectory(dir);
            Process.Start(dir);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "提示"); }
    }

    string DownloadDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "GitHub");
    }

    string Repo()
    {
        string s = txtRepo.Text.Trim();
        if (s == "") return "";
        s = s.Replace("https://", "").Replace("http://", "");
        if (s.StartsWith("www.")) s = s.Substring(4);
        if (s.StartsWith("github.com/")) s = s.Substring(11);
        if (s.StartsWith("/")) s = s.Substring(1);
        if (s.EndsWith("/")) s = s.Substring(0, s.Length - 1);
        if (s.EndsWith(".git")) s = s.Substring(0, s.Length - 4);
        string[] parts = s.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2) return parts[0] + "/" + parts[1];
        return s;
    }

    void DoRepo()
    {
        string r = Repo();
        if (r == "" || r.IndexOf('/') < 0)
        {
            lblStatus.Text = "请先输入 owner/repo，例如 torvalds/linux";
            MessageBox.Show("仓库格式为 owner/repo，例如 torvalds/linux", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        OpenUrl("https://github.com/" + r);
    }

    void DoCode()
    {
        string r = Repo();
        if (r == "" || r.IndexOf('/') < 0)
        {
            MessageBox.Show("仓库格式为 owner/repo，例如 microsoft/vscode", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        OpenUrl("https://github.dev/" + r);
    }

    void DoSearch()
    {
        string q = txtRepo.Text.Trim();
        if (q == "") q = "awesome";
        OpenUrl("https://github.com/search?q=" + Uri.EscapeDataString(q) + "&type=repositories");
    }

    string LangSlug()
    {
        switch (cbLang.SelectedIndex)
        {
            case 1: return "csharp";
            case 2: return "cpp";
            case 3: return "python";
            case 4: return "javascript";
            case 5: return "typescript";
            case 6: return "java";
            case 7: return "go";
            case 8: return "rust";
            case 9: return "lua";
            case 10: return "shell";
            default: return "";
        }
    }

    void OpenLang()
    {
        string slug = LangSlug();
        if (slug == "") OpenUrl("https://github.com/trending");
        else OpenUrl("https://github.com/trending/" + slug);
    }

    void CheckAsync()
    {
        btnCheck.Enabled = false;
        lblPing.Text = "检测中...";
        lblStatus.Text = "正在检测 github.com 与 github.dev…";
        Task.Run(() =>
        {
            string a = Probe("https://github.com");
            string b = Probe("https://github.dev");
            BeginInvoke((Action)(() =>
            {
                btnCheck.Enabled = true;
                lblPing.Text = "github.com：" + a + "   github.dev：" + b;
                lblStatus.Text = a.StartsWith("可用") ? "当前可以打开。" : "当前打不开，网络波动，换个时段再试。";
            }));
        });
    }

    string Probe(string url)
    {
        Stopwatch sw = Stopwatch.StartNew();
        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.Timeout = 7000;
            req.ReadWriteTimeout = 7000;
            req.AllowAutoRedirect = true;
            req.AddRange(0, 1023);
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                using (Stream st = resp.GetResponseStream())
                {
                    byte[] buf = new byte[1024];
                    st.Read(buf, 0, buf.Length);
                }
            }
            sw.Stop();
            return "可用 " + sw.ElapsedMilliseconds + "ms";
        }
        catch (Exception ex)
        {
            sw.Stop();
            WebException we = ex as WebException;
            if (we != null && we.Status == WebExceptionStatus.Timeout) return "超时";
            return "不可用";
        }
    }

    void OnClipTick()
    {
        if (!chkAuto.Checked) return;
        if (downloading || busy) return;
        string t;
        try
        {
            if (!Clipboard.ContainsText()) return;
            t = Clipboard.GetText();
        }
        catch { return; }
        if (t == null) return;
        t = t.Trim();
        if (t == "" || t == lastClip) return;
        string u = ExtractGithubUrl(t);
        if (u == "") return;
        lastClip = t;
        if (txtUrl.Text.Trim() != u) txtUrl.Text = u;
        if (chkAutoDL.Checked && IsFileLink(u))
        {
            lblDL.Text = "已识别链接，正在测速…";
            DoTest(true);
        }
        else if (IsFileLink(u))
        {
            lblDL.Text = "已识别文件链接，点「下载」开始。";
        }
        else
        {
            lblDL.Text = "已识别页面链接（不是文件），点「测速」可尝试下载。";
        }
    }

    string ExtractGithubUrl(string text)
    {
        if (text == null) return "";
        Match m = Regex.Match(text, @"https?://(?:www\.)?(?:github\.com|raw\.githubusercontent\.com)/[^\s""'<>]+", RegexOptions.IgnoreCase);
        if (!m.Success) return "";
        return m.Value.TrimEnd('.', ',', ')', ']', '。', '，', '）');
    }

    bool IsFileLink(string u)
    {
        string x = u.ToLower();
        return x.Contains("/releases/download/") || x.Contains("/archive/") || x.Contains("/raw/") || x.Contains("raw.githubusercontent.com");
    }

    string NormalizeUrl(string s)
    {
        s = (s == null) ? "" : s.Trim().Trim('"');
        if (s == "") return "";
        string m = ExtractGithubUrl(s);
        if (m != "") return m;
        if (s.StartsWith("http://") || s.StartsWith("https://")) return s;
        return "";
    }

    void DoTest(bool thenDownload)
    {
        string url = NormalizeUrl(txtUrl.Text);
        if (url == "")
        {
            lblDL.Text = "先把 GitHub 文件链接复制下来（自动识别），或粘贴到上面。";
            return;
        }
        if (busy || downloading) return;
        busy = true;
        btnTest.Enabled = false;
        lblDL.Text = "正在并发测速，最多十几秒…";
        bar.Value = 0;

        Task.Run(() =>
        {
            SemaphoreSlim sem = new SemaphoreSlim(3);
            List<Task> tasks = new List<Task>();
            foreach (Mirror m in mirrors)
            {
                Mirror mm = m;
                tasks.Add(Task.Run(() =>
                {
                    sem.Wait();
                    try { Measure(mm, url); }
                    finally { sem.Release(); }
                }));
            }
            Task.WaitAll(tasks.ToArray());

            Mirror best = null;
            foreach (Mirror m in mirrors)
                if (m.Ok && (best == null || m.Speed > best.Speed)) best = m;

            BeginInvoke((Action)(() =>
            {
                busy = false;
                btnTest.Enabled = true;
                if (best == null)
                {
                    lblDL.Text = "所有通道都不可用，可能网络受限，稍后重试。";
                    return;
                }
                lblDL.Text = "最快通道：" + best.Name + "（" + FmtSpeed(best.Speed) + "）";
                if (thenDownload) StartDownload(best);
            }));
        });
    }

    void Measure(Mirror m, string url)
    {
        Stopwatch sw = Stopwatch.StartNew();
        long got = 0;
        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(m.Prefix + url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;
            req.AllowAutoRedirect = true;
            req.AddRange(0, 524287);
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                using (Stream s = resp.GetResponseStream())
                {
                    byte[] buf = new byte[65536];
                    while (got < 524288)
                    {
                        int n = s.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        got += n;
                    }
                }
            }
            sw.Stop();
            m.Speed = got > 0 ? (long)(got / Math.Max(0.05, sw.Elapsed.TotalSeconds)) : 0;
            m.Ok = got > 16384;
        }
        catch
        {
            sw.Stop();
            m.Ok = false;
            m.Speed = 0;
        }
    }

    void OnDownloadClick()
    {
        if (downloading)
        {
            cancelFlag = true;
            lblDL.Text = "正在停止，已下载部分会保留，下次可续传…";
            return;
        }
        string url = NormalizeUrl(txtUrl.Text);
        if (url == "")
        {
            lblDL.Text = "先把 GitHub 文件链接复制下来，或粘贴到上面。";
            return;
        }
        Mirror best = null;
        foreach (Mirror m in mirrors)
            if (m.Ok && (best == null || m.Speed > best.Speed)) best = m;
        if (best == null) DoTest(true);
        else StartDownload(best);
    }

    void StartDownload(Mirror best)
    {
        if (downloading) return;
        string url = NormalizeUrl(txtUrl.Text);
        if (url == "") return;
        downloading = true;
        cancelFlag = false;
        btnDL.Text = "停止";
        btnTest.Enabled = false;
        bar.Value = 0;
        lblDL.Text = "正在通过 " + best.Name + " 下载…";
        Task.Run(() => DownloadWorker(url, best));
    }

    void DownloadWorker(string url, Mirror best)
    {
        string dir = DownloadDir();
        try { Directory.CreateDirectory(dir); }
        catch (Exception ex)
        {
            Finish("创建目录失败：" + ex.Message);
            return;
        }
        string name = GetFileName(url);
        string target = Path.Combine(dir, name);
        string part = target + ".part";

        long existing = 0;
        try { if (File.Exists(part)) existing = new FileInfo(part).Length; }
        catch { existing = 0; }

        try
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(best.Prefix + url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            req.AllowAutoRedirect = true;
            if (existing > 0) req.AddRange(existing);

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                long total = 0;
                if (resp.ContentLength > 0) total = resp.ContentLength + existing;

                using (Stream s = resp.GetResponseStream())
                using (FileStream fs = new FileStream(part, existing > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] buf = new byte[131072];
                    long done = existing;
                    Stopwatch sw = Stopwatch.StartNew();
                    long lastPush = 0;
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (cancelFlag) break;
                        fs.Write(buf, 0, n);
                        done += n;
                        long ms = sw.ElapsedMilliseconds;
                        if (ms - lastPush > 250)
                        {
                            lastPush = ms;
                            double sp = done / Math.Max(0.1, sw.Elapsed.TotalSeconds);
                            long d1 = done; long t1 = total;
                            BeginInvoke((Action)(() => UpdateProgress(d1, t1, sp)));
                        }
                    }
                }
            }

            if (cancelFlag)
            {
                BeginInvoke((Action)(() =>
                {
                    downloading = false;
                    btnDL.Text = "下载";
                    btnTest.Enabled = true;
                    lblDL.Text = "已停止，进度已保留，再点「下载」可续传。";
                }));
                return;
            }

            if (File.Exists(target)) File.Delete(target);
            File.Move(part, target);
            long size = new FileInfo(target).Length;
            BeginInvoke((Action)(() =>
            {
                downloading = false;
                btnDL.Text = "下载";
                btnTest.Enabled = true;
                bar.Value = 1000;
                lblDL.Text = "完成：" + target;
                Notify("下载完成：" + FmtSize(size), name);
                TrimMemory();
            }));
        }
        catch (Exception ex)
        {
            Finish("下载失败：" + ex.Message);
        }
    }

    void Finish(string msg)
    {
        BeginInvoke((Action)(() =>
        {
            downloading = false;
            btnDL.Text = "下载";
            btnTest.Enabled = true;
            lblDL.Text = msg;
        }));
    }

    void UpdateProgress(long done, long total, double speed)
    {
        if (total > 0)
        {
            int v = (int)(done * 1000 / total);
            if (v < 0) v = 0;
            if (v > 1000) v = 1000;
            bar.Value = v;
        }
        string txt = FmtSize(done);
        if (total > 0) txt += " / " + FmtSize(total) + "（" + (done * 100 / total) + "%）";
        txt += "   " + FmtSpeed((long)speed);
        if (total > done && speed > 1000) txt += "   剩余 " + FmtTime((total - done) / speed);
        lblDL.Text = txt;
    }

    string GetFileName(string url)
    {
        string s = url;
        int q = s.IndexOf('?');
        if (q >= 0) s = s.Substring(0, q);
        int i = s.LastIndexOf('/');
        string name = (i >= 0) ? s.Substring(i + 1) : s;
        if (name == "" || name.IndexOf('.') < 0) name = "download.bin";
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name;
    }

    string FmtSize(long b)
    {
        if (b < 1024) return b + " B";
        if (b < 1048576) return (b / 1024.0).ToString("0.0") + " KB";
        if (b < 1073741824L) return (b / 1048576.0).ToString("0.0") + " MB";
        return (b / 1073741824.0).ToString("0.00") + " GB";
    }

    string FmtSpeed(long bps)
    {
        if (bps < 1024) return bps + " B/s";
        if (bps < 1048576) return (bps / 1024.0).ToString("0.0") + " KB/s";
        return (bps / 1048576.0).ToString("0.00") + " MB/s";
    }

    string FmtTime(double sec)
    {
        if (sec < 60) return ((int)sec) + " 秒";
        if (sec < 3600) return ((int)(sec / 60)) + " 分 " + ((int)(sec % 60)) + " 秒";
        return ((int)(sec / 3600)) + " 小时 " + ((int)((sec % 3600) / 60)) + " 分";
    }

    void Notify(string title, string msg)
    {
        try { ni.ShowBalloonTip(2500, title, msg, ToolTipIcon.Info); }
        catch { }
    }
}
