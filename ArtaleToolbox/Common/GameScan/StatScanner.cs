using System.Text.RegularExpressions;
namespace ArtaleToolbox.Common.GameScan;

/// <summary>從角色資料視窗讀到的數值；讀不到的欄位為 null。ExpNeeded 是遊戲顯示的升級所需經驗（「目前/升級所需」的後者）。</summary>
/// HudBounds 是從畫面下方狀態列讀到等級與經驗值時，兩者合起來的範圍（截圖座標），下次可以只辨識這附近。
public sealed record ScanResult(int? Level, int? Accuracy, int? Int, int? Luk, long? Exp = null, long? ExpNeeded = null)
{
    public RectangleF? HudBounds { get; init; }
    public int? Str { get; init; }
    public int? Dex { get; init; }

    /// <summary>角色資料視窗上的表攻「最小 ~ 最大」。</summary>
    public (int Min, int Max)? Damage { get; init; }
}

/// <summary>
/// 在整張遊戲截圖中自動找出角色資料視窗的數值，不需要事先框選：
/// <list type="number">
/// <item>整張圖 OCR 一次，找「等級」「命中率」標籤（字小時可能只讀到「等」「命中」），讀它右邊那一格。</item>
/// <item>找「目前/升級所需(百分比)」格式的行當作經驗值，並驗算百分比。</item>
/// <item>找「49(4+45)」這種「總值(基礎+加成)」格式的行，推出能力值那一欄的位置與行距，
///       再逐行放大重新辨識；連續四行符合格式的就是力量、敏捷、智力、幸運。</item>
/// </list>
/// 整張圖辨識時小字常漏讀或讀錯，所以數值一律再以放大的小區塊重新辨識，整張圖的結果只拿來定位。
/// 讀錯比讀不到更糟，所以：能力值必須通過「基礎＋加成＝總值」驗算；等級與命中率沒辦法驗算，
/// 要用不同切法／影像處理至少兩次讀到相同數字才採用。
/// </summary>
public static class StatScanner
{
    private static readonly CellVariant[] Variants = { CellVariant.Smooth, CellVariant.Large, CellVariant.Contrast };

    /// <summary>狀態列經驗值條是黃色底白字，先試藍色通道。</summary>
    private static readonly CellVariant[] HudExpVariants = { CellVariant.InvertedBlue, CellVariant.Smooth, CellVariant.Contrast, CellVariant.Large };

    /// <summary>
    /// 整張圖辨識的倍率：先讓辨識時的寬度約為 3840、2880、1920（小畫面放大、4K 不放大），
    /// 再補上幾個固定倍率。同一張圖換倍率時，OCR 斷行與漏字的位置不同，所以找不到時換倍率再試。
    /// 最後才試 3、4 倍：遊戲視窗很小、字很小時才需要，也最慢。辨識寬度超過 8000 的倍率略過（OCR 上限 10000）。
    /// </summary>
    private static IEnumerable<double> FullPageScales(int width) =>
        new[] { 3840.0, 2880.0, 1920.0 }
            .Select(target => Math.Round(Math.Clamp(target / width, 0.5, 2.0), 2))
            .Concat(new[] { 1.5, 1.0, 1.25, 3.0, 4.0 })
            .Where(s => width * s <= 8000)
            .Distinct();

