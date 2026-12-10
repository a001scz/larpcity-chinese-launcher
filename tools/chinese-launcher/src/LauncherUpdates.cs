using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class LarpReleaseAsset
{
    public string name { get; set; }
    public string browser_download_url { get; set; }
    public string digest { get; set; }
    public long size { get; set; }
}

internal sealed class LarpTag
{
    public string name { get; set; }
}

internal sealed class LarpRelease
{
    public string tag_name { get; set; }
    public string name { get; set; }
    public string body { get; set; }
    public string html_url { get; set; }
    public string published_at { get; set; }
    public bool prerelease { get; set; }
    public bool draft { get; set; }
    public bool details_loaded { get; set; }
    public List<LarpReleaseAsset> assets { get; set; }

    public LarpReleaseAsset FullAsset()
    {
        string expected = "larp-" + tag_name + "-windows-FULL.zip";
        if (assets == null) return null;
        foreach (LarpReleaseAsset asset in assets)
        {
            if (asset != null && String.Equals(asset.name, expected, StringComparison.OrdinalIgnoreCase)) return asset;
        }
        return null;
    }

    public LarpReleaseAsset ChecksumAsset()
    {
        if (assets == null) return null;
        foreach (LarpReleaseAsset asset in assets)
        {
            if (asset != null && String.Equals(asset.name, "SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase)) return asset;
        }
        return null;
    }

    public override string ToString()
    {
        string date = "";
        DateTime parsed;
        if (DateTime.TryParse(published_at, out parsed)) date = "  ·  " + parsed.ToLocalTime().ToString("yyyy-MM-dd");
        return tag_name + (prerelease ? "  测试版" : "  正式版") + date;
    }
}

internal sealed partial class ChineseLauncher
{
    private ListBox updateReleaseList;
    private RichTextBox updateNotesBox;
    private Label updateCurrentLabel, updateStatusLabel;
    private Button updateCheckButton, updateApplyButton, updateOriginalButton, updateOpenReleaseButton;
    private CheckBox updateTranslateBox;
    private ProgressBar updateProgressBar;
    private readonly List<LarpRelease> updateReleases = new List<LarpRelease>();
    private bool updateBusy, updateShowingOriginal;
    private static readonly object bingTranslationSync = new object();
    private static CookieContainer bingTranslationCookies;
    private static string bingTranslationIg, bingTranslationToken, bingTranslationIid;
    private static long bingTranslationKey;
    private static int bingTranslationRequestSequence;
    private int updateNotesToken;
    private string updateOriginalBody = "", updateChineseBody = "";

    private void BuildUpdateTab(TabControl tabs)
    {
        TabPage page = NewTab("版本与更新");
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 1;
        layout.RowCount = 4;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45F));
        page.Controls.Add(layout);

        TableLayoutPanel top = new TableLayoutPanel();
        top.Dock = DockStyle.Fill;
        top.ColumnCount = 3;
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145F));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 205F));
        updateCurrentLabel = new Label();
        updateCurrentLabel.Text = "当前版本：" + BuildVersion() + "\r\n更新方式：官方 FULL 全量包，保留设置与存档";
        updateCurrentLabel.Dock = DockStyle.Fill;
        updateCurrentLabel.TextAlign = ContentAlignment.MiddleLeft;
        top.Controls.Add(updateCurrentLabel, 0, 0);
        updateCheckButton = SmallButton("检查更新", CheckForUpdates);
        updateCheckButton.Dock = DockStyle.Fill;
        updateCheckButton.Margin = new Padding(6, 8, 6, 8);
        top.Controls.Add(updateCheckButton, 1, 0);
        updateApplyButton = SmallButton("一键全量更新", BeginAutomaticUpdate);
        updateApplyButton.Dock = DockStyle.Fill;
        updateApplyButton.Margin = new Padding(6, 8, 0, 8);
        updateApplyButton.BackColor = Color.FromArgb(28, 133, 88);
        updateApplyButton.ForeColor = Color.White;
        updateApplyButton.Enabled = false;
        top.Controls.Add(updateApplyButton, 2, 0);
        layout.Controls.Add(top, 0, 0);

        updateStatusLabel = new Label();
        updateStatusLabel.Dock = DockStyle.Fill;
        updateStatusLabel.Text = "点击“检查更新”获取正式版、测试版及更新日志。";
        updateStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        updateStatusLabel.AutoEllipsis = true;
        layout.Controls.Add(updateStatusLabel, 0, 1);

        SplitContainer split = new SplitContainer();
        split.Dock = DockStyle.Fill;
        split.FixedPanel = FixedPanel.Panel1;
        layout.Controls.Add(split, 0, 2);

        Label releaseCaption = new Label();
        releaseCaption.Text = "发布版本（含测试版）";
        releaseCaption.Dock = DockStyle.Top;
        releaseCaption.Height = 27;
        releaseCaption.TextAlign = ContentAlignment.MiddleLeft;
        updateReleaseList = new ListBox();
        updateReleaseList.Dock = DockStyle.Fill;
        updateReleaseList.IntegralHeight = false;
        updateReleaseList.HorizontalScrollbar = true;
        updateReleaseList.SelectedIndexChanged += SelectedReleaseChanged;
        split.Panel1.Controls.Add(updateReleaseList);
        split.Panel1.Controls.Add(releaseCaption);

        TableLayoutPanel notesHeader = new TableLayoutPanel();
        notesHeader.Dock = DockStyle.Top;
        notesHeader.Height = 30;
        notesHeader.ColumnCount = 2;
        notesHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        notesHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145F));
        Label notesCaption = new Label();
        notesCaption.Text = "更新日志";
        notesCaption.Dock = DockStyle.Fill;
        notesCaption.TextAlign = ContentAlignment.MiddleLeft;
        notesHeader.Controls.Add(notesCaption, 0, 0);
        updateOriginalButton = SmallButton("查看英文原文", ToggleNotesLanguage);
        updateOriginalButton.Dock = DockStyle.Fill;
        updateOriginalButton.Margin = new Padding(3, 1, 3, 3);
        updateOriginalButton.Enabled = false;
        notesHeader.Controls.Add(updateOriginalButton, 1, 0);
        updateNotesBox = new RichTextBox();
        updateNotesBox.Dock = DockStyle.Fill;
        updateNotesBox.ReadOnly = true;
        updateNotesBox.ScrollBars = RichTextBoxScrollBars.Vertical;
        updateNotesBox.WordWrap = true;
        updateNotesBox.BackColor = Color.White;
        updateNotesBox.BorderStyle = BorderStyle.FixedSingle;
        updateNotesBox.DetectUrls = false;
        updateNotesBox.HideSelection = false;
        updateNotesBox.MaxLength = 1024 * 1024;
        updateNotesBox.Font = new Font("Microsoft YaHei UI", 9.5F);
        updateNotesBox.Text = "选择版本后，这里会显示更新日志。\r\n\r\n自动翻译使用必应中国；服务不可用时保留英文原文，不影响更新。";
        split.Panel2.Controls.Add(updateNotesBox);
        split.Panel2.Controls.Add(notesHeader);

        TableLayoutPanel bottom = new TableLayoutPanel();
        bottom.Dock = DockStyle.Fill;
        bottom.ColumnCount = 4;
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235F));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170F));
        updateTranslateBox = new CheckBox();
        updateTranslateBox.Text = "自动将更新日志翻译成中文";
        updateTranslateBox.Checked = true;
        updateTranslateBox.Dock = DockStyle.Fill;
        updateTranslateBox.TextAlign = ContentAlignment.MiddleLeft;
        updateTranslateBox.CheckedChanged += TranslationPreferenceChanged;
        bottom.Controls.Add(updateTranslateBox, 0, 0);
        updateOpenReleaseButton = SmallButton("打开发布页", OpenSelectedRelease);
        updateOpenReleaseButton.Dock = DockStyle.Fill;
        updateOpenReleaseButton.Margin = new Padding(4, 6, 4, 6);
        updateOpenReleaseButton.Enabled = false;
        bottom.Controls.Add(updateOpenReleaseButton, 1, 0);
        Label safety = new Label();
        safety.Text = "下载后校验 SHA-256；更新前自动备份。";
        safety.Dock = DockStyle.Fill;
        safety.TextAlign = ContentAlignment.MiddleLeft;
        bottom.Controls.Add(safety, 2, 0);
        updateProgressBar = new ProgressBar();
        updateProgressBar.Dock = DockStyle.Fill;
        updateProgressBar.Margin = new Padding(6, 11, 0, 11);
        updateProgressBar.Minimum = 0;
        updateProgressBar.Maximum = 100;
        bottom.Controls.Add(updateProgressBar, 3, 0);
        layout.Controls.Add(bottom, 0, 3);
        tabs.TabPages.Add(page);
        Shown += delegate
        {
            if (split.Width >= 500) split.SplitterDistance = 265;
        };
    }

    private LarpRelease SelectedRelease()
    {
        return updateReleaseList == null ? null : updateReleaseList.SelectedItem as LarpRelease;
    }

    private string CurrentReleaseTag()
    {
        try
        {
            string first = File.ReadAllLines(Path.Combine(root, "BUILD.txt"), Encoding.UTF8)[0];
            Match match = Regex.Match(first, @"v\d+\.\d+\.\d+(?:-[A-Za-z0-9.\-]+)?", RegexOptions.IgnoreCase);
            if (match.Success) return match.Value;
        }
        catch { }
        return "";
    }

    private void CheckForUpdates(object sender, EventArgs e)
    {
        if (updateBusy) return;
        SetUpdateBusy(true);
        SetUpdateStatus("正在连接 GitHub 获取版本与更新日志…", false);
        updateProgressBar.Style = ProgressBarStyle.Marquee;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                List<LarpRelease> releases = FetchReleases();
                Ui(delegate
                {
                    updateReleases.Clear();
                    updateReleases.AddRange(releases);
                    updateReleaseList.Items.Clear();
                    int preferred = -1;
                    for (int i = 0; i < updateReleases.Count; i++)
                    {
                        LarpRelease release = updateReleases[i];
                        updateReleaseList.Items.Add(release);
                        if (preferred < 0 && release.FullAsset() != null) preferred = i;
                    }
                    if (updateReleaseList.Items.Count > 0) updateReleaseList.SelectedIndex = preferred >= 0 ? preferred : 0;
                    LarpRelease latest = preferred >= 0 ? updateReleases[preferred] : null;
                    string current = CurrentReleaseTag();
                    updateCurrentLabel.Text = "当前版本：" + BuildVersion() + "\r\n最新 Windows NVIDIA 全量版：" + (latest == null ? "未找到" : latest.tag_name);
                    SetUpdateStatus(latest == null ? "已获取发布列表，但没有找到 Windows NVIDIA FULL 包。" :
                        String.Equals(current, latest.tag_name, StringComparison.OrdinalIgnoreCase) ?
                        "当前已是 releases 中最新可用全量版本；也可以选择其他版本重新安装。" :
                        "发现可更新版本 " + latest.tag_name + "；选择任意版本可查看日志或全量安装。", false);
                    SetUpdateBusy(false);
                    updateProgressBar.Style = ProgressBarStyle.Blocks;
                    updateProgressBar.Value = 0;
                });
            }
            catch (Exception ex)
            {
                Ui(delegate
                {
                    SetUpdateStatus("查询失败：" + ex.Message + "。可稍后重试或打开发布页。", true);
                    updateOpenReleaseButton.Enabled = true;
                    updateOpenReleaseButton.Tag = "https://github.com/larpcity/larp/releases";
                    SetUpdateBusy(false);
                    updateProgressBar.Style = ProgressBarStyle.Blocks;
                });
            }
        });
    }

    private List<LarpRelease> FetchReleases()
    {
        JavaScriptSerializer serializer = new JavaScriptSerializer();
        serializer.MaxJsonLength = 20 * 1024 * 1024;
        List<LarpRelease> result = new List<LarpRelease>();
        try
        {
            string json = DownloadText("https://api.github.com/repos/larpcity/larp/releases?per_page=50", "application/vnd.github+json");
            List<LarpRelease> parsed = serializer.Deserialize<List<LarpRelease>>(json) ?? new List<LarpRelease>();
            foreach (LarpRelease release in parsed)
            {
                if (release != null && !release.draft && !String.IsNullOrWhiteSpace(release.tag_name))
                {
                    release.details_loaded = true;
                    result.Add(release);
                }
            }
        }
        catch (WebException) { }
        if (result.Count == 0)
        {
            try { result = FetchReleasesFromTags(); }
            catch (WebException) { }
        }
        string cache = Path.Combine(root, @"updates\releases-cache.json");
        if (result.Count == 0 && File.Exists(cache))
        {
            result = serializer.Deserialize<List<LarpRelease>>(File.ReadAllText(cache, Encoding.UTF8)) ?? new List<LarpRelease>();
        }
        if (result.Count == 0) throw new InvalidDataException("GitHub 没有返回可用发布版本，且本地尚无缓存");
        Directory.CreateDirectory(Path.GetDirectoryName(cache));
        File.WriteAllText(cache, serializer.Serialize(result), new UTF8Encoding(false));
        return result;
    }

    private List<LarpRelease> FetchReleasesFromTags()
    {
        JavaScriptSerializer serializer = new JavaScriptSerializer();
        serializer.MaxJsonLength = 20 * 1024 * 1024;
        string json = DownloadText("https://api.github.com/repos/larpcity/larp/tags?per_page=50", "application/vnd.github+json");
        List<LarpTag> tags = serializer.Deserialize<List<LarpTag>>(json) ?? new List<LarpTag>();
        List<LarpRelease> result = new List<LarpRelease>();
        foreach (LarpTag tag in tags)
        {
            if (tag == null || String.IsNullOrWhiteSpace(tag.name)) continue;
            if (!Regex.IsMatch(tag.name, @"^v\d+\.\d+\.\d+(?:-[A-Za-z0-9.\-]+)?$", RegexOptions.IgnoreCase)) continue;
            if (tag.name.IndexOf("-linux", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tag.name.IndexOf("-amd", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tag.name.IndexOf("-arc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tag.name.IndexOf("-ps", StringComparison.OrdinalIgnoreCase) >= 0 ||
                tag.name.IndexOf("-enhanced", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            result.Add(new LarpRelease
            {
                tag_name = tag.name,
                name = tag.name,
                html_url = "https://github.com/larpcity/larp/releases/tag/" + Uri.EscapeDataString(tag.name),
                prerelease = tag.name.IndexOf("-rc", StringComparison.OrdinalIgnoreCase) >= 0 || tag.name.IndexOf("-test", StringComparison.OrdinalIgnoreCase) >= 0,
                details_loaded = false
            });
            if (result.Count >= 25) break;
        }
        if (result.Count > 0) PopulateReleaseDetails(result[0]);
        return result;
    }

    private void PopulateReleaseDetails(LarpRelease release)
    {
        if (release.details_loaded) return;
        JavaScriptSerializer serializer = new JavaScriptSerializer();
        serializer.MaxJsonLength = 20 * 1024 * 1024;
        string cache = Path.Combine(root, @"updates\release-details\" + SafeName(release.tag_name) + ".json");
        LarpRelease details = null;
        try
        {
            string json = DownloadText("https://api.github.com/repos/larpcity/larp/releases/tags/" + Uri.EscapeDataString(release.tag_name), "application/vnd.github+json");
            details = serializer.Deserialize<LarpRelease>(json);
            if (details != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cache));
                File.WriteAllText(cache, json, new UTF8Encoding(false));
            }
        }
        catch (WebException)
        {
            if (File.Exists(cache)) details = serializer.Deserialize<LarpRelease>(File.ReadAllText(cache, Encoding.UTF8));
            else throw;
        }
        if (details == null) throw new InvalidDataException("发布详情为空");
        release.name = details.name;
        release.body = details.body;
        release.html_url = details.html_url;
        release.published_at = details.published_at;
        release.prerelease = details.prerelease;
        release.draft = details.draft;
        release.assets = details.assets;
        release.details_loaded = true;
    }

    private void SelectedReleaseChanged(object sender, EventArgs e)
    {
        LarpRelease release = SelectedRelease();
        updateOpenReleaseButton.Tag = release == null ? null : release.html_url;
        updateOpenReleaseButton.Enabled = release != null;
        RefreshUpdateButtons();
        if (release == null) return;
        updateNotesToken++;
        int token = updateNotesToken;
        if (!release.details_loaded)
        {
            LoadReleaseDetails(release, token);
            return;
        }
        updateOriginalBody = release.body ?? "此版本没有更新日志。";
        updateChineseBody = "";
        updateShowingOriginal = false;
        string cache = NotesCachePath(release, true);
        if (File.Exists(cache))
        {
            try { updateChineseBody = File.ReadAllText(cache, Encoding.UTF8); } catch { }
        }
        ShowNotesBody();
        if (updateTranslateBox.Checked && String.IsNullOrEmpty(updateChineseBody)) TranslateReleaseNotes(release, token);
    }

    private void LoadReleaseDetails(LarpRelease release, int token)
    {
        updateOriginalBody = "";
        updateChineseBody = "";
        updateOriginalButton.Enabled = false;
        updateNotesBox.Text = "正在读取 " + release.tag_name + " 的更新日志和 FULL 下载信息…";
        SetUpdateStatus("正在读取 " + release.tag_name + " 发布详情…", false);
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                PopulateReleaseDetails(release);
                Ui(delegate
                {
                    if (token != updateNotesToken || SelectedRelease() != release) return;
                    updateReleaseList.Refresh();
                    updateOpenReleaseButton.Tag = release.html_url;
                    SelectedReleaseChanged(null, EventArgs.Empty);
                });
            }
            catch (Exception ex)
            {
                Ui(delegate
                {
                    if (token != updateNotesToken || SelectedRelease() != release) return;
                    updateNotesBox.Text = "发布详情读取失败：" + ex.Message + "\r\n\r\n可点击“打开发布页”查看，或稍后重新选择该版本重试。";
                    SetUpdateStatus("发布详情读取失败：" + ex.Message, true);
                    RefreshUpdateButtons();
                });
            }
        });
    }

    private void TranslateReleaseNotes(LarpRelease release, int token)
    {
        SetUpdateStatus("正在使用必应中国将 " + release.tag_name + " 的更新日志翻译成中文；期间可先阅读英文原文…", false);
        RenderReleaseNotes(updateNotesBox, "【正在自动翻译，暂时显示英文原文】\r\n\r\n" + updateOriginalBody);
        string source = updateOriginalBody;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                string translated = TranslateMarkdown(source);
                Directory.CreateDirectory(Path.GetDirectoryName(NotesCachePath(release, true)));
                File.WriteAllText(NotesCachePath(release, true), translated, new UTF8Encoding(false));
                Ui(delegate
                {
                    if (token != updateNotesToken || SelectedRelease() != release) return;
                    updateChineseBody = translated;
                    if (updateTranslateBox.Checked && !updateShowingOriginal) ShowNotesBody();
                    SetUpdateStatus(release.tag_name + " 更新日志已翻译成中文；原文也可随时查看。", false);
                });
            }
            catch (Exception ex)
            {
                Ui(delegate
                {
                    if (token != updateNotesToken || SelectedRelease() != release) return;
                    updateShowingOriginal = true;
                    ShowNotesBody();
                    RenderReleaseNotes(updateNotesBox, "【自动翻译不可用，已保留英文原文】\r\n原因：" + ex.Message + "\r\n\r\n" + updateOriginalBody);
                    SetUpdateStatus("翻译服务暂时不可用；查询和一键更新不受影响。", true);
                });
            }
        });
    }

    private void ShowNotesBody()
    {
        bool hasChinese = !String.IsNullOrEmpty(updateChineseBody);
        string body = updateShowingOriginal || !hasChinese ? updateOriginalBody : updateChineseBody;
        RenderReleaseNotes(updateNotesBox, body);
        updateOriginalButton.Text = updateShowingOriginal || !hasChinese ? "查看中文日志" : "查看英文原文";
        updateOriginalButton.Enabled = hasChinese;
    }

    private void ToggleNotesLanguage(object sender, EventArgs e)
    {
        if (String.IsNullOrEmpty(updateChineseBody))
        {
            updateShowingOriginal = true;
            ShowNotesBody();
            return;
        }
        updateShowingOriginal = !updateShowingOriginal;
        ShowNotesBody();
    }

    private void TranslationPreferenceChanged(object sender, EventArgs e)
    {
        LarpRelease release = SelectedRelease();
        if (release == null || !release.details_loaded) return;
        if (!updateTranslateBox.Checked)
        {
            updateShowingOriginal = true;
            ShowNotesBody();
        }
        else
        {
            updateShowingOriginal = false;
            if (!String.IsNullOrEmpty(updateChineseBody)) ShowNotesBody();
            else TranslateReleaseNotes(release, ++updateNotesToken);
        }
    }

    private void OpenSelectedRelease(object sender, EventArgs e)
    {
        string url = updateOpenReleaseButton.Tag as string;
        if (String.IsNullOrWhiteSpace(url)) url = "https://github.com/larpcity/larp/releases";
        try { Process.Start(url); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "打开发布页", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void SetUpdateStatus(string text, bool error)
    {
        if (updateStatusLabel == null) return;
        updateStatusLabel.Text = text;
        updateStatusLabel.ForeColor = error ? Color.Firebrick : Color.FromArgb(45, 55, 70);
    }

    private void SetUpdateBusy(bool busy)
    {
        updateBusy = busy;
        updateCheckButton.Enabled = !busy;
        updateReleaseList.Enabled = !busy;
        updateTranslateBox.Enabled = !busy;
        RefreshUpdateButtons();
    }

    private void RefreshUpdateButtons()
    {
        LarpRelease release = SelectedRelease();
        bool available = release != null && release.FullAsset() != null;
        updateApplyButton.Enabled = !updateBusy && available;
        if (release != null)
        {
            bool same = String.Equals(CurrentReleaseTag(), release.tag_name, StringComparison.OrdinalIgnoreCase);
            updateApplyButton.Text = available ? (same ? "全量重装所选版本" : "一键全量更新") : "无兼容 FULL 包";
        }
        else updateApplyButton.Text = "一键全量更新";
    }

    private void BeginAutomaticUpdate(object sender, EventArgs e)
    {
        LarpRelease release = SelectedRelease();
        LarpReleaseAsset asset = release == null ? null : release.FullAsset();
        if (release == null || asset == null || updateBusy) return;
        if (Process.GetProcessesByName("larp").Length > 0)
        {
            MessageBox.Show(this, "游戏仍在运行。请先完全退出游戏，再执行更新。", "无法更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        string message = "将使用官方 FULL 全量包安装 " + release.tag_name + "。\r\n\r\n" +
            "• 下载后强制校验 SHA-256。\r\n" +
            "• 更新前备份将被替换的文件、设置和存档。\r\n" +
            "• 保留 options.ini、controls.ini、启动器设置、user.ps1 / user.env、缓存和存档。\r\n" +
            "• 准备完成后启动器会关闭，安装结束后自动重新打开。\r\n\r\n是否继续？";
        if (MessageBox.Show(this, message, "确认全量更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
        SetUpdateBusy(true);
        updateProgressBar.Style = ProgressBarStyle.Blocks;
        updateProgressBar.Value = 0;
        ThreadPool.QueueUserWorkItem(delegate { PrepareAutomaticUpdate(release, asset); });
    }

    private void PrepareAutomaticUpdate(LarpRelease release, LarpReleaseAsset asset)
    {
        string work = Path.Combine(root, @"updates\launcher-updates\" + SafeName(release.tag_name));
        try
        {
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);
            SetUpdateStatusThreadSafe("正在读取官方 SHA-256 校验值…", false);
            Dictionary<string, string> hashes = ExpectedHashes(release, work);
            if (!hashes.ContainsKey("zip")) throw new InvalidDataException("该发布未提供可识别的 FULL 包 SHA-256，已停止自动更新");
            string zip = Path.Combine(work, asset.name);
            DownloadFile(asset.browser_download_url, zip, delegate(long received, long total)
            {
                int percent = total > 0 ? (int)Math.Min(99, received * 100L / total) : 0;
                Ui(delegate
                {
                    updateProgressBar.Value = Math.Max(0, Math.Min(99, percent));
                    SetUpdateStatus("正在下载 FULL 全量包：" + (received / 1048576L) + " / " + (total > 0 ? (total / 1048576L).ToString() : "?") + " MiB", false);
                });
            });
            string actual = ComputeSha256(zip);
            if (!String.Equals(actual, hashes["zip"], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("FULL 包 SHA-256 不匹配，文件未安装。\r\n期望：" + hashes["zip"] + "\r\n实际：" + actual);
            SetUpdateStatusThreadSafe("FULL 包校验通过，正在安全解压…", false);
            string extracted = Path.Combine(work, "extracted");
            ExtractZipSafely(zip, extracted);
            string stage = Path.Combine(extracted, "Larp");
            string larp = Path.Combine(stage, @"bin\larp.exe");
            if (!File.Exists(larp)) throw new FileNotFoundException("全量包中缺少 Larp\\bin\\larp.exe");
            string actualLarp = ComputeSha256(larp);
            if (hashes.ContainsKey("exe") && !String.Equals(actualLarp, hashes["exe"], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("larp.exe SHA-256 不匹配，文件未安装");
            string launcherUpdate = Path.Combine(work, "LarpCity-Chinese-Launcher.update");
            File.Copy(Application.ExecutablePath, launcherUpdate, true);
            string script = Path.Combine(work, "install-update.ps1");
            File.WriteAllText(script, CreateUpdaterScript(stage, launcherUpdate, release.tag_name, Process.GetCurrentProcess().Id), new UTF8Encoding(true));
            Ui(delegate
            {
                updateProgressBar.Value = 100;
                SetUpdateStatus("下载和校验已完成。启动器即将关闭并安装，完成后会自动重新打开。", false);
            });
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = "powershell.exe";
            info.Arguments = "-NoProfile -ExecutionPolicy Bypass -File " + Quote(script);
            info.WorkingDirectory = work;
            info.UseShellExecute = true;
            info.WindowStyle = ProcessWindowStyle.Hidden;
            Process.Start(info);
            Ui(delegate { Application.Exit(); });
        }
        catch (Exception ex)
        {
            Ui(delegate
            {
                SetUpdateBusy(false);
                updateProgressBar.Value = 0;
                SetUpdateStatus("更新准备失败：" + ex.Message, true);
                MessageBox.Show(this, "尚未安装任何更新。\r\n\r\n" + ex.Message, "更新失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            });
        }
    }

    private static Dictionary<string, string> ExpectedHashes(LarpRelease release, string work)
    {
        Dictionary<string, string> hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        ReadHashesFromText(release.body ?? "", release.FullAsset().name, hashes);
        LarpReleaseAsset checksum = release.ChecksumAsset();
        if (checksum != null)
        {
            try
            {
                string path = Path.Combine(work, "SHA256SUMS.txt");
                DownloadFile(checksum.browser_download_url, path, null);
                ReadHashesFromText(File.ReadAllText(path, Encoding.UTF8), release.FullAsset().name, hashes);
            }
            catch { }
        }
        string digest = release.FullAsset().digest ?? "";
        if (digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && digest.Length == 71) hashes["zip"] = digest.Substring(7);
        return hashes;
    }

    private static void ReadHashesFromText(string text, string fullName, Dictionary<string, string> hashes)
    {
        using (StringReader reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                Match match = Regex.Match(line, @"(?i)\b[a-f0-9]{64}\b");
                if (!match.Success) continue;
                if (line.IndexOf(fullName, StringComparison.OrdinalIgnoreCase) >= 0) hashes["zip"] = match.Value;
                else if (Regex.IsMatch(line, @"(?i)(?:bin[\\/])?larp\.exe")) hashes["exe"] = match.Value;
            }
        }
    }

    private static HttpWebRequest WebRequestFor(string url, string accept)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
        request.UserAgent = "LarpCity-Chinese-Launcher-Update/1.0";
        request.Accept = accept;
        request.Timeout = 30000;
        request.ReadWriteTimeout = 90000;
        request.AllowAutoRedirect = true;
        request.Proxy = WebRequest.DefaultWebProxy;
        if (request.Proxy != null) request.Proxy.Credentials = CredentialCache.DefaultCredentials;
        if (url.IndexOf("api.github.com", StringComparison.OrdinalIgnoreCase) >= 0) request.Headers["X-GitHub-Api-Version"] = "2022-11-28";
        return request;
    }

    private static string DownloadText(string url, string accept)
    {
        HttpWebRequest request = WebRequestFor(url, accept);
        using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
        using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) return reader.ReadToEnd();
    }

    private static void DownloadFile(string url, string path, Action<long, long> progress)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        HttpWebRequest request = WebRequestFor(url, "application/octet-stream");
        using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
        using (Stream input = response.GetResponseStream())
        using (FileStream output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            long total = response.ContentLength, received = 0;
            byte[] buffer = new byte[256 * 1024];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, read);
                received += read;
                if (progress != null) progress(received, total);
            }
        }
    }

    private static string ComputeSha256(string path)
    {
        using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
        using (FileStream stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }

    private static void ExtractZipSafely(string zip, string destination)
    {
        if (Directory.Exists(destination)) Directory.Delete(destination, true);
        Directory.CreateDirectory(destination);
        string prefix = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using (ZipArchive archive = ZipFile.OpenRead(zip))
        {
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (String.IsNullOrEmpty(entry.Name)) continue;
                string target = Path.GetFullPath(Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("压缩包包含越界路径，已停止解压");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target, true);
            }
        }
    }

    private static string SafeName(string value)
    {
        string safe = Regex.Replace(value ?? "unknown", @"[^A-Za-z0-9._-]", "_");
        return String.IsNullOrWhiteSpace(safe) ? "unknown" : safe;
    }

    private string NotesCachePath(LarpRelease release, bool chinese)
    {
        return Path.Combine(root, @"updates\release-notes\" + SafeName(release.tag_name) + (chinese ? ".zh-CN.txt" : ".en.txt"));
    }

    private static string TranslateMarkdown(string text)
    {
        StringBuilder result = new StringBuilder();
        StringBuilder chunk = new StringBuilder();
        bool code = false;
        using (StringReader reader = new StringReader(text.Replace("\r\n", "\n")))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.TrimStart().StartsWith("```"))
                {
                    FlushTranslationChunk(chunk, result);
                    result.Append(line).Append('\n');
                    code = !code;
                    continue;
                }
                if (code)
                {
                    result.Append(line).Append('\n');
                    continue;
                }
                AppendTranslatableText(chunk, result, line + "\n");
            }
        }
        FlushTranslationChunk(chunk, result);
        return result.ToString().TrimEnd();
    }

    private static void AppendTranslatableText(StringBuilder chunk, StringBuilder output, string text)
    {
        string remaining = text;
        while (remaining.Length > 0)
        {
            int capacity = 900 - chunk.Length;
            if (capacity <= 0)
            {
                FlushTranslationChunk(chunk, output);
                capacity = 900;
            }
            if (remaining.Length <= capacity)
            {
                chunk.Append(remaining);
                break;
            }
            int take = capacity;
            int space = remaining.LastIndexOf(' ', take - 1, take);
            if (space >= take / 2) take = space + 1;
            chunk.Append(remaining.Substring(0, take));
            remaining = remaining.Substring(take);
            FlushTranslationChunk(chunk, output);
        }
    }

    private static void FlushTranslationChunk(StringBuilder chunk, StringBuilder output)
    {
        if (chunk.Length == 0) return;
        string source = chunk.ToString();
        chunk.Length = 0;
        if (String.IsNullOrWhiteSpace(source)) { output.Append(source); return; }
        string cache = TranslationCachePath(source);
        string translated = File.Exists(cache) ? File.ReadAllText(cache, Encoding.UTF8) : TranslateChunk(source);
        if (!File.Exists(cache))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cache));
            File.WriteAllText(cache, translated, new UTF8Encoding(false));
        }
        string trailingWhitespace = Regex.Match(source, @"[ \t\r\n]*$").Value;
        output.Append(translated.TrimEnd(' ', '\t', '\r', '\n')).Append(trailingWhitespace);
        Thread.Sleep(120);
    }

    private static string TranslateChunk(string source)
    {
        try { return TranslateBingChunk(source); }
        catch (Exception ex)
        {
            lock (bingTranslationSync)
            {
                bingTranslationCookies = null;
                bingTranslationToken = null;
            }
            throw new InvalidDataException("必应中国：" + ex.Message, ex);
        }
    }

    private static void EnsureBingTranslationSession()
    {
        lock (bingTranslationSync)
        {
            if (bingTranslationCookies != null && !String.IsNullOrEmpty(bingTranslationToken)) return;
            CookieContainer cookies = new CookieContainer();
            HttpWebRequest request = WebRequestFor("https://cn.bing.com/translator", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            request.CookieContainer = cookies;
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
            request.Headers["Accept-Language"] = "zh-CN,zh;q=0.9,en;q=0.8";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 20000;
            string html;
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) html = reader.ReadToEnd();
            Match ig = Regex.Match(html, "IG:\"([^\"]+)\"");
            Match parameters = Regex.Match(html, "params_AbusePreventionHelper\\s*=\\s*\\[(\\d+),\"([^\"]+)\",");
            if (!ig.Success || !parameters.Success) throw new InvalidDataException("翻译页面没有返回所需会话参数");
            Match iid = Regex.Match(html, "data-iid=\"([^\"]+)\"");
            bingTranslationCookies = cookies;
            bingTranslationIg = ig.Groups[1].Value;
            bingTranslationKey = Int64.Parse(parameters.Groups[1].Value);
            bingTranslationToken = parameters.Groups[2].Value;
            bingTranslationIid = iid.Success ? iid.Groups[1].Value : "translator.5023";
            bingTranslationRequestSequence = 0;
        }
    }

    private static string TranslateBingChunk(string source)
    {
        EnsureBingTranslationSession();
        string ig, token, iid;
        long key;
        int sequence;
        CookieContainer cookies;
        lock (bingTranslationSync)
        {
            ig = bingTranslationIg;
            key = bingTranslationKey;
            token = bingTranslationToken;
            iid = bingTranslationIid;
            cookies = bingTranslationCookies;
            sequence = ++bingTranslationRequestSequence;
        }
        string url = "https://cn.bing.com/ttranslatev3?isVertical=1&IG=" + Uri.EscapeDataString(ig) +
            "&IID=" + Uri.EscapeDataString(iid) + "." + sequence;
        HttpWebRequest request = WebRequestFor(url, "application/json");
        request.CookieContainer = cookies;
        request.Referer = "https://cn.bing.com/translator";
        request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        request.Headers["Accept-Language"] = "zh-CN,zh;q=0.9,en;q=0.8";
        request.Headers["X-Requested-With"] = "XMLHttpRequest";
        request.Timeout = 15000;
        request.ReadWriteTimeout = 20000;
        request.Method = "POST";
        request.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
        List<string> protectedParts = new List<string>();
        string preparedSource = ProtectTranslationParts(source, protectedParts);
        string form = "fromLang=en&text=" + Uri.EscapeDataString(preparedSource) + "&to=zh-Hans&token=" +
            Uri.EscapeDataString(token) + "&key=" + key + "&tryFetchingGenderDebiasedTranslations=true";
        byte[] payload = Encoding.UTF8.GetBytes(form);
        request.ContentLength = payload.Length;
        using (Stream body = request.GetRequestStream()) body.Write(payload, 0, payload.Length);
        string json;
        using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
        using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) json = reader.ReadToEnd();
        JavaScriptSerializer serializer = new JavaScriptSerializer();
        serializer.MaxJsonLength = 10 * 1024 * 1024;
        object[] root = serializer.DeserializeObject(json) as object[];
        Dictionary<string, object> first = root != null && root.Length > 0 ? root[0] as Dictionary<string, object> : null;
        object[] translations = first != null && first.ContainsKey("translations") ? first["translations"] as object[] : null;
        Dictionary<string, object> translation = translations != null && translations.Length > 0 ? translations[0] as Dictionary<string, object> : null;
        string translated = translation != null && translation.ContainsKey("text") ? translation["text"] as string : null;
        if (String.IsNullOrWhiteSpace(translated)) throw new InvalidDataException("必应中国没有返回有效译文");
        return RestoreTranslationParts(translated, protectedParts);
    }

    private static string ProtectTranslationParts(string source, List<string> parts)
    {
        string prepared = Regex.Replace(source, @"https?://[^\s\]<>`]+", delegate(Match match) { return ProtectTranslationMatch(match, parts); });
        prepared = Regex.Replace(prepared, @"`[^`\r\n]+`", delegate(Match match) { return ProtectTranslationMatch(match, parts); });
        prepared = Regex.Replace(prepared, @"(?<![A-Za-z0-9_])\d[\d,]*(?:\.\d+)?(?:x\d[\d,]*)?", delegate(Match match) { return ProtectTranslationMatch(match, parts); });
        return prepared;
    }

    private static string ProtectTranslationMatch(Match match, List<string> parts)
    {
        int index = parts.Count;
        parts.Add(match.Value);
        return "__LARP" + index + "__";
    }

    private static string RestoreTranslationParts(string translated, List<string> parts)
    {
        bool[] found = new bool[parts.Count];
        string restored = Regex.Replace(translated, @"_*\s*LARP\s*(\d+)\s*_*", delegate(Match match)
        {
            int index;
            if (Int32.TryParse(match.Groups[1].Value, out index) && index >= 0 && index < parts.Count)
            {
                found[index] = true;
                return parts[index];
            }
            return match.Value;
        }, RegexOptions.IgnoreCase);
        for (int i = 0; i < parts.Count; i++)
        {
            if (found[i]) continue;
            string directory = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            Directory.CreateDirectory(Path.Combine(directory, "updates"));
            File.WriteAllText(Path.Combine(directory, @"updates\translation-error.txt"),
                "Missing marker: __LARP" + i + "__\r\nProtected value: " + parts[i] + "\r\n\r\n" + translated, new UTF8Encoding(false));
            throw new InvalidDataException("译文缺少受保护的技术内容，已停止使用该段译文");
        }
        return restored;
    }

    private static string TranslationCachePath(string source)
    {
        using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
        {
            string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("bing-cn-v2\0" + source))).Replace("-", "");
            string directory = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            return Path.Combine(directory, @"updates\translation-cache\" + hash + ".txt");
        }
    }

    private void Ui(Action action)
    {
        if (IsDisposed || Disposing) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(action); } catch { }
        }
        else action();
    }

    private void SetUpdateStatusThreadSafe(string text, bool error)
    {
        Ui(delegate { SetUpdateStatus(text, error); });
    }
}
