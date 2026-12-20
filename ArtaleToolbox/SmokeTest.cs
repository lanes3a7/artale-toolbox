#if SMOKE_TEST
using System.Text.Json;

using ArtaleToolbox.Common;
using ArtaleToolbox.Platform;
using ArtaleToolbox.Tools.BossTimer;
using ArtaleToolbox.Tools.ExpTracker;

namespace ArtaleToolbox;

/// <summary>
/// 發佈版（裁剪過的單一執行檔）的冒煙測試：只在定義 SMOKE_TEST 時編譯，正式版不含這段。
/// 打開每個工具與設定視窗並截圖、跑一次 OCR 與 JSON 序列化，確認裁剪沒有拿掉需要的程式碼。
/// 不關閉視窗、不寫入使用者的設定檔（最後直接結束程序）。
/// <para>用法：<c>dotnet publish … -p:DefineConstants=SMOKE_TEST</c>，再執行 <c>ArtaleToolbox.exe 輸出資料夾 [測試截圖.png]</c>。</para>
/// </summary>
internal static class SmokeTest
{
    public static void Run(string outDir, string? image)
    {
        Directory.CreateDirectory(outDir);
        // 同步環境由測試自己管：只有開視窗期間（UiContext）才裝 WinForms 的，建立控制項時不要自動裝
        WindowsFormsSynchronizationContext.AutoInstall = false;
        var log = new List<string>();
        int failures = 0;

        void Check(string name, Action action)
        {
            File.AppendAllText(Path.Combine(outDir, "progress.log"), name + Environment.NewLine); // 卡住時看得出是哪一項
            SynchronizationContext.SetSynchronizationContext(null); // 預設沒有同步環境：同步等待非同步結果不會死結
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

        // 沒有 Application.Run：視窗裡的非同步方法（例如有效輸出的「計算」）要有 WinForms 的同步環境，await 之後才會回到這個執行緒，
        // 不然會跑到背景執行緒去改控制項。開視窗期間裝上，結束再換回來
        // （不能整個測試都裝：OCR 等檢查在這個執行緒同步等待非同步結果，會死結）。
        IDisposable UiContext()
        {
            var old = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            return new Restore(() => SynchronizationContext.SetSynchronizationContext(old));
        }

        // 處理一段時間的訊息，讓視窗裡的非同步計算在同步環境換回去之前跑完
        void Pump(int ms)
        {
            var until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
        }

        void ShowAndSnap(Form form, string name)
        {
            using var _ = UiContext();
            void Mark(string step) => File.AppendAllText(Path.Combine(outDir, "progress.log"), $"  {name}: {step}{Environment.NewLine}");
            Mark("show");
            form.Show();
            Mark("pump");
            Pump(2500);
            Mark("snap");
            Snap(form, name);
        }

        Check("launcher", () => ShowAndSnap(new LauncherForm(), "launcher"));
        Check("voice synth", () =>
        {
            var wav = Task.Run(() => Common.VoiceAnnouncer.SynthesizeAsync("30秒後技能 1")).GetAwaiter().GetResult();
            if (wav.Length < 4000 || System.Text.Encoding.ASCII.GetString(wav, 0, 4) != "RIFF")
                throw new InvalidOperationException($"語音合成結果不對：{wav.Length} bytes");
            log.Add($"     voice wav {wav.Length} bytes");
        });
        Check("mage math vs sheet", () =>
        {
            // 「Artale 大法 1 刀魔攻需求表」右側：魔攻 1279、智力 1149、技能 570、魔防消除 110%、魔激 150%、魔防 710、熟練 80%、等差 0
            // 表上最大 96251、最小 85024（表沒有捨去小數，這裡捨去，差 1 以內）
            var s = new Tools.MageBomb.MageStats(1279, 1149, 0.8, 570, 1.1, 1.5);
            var (min, max) = Tools.MageBomb.MageMath.Damage(s, 710, 0, 1);
            if (Math.Abs(max - 96251) > 1 || Math.Abs(min - 85024) > 1)
                throw new InvalidOperationException($"傷害 {min}~{max}，表上是 85024~96251");
            // 左表（2 下打死、智力 = 魔攻 − 130）：遠古妖精 75000/600 暴風雪 LV10 → 926、LV30 → 757；
            // 幽靈船夫 144560/600 暴風雪（表當成抗冰 ×0.5）LV10 → 2116、火流星（×1.5）LV10 → 1085
            int? Need(int skillAtk, long hp, double elem) =>
                Tools.MageBomb.MageMath.RequiredMatk(s with { SkillAttack = skillAtk }, hp, 600, 0, elem, 2, 130);
            foreach (var (atk, hp, elem, want) in new[] { (420, 75000L, 1.0, 926), (570, 75000L, 1.0, 757), (420, 144560L, 0.5, 2116), (420, 144560L, 1.5, 1085) })
                if (Need(atk, hp, elem) is not int got || Math.Abs(got - want) > 1)
                    throw new InvalidOperationException($"需要魔攻 技能{atk} HP{hp} ×{elem}：算出 {Need(atk, hp, elem)}，表上 {want}");
            // 技能表：暴風雪 30 等 570、MP 3500；天怒 21 等 553、MP 6950；15 等 470 / 490
            if (Tools.MageBomb.MageMath.SkillAttack(Tools.MageBomb.MageSkill.Blizzard, 30) != 570 || Tools.MageBomb.MageMath.SkillMp(Tools.MageBomb.MageSkill.Blizzard, 30) != 3500
                || Tools.MageBomb.MageMath.SkillAttack(Tools.MageBomb.MageSkill.Genesis, 21) != 553 || Tools.MageBomb.MageMath.SkillMp(Tools.MageBomb.MageSkill.Genesis, 21) != 6950
                || Tools.MageBomb.MageMath.SkillAttack(Tools.MageBomb.MageSkill.Meteor, 15) != 470 || Tools.MageBomb.MageMath.SkillAttack(Tools.MageBomb.MageSkill.Genesis, 15) != 490)
                throw new InvalidOperationException("技能攻擊力或 MP 和原表的技能表不同");
            // 打死率：1~2 打兩下，加總 ≥ 3 的機率 3/4；1 下的機率和原表的連續公式差不多
            double p2 = Tools.MageBomb.MageMath.KillChance(1, 2, 2, 3);
            double p1 = Tools.MageBomb.MageMath.KillChance(80000, 100000, 1, 95000);
            log.Add($"     mage: {min}~{max}, conv p2={p2}, p1={p1:0.0000}");
            if (Math.Abs(p2 - 0.75) > 1e-9 || Math.Abs(p1 - 5001.0 / 20001) > 1e-9)
                throw new InvalidOperationException($"打死率算錯：{p2} / {p1}");
        });
        Check("mage presets vs sheet", () =>
        {
            // 原表「神木+神殿」分頁（1 下打死、智力 = 魔攻 − 130、等差 0）：暴風雪 LV10/20/30、火流星 LV10/20/30
            var s = new Tools.MageBomb.MageStats(1279, 1149, 0.8, 570, 1.1, 1.5);
            var db = Tools.AccCalculator.MonsterDb.All;
            var noDb = Tools.MageBomb.MageBombForm.CommonMonsters.Where(n => db.All(m => m.Name != n)).ToList();
            if (noDb.Count > 0)
                throw new InvalidOperationException("帶入怪對不到內建怪物資料：" + string.Join(",", noDb));
            // 用內建資料（HP、魔防、照原表補過的屬性）算，要和原表一致
            var want = new (string Name, int[] Blizzard, int[] Meteor)[]
            {
                ("赤翼龍", new[] { 888, 771, 725 }, new[] { 1764, 1551, 1467 }),
                ("困拉黑球", new[] { 1137, 992, 935 }, new[] { 1137, 992, 935 }),
                ("悔恨的神官", new[] { 2230, 1969, 1865 }, new[] { 1149, 1002, 944 }),
                ("雪女", new[] { 1470, 1288, 1217 }, new[] { 1470, 1288, 1217 }),
                ("忘卻的神官", new[] { 1509, 1324, 1250 }, new[] { 1924, 1695, 1604 }),
            };
            int[] atk = { 420, 520, 570 };
            foreach (var (name, bl, me) in want)
            {
                var m = db.First(x => x.Name == name);
                for (int i = 0; i < 3; i++)
                    foreach (var (skill, expect) in new[] { (Tools.MageBomb.MageSkill.Blizzard, bl[i]), (Tools.MageBomb.MageSkill.Meteor, me[i]) })
                    {
                        double elem = Tools.MageBomb.MageMath.ElementRate(skill, m.Weak, m.Strong, m.Immune);
                        int? got = Tools.MageBomb.MageMath.RequiredMatk(s with { SkillAttack = atk[i] }, m.Hp, m.MagicDef ?? 0, 0, elem, 1, 130);
                        if (got is not int g || Math.Abs(g - expect) > 1)
                            throw new InvalidOperationException($"{name} {skill} 技能{atk[i]}：算出 {got}，表上 {expect}");
                    }
            }
        });
        Check("mage buffs", () =>
        {
            // 主教：魔防消除＋魂之劍 1.3、沒有魔激、聖靈祈禱 總傷 + 智力 × 0.025%
            var s = new Tools.MageBomb.MageStats(1279, 1149, 0.8, 670, 1.3, 1, 0.00025);
            var (_, max) = Tools.MageBomb.MageMath.Damage(s, 600, 0, 1);
            double basic = (1279.0 * 1279 + 1279 * 1000) / 300 + 0.5 * 1149;
            long want = (long)Math.Floor((basic * 6.7 * 1.3 - 300) * (1 + 1149 * 0.00025));
            if (Math.Abs(max - want) > 1)
                throw new InvalidOperationException($"主教加成：最大 {max}，應該是 {want}");
            // 需要魔攻要剛好是最小的那個（智力跟著魔攻加，加成也跟著變）
            var need = Tools.MageBomb.MageMath.RequiredMatk(s, 150000, 600, 0, 1, 1, 130);
            bool Kills(int m) => Tools.MageBomb.MageMath.Damage(s with { Matk = m, Int = m - 130 }, 600, 0, 1).Min >= 150000;
            if (need is not int n || !Kills(n) || Kills(n - 1))
                throw new InvalidOperationException($"主教需要魔攻 {need} 不是剛好打得死的最小值");
        });
        Check("party exp vs sheet", () =>
        {
            // 光哥 artale 工具「吸趴」：怪物 4000 經驗；帶練者 173 等祈禱 50%，隊員 108 等活動 150% + hot time 200% + 祈禱 50%
            // 表上 帶練者 3755＋375、隊員 6149＋614
            var split = Tools.PartyExp.PartyExpMath.Split(4000, new[]
            {
                new Tools.PartyExp.PartyShare(173, 0.5, true),
                new Tools.PartyExp.PartyShare(108, 4.0, true),
                new Tools.PartyExp.PartyShare(30, 1.0, false), // 等級太低，不分經驗、不算人數
            });
            if (split[0] != (3755, 375) || split[1] != (6149, 614) || split[2] != (0, 0))
                throw new InvalidOperationException($"組隊分經驗：{string.Join(" / ", split)}");
            // 只有一個人：怪物經驗 × (1 + 加倍)，祈禱照填的 50%（原表固定 25%）
            var solo = Tools.PartyExp.PartyExpMath.Split(4000, new[] { new Tools.PartyExp.PartyShare(173, 0.5, true) });
            if (solo[0] != (6000, 0))
                throw new InvalidOperationException($"一個人：{solo[0]}");
            if (!Tools.PartyExp.PartyExpMath.IsEffective(95, 100) || Tools.PartyExp.PartyExpMath.IsEffective(94, 100))
                throw new InvalidOperationException("有效隊員要是等級 ≥ 怪物等級 − 5");
        });
        Check("mage form", () =>
        {
            using var form = new Tools.MageBomb.MageBombForm();
            ShowAndSnap(form, "mage-bomb");
            form.Close();
        });
        Check("leveling compare toggle", () =>
        {
            using var ui = UiContext();
            using var form = new Tools.Leveling.LevelingForm();
            ShowAndSnap(form, "leveling-single");
            var compare = (Button)typeof(Tools.Leveling.LevelingForm)
                .GetField("_compare", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(form)!;
            compare.PerformClick();
            Pump(2500);
            Snap(form, "leveling-compare");
            compare.PerformClick(); // 切回來，不改到使用者存的設定
            Pump(2500);
            form.Close();
        });
        Check("leveling preset", () =>
        {
            var missing = Tools.Leveling.LevelingForm.PresetMonsters.Where(n => Tools.AccCalculator.MonsterDb.All.All(m => m.Name != n)).ToList();
            if (missing.Count > 0)
                throw new InvalidOperationException("常見練等怪不在怪物資料裡：" + string.Join(",", missing));
        });
        Check("blank number is zero", () =>
        {
            using var n = new Common.BlankAsZeroNumber { Minimum = 0, Maximum = 1439, Value = 5 };
            n.Text = "";
            if (n.Value != 0)
                throw new InvalidOperationException($"清空的欄位讀到 {n.Value}，應該是 0");
        });
        Check("level-up infer", () =>
        {
            // 剛升級：經驗很小，原等級算出 0.01% 對不上，升一級、升兩級都是 0.00%，要判成升一級
            const int L = 89;
            long exp = (Tools.ExpCalculator.ExpTable.ToNext(L) + 9999) / 10000;
            var prev = new Tools.ExpTracker.PcHudValue(L, Tools.ExpCalculator.ExpTable.ToNext(L) - 1000);
            int? got = Tools.ExpTracker.PcHudReader.InferLevel(exp, 0.00m, prev);
            log.Add($"     level-up exp {exp} → Lv.{got}");
            if (got != L + 1)
                throw new InvalidOperationException($"剛升級判成 Lv.{got}，應該是 {L + 1}");
        });
        Check("exp session recovers", () =>
        {
            var s = new Tools.ExpTracker.ExpSession();
            var t = DateTime.Now;
            s.Start(t);
            s.Add(new(t, 89, 1000));
            s.Add(new(t.AddSeconds(10), 89, 5000));
            s.Add(new(t.AddSeconds(20), 91, 10)); // 讀錯：多算一級
            for (int i = 1; i <= Tools.ExpTracker.ExpSession.RejectsBeforeCorrect; i++)
            {
                bool ok = s.Add(new(t.AddSeconds(20 + i * 10), 90, 100 * i));
                if (ok != (i == Tools.ExpTracker.ExpSession.RejectsBeforeCorrect))
                    throw new InvalidOperationException($"第 {i} 次讀到正確等級的結果不對：{ok}");
            }
            s.Add(new(t.AddSeconds(60), 90, 900));
            if (s.Last?.Level != 90 || s.Gained != 4000 + 600)
                throw new InvalidOperationException($"讀錯後沒有恢復：Lv.{s.Last?.Level} 獲得 {s.Gained}");
            s.Reset();
            if (s.Last is not null || !s.Add(new(t, 50, 0)))
                throw new InvalidOperationException("重置後還在用舊的等級擋讀值");
        });
        Check("damage range parse", () =>
        {
            foreach (var (text, min, max) in new[] { ("攻擊力 2290 ~ 3802", 2290, 3802), ("2290～3802", 2290, 3802), ("攻擊 360-642", 360, 642), ("1 一 5", 1, 5) })
                if (Common.GameScan.StatScanner.ParseDamage(text) != (min, max))
                    throw new InvalidOperationException($"表攻讀錯：「{text}」→ {Common.GameScan.StatScanner.ParseDamage(text)}");
            if (Common.GameScan.StatScanner.ParseDamage("3802 ~ 2290") is not null || Common.GameScan.StatScanner.ParseDamage("4247/4247") is not null)
                throw new InvalidOperationException("不是表攻的文字被當成表攻");
        });
        Check("damage range scan (synthetic)", () =>
        {
            // 自己畫一個類似角色資料視窗的畫面，實際跑一次 OCR，確認表攻與四個能力值都讀得到（版面與遊戲不同，只驗證辨識流程）
            using var shot = new Bitmap(1280, 720);
            using (var g = Graphics.FromImage(shot))
            using (var font = new Font("Microsoft JhengHei UI", 11))
            {
                g.Clear(Color.FromArgb(245, 240, 225));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                string[] rows = { "攻擊力    2290 ~ 3802", "力量    105(4+101)", "敏捷    700(450+250)", "智力    4(4+0)", "幸運    4(4+0)" };
                for (int i = 0; i < rows.Length; i++)
                    g.DrawString(rows[i], font, Brushes.Black, 200, 200 + i * 26);
            }
            // 放到背景執行緒等：這個執行緒建過控制項後有 WinForms 的同步環境，直接等非同步結果會死結
            var r = Task.Run(() => Common.GameScan.StatScanner.ScanAsync(shot, new[] { Common.GameScan.StatField.Damage, Common.GameScan.StatField.Str, Common.GameScan.StatField.Dex, Common.GameScan.StatField.Luk }))
                .GetAwaiter().GetResult();
            log.Add($"     synthetic scan: damage={r.Damage} str={r.Str} dex={r.Dex} int={r.Int} luk={r.Luk}");
            if (r.Damage != (2290, 3802) || r.Str != 105 || r.Dex != 700 || r.Luk != 4)
                throw new InvalidOperationException("合成畫面辨識結果不對");
        });
        Check("stat ratio math", () =>
        {
            var bow = Tools.StatRatio.Weapon.All.First(w => w.Name == "弓");
            var a = Tools.StatRatio.Build.FromStats(bow, 300, 50, 60, 0.6);
            var b = Tools.StatRatio.Build.FromRange(bow, a.Min, a.Max, 60, 0.6);
            if (Math.Abs(a.Max - 642) > 0.01 || Math.Abs(a.RatioByMax - 5.245) > 0.01 || Math.Abs(b.RatioByMax - a.RatioByMax) > 1e-9
                || Math.Abs(b.RatioByAverage - a.RatioByAverage) > 1e-9)
                throw new InvalidOperationException($"屬攻比算錯：{a.Max} {a.RatioByMax} {b.RatioByMax} {a.RatioByAverage} {b.RatioByAverage}");
            // 實測資料（2026-12-16）：敏 700、力 105、熟練 65%，遊戲表攻 2290 ~ 3802 → 反推攻擊力 153（畫面顯示 149）
            var real = Tools.StatRatio.Build.FromDisplay(bow, 2290, 3802, 700, 105);
            if (real.Attack != 153 || Math.Abs(real.Mastery - 0.65) > 0.005 || Math.Abs(real.RatioByMax - 4.777) > 0.005)
                throw new InvalidOperationException($"反推錯誤：攻擊 {real.Attack}、熟練 {real.Mastery}、屬攻比 {real.RatioByMax}");
            // 1 攻擊力的最大傷害增加量 = 屬攻比 × 1 主屬性的增加量
            double perAtk = a.Plus(1, 0, 0).Max - a.Max, perMain = a.Plus(0, 1, 0).Max - a.Max;
            if (Math.Abs(perAtk / perMain - a.RatioByMax) > 0.05)
                throw new InvalidOperationException($"屬攻比與實際增加量不符：{perAtk / perMain} vs {a.RatioByMax}");
        });
        Check("release notes", () =>
        {
            string log = ReleaseNotesForm.LoadChangelog();
            if (!log.StartsWith("## v") || !log.Contains("## v1.0"))
                throw new InvalidOperationException("內嵌的 CHANGELOG 讀不到或格式不對");
            ShowAndSnap(new ReleaseNotesForm(), "dlg-release-notes");
        });
        Check("update parse", () =>
        {
            const string json = """
                {"tag_name":"v4.1","html_url":"https://example.invalid/r","draft":false,"prerelease":false,
                 "body":"- **修正**：某個問題\n- 新增：某功能",
                 "assets":[{"name":"notes.txt","size":1,"browser_download_url":"x"},
                           {"name":"ArtaleToolbox.exe","size":123,"digest":"sha256:ABCD","browser_download_url":"https://example.invalid/ArtaleToolbox.exe"}]}
                """;
            var info = Updater.Parse(json, new Version(4, 0)) ?? throw new InvalidOperationException("沒有偵測到新版");
            if (info.Version != new Version(4, 1) || info.Size != 123 || info.Sha256 != "abcd" || info.Notes.Contains("**"))
                throw new InvalidOperationException($"解析錯誤：{info}");
            if (Updater.Parse(json, new Version(4, 1)) is not null || Updater.Parse(json, new Version(5, 0)) is not null)
                throw new InvalidOperationException("同版或較新版不應提示更新");
            ShowAndSnap(new UpdateForm(info), "dlg-update");
        });
        foreach (var tool in ToolRegistry.All)
            Check($"tool {tool.Name}", () => ShowAndSnap(tool.CreateWindow(), "tool-" + tool.GetType().Name));

        var respawn = Tools.RespawnTimer.Settings.Load();
        var boss = BossSettings.Load();
        var tracker = TrackerSettings.Load();
        Check("dialog respawn keys", () => ShowAndSnap(new Tools.RespawnTimer.KeySettingsForm(respawn), "dlg-respawn-keys"));
        Check("dialog respawn timing", () => ShowAndSnap(new Tools.RespawnTimer.SettingsForm(respawn), "dlg-respawn-timing"));
        Check("dialog tracker keys", () => ShowAndSnap(new TrackerKeysForm(tracker, respawn), "dlg-tracker-keys"));
        Check("dialog boss", () => ShowAndSnap(new BossSettingsForm(boss), "dlg-boss"));
        Check("boss slots", () =>
        {
            BossSlot On(string name) => new() { Name = name, Seconds = 30, Enabled = true };
            BossSlot Edited(BossSlot s) { s.Seconds = 45; return s; } // 沒啟用但時間改過：保留
            List<BossSlot> Fixed(params BossSlot[] slots)
            {
                var b = new BossSettings { Slots = slots.ToList() };
                b.Normalize();
                return b.Slots;
            }
            // 舊版補上的沒用到的預設倒數器（結尾、沒啟用、沒改過）拿掉；中間的、改過的保留；最多 10 個
            if (Fixed(On("A"), BossSettings.DefaultSlot(1), BossSettings.DefaultSlot(2)).Count != 1
                || Fixed(On("A"), BossSettings.DefaultSlot(1), On("C")).Count != 3
                || Fixed(On("A"), Edited(BossSettings.DefaultSlot(1))).Count != 2
                || Fixed(Enumerable.Range(0, 12).Select(i => On($"S{i}")).ToArray()).Count != BossSettings.MaxSlots
                || Fixed().Count != 1)
                throw new InvalidOperationException("倒數器數量整理錯誤");
            var full = new BossSettings { Slots = Enumerable.Range(0, BossSettings.MaxSlots).Select(i => On($"技能 {i + 1}")).ToList() };
            full.Normalize();
            if (full.Keys.Count != BossSettings.MaxSlots || full.Keys[9] != (Keys.Control | Keys.D0))
                throw new InvalidOperationException("重置鍵應固定 10 個，第 10 個是 Ctrl+0");
            ShowAndSnap(new BossSettingsForm(full), "dlg-boss-full");
            foreach (var (name, spoken) in new[] { ("黑鎖(先躲)", "黑鎖"), ("大電（F2）", "大電"), ("左手(a(b))消技", "左手消技"), ("技能(沒關", "技能"), ("(全括)", ""), ("困拉黑球", "困拉黑球") })
                if (BossSlot.Spoken(name) != spoken)
                    throw new InvalidOperationException($"「{name}」應唸「{spoken}」，實際「{BossSlot.Spoken(name)}」");
        });
        Check("dialog source window", () => ShowAndSnap(new SourceWindowForm(tracker, IntPtr.Zero), "dlg-source"));
        Check("leveling math", () =>
        {
            // Artale 實測：表攻 406～701 打鋼之肥肥（物防 350）→ 214～509；打防禦 0 → 不變
            var t = new Tools.Leveling.Target("鋼之肥肥", 2200, 72, 350);
            int cut = Tools.Leveling.LevelingMath.Reduction(t, false);
            long lo = Tools.Leveling.LevelingMath.Hit(406, 1, cut), hi = Tools.Leveling.LevelingMath.Hit(701, 1, cut);
            if (cut != 192 || lo != 214 || hi != 509 || Tools.Leveling.LevelingMath.Hit(157, 1, cut) != 1)
                throw new InvalidOperationException($"防禦扣減算錯：扣 {cut}，{lo}～{hi}");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var stats = new Tools.Leveling.Stats(360, 642, 0.55, 2.4);
            // 命中率是獨立乘區：50% 命中時每次攻擊的經驗剛好是 100% 的一半（同一組亂數）
            var mob = new Tools.Leveling.Target("洛伊德", 4400, 168, 180);
            var skill = new Tools.Leveling.Skill("二連箭", 0.65, 2, 1);
            double full = Tools.Leveling.LevelingMath.Simulate(mob, skill, stats, false, 2000, new Random(7)).ExpPerAttack;
            double half = Tools.Leveling.LevelingMath.Simulate(mob with { HitRate = 0.5 }, skill, stats, false, 2000, new Random(7)).ExpPerAttack;
            if (Math.Abs(half / full - 0.5) > 1e-9 || Tools.Leveling.LevelingMath.Simulate(mob with { HitRate = 0 }, skill, stats, false, 10, new Random(7)).CanKill)
                throw new InvalidOperationException($"命中率乘區算錯：{full} → {half}");
            var targets = new[] { new Tools.Leveling.Target("沙漠毒蠍", 780, 58, 40), new Tools.Leveling.Target("洛伊德", 4400, 168, 180), new Tools.Leveling.Target("刺棘魚", 17000, 1400, 645) };
            var s1 = new Tools.Leveling.Skill("二連箭", 0.65, 2, 1);
            var s2 = new Tools.Leveling.Skill("疾風射擊", 1.6, 1, 4);
            var c1 = Tools.Leveling.LevelingMath.Thresholds(targets, s1, s2, stats, false, false, 190, 1930);
            var c2 = Tools.Leveling.LevelingMath.Thresholds(targets, s1, s2, stats, false, true, 190, 1930);
            log.Add($"     thresholds {sw.ElapsedMilliseconds} ms: " + string.Join(", ", c1.Select(x => $"{x.Max}:{x.From}->{x.To}")) + " | " + string.Join(", ", c2.Select(x => $"{x.Max}:{x.From}->{x.To}")));
        });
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

internal sealed class Restore(Action action) : IDisposable
{
    public void Dispose() => action();
}
#endif
