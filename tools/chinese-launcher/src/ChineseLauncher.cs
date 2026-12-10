using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal sealed class Choice
{
    public readonly string Text;
    public readonly string Value;
    public Choice(string text, string value) { Text = text; Value = value; }
    public override string ToString() { return Text; }
}

internal sealed partial class ChineseLauncher : Form
{
    private readonly string root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    private readonly string configFile;
    private readonly string gamePathDefault = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
    private readonly Font uiFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
    private readonly ToolTip tips = new ToolTip();

    private TextBox gamePath;
    private ComboBox consoleProfile, resolution, displayMode, frameRate, streamBudget;
    private ComboBox upscaler, upscaleMode, frameGeneration, frameGenerator, reflex, textureDetail;
    private ComboBox language, controls, prompts, vehicleCenter, perfOverlay, preloadThreads;
    private ComboBox vignette, filmGrain, lensFlares, weatherFix;
    private ComboBox fovThirdOnFoot, fovThirdVehicle, fovFirstOnFoot, fovFirstVehicle;
    private NumericUpDown sharpening, exposure, hdrNits, hdrPaperWhite, mouseSensitivity;
    private CheckBox hdr, invertY, directMouse, keyboardDriving, skipIntro, mfgUnlock, sessionWatch, residencyFix;
    private Label statusLabel, gameCheckLabel;
    private Button launchButton;
    private Process gameProcess;
    private StreamWriter playLog;
    private readonly object logLock = new object();

    public ChineseLauncher()
    {
        configFile = Path.Combine(root, "launcher-settings.ini");
        Text = "LarpCity 中文启动器";
        Font = uiFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(900, 735);
        MinimumSize = new Size(850, 680);
        BackColor = Color.FromArgb(244, 246, 249);

        Panel header = new Panel();
        header.Dock = DockStyle.Top;
        header.Height = 70;
        header.BackColor = Color.FromArgb(25, 38, 58);
        Label title = new Label();
        title.Text = "LarpCity  中文启动器";
        title.ForeColor = Color.White;
        title.Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold);
        title.AutoSize = true;
        title.Location = new Point(20, 12);
        header.Controls.Add(title);
        Label subtitle = new Label();
        subtitle.Text = "Windows NVIDIA · " + BuildVersion() + " · 设置自动保存 · 存档独立保留";
        subtitle.ForeColor = Color.FromArgb(190, 211, 235);
        subtitle.AutoSize = true;
        subtitle.Location = new Point(23, 45);
        header.Controls.Add(subtitle);
        Controls.Add(header);

        Panel bottom = new Panel();
        bottom.Dock = DockStyle.Bottom;
        bottom.Height = 62;
        bottom.BackColor = Color.White;
        Controls.Add(bottom);

        statusLabel = new Label();
        statusLabel.Dock = DockStyle.Bottom;
        statusLabel.Height = 29;
        statusLabel.Padding = new Padding(15, 6, 10, 0);
        statusLabel.BackColor = Color.FromArgb(232, 236, 242);
        statusLabel.ForeColor = Color.FromArgb(45, 55, 70);
        Controls.Add(statusLabel);

        TabControl tabs = new TabControl();
        tabs.Dock = DockStyle.Fill;
        tabs.Padding = new Point(14, 8);
        tabs.Font = new Font("Microsoft YaHei UI", 10F);
        Controls.Add(tabs);
        tabs.BringToFront();

        TabPage basic = NewTab("基础与画质");
        TabPage advanced = NewTab("输入与高级");
        TabPage tools = NewTab("工具与帮助");
        tabs.TabPages.Add(basic);
        tabs.TabPages.Add(advanced);
        tabs.TabPages.Add(tools);
        BuildUpdateTab(tabs);

        BuildBasicTab(basic);
        BuildAdvancedTab(advanced);
        BuildToolsTab(tools);
        BuildBottomButtons(bottom);