    /// <param name="fields">需要的欄位；全部找到就提早結束，省下再次辨識的時間。</param>
    /// <param name="expToNext">
    /// 等級經驗值表（某等級升級所需經驗）。有給才會讀畫面下方狀態列的「LV.143」與「58430197[57.64%]」：
    /// 狀態列沒有升級所需經驗，要靠經驗表驗算百分比。
    /// </param>
    public static async Task<ScanResult> ScanAsync(Bitmap shot, IReadOnlyCollection<StatField>? fields = null, Func<int, long>? expToNext = null)
    {
        fields ??= new[] { StatField.Level, StatField.Accuracy, StatField.Int, StatField.Luk, StatField.Exp };
        int? level = null, acc = null, intValue = null, lukValue = null, strValue = null, dexValue = null;
        (int Min, int Max)? damage = null;
        var damageVotes = new Dictionary<(int, int), int>();
        (long Current, long Needed)? exp = null;
        var expVotes = new Dictionary<(long, long), int>();
        // 投票紀錄跨倍率累積：同一個數字在不同倍率的整張圖或不同切法讀到兩次就採用
        var levelVotes = new Dictionary<int, int>();
        var accVotes = new Dictionary<int, int>();
        var hudVotes = new Dictionary<(int, long), int>();
        RectangleF? hudBounds = null;
        bool Need(StatField f, object? v) => fields.Contains(f) && v is null;

        foreach (double scale in FullPageScales(shot.Width))
        {
            var lines = await OcrReader.ReadLinesAsync(shot, scale);
            if (Need(StatField.Level, level))
                level = await ReadRightOfLabelAsync(shot, lines, new[] { "等級", "等" }, v => v is >= 1 and <= 250, levelVotes);
            if (Need(StatField.Accuracy, acc))
                acc = await ReadRightOfLabelAsync(shot, lines, new[] { "命中率", "命中" }, v => v is >= 0 and <= 9999, accVotes);
            if (Need(StatField.Int, intValue) || Need(StatField.Luk, lukValue) || Need(StatField.Str, strValue) || Need(StatField.Dex, dexValue))
            {
                var stats = await ReadStatsAsync(shot, lines);
                (strValue, dexValue, intValue, lukValue) = (strValue ?? stats.Str, dexValue ?? stats.Dex, intValue ?? stats.Int, lukValue ?? stats.Luk);
            }
            if (Need(StatField.Damage, damage))
                damage = await ReadDamageAsync(shot, lines, damageVotes);
            if (Need(StatField.Exp, exp))
                exp = await ReadExpAsync(shot, lines, expVotes);

            // 角色資料視窗沒開時，改讀畫面下方的狀態列（等級與經驗值條）
            if (expToNext is not null && (Need(StatField.Exp, exp) || (Need(StatField.Level, level) && fields.Contains(StatField.Exp))))
            {
                if (await ReadHudAsync(shot, lines, expToNext, hudVotes) is var (hudLevel, hudExp, bounds))
                {
                    level ??= hudLevel;
                    if (level == hudLevel && exp is null)
                    {
                        exp = (hudExp, expToNext(hudLevel));
                        hudBounds = bounds;
                    }
                }
            }

            if (!Need(StatField.Level, level) && !Need(StatField.Accuracy, acc) &&
                !Need(StatField.Int, intValue) && !Need(StatField.Luk, lukValue) && !Need(StatField.Exp, exp) &&
                !Need(StatField.Str, strValue) && !Need(StatField.Dex, dexValue) && !Need(StatField.Damage, damage))
                break;
        }
        return new ScanResult(level, acc, intValue, lukValue, exp?.Current, exp?.Needed)
        {
            HudBounds = hudBounds,
            Str = strValue,
            Dex = dexValue,
            Damage = damage,
        };
    }

    // ───────────── 標籤右邊的數值（等級、命中率） ─────────────

