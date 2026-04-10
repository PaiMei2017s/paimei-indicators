using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

namespace PaiMei
{
    [DisplayName("PaiGEXLevels")]
    [Category("PaiMei")]
    public class PaiGEXLevels : Indicator
    {
        private class GexLevel
        {
            public double Price;
            public string Code      = "";
            public string Name      = "";
            public double GexValue;
            public string Source    = "";
        }

        private List<GexLevel>     _levels       = new();
        private DateTime           _lastLoad     = DateTime.MinValue;
        private FileSystemWatcher? _watcher;
        private volatile bool      _reloadNeeded = false;
        private string             _statusText   = "Warte auf gex_levels.csv ...";

        private string _dataFile      = @"C:\Temp\PaiMei\gex_levels.csv";
        private Color  _cwColorAbove  = Color.FromArgb(220, 220,  60,  60);
        private Color  _cwColorBelow  = Color.FromArgb(180,  60, 200, 100);
        private Color  _specialColor  = Color.FromArgb(220, 255, 210,   0);
        private int    _lineWidth     = 1;
        private int    _labelFontSize = 9;
        private int    _barMaxWidthPx = 120;
        private bool   _showCallWalls = true;
        private bool   _showSpecial   = true;
        private bool   _showGexBars   = true;
        private double _minGexFilter  = 0.0;

        [Display(Name = "Datei", GroupName = "Daten", Order = 10)]
        public string DataFile
        {
            get => _dataFile;
            set { _dataFile = value; SetupWatcher(); RecalculateValues(); }
        }

        [Display(Name = "Call Wall Farbe (uber Preis)", GroupName = "Darstellung", Order = 20)]
        public Color CwColorAbove { get => _cwColorAbove; set { _cwColorAbove = value; } }

        [Display(Name = "Call Wall Farbe (unter Preis)", GroupName = "Darstellung", Order = 21)]
        public Color CwColorBelow { get => _cwColorBelow; set { _cwColorBelow = value; } }

        [Display(Name = "Spezial-Level Farbe (ZG/MP/EH/EL)", GroupName = "Darstellung", Order = 22)]
        public Color SpecialColor { get => _specialColor; set { _specialColor = value; } }

        [Display(Name = "Linienstaerke", GroupName = "Darstellung", Order = 23)]
        public int LineWidth
        {
            get => _lineWidth;
            set { _lineWidth = Math.Clamp(value, 1, 5); }
        }

        [Display(Name = "Label Schriftgroesse", GroupName = "Darstellung", Order = 24)]
        public int LabelFontSize
        {
            get => _labelFontSize;
            set { _labelFontSize = Math.Clamp(value, 7, 16); }
        }

        [Display(Name = "Max. Balkenbreite (px)", GroupName = "Darstellung", Order = 25)]
        public int BarMaxWidthPx
        {
            get => _barMaxWidthPx;
            set { _barMaxWidthPx = Math.Clamp(value, 20, 300); }
        }

        [Display(Name = "Call Walls anzeigen", GroupName = "Filter", Order = 30)]
        public bool ShowCallWalls
        {
            get => _showCallWalls;
            set { _showCallWalls = value; RecalculateValues(); }
        }

        [Display(Name = "Spezial-Levels anzeigen (ZG MP EM Vol)", GroupName = "Filter", Order = 31)]
        public bool ShowSpecial
        {
            get => _showSpecial;
            set { _showSpecial = value; RecalculateValues(); }
        }

        [Display(Name = "GEX-Staerke-Balken anzeigen", GroupName = "Filter", Order = 32)]
        public bool ShowGexBars
        {
            get => _showGexBars;
            set { _showGexBars = value; }
        }

        [Display(Name = "Min. GEX-Wert Filter (0 = alles)", GroupName = "Filter", Order = 33)]
        public double MinGexFilter
        {
            get => _minGexFilter;
            set { _minGexFilter = Math.Clamp(value, 0, 1000); RecalculateValues(); }
        }

        public PaiGEXLevels()
        {
            DenyToChangePanel = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);
        }

