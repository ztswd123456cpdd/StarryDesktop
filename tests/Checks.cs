using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Off-screen checks. Never run the dock, register hotkeys, or change system settings.
partial class Dock {
    static int passed;
    static void Check(bool ok, string what) {
        if (!ok) throw new InvalidOperationException(what);
        passed++;
    }

    partial class Finder {
        public static void CheckSearch() {
            string input = "pdf:示例";
            Check(Scope(ref input) == "pdf" && input == "示例", "parse search scope");
            Check(Accept("pdf", "a.pdf", false) && !Accept("pdf", "a.txt", false), "filter");
            Check(Fuzzy("PowerPoint", "pwp"), "fuzzy matching");
            Check(Pinyin("文件夹") == "WJJ", "pinyin initials");
            Check(Calc("2*(10+3)") == "26", "arithmetic");
            Check(Calc("1.2m转mm") == "1200 mm" && Calc("20m转kg") == "", "units");
        }
    }

    static void CheckBar() {
        Check(defaults.Length == 12, "default dock");
        var pins = defaults.Skip(2).Take(7).ToList();
        Check(Arrange(pins, new List<string>{"A","A"}, 24).Length == 13, "dedup");
        Check(Arrange(pins, new List<string>{"A"}, 12)[8] == "更多窗口", "overflow");
        using (var d = new Dock(6)) {
            for (int i = 0; i < apps.Length; i++)
                Check(d.Hit(d.Pos(i), 65) == i, "dock slot " + i);
            for (int id = StartKey; id <= DeskKey; id++)
                Check(d.Hit(d.SystemX(id), 65) == id, "system slot " + id);
            d.arrangement = ScreenMode.Normal;
            Check(d.NeedsBar(false, false, 90000), "normal");
            d.arrangement = ScreenMode.Maximized;
            Check(!d.NeedsBar(false, false, 90000) && d.NeedsBar(false, true, 90000), "maximized");
            d.arrangement = ScreenMode.FullScreen;
            Check(!d.NeedsBar(false, true, 90000), "fullscreen");
        }
        Check(TrayDone(true, 300) && !TrayDone(true, 90), "tray hand-off");
        Check(!Faulted(0) && !Faulted(1) && Faulted(CrashCode), "recovery");
        Check(!Views.CanClose(MouseButtons.Right, true, true, true) &&
              Views.CanClose(MouseButtons.Left, true, true, true), "close gesture");
    }

    static void CheckWidgets() {
        Prepare();
        // Replace the entire local catalog before drawing. All visible entries are fixtures.
        catalog = new List<Item>();
        foreach (string label in new[]{"文档","图片","下载","此电脑","回收站","桌面","相册",
            "参考资料","灵感","设计稿","旅行","手册","素材","项目","草图","归档","笔记"}) {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), label);
            var entry = new Item(label, path, "文件", "", "文件夹");
            entry.folder = true;
            catalog.Add(entry);
        }
        quick = catalog.ToList();
        todo = new List<string>{"1整理桌面","0读完一本书","0备份相册"};
        cpu = 12; gpu = 7; mem.load = 35;
        mem.total = 16UL << 30; mem.free = 10UL << 30;
        Verge.State = "关"; Verge.Current = "";
        var screen = Screen.PrimaryScreen.Bounds;
        using (var canvas = new Bitmap(screen.Width, screen.Height))
        using (var g = Graphics.FromImage(canvas))
        using (var paper = new Bitmap(opt.Wallpaper())) {
            float s = Math.Max((float)screen.Width / paper.Width, (float)screen.Height / paper.Height);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(paper, (screen.Width - paper.Width*s)/2, (screen.Height - paper.Height*s)/2, paper.Width*s, paper.Height*s);
            for (int i = 0; i < 8; i++) {
                using (var d = new Dock(i)) {
                    d.barVolume = 30; d.barLight = 65; d.battery = 82;
                    d.language = "中"; d.linkMode = "无线"; d.bluetoothState = "开";
                    using (var view = d.Render()) {
                        Check(view.Width == d.Width && view.Height == d.Height, "render widget " + i);
                        g.DrawImageUnscaled(view, d.Left - screen.Left, d.Top - screen.Top);
                    }
                    if (i == 0) Check(d.group.Count == catalog.Count, "example files only");
                }
            }
            int width = Math.Min(canvas.Width, 1440);
            using (var thumb = new Bitmap(canvas, width, width * canvas.Height / canvas.Width))
                thumb.Save(Path.Combine(home, "preview.png"), ImageFormat.Png);
        }
    }

    [STAThread] public static int Main() {
        try {
            testing = true;
            Application.EnableVisualStyles();
            Check(!File.Exists(cityFile), "fresh weather state");
            Finder.CheckSearch();
            CheckBar();
            CheckWidgets();
            Console.WriteLine("PASS {0} checks. Demo: {1}", passed, Path.Combine(home, "preview.png"));
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
