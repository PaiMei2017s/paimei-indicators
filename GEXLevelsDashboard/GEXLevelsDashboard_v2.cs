// ═══════════════════════════════════════════════════════════════════════════
// GEX Levels Dashboard – NQ/NDX/QQQ Gamma Exposure
// v2.0 – Liest Daten aus GEXData.txt (FileSystemWatcher)
// Datei ablegen: C:\GEX\GEXData.txt  (oder eigener Pfad im Setting)
// © PaiMei – 2026
// ═══════════════════════════════════════════════════════════════════════════

namespace ATAS.Indicators.Technical
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.ComponentModel.DataAnnotations;
    using System.Drawing;
    using System.IO;
    using System.Linq;
    using ATAS.Indicators;
    using OFT.Rendering.Context;
    using OFT.Rendering.Tools;
    using Color = System.Drawing.Color;

    // ────────────────────────────────────────────────────────────────────────
    // Datenmodell
    // ────────────────────────────────────────────────────────────────────────
    internal class GexLevel
    {
        public decimal Price      { get; set; }
        public string  Abbr       { get; set; } = "";
        public string  Name       { get; set; } = "";
        public string  Tooltip    { get; set; } = "";
        public decimal GexValue   { get; set; }   // Absolut-Wert in M
        public bool    IsCall     { get; set; }   // true=CW, false=PW
        public bool    IsSpecial  { get; set; }   // ZG/MP/EH/EL/VH/VL/PDH/PDL/PWH/PWL
    }

    internal class ProfilePoint
    {
        public decimal Price { get; set; }
        public decimal Value { get; set; }   // signed (neg = put side)
        public int     Dir   { get; set; }   // 1 = call, -1 = put
    }

    // ────────────────────────────────────────────────────────────────────────
    [DisplayName("GEX Levels Dashboard – PaiMei v2")]
    public class GEXLevelsDashboard : Indicator
    {
        // ── Settings ────────────────────────────────────────────────────────
        [Display(Name = "Datenpfad (GEXData.txt)", GroupName = "Daten", Order = 0)]
        public string DataFilePath { get; set; } = @"C:\GEX\GEXData.txt";

        [Display(Name = "Max. Levels anzeigen", GroupName = "Filter", Order = 1)]
        public int MaxLevels { get; set; } = 20;

        [Display(Name = "Nur Levels innerhalb % vom Preis", GroupName = "Filter", Order = 2)]
        public decimal NearPct { get; set; } = 5m;

        [Display(Name = "Linienbreite", GroupName = "Style", Order = 10)]
        public int LineWidth { get; set; } = 1;

        [Display(Name = "Profil-Balken Breite (Bars)", GroupName = "Style", Order = 11)]
        public int ProfileWidth { get; set; } = 8;

        [Display(Name = "Profil anzeigen", GroupName = "Style", Order = 12)]
        public bool ShowProfile { get; set; } = true;

        [Display(Name = "Labels anzeigen", GroupName = "Style", Order = 13)]
        public bool ShowLabels { get; set; } = true;

        // ── Intern ──────────────────────────────────────────────────────────
        private List<GexLevel>    _levels  = new();
        private List<ProfilePoint> _profile = new();
        private FileSystemWatcher? _watcher;
        private volatile bool      _dirty   = true;   // beim Start direkt laden

        // ────────────────────────────────────────────────────────────────────
        public GEXLevelsDashboard() : base(true) { }

        // ── Initialisierung ─────────────────────────────────────────────────
        protected override void OnInitialize()
        {
            StartWatcher();
        }

        private void StartWatcher()
        {
            _watcher?.Dispose();

            var dir  = Path.GetDirectoryName(DataFilePath)  ?? @"C:\GEX";
            var file = Path.GetFileName(DataFilePath)        ?? "GEXData.txt";

            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            _watcher = new FileSystemWatcher(dir, file)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += (_, _) => _dirty = true;
            _watcher.Created += (_, _) => _dirty = true;

            _dirty = true;   // direkt beim Start einmal laden
        }

        // ── Bar-Berechnung ───────────────────────────────────────────────────
        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar != CurrentBar - 1) return;   // nur letzter Bar

            if (_dirty)
            {
                LoadFile();
                _dirty = false;
            }
        }

        // ── Datei lesen & parsen ─────────────────────────────────────────────
        private void LoadFile()
        {
            try
            {
                if (!File.Exists(DataFilePath)) return;

                string raw = File.ReadAllText(DataFilePath).Trim();
                ParseData(raw);
                RedrawChart();
            }
            catch (Exception ex)
            {
                // Fehler still – Indikator bleibt stabil
                _ = ex;
            }
        }

        private void ParseData(string raw)
        {
            _levels.Clear();
            _profile.Clear();

            // Split in L-Teil und P-Teil
            int pipeIdx = raw.IndexOf("|P:", StringComparison.Ordinal);
            string lPart = pipeIdx >= 0 ? raw.Substring(0, pipeIdx)  : raw;
            string pPart = pipeIdx >= 0 ? raw.Substring(pipeIdx + 3) : "";

            // ── L-Teil ──────────────────────────────────────────────────────
            // Entferne führendes "L:"
            if (lPart.StartsWith("L:")) lPart = lPart.Substring(2);

            foreach (var entry in lPart.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(entry)) continue;

                // Format: price,abbr,name,tooltip,gexValue
                // Achtung: tooltip enthält '~' als Trennzeichen, aber kein Komma
                // Wir splitten nur an den ersten 4 Kommas
                var parts = entry.Split(',');
                if (parts.Length < 5) continue;

                if (!decimal.TryParse(parts[0], out decimal price)) continue;
                if (!decimal.TryParse(parts[4], out decimal gex))   continue;

                string abbr    = parts[1].Trim();
                string name    = parts[2].Trim();
                string tooltip = parts[3].Trim();

                bool isSpecial = abbr is "ZG" or "MP" or "EH" or "EL"
                                         or "VH" or "VL" or "PDH" or "PDL"
                                         or "PWH" or "PWL";
                bool isCall    = abbr == "CW";

                _levels.Add(new GexLevel
                {
                    Price     = price,
                    Abbr      = abbr,
                    Name      = name,
                    Tooltip   = tooltip,
                    GexValue  = Math.Abs(gex),
                    IsCall    = isCall,
                    IsSpecial = isSpecial
                });
            }

            // ── P-Teil ──────────────────────────────────────────────────────
            foreach (var entry in pPart.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(entry)) continue;

                var parts = entry.Split(',');
                if (parts.Length < 3) continue;

                if (!decimal.TryParse(parts[0], out decimal price)) continue;
                if (!decimal.TryParse(parts[1], out decimal val))   continue;
                if (!int.TryParse   (parts[2], out int dir))        continue;

                _profile.Add(new ProfilePoint { Price = price, Value = val, Dir = dir });
            }
        }

        // ── Rendering ───────────────────────────────────────────────────────
        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (_levels.Count == 0) return;

            decimal lastPrice = CurrentBar > 0
                ? GetCandle(CurrentBar - 1).Close
                : 0m;

            var visibleLevels = FilterLevels(lastPrice);

            DrawLevelLines(context, visibleLevels, lastPrice);

            if (ShowProfile && _profile.Count > 0)
                DrawProfile(context);

            DrawSignature(context);
        }

        // ── Level-Filter ─────────────────────────────────────────────────────
        private List<GexLevel> FilterLevels(decimal lastPrice)
        {
            var filtered = _levels.AsEnumerable();

            // Immer: Special Levels (ZG, MP, PDH …)
            // Wall-Levels: nur innerhalb NearPct% und maximal MaxLevels
            if (lastPrice > 0 && NearPct > 0)
            {
                filtered = filtered.Where(l =>
                    l.IsSpecial ||
                    Math.Abs((l.Price - lastPrice) / lastPrice * 100m) <= NearPct
                );
            }

            // Sort by distance, dann MaxLevels
            var walls = filtered.Where(l => !l.IsSpecial)
                                 .OrderBy(l => Math.Abs(l.Price - lastPrice))
                                 .Take(MaxLevels);
            var special = filtered.Where(l => l.IsSpecial);

            return special.Concat(walls).ToList();
        }

        // ── Linien zeichnen ──────────────────────────────────────────────────
        private void DrawLevelLines(RenderContext context, List<GexLevel> levels, decimal lastPrice)
        {
            var container = ChartInfo?.ChartContainer;
            if (container == null) return;
            var region = container.Region;
            int xLeft  = region.Left;
            int xRight = region.Right;

            foreach (var lvl in levels)
            {
                int y = ChartInfo.GetYByPrice(lvl.Price);
                if (y < region.Top || y > region.Bottom) continue;

                Color  col  = LevelColor(lvl, lastPrice);
                var    pen  = new RenderPen(col, LineWidth, DashStyle(lvl));

                context.DrawLine(pen, xLeft, y, xRight, y);

                if (ShowLabels)
                    DrawLabel(context, lvl, xLeft, y, col);
            }
        }

        private Color LevelColor(GexLevel lvl, decimal lastPrice)
        {
            return lvl.Abbr switch
            {
                "ZG"  => Color.FromArgb(180, 180, 180),
                "MP"  => Color.FromArgb(255,  80,  80),
                "EH"  => Color.FromArgb( 80, 150, 255),
                "EL"  => Color.FromArgb( 80, 150, 255),
                "VH"  => Color.FromArgb(130, 130, 130),
                "VL"  => Color.FromArgb(130, 130, 130),
                "PDH" => Color.FromArgb(160, 160, 160),
                "PDL" => Color.FromArgb(160, 160, 160),
                "PWH" => Color.FromArgb(130, 130, 130),
                "PWL" => Color.FromArgb(130, 130, 130),
                "CW"  => lvl.Price > lastPrice
                              ? Color.FromArgb( 50, 200,  50)
                              : Color.FromArgb(200,  50,  50),
                "PW"  => lvl.Price < lastPrice
                              ? Color.FromArgb(200,  50,  50)
                              : Color.FromArgb( 50, 200,  50),
                _     => Color.Gray
            };
        }

        private System.Drawing.Drawing2D.DashStyle DashStyle(GexLevel lvl)
        {
            return lvl.Abbr switch
            {
                "ZG"              => System.Drawing.Drawing2D.DashStyle.Solid,
                "MP"              => System.Drawing.Drawing2D.DashStyle.DashDot,
                "EH" or "EL"      => System.Drawing.Drawing2D.DashStyle.Dash,
                "VH" or "VL"      => System.Drawing.Drawing2D.DashStyle.Dot,
                "PDH" or "PDL"
                or "PWH" or "PWL" => System.Drawing.Drawing2D.DashStyle.Dot,
                _                 => System.Drawing.Drawing2D.DashStyle.Solid
            };
        }

        private void DrawLabel(RenderContext context, GexLevel lvl, int xLeft, int y, Color col)
        {
            string label = lvl.GexValue > 0
                ? $" {lvl.Abbr}  {lvl.Price:F0}  [{lvl.GexValue:F1}M]"
                : $" {lvl.Abbr}  {lvl.Price:F0}";

            var font = new RenderFont("Consolas", 8.5f);
            context.DrawString(label, font, col, xLeft + 4, y - 11);
        }

        // ── GEX Profil ──────────────────────────────────────────────────────
        private void DrawProfile(RenderContext context)
        {
            if (_profile.Count == 0) return;

            var container = ChartInfo?.ChartContainer;
            if (container == null) return;
            var region = container.Region;
            int xBase  = region.Right - 10;

            // Maximaler Absolutwert für Skalierung
            decimal maxVal = _profile.Max(p => Math.Abs(p.Value));
            if (maxVal == 0) return;

            int maxBarPx = ProfileWidth * 6;   // Pixel für maximalen Balken

            foreach (var pt in _profile)
            {
                int y = ChartInfo.GetYByPrice(pt.Price);
                if (y < region.Top || y > region.Bottom) continue;

                int barLen = (int)(Math.Abs(pt.Value) / maxVal * maxBarPx);
                if (barLen < 1) barLen = 1;

                Color col = pt.Dir > 0
                    ? Color.FromArgb(60, 0, 200, 60)
                    : Color.FromArgb(60, 200, 0, 0);

                context.FillRectangle(col, new Rectangle(xBase - barLen, y - 1, barLen, 2));
            }
        }

        // ── Signatur ────────────────────────────────────────────────────────
        private void DrawSignature(RenderContext context)
        {
            var container = ChartInfo?.ChartContainer;
            if (container == null) return;
            var region = container.Region;
            string sig  = $"GEX Dashboard v2  |  {_levels.Count} Levels  |  {_profile.Count} Profile-Points";
            context.DrawString(sig, new RenderFont("Arial", 8), Color.FromArgb(120, 120, 120),
                               region.Left + 5, region.Bottom - 18);
        }

        // ── Cleanup ──────────────────────────────────────────────────────────
        public override void Dispose()
        {
            _watcher?.Dispose();
            base.Dispose();
        }
    }
}