        protected override void OnInitialize()
        {
            SetupWatcher();
            LoadFile();
        }

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0 && _reloadNeeded)
            {
                _reloadNeeded = false;
                LoadFile();
            }
        }

        private void SetupWatcher()
        {
            _watcher?.Dispose();
            _watcher = null;

            var dir = Path.GetDirectoryName(_dataFile);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

            _watcher = new FileSystemWatcher(dir, Path.GetFileName(_dataFile))
            {
                NotifyFilter        = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += (_, _) => { _reloadNeeded = true; };
            _watcher.Created += (_, _) => { _reloadNeeded = true; };
        }

        private void LoadFile()
        {
            if (!File.Exists(_dataFile))
            {
                _statusText = "Datei nicht gefunden: " + _dataFile;
                _levels.Clear();
                return;
            }

            try
            {
                var newLevels = new List<GexLevel>();

                foreach (var line in File.ReadAllLines(_dataFile))
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                    if (line.StartsWith("source,"))                              continue;

                    var parts = line.Split(',');
                    if (parts.Length < 6) continue;

                    if (!double.TryParse(parts[1].Trim(), NumberStyles.Any,
                            CultureInfo.InvariantCulture, out var price)) continue;

                    var code = parts[2].Trim();
                    var name = parts[3].Trim();

                    if (!double.TryParse(parts[4].Trim(), NumberStyles.Any,
                            CultureInfo.InvariantCulture, out var gex)) continue;

                    var src = parts[0].Trim();
                    if (src == "L" && code == "CW" && gex < _minGexFilter) continue;

                    newLevels.Add(new GexLevel
                    {
                        Source   = src,
                        Price    = price,
                        Code     = code,
                        Name     = name,
                        GexValue = gex
                    });
                }

                _levels   = newLevels;
                _lastLoad = DateTime.Now;
                int lCnt  = _levels.Count(x => x.Source == "L");
                int pCnt  = _levels.Count(x => x.Source == "P");
                _statusText = $"OK {_lastLoad:HH:mm:ss} | {lCnt}L {pCnt}P";
            }
            catch (Exception ex)
            {
                _statusText = "ERR: " + ex.Message;
            }
        }

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (layout != DrawingLayouts.Historical) return;
            if (ChartInfo == null) return;

            var statusFont = new RenderFont("Consolas", 8);
            context.DrawString("PaiGEXLevels | " + _statusText,
                statusFont, Color.FromArgb(160, 160, 160, 160),
                ChartInfo.Region.Left + 4, ChartInfo.Region.Top + 4);

            if (_levels == null || _levels.Count == 0) return;

            double currentPrice = 0;
            if (CurrentBar > 1)
                currentPrice = (double)GetCandle(CurrentBar - 1).Close;

            int chartLeft  = ChartInfo.Region.Left;
            int chartRight = ChartInfo.Region.Right;

            // Linke Seite (spiegelbildlich zur Preisskala):
            // | Preisskala-Links | Label-Box | Balken |------- Linie ------->|
            const int LABEL_WIDTH  = 190;
            const int SCALE_GAP    = 2;
            int labelLeft  = chartLeft + SCALE_GAP;
            int labelRight = labelLeft + LABEL_WIDTH;
            int barStart   = labelRight + 4;

            var lLevels = _levels.Where(x => x.Source == "L").ToList();
            double maxGex = lLevels.Count > 0 ? lLevels.Max(x => Math.Abs(x.GexValue)) : 1.0;
            if (maxGex <= 0) maxGex = 1.0;

            var labelFont = new RenderFont("Consolas", _labelFontSize);

            foreach (var lv in lLevels)
            {
                bool isCallWall = lv.Code == "CW";
                bool isSpecial  = !isCallWall;

                if (isCallWall && !_showCallWalls) continue;
                if (isSpecial  && !_showSpecial)   continue;

                int y = ChartInfo.GetYByPrice((decimal)lv.Price, false);
                if (y < ChartInfo.Region.Top || y > ChartInfo.Region.Bottom) continue;

                bool above = lv.Price >= currentPrice;

                Color lineColor;
                if (isSpecial)  lineColor = _specialColor;
                else            lineColor = above ? _cwColorAbove : _cwColorBelow;

                // Stärke-Balken (links nach rechts ab barStart)
                int lineStartX = barStart;
                if (_showGexBars && lv.GexValue > 0)
                {
                    int barW = (int)(_barMaxWidthPx * (lv.GexValue / maxGex));
                    barW     = Math.Clamp(barW, 3, _barMaxWidthPx);
                    int barH = Math.Max(5, _lineWidth + 4);
                    var barC = Color.FromArgb(
                        isSpecial ? 180 : 220,
                        lineColor.R, lineColor.G, lineColor.B);
                    context.FillRectangle(barC, new Rectangle(barStart, y - barH / 2, barW, barH));
                    lineStartX = barStart + _barMaxWidthPx + 4;
                }

                // Linie: vom Ende des Balkenbereichs bis zum rechten Rand
                int lineW = isSpecial ? Math.Max(_lineWidth, 2) : _lineWidth;
                var pen   = new RenderPen(lineColor, lineW);
                context.DrawLine(pen, lineStartX, y, chartRight, y);

                // Label-Box links
                string label = isCallWall
                    ? $"{(int)lv.Price}  {lv.Code}  {lv.GexValue:F1}M"
                    : $"{(int)lv.Price}  {lv.Code}  {lv.Name}";

                var bgColor = Color.FromArgb(isSpecial ? 220 : 190,
                    lineColor.R, lineColor.G, lineColor.B);
                context.FillRectangle(bgColor, new Rectangle(labelLeft, y - 9, LABEL_WIDTH, 18));

                if (isSpecial)
                {
                    var borderPen = new RenderPen(Color.White, 1);
                    context.DrawLine(borderPen, labelLeft, y - 9, labelLeft + LABEL_WIDTH, y - 9);
                    context.DrawLine(borderPen, labelLeft, y + 9, labelLeft + LABEL_WIDTH, y + 9);
                }

                context.DrawString(label, labelFont, Color.White, labelLeft + 4, y - 7);
            }
        }
    }
}