    /// <param name="labels">完整標籤與字小時可能只讀到的前半段，例如「等級」「等」。</param>
    private static async Task<int?> ReadRightOfLabelAsync(Bitmap shot, IReadOnlyList<OcrLine> lines, string[] labels, Func<int, bool> valid, Dictionary<int, int> votes)
    {
        string full = labels[0];
        var labelLines = lines.Where(l =>
            (l.Text.StartsWith(full) && l.Text.Length <= full.Length + 7) ||   // 完整標籤（可能和數值黏在一起）
            labels.Skip(1).Any(p => l.Text == p));                            // 只讀到前半段，該行只有這幾個字

        foreach (var line in labelLines)
        {
            int? Vote(int? v)
            {
                if (v is not int x || !valid(x)) return null;
                votes[x] = votes.GetValueOrDefault(x) + 1;
                return votes[x] >= 2 ? x : null; // 兩次讀到相同數字才採用
            }

            var b = line.Bounds;
            float h = b.Height;
            float cy = b.Y + h / 2;

            // 標籤和數值被辨識成同一行（例如「等級175」）：算一票
            string label = labels.First(p => line.Text.StartsWith(p));
            if (line.Text.Length > label.Length)
                Vote(OcrReader.ParseStat(line.Text[label.Length..]));

            // 同一列、標籤右邊最近的數字行：整張圖讀到的文字算一票，並以它的位置切格子重新辨識
            var valueLine = lines
                .Where(l => l != line && l.Bounds.X > b.Right - h * 0.5f && l.Bounds.X < b.Right + h * 10
                         && Math.Abs(l.Bounds.Y + l.Bounds.Height / 2 - cy) < h * 0.6f
                         && l.Text.Length > 0 && char.IsDigit(l.Text[0]))
                .OrderBy(l => l.Bounds.X)
                .FirstOrDefault();

            var cells = new List<Rectangle>();
            if (valueLine is not null)
            {
                if (Vote(OcrReader.ParseStat(valueLine.Text)) is int fromPage) return fromPage;
                var vb = valueLine.Bounds;
                float vh = Math.Max(h, vb.Height);
                cells.Add(Rectangle.Round(new RectangleF(vb.X - vh * 0.4f, cy - vh * 0.8f, vb.Width + vh * 3f, vh * 1.6f)));
            }
            // 起點逐步右移（避開標籤底色與格線）
            foreach (float offset in new[] { 0.3f, 1.2f, 2.2f, 3.4f })
                cells.Add(Rectangle.Round(new RectangleF(b.Right + h * offset, cy - h * 0.8f, h * 6f, h * 1.6f)));

            foreach (var variant in Variants)
            foreach (var cell in cells)
            {
                if (Vote(OcrReader.ParseStat(await OcrReader.ReadAsync(shot, cell, variant))) is int v)
                    return v;
            }
        }
        return null;
    }

    // ───────────── 表攻 ─────────────

    /// <summary>「2290 ~ 3802」：表攻最小 ~ 最大（波浪號可能被讀成 ～、〜、- 或「一」）。</summary>
    internal static readonly Regex DamagePattern = new(@"(\d{1,6})[~～〜\-一]{1,2}(\d{1,6})", RegexOptions.Compiled);