        LoadSettings();
        UpdateGameCheck();
        SetStatus("就绪。修改后点击“保存设置”，或直接启动游戏。", false);
        FormClosing += OnFormClosing;
    }

    private string BuildVersion()
    {
        try
        {
            string[] lines = File.ReadAllLines(Path.Combine(root, "BUILD.txt"), Encoding.UTF8);
            if (lines.Length > 0)
            {
                string build = lines[0].Trim();
                if (build.StartsWith("LarpCity ", StringComparison.OrdinalIgnoreCase)) build = build.Substring("LarpCity ".Length);
                int platformSuffix = build.IndexOf(" - Windows ", StringComparison.OrdinalIgnoreCase);
                if (platformSuffix > 0) build = build.Substring(0, platformSuffix);
                if (build.IndexOf("rc.", StringComparison.OrdinalIgnoreCase) >= 0) build += " 测试版";
                return build;
            }
        }
        catch { }
        return "版本未知";
    }

    private TabPage NewTab(string text)
    {
        TabPage page = new TabPage(text);
        page.BackColor = Color.FromArgb(244, 246, 249);
        page.Padding = new Padding(12);
        return page;
    }

    private TableLayoutPanel NewGrid()
    {
        TableLayoutPanel grid = new TableLayoutPanel();
        grid.Dock = DockStyle.Top;
        grid.AutoSize = true;
        grid.ColumnCount = 3;
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178F));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155F));
        grid.Padding = new Padding(8, 6, 8, 6);
        return grid;
    }

    private void AddRow(TableLayoutPanel grid, string label, Control control, Control extra, string tip)
    {
        int row = grid.RowCount;
        grid.RowCount++;
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 39F));
        Label caption = new Label();
        caption.Text = label;
        caption.AutoEllipsis = true;
        caption.Dock = DockStyle.Fill;
        caption.TextAlign = ContentAlignment.MiddleLeft;
        grid.Controls.Add(caption, 0, row);
        control.Dock = DockStyle.Fill;
        control.Margin = new Padding(3, 4, 8, 4);
        grid.Controls.Add(control, 1, row);
        if (extra != null)
        {
            extra.Dock = DockStyle.Fill;
            extra.Margin = new Padding(3, 4, 3, 4);
            grid.Controls.Add(extra, 2, row);
        }
        else
        {
            grid.Controls.Add(new Label(), 2, row);
        }
        if (!String.IsNullOrEmpty(tip))
        {
            tips.SetToolTip(caption, tip);
            tips.SetToolTip(control, tip);
        }
    }

    private ComboBox Combo(params Choice[] choices)
    {
        ComboBox box = new ComboBox();
        box.DropDownStyle = ComboBoxStyle.DropDownList;
        box.FlatStyle = FlatStyle.Flat;
        box.Items.AddRange(choices);
        if (box.Items.Count > 0) box.SelectedIndex = 0;
        return box;
    }

    private ComboBox SwitchWithDefault()
    {
        return Combo(new Choice("游戏默认（不修改）", "default"), new Choice("关闭", "off"), new Choice("开启", "on"));
    }

    private ComboBox FovSelector()
    {
        return Combo(new Choice("游戏默认", "default"), new Choice("80°", "80"), new Choice("85°", "85"),
            new Choice("90°", "90"), new Choice("95°", "95"), new Choice("100°", "100"),
            new Choice("105°", "105"), new Choice("110°", "110"), new Choice("115°", "115"), new Choice("120°", "120"));
    }

    private NumericUpDown Number(decimal min, decimal max, decimal value, decimal increment, int decimals)
    {
        NumericUpDown n = new NumericUpDown();
        n.Minimum = min;
        n.Maximum = max;
        n.Value = value;
        n.Increment = increment;
        n.DecimalPlaces = decimals;
        n.TextAlign = HorizontalAlignment.Left;
        return n;
    }

    private Button SmallButton(string text, EventHandler action)
    {
        Button b = new Button();
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.BackColor = Color.White;
        b.Click += action;
        return b;
    }

    private GroupBox Group(string text, Control child)
    {
        GroupBox g = new GroupBox();
        g.Text = text;
        g.Dock = DockStyle.Top;
        g.AutoSize = true;
        g.Padding = new Padding(8);
        child.Dock = DockStyle.Top;
        g.Controls.Add(child);
        return g;
    }

    private void BuildBasicTab(TabPage page)
    {
        Panel scroll = new Panel();
        scroll.Dock = DockStyle.Fill;
        scroll.AutoScroll = true;
        page.Controls.Add(scroll);

        TableLayoutPanel paths = NewGrid();
        gamePath = new TextBox();
        gamePath.TextChanged += delegate { UpdateGameCheck(); };
        Button browse = SmallButton("浏览…", BrowseGame);
        AddRow(paths, "游戏目录", gamePath, browse, "选择包含 game_scarlett_master.exe 的目录。");
        gameCheckLabel = new Label();
        gameCheckLabel.Text = "正在检查…";
        gameCheckLabel.AutoEllipsis = true;
        gameCheckLabel.ForeColor = Color.DimGray;
        AddRow(paths, "文件检查", gameCheckLabel, null, "检查主程序和纹理数据库。");
        TableLayoutPanel grid = NewGrid();
        consoleProfile = Combo(
            new Choice("Series S（推荐 8–12 GB 显存）", "series-s"),
            new Choice("Series X（推荐 16 GB 以上显存）", "series-x"));
        AddRow(grid, "主机性能配置", consoleProfile, null, "RTX 5060 8 GB 推荐 Series S。");

        resolution = Combo(
            new Choice("游戏默认", "default"), new Choice("3840 × 2160（4K）", "3840x2160"),
            new Choice("2560 × 1440（2K）", "2560x1440"), new Choice("1920 × 1080（推荐）", "1920x1080"),
            new Choice("1664 × 936", "1664x936"), new Choice("1280 × 720", "1280x720"),
            new Choice("3440 × 1440（超宽屏）", "3440x1440"), new Choice("5120 × 1440（超宽屏）", "5120x1440"));
        AddRow(grid, "输出分辨率", resolution, null, "实际输出大小；超宽屏分辨率适用于对应显示器。");

        displayMode = Combo(new Choice("无边框窗口（推荐）", "borderless"), new Choice("普通窗口", "windowed"));
        AddRow(grid, "显示模式", displayMode, null, "无边框与独占全屏在 LarpCity 中使用相同呈现路径。");

        frameRate = Combo(new Choice("30 FPS", "30"), new Choice("40 FPS", "40"), new Choice("60 FPS（推荐）", "60"));
        AddRow(grid, "帧率上限", frameRate, null, "游戏目标帧率，会覆盖 F10 菜单内的帧率上限。");

        streamBudget = Combo(new Choice("默认", "default"), new Choice("1500 MB", "1500"),
            new Choice("2000 MB", "2000"), new Choice("2500 MB（8 GB 推荐）", "2500"),
            new Choice("3000 MB", "3000"), new Choice("3500 MB", "3500"));
        streamBudget.DropDownStyle = ComboBoxStyle.DropDown;
        AddRow(grid, "纹理／几何流送预算", streamBudget, null, "可手动输入 MB 数值。显存不足时降低，过低会导致纹理反复加载。");

        upscaler = Combo(new Choice("自动", "auto"), new Choice("NVIDIA DLSS（推荐）", "dlss"),
            new Choice("AMD FSR", "fsr"), new Choice("关闭", "off"));
        AddRow(grid, "超分辨率", upscaler, null, "RTX 显卡推荐 DLSS。");

        upscaleMode = Combo(new Choice("原生／DLAA", "native"), new Choice("极高质量", "ultra quality"),
            new Choice("质量（推荐）", "quality"), new Choice("平衡", "balanced"),
            new Choice("性能", "performance"), new Choice("超高性能", "ultra performance"),
            new Choice("自定义 0.652（1248×704，规避彩边）", "0.652"),
            new Choice("自定义 0.696（1344×752，规避彩边）", "0.696"));
        AddRow(grid, "超分辨率质量", upscaleMode, null, "质量越高，内部渲染分辨率越高。夜晚水岸彩边可尝试 0.652 或 0.696。");

        textureDetail = Combo(new Choice("完整细节", "0"), new Choice("降低一级", "1"), new Choice("降低两级", "2"));
        AddRow(grid, "纹理细节", textureDetail, null, "显存占用过高时可降低一级。");

        frameGeneration = Combo(new Choice("关闭（最稳妥）", "off"), new Choice("2 倍", "2x"),
            new Choice("3 倍", "3x"), new Choice("4 倍", "4x"), new Choice("5 倍", "5x"), new Choice("6 倍", "6x"));
        AddRow(grid, "帧生成", frameGeneration, null, "需要启用 DLSS、FSR 或其他支持的帧生成器。");

        frameGenerator = Combo(new Choice("自动", "auto"), new Choice("NVIDIA DLSS", "dlss"),
            new Choice("AMD FSR", "fsr"), new Choice("MVFG（通用）", "mvfg"));
        AddRow(grid, "帧生成器", frameGenerator, null, "RTX 50 系列可优先使用 DLSS。");

        reflex = Combo(new Choice("开启（推荐）", "on"), new Choice("关闭", "off"), new Choice("开启＋Boost", "boost"));
        AddRow(grid, "NVIDIA Reflex", reflex, null, "降低输入延迟；Boost 会维持较高显卡频率。");
        scroll.Controls.Add(Group("画面与性能", grid));
        scroll.Controls.Add(Group("游戏位置", paths));
    }

    private void BuildAdvancedTab(TabPage page)
    {
        Panel scroll = new Panel();
        scroll.Dock = DockStyle.Fill;
        scroll.AutoScroll = true;
        page.Controls.Add(scroll);

        TableLayoutPanel image = NewGrid();
        sharpening = Number(0, 1, 0.20M, 0.05M, 2);
        AddRow(image, "锐化强度", sharpening, null, "0 为关闭，建议从 0.20 开始。");
        exposure = Number(-2, 2, 0, 0.25M, 2);
        AddRow(image, "曝光补偿（EV）", exposure, null, "调整画面亮度，游戏内 F10 也可实时修改。");
        hdr = new CheckBox();
        hdr.Text = "启用 HDR10（需先打开 Windows HDR）";
        AddRow(image, "HDR", hdr, null, "只在显示器和 Windows 均启用 HDR 时打开。");
        hdrNits = Number(200, 10000, 1000, 100, 0);
        AddRow(image, "HDR 峰值亮度（尼特）", hdrNits, null, "仅在 HDR 开启时使用；一般填写显示器峰值亮度。");
        hdrPaperWhite = Number(80, 500, 150, 10, 0);
        AddRow(image, "HDR 白点亮度（尼特）", hdrPaperWhite, null, "控制 HDR 下 HUD 和菜单的亮度，推荐 150–203。");
        language = Combo(new Choice("简体中文", "zh-CN"), new Choice("繁體中文", "zh-TW"),
            new Choice("跟随系统", "auto"), new Choice("English", "en"));
        AddRow(image, "游戏内 LarpCity 菜单语言", language, null, "控制 F10 菜单和兼容层界面语言。");
        perfOverlay = Combo(new Choice("关闭", "off"), new Choice("小型性能面板", "mini"), new Choice("中型性能面板", "medium"));
        AddRow(image, "启动时性能面板", perfOverlay, null, "游戏中随时可按 F9 切换。");

        TableLayoutPanel picture = NewGrid();
        vignette = SwitchWithDefault();
        AddRow(picture, "暗角效果", vignette, null, "关闭可移除画面四角的变暗效果；默认不修改游戏设置。");
        filmGrain = SwitchWithDefault();
        AddRow(picture, "胶片颗粒（实验）", filmGrain, null, "官方尚未完全确认此项目在游戏中的效果。");
        lensFlares = SwitchWithDefault();
        AddRow(picture, "镜头光晕（实验）", lensFlares, null, "控制太阳和强光的镜头光晕；默认不修改。");
        weatherFix = SwitchWithDefault();
        AddRow(picture, "天气与季节修复（实验）", weatherFix, null, "默认关闭。开启前请备份 saves 和 storage；更改后重启生效。");
        fovThirdOnFoot = FovSelector();
        AddRow(picture, "第三人称步行视野", fovThirdOnFoot, null, "16:9 下的水平视野角度，仅支持游戏 1.0.2.1。");
        fovThirdVehicle = FovSelector();
        AddRow(picture, "第三人称载具视野", fovThirdVehicle, null, "驾驶载具时的第三人称水平视野。");
        fovFirstOnFoot = FovSelector();
        AddRow(picture, "第一人称步行视野", fovFirstOnFoot, null, "第一人称步行时的水平视野。");
        fovFirstVehicle = FovSelector();
        AddRow(picture, "第一人称载具视野", fovFirstVehicle, null, "驾驶载具时的第一人称水平视野。");
        TableLayoutPanel input = NewGrid();
        controls = Combo(new Choice("自动切换", "auto"), new Choice("键鼠", "mnk"), new Choice("手柄", "pad"));
        AddRow(input, "输入方式", controls, null, "自动模式会在检测到手柄使用后切换。");
        prompts = Combo(new Choice("自动", "auto"), new Choice("键盘按键", "keys"),
            new Choice("Xbox 图标", "xbox"), new Choice("PlayStation 图标", "playstation"));
        AddRow(input, "屏幕按键提示", prompts, null, "选择游戏内操作提示样式。");
        mouseSensitivity = Number(0.1M, 5, 1, 0.1M, 2);
        AddRow(input, "鼠标灵敏度倍率", mouseSensitivity, null, "1.00 为默认。");
        directMouse = new CheckBox();
        directMouse.Text = "直接 1:1 鼠标视角（推荐）";
        AddRow(input, "鼠标视角", directMouse, null, "关闭后恢复右摇杆模拟方式。");
        invertY = new CheckBox();
        invertY.Text = "反转鼠标 Y 轴";
        AddRow(input, "垂直视角", invertY, null, "反转上下视角。");
        keyboardDriving = new CheckBox();
        keyboardDriving.Text = "启用 WASD 键盘驾驶";
        AddRow(input, "键盘驾驶", keyboardDriving, null, "W/S 油门刹车，A/D 转向，空格手刹。");
        vehicleCenter = Combo(new Choice("自动回正", "1"), new Choice("延迟后平滑回正", "auto"), new Choice("不回正", "0"));
        AddRow(input, "载具镜头", vehicleCenter, null, "控制驾驶时视角是否自动回正。");
        TableLayoutPanel advancedGrid = NewGrid();
        preloadThreads = Combo(new Choice("自动（推荐）", "auto"), new Choice("低", "low"),
            new Choice("中", "medium"), new Choice("高", "high"), new Choice("全部核心", "max"));
        AddRow(advancedGrid, "着色器编译线程", preloadThreads, null, "首次启动编译较慢；自动模式会兼顾内存。");
        skipIntro = new CheckBox();
        skipIntro.Text = "跳过开场视频";
        AddRow(advancedGrid, "开场视频", skipIntro, null, "只跳过启动时的开场视频。");
        mfgUnlock = new CheckBox();
        mfgUnlock.Text = "启用 RTX 40 多帧生成解锁（RTX 50 无需开启）";
        AddRow(advancedGrid, "多帧生成解锁", mfgUnlock, null, "RTX 40 使用 3×～6× 时开启；RTX 50 原生支持 2×～6×，无需开启。外部工具可自动检测。");
        sessionWatch = new CheckBox();
        sessionWatch.Text = "记录每分钟性能、显存与内存变化（推荐）";
        AddRow(advancedGrid, "会话监测", sessionWatch, null, "写入 play.log，用于排查游玩一段时间后帧率骤降。");
        residencyFix = new CheckBox();
        residencyFix.Text = "启用 10 GB 以下显存驻留优化（推荐）";
        AddRow(advancedGrid, "低显存优化", residencyFix, null, "降低长时间游玩后显存不足导致帧率骤降的概率，重启后生效。");
        scroll.Controls.Add(Group("启动与实验功能", advancedGrid));
        scroll.Controls.Add(Group("键鼠与手柄", input));
        scroll.Controls.Add(Group("新版画面效果与视野", picture));
        scroll.Controls.Add(Group("显示增强", image));
    }

    private void BuildToolsTab(TabPage page)
    {
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 1;
        layout.RowCount = 3;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 216F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        page.Controls.Add(layout);

        TableLayoutPanel buttons = new TableLayoutPanel();
        buttons.Dock = DockStyle.Fill;
        buttons.ColumnCount = 3;
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        buttons.RowCount = 4;
        for (int i = 0; i < 4; i++) buttons.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
        buttons.Padding = new Padding(3);

        AddToolButton(buttons, "检测 NVIDIA 显存堆", QueryNvProfile, 0, 0);
        AddToolButton(buttons, "一键修复（1024 MiB）", ApplyNvProfile, 1, 0);
        AddToolButton(buttons, "打开运行日志", OpenLog, 2, 0);
        AddToolButton(buttons, "打包诊断日志", ZipLogs, 0, 1);
        AddToolButton(buttons, "打开存档目录", OpenData, 1, 1);
        AddToolButton(buttons, "打开游戏目录", OpenGame, 2, 1);
        AddToolButton(buttons, "打开 LarpCity 目录", OpenRoot, 0, 2);
        AddToolButton(buttons, "清理着色器缓存", ClearCache, 1, 2);
        AddToolButton(buttons, "检查游戏文件", delegate { UpdateGameCheck(true); }, 2, 2);
        AddToolButton(buttons, "查看电脑推荐设置", RecommendSettings, 0, 3);
        AddToolButton(buttons, "备份存档与设置", BackupData, 1, 3);
        layout.Controls.Add(buttons, 0, 1);

        Label warning = new Label();
        warning.Dock = DockStyle.Fill;
        warning.Height = 50;
        warning.Padding = new Padding(8, 10, 8, 0);
        warning.ForeColor = Color.FromArgb(150, 80, 20);
        warning.Text = "注意：修复 NVIDIA 显存堆会弹出管理员授权。清缓存不会删除存档，但下次启动会重新编译着色器。";
        layout.Controls.Add(warning, 0, 0);

        TextBox help = new TextBox();
        help.Dock = DockStyle.Fill;
        help.Multiline = true;
        help.ReadOnly = true;
        help.ScrollBars = ScrollBars.Vertical;
        help.BorderStyle = BorderStyle.FixedSingle;
        help.BackColor = Color.White;
        help.Font = new Font("Microsoft YaHei UI", 10F);
        help.Text =
            "首次启动须知\r\n" +
            "1. 推荐先点“一键修复（1024 MiB）”，再启动游戏。\r\n" +
            "2. 首次启动会编译大量着色器，可能持续数分钟到更久；编译到 100% 前，键鼠和手柄会暂时无响应。\r\n" +
            "3. 到达灰色待机画面并非卡死，按 Enter 或手柄 Start/A 继续。\r\n\r\n" +
            "游戏内快捷键\r\n" +
            "F9：性能面板　　F10：LarpCity 设置菜单　　F7：第一人称视角\r\n\r\n" +
            "RTX 5060 推荐起点\r\n" +
            "Series S · 1920×1080 · 60 FPS · 流送预算 2500 MB · DLSS 质量 · 帧生成关闭。\r\n" +
            "稳定后可尝试 DLSS 2 倍帧生成；RTX 50 可直接选择 3～6 倍，RTX 40 才需开启解锁。\r\n\r\n" +
            "常见问题\r\n" +
            "• 0x887A0005／显存堆错误：执行 NVIDIA 一键修复，保持 Series S 和 2500 MB。\r\n" +
            "• 纹理缺失：点“检查游戏文件”，确认 ttdb_graphics.ttpf 为 34,411,776 字节。\r\n" +
            "• 修改设置不生效：完全退出游戏并重新启动；多数启动参数不会在当前进程中热更新。\r\n" +
            "• 存档位置：本目录 data\\7952987A；清理缓存不会动到这里。";
        layout.Controls.Add(help, 0, 2);
    }

    private void AddToolButton(TableLayoutPanel grid, string text, EventHandler action, int column, int row)
    {
        Button b = SmallButton(text, action);
        b.Dock = DockStyle.Fill;
        b.Margin = new Padding(6);
        grid.Controls.Add(b, column, row);
    }

    private void BuildBottomButtons(Panel bottom)
    {
        Button save = SmallButton("保存设置", delegate { SaveAll(true); });
        save.Width = 120;
        save.Height = 38;
        save.Location = new Point(20, 12);
        bottom.Controls.Add(save);

        Button defaults = SmallButton("恢复推荐值", RestoreDefaults);
        defaults.Width = 120;
        defaults.Height = 38;
        defaults.Location = new Point(150, 12);
        bottom.Controls.Add(defaults);

        launchButton = new Button();
        launchButton.Text = "启动游戏";
        launchButton.Width = 190;
        launchButton.Height = 40;
        launchButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        launchButton.Location = new Point(bottom.Width - 210, 11);
        launchButton.FlatStyle = FlatStyle.Flat;
        launchButton.BackColor = Color.FromArgb(28, 133, 88);
        launchButton.ForeColor = Color.White;
        launchButton.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
        launchButton.Click += LaunchGame;
        bottom.Controls.Add(launchButton);
        bottom.Resize += delegate { launchButton.Left = bottom.Width - 210; };
    }

    private static string ComboValue(ComboBox box)
    {
        Choice item = box.SelectedItem as Choice;
        return item == null ? box.Text.Trim() : item.Value;
    }

    private static void SetCombo(ComboBox box, string value)
    {
        for (int i = 0; i < box.Items.Count; i++)
        {
            Choice item = box.Items[i] as Choice;
            if (item != null && String.Equals(item.Value, value, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                return;
            }
        }
        if (box.DropDownStyle == ComboBoxStyle.DropDown) box.Text = value;
        else if (box.Items.Count > 0) box.SelectedIndex = 0;
    }

    private static bool CheckValue(CheckBox box) { return box.Checked; }
    private static string Bool(CheckBox box) { return box.Checked ? "1" : "0"; }

    private Dictionary<string, string> CurrentSettings()
    {
        Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        d["game_path"] = gamePath.Text.Trim();
        d["console"] = ComboValue(consoleProfile);
        d["resolution"] = ComboValue(resolution);
        d["display_mode"] = ComboValue(displayMode);
        d["frame_rate"] = ComboValue(frameRate);
        d["stream_budget"] = ComboValue(streamBudget);
        d["upscaler"] = ComboValue(upscaler);
        d["upscale_mode"] = ComboValue(upscaleMode);
        d["texture_detail"] = ComboValue(textureDetail);
        d["frame_generation"] = ComboValue(frameGeneration);
        d["frame_generator"] = ComboValue(frameGenerator);
        d["reflex"] = ComboValue(reflex);
        d["sharpening"] = sharpening.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        d["exposure"] = exposure.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        d["hdr"] = Bool(hdr);
        d["hdr_nits"] = ((int)hdrNits.Value).ToString();
        d["hdr_paper_white"] = ((int)hdrPaperWhite.Value).ToString();
        d["vignette"] = ComboValue(vignette);
        d["film_grain"] = ComboValue(filmGrain);
        d["lens_flares"] = ComboValue(lensFlares);
        d["weather_fix"] = ComboValue(weatherFix);
        d["fov_third_on_foot"] = ComboValue(fovThirdOnFoot);
        d["fov_third_vehicle"] = ComboValue(fovThirdVehicle);
        d["fov_first_on_foot"] = ComboValue(fovFirstOnFoot);
        d["fov_first_vehicle"] = ComboValue(fovFirstVehicle);
        d["language"] = ComboValue(language);
        d["perf_overlay"] = ComboValue(perfOverlay);
        d["controls"] = ComboValue(controls);
        d["prompts"] = ComboValue(prompts);
        d["mouse_sensitivity"] = mouseSensitivity.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        d["direct_mouse"] = Bool(directMouse);
        d["invert_y"] = Bool(invertY);
        d["keyboard_driving"] = Bool(keyboardDriving);
        d["vehicle_center"] = ComboValue(vehicleCenter);
        d["preload_threads"] = ComboValue(preloadThreads);
        d["skip_intro"] = Bool(skipIntro);
        d["mfg_unlock"] = Bool(mfgUnlock);
        d["session_watch"] = Bool(sessionWatch);
        d["residency_fix"] = Bool(residencyFix);
        return d;
    }

    private void RestoreRecommended()
    {
        gamePath.Text = gamePathDefault;
        SetCombo(consoleProfile, "series-s");
        SetCombo(resolution, "1920x1080");
        SetCombo(displayMode, "borderless");
        SetCombo(frameRate, "60");
        SetCombo(streamBudget, "2500");
        SetCombo(upscaler, "dlss");
        SetCombo(upscaleMode, "quality");
        SetCombo(textureDetail, "0");
        SetCombo(frameGeneration, "off");
        SetCombo(frameGenerator, "dlss");
        SetCombo(reflex, "on");
        sharpening.Value = 0.20M;
        exposure.Value = 0;
        hdr.Checked = false;
        hdrNits.Value = 1000;
        hdrPaperWhite.Value = 150;
        SetCombo(vignette, "default");
        SetCombo(filmGrain, "default");
        SetCombo(lensFlares, "default");
        SetCombo(weatherFix, "default");
        SetCombo(fovThirdOnFoot, "default");
        SetCombo(fovThirdVehicle, "default");
        SetCombo(fovFirstOnFoot, "default");
        SetCombo(fovFirstVehicle, "default");
        SetCombo(language, "zh-CN");
        SetCombo(perfOverlay, "off");
        SetCombo(controls, "auto");
        SetCombo(prompts, "auto");
        mouseSensitivity.Value = 1;
        directMouse.Checked = true;
        invertY.Checked = false;
        keyboardDriving.Checked = true;
        SetCombo(vehicleCenter, "1");
        SetCombo(preloadThreads, "auto");
        skipIntro.Checked = true;
        mfgUnlock.Checked = false;
        sessionWatch.Checked = true;
        residencyFix.Checked = true;
    }

    private void RestoreDefaults(object sender, EventArgs e)
    {
        if (MessageBox.Show(this, "确定恢复 RTX 5060 推荐设置吗？游戏目录也会恢复为初始位置。", "恢复推荐值",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            RestoreRecommended();
            SetStatus("已恢复推荐值，点击“保存设置”后生效。", false);
        }
    }

    private void LoadSettings()
    {
        RestoreRecommended();
        if (!File.Exists(configFile)) return;
        try
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(configFile, Encoding.UTF8))
            {
                string t = line.Trim();
                if (t.Length == 0 || t.StartsWith("#") || t.StartsWith(";")) continue;
                int p = t.IndexOf('=');
                if (p > 0) d[t.Substring(0, p).Trim()] = t.Substring(p + 1).Trim();
            }
            if (d.ContainsKey("game_path")) gamePath.Text = d["game_path"];
            SetCombo(consoleProfile, Get(d, "console", "series-s"));
            SetCombo(resolution, Get(d, "resolution", "1920x1080"));
            SetCombo(displayMode, Get(d, "display_mode", "borderless"));
            SetCombo(frameRate, Get(d, "frame_rate", "60"));
            SetCombo(streamBudget, Get(d, "stream_budget", "2500"));
            SetCombo(upscaler, Get(d, "upscaler", "dlss"));
            SetCombo(upscaleMode, Get(d, "upscale_mode", "quality"));
            SetCombo(textureDetail, Get(d, "texture_detail", "0"));
            SetCombo(frameGeneration, Get(d, "frame_generation", "off"));
            SetCombo(frameGenerator, Get(d, "frame_generator", "dlss"));
            SetCombo(reflex, Get(d, "reflex", "on"));
            SetNumeric(sharpening, Get(d, "sharpening", "0.20"));
            SetNumeric(exposure, Get(d, "exposure", "0.00"));
            hdr.Checked = Get(d, "hdr", "0") == "1";
            SetNumeric(hdrNits, Get(d, "hdr_nits", "1000"));
            SetNumeric(hdrPaperWhite, Get(d, "hdr_paper_white", "150"));
            SetCombo(vignette, Get(d, "vignette", "default"));
            SetCombo(filmGrain, Get(d, "film_grain", "default"));
            SetCombo(lensFlares, Get(d, "lens_flares", "default"));
            SetCombo(weatherFix, Get(d, "weather_fix", "default"));
            SetCombo(fovThirdOnFoot, Get(d, "fov_third_on_foot", "default"));
            SetCombo(fovThirdVehicle, Get(d, "fov_third_vehicle", "default"));
            SetCombo(fovFirstOnFoot, Get(d, "fov_first_on_foot", "default"));
            SetCombo(fovFirstVehicle, Get(d, "fov_first_vehicle", "default"));
            SetCombo(language, Get(d, "language", "zh-CN"));
            SetCombo(perfOverlay, Get(d, "perf_overlay", "off"));
            SetCombo(controls, Get(d, "controls", "auto"));
            SetCombo(prompts, Get(d, "prompts", "auto"));
            SetNumeric(mouseSensitivity, Get(d, "mouse_sensitivity", "1.00"));
            directMouse.Checked = Get(d, "direct_mouse", "1") == "1";
            invertY.Checked = Get(d, "invert_y", "0") == "1";
            keyboardDriving.Checked = Get(d, "keyboard_driving", "1") == "1";
            SetCombo(vehicleCenter, Get(d, "vehicle_center", "1"));
            SetCombo(preloadThreads, Get(d, "preload_threads", "auto"));
            skipIntro.Checked = Get(d, "skip_intro", "1") == "1";
            mfgUnlock.Checked = Get(d, "mfg_unlock", "0") == "1";
            sessionWatch.Checked = Get(d, "session_watch", "1") == "1";
            residencyFix.Checked = Get(d, "residency_fix", "1") == "1";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "读取启动器设置失败，已使用推荐值。\r\n" + ex.Message, "设置读取", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            RestoreRecommended();
        }
    }

    private static string Get(Dictionary<string, string> d, string key, string fallback)
    {
        return d.ContainsKey(key) ? d[key] : fallback;
    }

    private static void SetNumeric(NumericUpDown n, string value)
    {
        decimal parsed;
        if (Decimal.TryParse(value, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out parsed))
        {
            n.Value = Math.Max(n.Minimum, Math.Min(n.Maximum, parsed));
        }
    }

    private bool ValidateSettings(bool showDialog)
    {
        StringBuilder errors = new StringBuilder();
        string gameExe = Path.Combine(gamePath.Text.Trim(), "game_scarlett_master.exe");
        string textureDb = Path.Combine(gamePath.Text.Trim(), @"data\ttdb\graphics\ttdb_graphics.ttpf");
        if (!File.Exists(gameExe)) errors.AppendLine("• 找不到 game_scarlett_master.exe，请重新选择游戏目录。");
        if (!File.Exists(textureDb)) errors.AppendLine("• 缺少 data\\ttdb\\graphics\\ttdb_graphics.ttpf。");
        else if (new FileInfo(textureDb).Length != 34411776L) errors.AppendLine("• ttdb_graphics.ttpf 大小不是 34,411,776 字节，游戏文件可能不完整。");
        if (!File.Exists(Path.Combine(root, @"bin\larp.exe"))) errors.AppendLine("• 启动器必须放在 LarpCity 主目录，且 bin\\larp.exe 必须存在。");
        if (!Directory.Exists(Path.Combine(root, @"bin\shader-replace"))) errors.AppendLine("• 缺少 bin\\shader-replace，运行包不完整。");
        string budget = ComboValue(streamBudget);
        int budgetNumber;
        if (!String.Equals(budget, "default", StringComparison.OrdinalIgnoreCase) &&
            (!Int32.TryParse(budget, out budgetNumber) || budgetNumber < 1 || budgetNumber > 1048576))
            errors.AppendLine("• 流送预算必须是 default 或 1–1048576 的整数。");
        if (errors.Length > 0 && showDialog)
            MessageBox.Show(this, errors.ToString(), "启动前检查未通过", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return errors.Length == 0;
    }

    private void SaveAll(bool notify)
    {
        if (!ValidateSettings(true)) return;
        try
        {
            Dictionary<string, string> d = CurrentSettings();
            StringBuilder ini = new StringBuilder();
            ini.AppendLine("; LarpCity 中文启动器设置，请勿重复定义键名。");
            foreach (KeyValuePair<string, string> pair in d) ini.AppendLine(pair.Key + "=" + pair.Value);
            File.WriteAllText(configFile, ini.ToString(), new UTF8Encoding(false));
            WriteRuntimeFiles(d);
            SetStatus("设置已保存。重新启动游戏后全部生效。", false);
            if (notify) MessageBox.Show(this, "设置已保存。", "保存成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "保存失败：\r\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void WriteRuntimeFiles(Dictionary<string, string> d)
    {
        File.WriteAllText(Path.Combine(root, "game-dir.txt"), d["game_path"], new UTF8Encoding(false));
        string options = "; 由 LarpCity 中文启动器生成；官方 series-s.cmd / series-x.cmd 也会读取。\r\n" +
            "frame_rate = " + d["frame_rate"] + "\r\nstream_budget = " + d["stream_budget"] + "\r\n";
        File.WriteAllText(Path.Combine(root, "options.ini"), options, new UTF8Encoding(false));
        Directory.CreateDirectory(Path.Combine(root, "cache"));
        Directory.CreateDirectory(Path.Combine(root, "data"));
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        UpdatePictureSettings(d);
    }

    private void UpdatePictureSettings(Dictionary<string, string> d)
    {
        string directory = Path.Combine(root, @"data\7952987A");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "settings.ini");
        List<string> lines = File.Exists(path)
            ? new List<string>(File.ReadAllLines(path, Encoding.UTF8))
            : new List<string>();
        SetPictureValue(lines, "hdr_paper_white", d["hdr_paper_white"]);
        SetPictureValue(lines, "vignette", IniChoice(d["vignette"]));
        SetPictureValue(lines, "film_grain", IniChoice(d["film_grain"]));
        SetPictureValue(lines, "lens_flares", IniChoice(d["lens_flares"]));
        SetPictureValue(lines, "weather_fix", IniChoice(d["weather_fix"]));
        SetPictureValue(lines, "fov_third_on_foot", IniChoice(d["fov_third_on_foot"]));
        SetPictureValue(lines, "fov_third_vehicle", IniChoice(d["fov_third_vehicle"]));
        SetPictureValue(lines, "fov_first_on_foot", IniChoice(d["fov_first_on_foot"]));
        SetPictureValue(lines, "fov_first_vehicle", IniChoice(d["fov_first_vehicle"]));
        string temporary = path + ".new";
        File.WriteAllText(temporary, String.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
        File.Copy(temporary, path, true);
        File.Delete(temporary);
    }

    private static string IniChoice(string value)
    {
        return String.Equals(value, "default", StringComparison.OrdinalIgnoreCase) ? null : value;
    }

    private static void SetPictureValue(List<string> lines, string key, string value)
    {
        int section = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            if (String.Equals(lines[i].Trim(), "[picture]", StringComparison.OrdinalIgnoreCase)) { section = i; break; }
        }
        if (section < 0) { lines.Add("[picture]"); section = lines.Count - 1; }
        int end = section + 1;
        while (end < lines.Count && !lines[end].TrimStart().StartsWith("[")) end++;
        int found = -1;
        for (int i = section + 1; i < end; i++)
        {
            string line = lines[i].Trim();
            int equals = line.IndexOf('=');
            if (equals > 0 && String.Equals(line.Substring(0, equals).Trim(), key, StringComparison.OrdinalIgnoreCase))
            {
                found = i;
                break;
            }
        }
        if (value == null)
        {
            if (found >= 0) lines.RemoveAt(found);
        }
        else if (found >= 0) lines[found] = key + " = " + value;
        else lines.Insert(end, key + " = " + value);
    }

    private void BrowseGame(object sender, EventArgs e)
    {
        using (FolderBrowserDialog dialog = new FolderBrowserDialog())
        {
            dialog.Description = "选择包含 game_scarlett_master.exe 的游戏目录";
            dialog.SelectedPath = gamePath.Text.Trim();
            if (dialog.ShowDialog(this) == DialogResult.OK) gamePath.Text = dialog.SelectedPath;
        }
    }

    private void UpdateGameCheck()
    {
        UpdateGameCheck(false);
    }

    private void UpdateGameCheck(bool notify)
    {
        if (gameCheckLabel == null) return;
        string exe = Path.Combine(gamePath.Text.Trim(), "game_scarlett_master.exe");
        string db = Path.Combine(gamePath.Text.Trim(), @"data\ttdb\graphics\ttdb_graphics.ttpf");
        bool exeOk = File.Exists(exe);
        bool dbOk = File.Exists(db) && new FileInfo(db).Length == 34411776L;
        if (exeOk && dbOk)
        {
            gameCheckLabel.Text = "主程序与纹理数据库正常";
            gameCheckLabel.ForeColor = Color.FromArgb(20, 125, 75);
        }
        else
        {
            gameCheckLabel.Text = (exeOk ? "主程序正常；" : "主程序缺失；") + (dbOk ? "纹理库正常" : "纹理库缺失或大小异常");
            gameCheckLabel.ForeColor = Color.Firebrick;
        }
        if (notify) ValidateSettings(true);
    }

    private void SetStatus(string text, bool error)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string, bool>(SetStatus), new object[] { text, error });
            return;
        }
        statusLabel.Text = text;
        statusLabel.ForeColor = error ? Color.Firebrick : Color.FromArgb(45, 55, 70);
    }

    private void LaunchGame(object sender, EventArgs e)
    {
        if (gameProcess != null && !gameProcess.HasExited)
        {
            MessageBox.Show(this, "游戏已经在运行。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!ValidateSettings(true)) return;
        SaveAll(false);
        try
        {
            Dictionary<string, string> d = CurrentSettings();
            string bin = Path.Combine(root, "bin");
            string larp = Path.Combine(bin, "larp.exe");
            string gameExe = Path.Combine(d["game_path"], "game_scarlett_master.exe");
            Directory.CreateDirectory(Path.Combine(root, "logs"));
            string logPath = Path.Combine(root, @"logs\play.log");
            playLog = new StreamWriter(logPath, false, new UTF8Encoding(false));
            playLog.WriteLine("LarpCity 中文启动器 · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = larp;
            info.WorkingDirectory = root;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.Arguments = "run " + Quote(gameExe) + " --execute --console " + d["console"];
            if (!String.Equals(d["stream_budget"], "default", StringComparison.OrdinalIgnoreCase))
                info.Arguments += " --stream-budget " + d["stream_budget"];
            info.Arguments += " --";
            if (d["skip_intro"] == "1") info.Arguments += " -skipToIIS";

            List<string> oldVariables = new List<string>();
            foreach (DictionaryEntry item in Environment.GetEnvironmentVariables())
            {
                string key = (string)item.Key;
                if (key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)) oldVariables.Add(key);
            }
            foreach (string key in oldVariables) info.EnvironmentVariables.Remove(key);

            SetEnv(info, "LARP_CACHE_DIR", Path.Combine(root, "cache"));
            SetEnv(info, "LARP_DATA_DIR", Path.Combine(root, "data"));
            SetEnv(info, "LARP_FRAME_RATE", d["frame_rate"]);
            SetEnv(info, "LARP_DLSS_PATH", Path.Combine(bin, "dlss"));
            SetEnv(info, "LARP_FSR_PATH", Path.Combine(bin, "fsr"));
            SetEnv(info, "LARP_DS_TRIGGERS", "1");
            SetEnv(info, "LARP_PROMPTS", d["prompts"]);
            SetEnv(info, "LARP_TRAINER", "1");
            SetEnv(info, "LARP_LANGUAGE", d["language"]);
            SetEnv(info, "LARP_DISPLAY_MODE", d["display_mode"]);
            SetEnv(info, "LARP_UPSCALER_SCALE", d["upscale_mode"]);
            SetEnv(info, "LARP_SHARPENING", d["sharpening"]);
            SetEnv(info, "LARP_FRAME_GENERATION", d["frame_generation"]);
            SetEnv(info, "LARP_REFLEX", d["reflex"]);
            SetEnv(info, "LARP_TEXTURE_DETAIL", d["texture_detail"]);
            SetEnv(info, "LARP_CONTROLS", d["controls"]);
            SetEnv(info, "LARP_MOUSE_SENS", d["mouse_sensitivity"]);
            SetEnv(info, "LARP_MOUSE_INVERT_Y", d["invert_y"]);
            SetEnv(info, "LARP_MOUSE_CAMERA", d["direct_mouse"] == "1" ? "direct" : "stick");
            SetEnv(info, "LARP_KEYBOARD_DRIVING", d["keyboard_driving"]);
            SetEnv(info, "LARP_VEHICLE_AUTO_CENTER", d["vehicle_center"]);
            SetEnv(info, "LARP_HDR", d["hdr"]);
            SetEnv(info, "LARP_EXPOSURE", d["exposure"]);
            SetEnv(info, "LARP_PERF_OVERLAY", d["perf_overlay"]);
            SetEnv(info, "LARP_SKIP_INTRO", d["skip_intro"]);
            SetEnv(info, "LARP_MFG_UNLOCKER", d["mfg_unlock"]);
            SetEnv(info, "LARP_SESSION_WATCH", d["session_watch"]);
            SetEnv(info, "LARP_RESIDENCY_ALIAS_POOL", d["residency_fix"]);
            if (d["resolution"] != "default") SetEnv(info, "LARP_RESOLUTION", d["resolution"]);
            if (d["upscaler"] != "auto") SetEnv(info, "LARP_UPSCALER", d["upscaler"]);
            if (d["frame_generator"] != "auto") SetEnv(info, "LARP_FRAME_GENERATOR", d["frame_generator"]);
            if (d["weather_fix"] != "default") SetEnv(info, "LARP_WEATHER_FIX", d["weather_fix"] == "on" ? "1" : "0");
            if (d["hdr"] == "1")
            {
                SetEnv(info, "LARP_HDR_MAX_NITS", d["hdr_nits"]);
                SetEnv(info, "LARP_HDR_PAPER_WHITE", d["hdr_paper_white"]);
            }
            if (d["preload_threads"] != "auto") SetEnv(info, "LARP_PRELOAD_THREADS", d["preload_threads"]);

            gameProcess = new Process();
            gameProcess.StartInfo = info;
            gameProcess.EnableRaisingEvents = true;
            gameProcess.OutputDataReceived += OnGameOutput;
            gameProcess.ErrorDataReceived += OnGameOutput;
            gameProcess.Exited += OnGameExited;
            if (!gameProcess.Start()) throw new InvalidOperationException("进程未能启动。");
            gameProcess.BeginOutputReadLine();
            gameProcess.BeginErrorReadLine();
            launchButton.Enabled = false;
            launchButton.Text = "游戏运行中";
            SetStatus("游戏已启动（PID " + gameProcess.Id + "）。首次编译期间请耐心等待。", false);
        }
        catch (Exception ex)
        {
            if (playLog != null) { playLog.Dispose(); playLog = null; }
            gameProcess = null;
            launchButton.Enabled = true;
            launchButton.Text = "启动游戏";
            SetStatus("启动失败：" + ex.Message, true);
            MessageBox.Show(this, "启动失败：\r\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }
    private static void SetEnv(ProcessStartInfo info, string key, string value) { info.EnvironmentVariables[key] = value; }

    private void OnGameOutput(object sender, DataReceivedEventArgs e)
    {
        if (e.Data == null) return;
        lock (logLock)
        {
            if (playLog != null)
            {
                playLog.WriteLine(e.Data);
                playLog.Flush();
            }
        }
    }

    private void OnGameExited(object sender, EventArgs e)
    {
        int code = -1;
        try { code = gameProcess.ExitCode; } catch { }
        Thread.Sleep(250);
        lock (logLock)
        {
            if (playLog != null) { playLog.Dispose(); playLog = null; }
        }
        if (IsDisposed || Disposing) return;
        try
        {
            BeginInvoke(new Action(delegate
            {
                launchButton.Enabled = true;
                launchButton.Text = "启动游戏";
                SetStatus("游戏已退出，代码 " + code + "。详情见 logs\\play.log。", code != 0);
            }));
        }
        catch { }
    }

    private void QueryNvProfile(object sender, EventArgs e)
    {
        string output;
        int code = RunCaptured(Path.Combine(root, @"bin\larp.exe"), "nv-profile", Path.Combine(root, "bin"), out output);
        SetStatus(code == 0 ? "NVIDIA 检测完成：" + FirstLine(output) : "检测失败：" + FirstLine(output), code != 0);
        MessageBox.Show(this, String.IsNullOrWhiteSpace(output) ? "未返回信息。" : output, "NVIDIA 显存堆检测", MessageBoxButtons.OK,
            code == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private void RecommendSettings(object sender, EventArgs e)
    {
        SetStatus("正在读取此电脑的推荐设置，不会自动应用…", false);
        string output;
        int code = RunCaptured(Path.Combine(root, @"bin\larp.exe"), "recommend", root, out output);
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        string path = Path.Combine(root, @"logs\hardware-recommend.txt");
        File.WriteAllText(path, output, new UTF8Encoding(false));
        SetStatus(code == 0 ? "推荐设置已生成，仅查看，未修改任何设置。" : "读取推荐设置失败。", code != 0);
        Process.Start("notepad.exe", Quote(path));
    }

    private void BackupData(object sender, EventArgs e)
    {
        try
        {
            string source = Path.Combine(root, "data");
            if (!Directory.Exists(source)) throw new DirectoryNotFoundException("存档目录不存在：" + source);
            string destination = Path.Combine(root, @"data-backups\" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            CopyDirectory(source, destination);
            SetStatus("存档与设置已备份到 data-backups。", false);
            MessageBox.Show(this, "备份完成：\r\n" + destination, "存档备份", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "备份失败：\r\n" + ex.Message, "存档备份", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
        foreach (string directory in Directory.GetDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    private void ApplyNvProfile(object sender, EventArgs e)
    {
        if (MessageBox.Show(this, "将为 LarpCity 设置 1024 MiB NVIDIA 着色器堆（适合 8–10 GB 显存）。\r\nWindows 会请求管理员授权，是否继续？",
            "NVIDIA 一键修复", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = Path.Combine(root, @"bin\larp.exe");
            info.Arguments = "nv-profile --mb 1024";
            info.WorkingDirectory = Path.Combine(root, "bin");
            info.UseShellExecute = true;
            info.Verb = "runas";
            Process p = Process.Start(info);
            p.WaitForExit();
            string output;
            RunCaptured(info.FileName, "nv-profile", info.WorkingDirectory, out output);
            MessageBox.Show(this, "修复命令已执行。当前检测结果：\r\n\r\n" + output, "NVIDIA 一键修复", MessageBoxButtons.OK, MessageBoxIcon.Information);
            SetStatus("NVIDIA 修复完成：" + FirstLine(output), false);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "未执行修复：" + ex.Message, "NVIDIA 一键修复", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private int RunCaptured(string file, string arguments, string workingDirectory, out string output)
    {
        try
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = file;
            info.Arguments = arguments;
            info.WorkingDirectory = workingDirectory;
            info.UseShellExecute = false;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.CreateNoWindow = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            info.EnvironmentVariables["LARP_LANGUAGE"] = "zh-CN";
            info.EnvironmentVariables["LARP_GAME_DIR"] = gamePath.Text.Trim();
            info.EnvironmentVariables["LARP_DATA_DIR"] = Path.Combine(root, "data");
            using (Process p = Process.Start(info))
            {
                output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
        catch (Exception ex)
        {
            output = ex.Message;
            return -1;
        }
    }

    private static string FirstLine(string text)
    {
        if (String.IsNullOrWhiteSpace(text)) return "无输出";
        return text.Trim().Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
    }

    private void OpenLog(object sender, EventArgs e)
    {
        string path = Path.Combine(root, @"logs\play.log");
        if (!File.Exists(path)) File.WriteAllText(path, "尚未生成游戏日志。\r\n", Encoding.UTF8);
        Process.Start("notepad.exe", Quote(path));
    }

    private void ZipLogs(object sender, EventArgs e)
    {
        SetStatus("正在打包诊断日志…", false);
        string output;
        int code = RunCaptured(Path.Combine(root, @"bin\larp.exe"), "zip-logs", root, out output);
        SetStatus(code == 0 ? "诊断日志已打包到 logs 目录。" : "日志打包失败。", code != 0);
        MessageBox.Show(this, output, "诊断日志", MessageBoxButtons.OK, code == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        OpenRoot(sender, e);
    }

    private void OpenData(object sender, EventArgs e) { OpenFolder(Path.Combine(root, @"data\7952987A")); }
    private void OpenGame(object sender, EventArgs e) { OpenFolder(gamePath.Text.Trim()); }
    private void OpenRoot(object sender, EventArgs e) { OpenFolder(root); }

    private void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start("explorer.exe", Quote(path));
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "打开目录", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void ClearCache(object sender, EventArgs e)
    {
        if (gameProcess != null && !gameProcess.HasExited)
        {
            MessageBox.Show(this, "请先退出游戏再清理缓存。", "缓存清理", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (MessageBox.Show(this, "确定清理着色器缓存吗？\r\n\r\n不会删除存档，但下次启动需要重新编译，可能耗时较长。",
            "确认清理缓存", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            string cache = Path.Combine(root, "cache");
            if (Directory.Exists(cache)) Directory.Delete(cache, true);
            Directory.CreateDirectory(cache);
            SetStatus("着色器缓存已清理，存档未改动。", false);
            MessageBox.Show(this, "缓存已清理。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, "清理失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private void OnFormClosing(object sender, FormClosingEventArgs e)
    {
        if (gameProcess != null && !gameProcess.HasExited)
        {
            e.Cancel = true;
            WindowState = FormWindowState.Minimized;
            SetStatus("游戏仍在运行，启动器已最小化；游戏退出后再关闭。", false);
            return;
        }
        if (ValidateSettings(false)) SaveAll(false);
    }

    public int SelfTest()
    {
        StringBuilder report = new StringBuilder();
        report.AppendLine("LarpCity 中文启动器自检 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        report.AppendLine("主目录：" + root);
        bool ok = ValidateSettings(false);
        report.AppendLine("文件检查：" + (ok ? "通过" : "失败"));
        try
        {
            Dictionary<string, string> d = CurrentSettings();
            File.WriteAllText(configFile, "; 自检保存\r\ngame_path=" + d["game_path"] + "\r\n", new UTF8Encoding(false));
            SaveAll(false);
            report.AppendLine("配置写入：通过");
            string output;
            int code = RunCaptured(Path.Combine(root, @"bin\larp.exe"), "nv-profile", Path.Combine(root, "bin"), out output);
            report.AppendLine("larp.exe 执行：退出代码 " + code);
            report.AppendLine(output.Trim());
            ok = ok && code == 0;
        }
        catch (Exception ex)
        {
            ok = false;
            report.AppendLine("异常：" + ex);
        }
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        File.WriteAllText(Path.Combine(root, @"logs\launcher-self-test.log"), report.ToString(), new UTF8Encoding(false));
        return ok ? 0 : 1;
    }
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (ChineseLauncher form = new ChineseLauncher())
        {
            if (args.Length > 0 && args[0] == "--self-test") return form.SelfTest();
            if (args.Length > 0 && args[0] == "--update-self-test") return form.UpdateModuleSelfTest();
            Application.Run(form);
            return 0;
        }
    }
}
