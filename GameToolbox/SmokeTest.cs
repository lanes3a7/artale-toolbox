#if SMOKE_TEST
using System.Text.Json;

using GameToolbox.Common;
using GameToolbox.Platform;
using GameToolbox.Tools.BossTimer;
using GameToolbox.Tools.ExpTracker;

namespace GameToolbox;

/// <summary>
/// 發佈版（裁剪過的單一執行檔）的冒煙測試：只在定義 SMOKE_TEST 時編譯，正式版不含這段。
/// 打開每個工具與設定視窗並截圖、跑一次 OCR 與 JSON 序列化，確認裁剪沒有拿掉需要的程式碼。
/// 不關閉視窗、不寫入使用者的設定檔（最後直接結束程序）。
/// <para>用法：<c>dotnet publish … -p:DefineConstants=SMOKE_TEST</c>，再執行 <c>GameToolbox.exe 輸出資料夾 [測試截圖.png]</c>。</para>
/// </summary>
internal static class SmokeTest
{
    public static void Run(string outDir, string? image)
    {
        Directory.CreateDirectory(outDir);
        var log = new List<string>();
        int failures = 0;

        void Check(string name, Action action)
        {
            try
            {
                action();
                log.Add($"OK   {name}");
            }
            catch (Exception ex)
            {
                failures++;
                log.Add($"FAIL {name}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        void Snap(Control c, string name)
        {
            using var bmp = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height));
            c.DrawToBitmap(bmp, new Rectangle(Point.Empty, c.Size));
            bmp.Save(Path.Combine(outDir, name + ".png"));
        }

        void ShowAndSnap(Form form, string name)
        {
            form.Show();
            Application.DoEvents();
            Snap(form, name);
        }

        Check("launcher", () => ShowAndSnap(new LauncherForm(), "launcher"));
        foreach (var tool in ToolRegistry.All)
            Check($"tool {tool.Name}", () => ShowAndSnap(tool.CreateWindow(), "tool-" + tool.GetType().Name));

        var respawn = Tools.RespawnTimer.Settings.Load();
        var boss = BossSettings.Load();
        var tracker = TrackerSettings.Load();
        Check("dialog respawn keys", () => ShowAndSnap(new Tools.RespawnTimer.KeySettingsForm(respawn), "dlg-respawn-keys"));
        Check("dialog respawn timing", () => ShowAndSnap(new Tools.RespawnTimer.SettingsForm(respawn), "dlg-respawn-timing"));
        Check("dialog tracker keys", () => ShowAndSnap(new TrackerKeysForm(tracker, respawn), "dlg-tracker-keys"));
        Check("dialog boss", () => ShowAndSnap(new BossSettingsForm(boss), "dlg-boss"));
        Check("dialog source window", () => ShowAndSnap(new SourceWindowForm(tracker, IntPtr.Zero), "dlg-source"));
        Check("monster db extras", () =>
        {
            var all = Tools.AccCalculator.MonsterDb.All;
            var m = all.First(x => x.Name == "藍菇菇");
            if (m.Drops is not { Length: > 0 } || m.PhysDef is null || m.Maps is not { Length: > 0 })
                throw new InvalidOperationException("怪物資料缺少掉落、防禦或地圖");
            var noImage = all.Where(x => x.Img is not null && Tools.AccCalculator.MonsterDb.ImageOf(x) is null).Select(x => x.Name).ToList();
            if (noImage.Count > 0)
                throw new InvalidOperationException("讀不到怪物圖片：" + string.Join("、", noImage.Take(5)));
        });

        Check("json round trip", () =>
        {
            var back = JsonSerializer.Deserialize<BossSettings>(JsonSerializer.Serialize(boss))!;
            if (back.Presets.Count != boss.Presets.Count || back.Keys.Count != boss.Keys.Count)
                throw new InvalidOperationException("BossSettings 序列化後內容不同");
            JsonSerializer.Deserialize<Tools.RespawnTimer.Settings>(JsonSerializer.Serialize(respawn));
            JsonSerializer.Deserialize<TrackerSettings>(JsonSerializer.Serialize(tracker));
        });

        if (image is not null)
        {
            Check("ocr", () =>
            {
                using var bmp = new Bitmap(image);
                var lines = OcrReader.ReadLinesAsync(bmp, 1.5).GetAwaiter().GetResult();
                var hud = PcHudReader.ReadAsync(bmp, null).GetAwaiter().GetResult();
                log.Add($"     ocr lines={lines.Count} hud={hud}");
                if (lines.Count == 0)
                    throw new InvalidOperationException("OCR 沒有讀到任何文字");
            });
        }

        log.Add(failures == 0 ? "ALL OK" : $"{failures} FAILED");
        File.WriteAllLines(Path.Combine(outDir, "smoke.log"), log);
        Environment.Exit(failures == 0 ? 0 : 1);
    }
}
#endif