    /// <summary>從一行文字取出表攻；最小要大於 0、不超過最大，否則當作讀錯。</summary>
    internal static (int Min, int Max)? ParseDamage(string text)
    {
        var m = DamagePattern.Match(OcrReader.Normalize(text));
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out int min) || !int.TryParse(m.Groups[2].Value, out int max))
            return null;
        return min > 0 && min <= max ? (min, max) : null;
    }

    /// <summary>
    /// 找「數字 ~ 數字」格式的行當作表攻，不靠標籤（標籤名稱與字小時讀不讀得到都不影響）。
    /// 沒辦法驗算，所以整張圖讀到的算一票，再放大那一行用不同影像處理重新辨識，兩次讀到相同的才採用。
    /// </summary>
    private static async Task<(int, int)?> ReadDamageAsync(Bitmap shot, IReadOnlyList<OcrLine> lines, Dictionary<(int, int), int> votes)
    {
        (int, int)? Vote((int, int)? v)
        {
            if (v is not { } key) return null;
            votes[key] = votes.GetValueOrDefault(key) + 1;
            return votes[key] >= 2 ? key : null;
        }

        foreach (var line in lines.Where(l => DamagePattern.IsMatch(OcrReader.Normalize(l.Text))))
        {
            if (Vote(ParseDamage(line.Text)) is { } fromPage)
                return fromPage;
            var b = line.Bounds;
            var cell = Rectangle.Round(new RectangleF(b.X - b.Height * 0.5f, b.Y - b.Height * 0.4f, b.Width + b.Height * 2f, b.Height * 1.8f));
            foreach (var variant in Variants)
            {
                if (Vote(ParseDamage(await OcrReader.ReadAsync(shot, cell, variant))) is { } v)
                    return v;
            }
        }
        return null;
    }

    // ───────────── 經驗值 ─────────────

    /// <summary>「396038769/558913012(70%)」：目前／升級所需（百分比）。</summary>
    private static readonly Regex ExpPattern = new(@"(\d{1,12})/(\d{1,12})\((\d{1,3})%?\)", RegexOptions.Compiled);

    /// <summary>
    /// 讀「目前/升級所需(百分比)」那一行。「經驗值」標籤常讀不到，所以直接找這種格式的行（數字/數字，後面有括號或 %），
    /// 不靠標籤。目前經驗必須小於升級所需，且算出的百分比要和畫面上的相符（差 1 以內），再加上兩次讀到相同結果才採用。
    /// 血量、魔力的「4247/4247」沒有括號與百分比，不會被當成經驗值。
    /// </summary>
    private static async Task<(long, long)?> ReadExpAsync(Bitmap shot, IReadOnlyList<OcrLine> lines, Dictionary<(long, long), int> votes)
    {
        (long, long)? Vote(string text)
        {
            var m = ExpPattern.Match(OcrReader.Normalize(text));
            if (!m.Success || !long.TryParse(m.Groups[1].Value, out long cur) || !long.TryParse(m.Groups[2].Value, out long need))
                return null;
            int pct = int.Parse(m.Groups[3].Value);
            if (need <= 0 || cur >= need || Math.Abs(cur * 100 / need - pct) > 1)
                return null;
            var key = (cur, need);
            votes[key] = votes.GetValueOrDefault(key) + 1;
            return votes[key] >= 2 ? key : null;
        }

        var candidates = lines.Where(l => l.Text.Length >= 5 && char.IsDigit(l.Text[0]) && l.Text.Contains('/')
                                       && (l.Text.Contains('%') || l.Text.Contains('(')));
        foreach (var line in candidates)
        {
            if (Vote(line.Text) is { } fromPage) return fromPage;

            var b = line.Bounds;
            float h = b.Height;
            float cy = b.Y + h / 2;
            var cells = new[]
            {
                Rectangle.Round(new RectangleF(b.X - h * 0.4f, cy - h * 0.8f, b.Width + h * 2f, h * 1.6f)),
                Rectangle.Round(new RectangleF(b.X - h * 0.6f, cy - h * 1.0f, b.Width + h * 3f, h * 2.0f)),
            };
            foreach (var variant in Variants)
            foreach (var cell in cells)
            {
                if (Vote(await OcrReader.ReadAsync(shot, cell, variant)) is { } v)
                    return v;
            }
        }
        return null;
    }

    // ───────────── 畫面下方狀態列（LV.143、58430197[57.64%]） ─────────────

    /// <summary>經驗值條：開頭是目前經驗，後面接百分比。中括號與小數點常讀壞，所以只要求開頭數字與結尾「數字%」。</summary>
    private static readonly Regex DigitRun = new(@"\d{4,12}", RegexOptions.Compiled);

    /// <summary>經驗值條的候選行：有一段至少 4 位的數字，而且有 %（前後常黏著條的邊框、括號常讀壞）。</summary>
    private static bool LooksLikeHudExp(string text) => text.Contains('%') && DigitRun.IsMatch(text);

    /// <summary>
    /// 從經驗值條的文字列出可能的（目前經驗, 百分比末幾位）。OCR 常把「[」讀成數字或整個漏掉，
    /// 所以也試著去掉數字尾端 1～2 位、或把黏在一起的百分比拆開；每個候選之後都要通過經驗表驗算。
    /// Clean 表示數字和百分比之間有分隔、沒有去掉任何數字，是比較可信的讀法。
    /// </summary>
    private static IEnumerable<(long Cur, string PctTail, bool Clean)> HudExpCandidates(string text)
    {
        // 字小時開頭的 5 常被讀成 s
        text = System.Text.RegularExpressions.Regex.Replace(text, @"[sS](?=\d{3})", "5");
        var run = DigitRun.Match(text);
        int pctAt = run.Success ? text.IndexOf('%', run.Index) : -1;
        if (pctAt < 0)
            yield break;
        string digits = run.Value;
        int tailStart = pctAt;
        while (tailStart > 0 && char.IsDigit(text[tailStart - 1]))
            tailStart--;

        if (tailStart <= run.Index + digits.Length && pctAt == run.Index + digits.Length)
        {
            // 數字與百分比黏在一起，例如「5843019764%」
            for (int k = 2; k <= 4 && digits.Length - k >= 4; k++)
                yield return (long.Parse(digits[..^k]), digits[^k..], false);
            yield break;
        }

        string tail = text[tailStart..pctAt];
        if (tail.Length < 2)
            yield break;
        for (int drop = 0; drop <= 2 && digits.Length - drop >= 4; drop++)
            yield return (long.Parse(digits[..^drop]), tail.Length > 4 ? tail[^4..] : tail, drop == 0);
    }

    /// <summary>等級：「LV.143」常被讀成「山.143」「LⅥ143」「LV·143」。</summary>
    private static readonly Regex HudLevelPattern = new(@"^(?:L[^\d]{0,3}|[山1][^\d]{1,3})(\d{1,3})$", RegexOptions.Compiled);

    /// <summary>
    /// 讀狀態列的等級與目前經驗。狀態列只有「目前經驗[百分比]」，所以用經驗表算出百分比，
    /// 和畫面上百分比的末幾位比對：等級或經驗任一讀錯都對不上。
    /// 百分比只到小數第二位，經驗的最後幾位驗不到，所以還要多次讀到相同結果：
    /// 至少一次是乾淨的讀法時要 2 票，全靠去掉或拆開數字湊出來的要 3 票。
    /// </summary>
    private static async Task<(int Level, long Exp, RectangleF Bounds)?> ReadHudAsync(Bitmap shot, IReadOnlyList<OcrLine> lines, Func<int, long> expToNext, Dictionary<(int, long), int> votes)
    {
        var clean = new HashSet<(int, long)>();
        var levelLines = lines.Where(l => HudLevelPattern.IsMatch(l.Text)).ToList();

        // 要讀的經驗值條位置：整張圖辨識到的候選行，加上依等級那一行推算的位置
        // （經驗值條在「LV.143」下方約 4.6 行高、往右約 3 行高；字小時整張圖常認不出經驗值條，但等級認得出來）
        var probes = new List<(RectangleF Bar, List<OcrLine> Levels, string? PageText)>();
        foreach (var expLine in lines.Where(l => LooksLikeHudExp(l.Text)))
        {
            var eb = expLine.Bounds;
            float h = eb.Height;
            var near = levelLines.Where(l => l.Bounds.Bottom <= eb.Y + h * 0.5f && l.Bounds.Y > eb.Y - h * 8
                && l.Bounds.X > eb.X - h * 12 && l.Bounds.X < eb.Right + h * 4).ToList();
            if (near.Count > 0)
                probes.Add((eb, near, expLine.Text));
        }
        foreach (var levelLine in levelLines)
        {
            var lb = levelLine.Bounds;
            float h = lb.Height;
            var bar = new RectangleF(lb.X + h * 3.0f, lb.Y + h * 4.6f, h * 8f, h * 0.9f);
            if (!probes.Any(p => p.Bar.IntersectsWith(bar)))
                probes.Add((bar, new List<OcrLine> { levelLine }, null));
        }

        foreach (var (eb, near, pageText) in probes)
        {
            float h = eb.Height;
            var levels = new HashSet<int>();
            foreach (var line in near)
            {
                levels.Add(int.Parse(HudLevelPattern.Match(line.Text).Groups[1].Value));
                var lb = line.Bounds;
                var cell = Rectangle.Round(new RectangleF(lb.X - lb.Height * 0.4f, lb.Y - lb.Height * 0.3f, lb.Width + lb.Height * 0.8f, lb.Height * 1.6f));
                foreach (var variant in Variants)
                {
                    var m = HudLevelPattern.Match(OcrReader.Normalize(await OcrReader.ReadAsync(shot, cell, variant)));
                    if (m.Success) levels.Add(int.Parse(m.Groups[1].Value));
                }
            }

            (int, long)? Vote(string text)
            {
                var counted = new HashSet<(int, long)>();
                foreach (var (cur, pctTail, isClean) in HudExpCandidates(OcrReader.Normalize(text)))
                foreach (int lv in levels)
                {
                    long need = expToNext(lv);
                    if (lv is < 1 or > 250 || need <= 0 || cur >= need)
                        continue;
                    // 百分比到小數第二位，遊戲可能捨去或四捨五入，兩種都接受
                    long floor = cur * 10000 / need;
                    long round = (cur * 10000 + need / 2) / need;
                    if (!floor.ToString().EndsWith(pctTail) && !round.ToString().EndsWith(pctTail))
                        continue;
                    var key = (lv, cur);
                    if (!counted.Add(key))
                        continue; // 同一次讀到的文字只算一票
                    votes[key] = votes.GetValueOrDefault(key) + 1;
                    if (isClean) clean.Add(key);
                    if (votes[key] >= (clean.Contains(key) ? 2 : 3)) return key;
                }
                return null;
            }

            var bounds = RectangleF.Union(eb, near.Select(l => l.Bounds).Aggregate(RectangleF.Union));
            if (pageText is not null && Vote(pageText) is { } fromPage) return (fromPage.Item1, fromPage.Item2, bounds);
            var cells = new[]
            {
                Rectangle.Round(new RectangleF(eb.X - h * 0.5f, eb.Y - h * 0.4f, eb.Width + h * 1.5f, h * 1.8f)),
                Rectangle.Round(new RectangleF(eb.X - h * 1.5f, eb.Y - h * 0.6f, eb.Width + h * 4f, h * 2.2f)),
            };
            foreach (var variant in HudExpVariants)
            foreach (var cell in cells)
            {
                if (Vote(await OcrReader.ReadAsync(shot, cell, variant)) is { } v)
                    return (v.Item1, v.Item2, bounds);
            }
        }
        return null;
    }

    // ───────────── 力量／敏捷／智力／幸運 ─────────────

    /// <summary>定位用的寬鬆格式：數字緊接「(」再接數字，例如 49(4+45)、字小時讀壞的 51(477)。不含 %（排除經驗值那行）。</summary>
    private static readonly Regex LooseStat = new(@"^\d{1,6}\(\d", RegexOptions.Compiled);

    private static async Task<(int? Str, int? Dex, int? Int, int? Luk)> ReadStatsAsync(Bitmap shot, IReadOnlyList<OcrLine> lines)
    {
        var anchors = lines.Where(l => !l.Text.Contains('%') && LooseStat.IsMatch(l.Text))
                           .OrderBy(l => l.Bounds.Y).ToList();
        if (anchors.Count == 0)
            return (null, null, null, null);

        // 同一欄的錨點才算：以最左邊的錨點為準，x 相差太多的排除（例如其他視窗剛好有類似格式）
        float h = Median(anchors.Select(a => a.Bounds.Height));
        float colX = anchors.Min(a => a.Bounds.X);
        anchors = anchors.Where(a => Math.Abs(a.Bounds.X - colX) < h * 2).ToList();

        // 行距：相鄰錨點的最小間距；只有一個錨點時用字高估計。間距可能是 2、3 行，所以再試 1/2、1/3。
        var gaps = anchors.Zip(anchors.Skip(1), (a, b) => b.Bounds.Y - a.Bounds.Y).Where(d => d > h * 0.6f).ToList();
        float basePitch = gaps.Count > 0 ? gaps.Min() : h * 1.75f;
        float startY = anchors[0].Bounds.Y + h / 2;

        foreach (float pitch in new[] { basePitch, basePitch / 2, basePitch / 3 }.Where(p => p > h * 0.9f))
        {
            var rows = new Dictionary<int, int?>();
            for (int k = -4; k <= 4; k++)
            {
                float cy = startY + k * pitch;
                var cell = Rectangle.Round(new RectangleF(colX - h * 0.4f, cy - h * 0.85f, h * 14f, h * 1.7f));
                rows[k] = await ReadStatRowAsync(shot, cell);
            }

            // 找連續四行都通過驗算的區段：依序為力量、敏捷、智力、幸運
            for (int k = -4; k <= 1; k++)
            {
                if (Enumerable.Range(k, 4).All(i => rows[i] is not null))
                    return (rows[k], rows[k + 1], rows[k + 2], rows[k + 3]);
            }
        }
        return (null, null, null, null);
    }

    /// <summary>逐一換影像處理方式讀這一行，第一個通過「基礎＋加成＝總值」驗算的就採用。</summary>
    private static async Task<int?> ReadStatRowAsync(Bitmap shot, Rectangle cell)
    {
        foreach (var variant in Variants)
        {
            if (OcrReader.ParseStatWithBreakdown(await OcrReader.ReadAsync(shot, cell, variant)) is int v)
                return v;
        }
        return null;
    }

    private static float Median(IEnumerable<float> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted[sorted.Count / 2];
    }
}
