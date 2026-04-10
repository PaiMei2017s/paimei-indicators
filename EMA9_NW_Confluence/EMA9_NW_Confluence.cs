// ═══════════════════════════════════════════════════════════════════════════
// EMA9 x Nadaraya-Watson Confluence Indikator für ATAS
// Portiert von Pine Script (© Lupown / PaiMei)
// Zeigt NW-Kurve, ATR-Bänder, EMA9 und Crossover-Signale
// Optional: CSV schreiben für PaiMei AutoTrader
// © PaiMei – 2026 – v1.5
// ═══════════════════════════════════════════════════════════════════════════

namespace ATAS.Indicators.Technical
{
    using System;
    using System.ComponentModel;
    using System.ComponentModel.DataAnnotations;
    using System.Drawing;
    using System.IO;
    using ATAS.Indicators;
    using OFT.Rendering.Context;
    using OFT.Rendering.Tools;
    using Color = System.Drawing.Color;

    [DisplayName("EMA9 x Nadaraya-Watson – PaiMei")]
    public class EMA9_NW_Confluence : Indicator
    {
        private const string sVersion = "1.5";

        // ── Parameter ────────────────────────────────────────────────────────
        private double _h          = 8.0;   // Lookback Window
        private double _r          = 8.0;   // Relative Weighting
        private int    _x0         = 25;    // Start Regression at Bar
        private int    _lag        = 2;     // Lag für Crossover
        private double _atrPeriod  = 32;    // ATR Period
        private double _atrMult    = 2.7;   // ATR Multiplier
        private int    _emaFast    = 9;     // EMA Fast Period
        private int    _emaSlow    = 21;    // EMA Slow Period
        private bool   _showMiddle = true;
        private bool   _showEMA9   = true;
        private bool   _showEMA21  = false;
        private bool   _showBands  = true;
        private bool   _writeCSV   = false;
        private string _csvPath    = @"F:\documents\Atasindicator\tv_signal.csv";
        private int    _triangleSize = 12;  // Dreieck Größe in Pixel

        // ── Farben ────────────────────────────────────────────────────────────
        private Color _colorBull   = Color.Lime;
        private Color _colorBear   = Color.Red;
        private Color _colorEMA9   = Color.Cyan;
        private Color _colorEMA21  = Color.Orange;
        private Color _colorBandUp = Color.FromArgb(0, 247, 8);
        private Color _colorBandDn = Color.Red;

        // ── Interne Daten ─────────────────────────────────────────────────────
        private double[]? _yhat1;
        private double[]? _yhat2;
        private double[]? _upperBand;
        private double[]? _lowerBand;
        private double[]? _ema9;
        private double[]? _ema21;
        private double[]? _atr;
        private int      _lastBar = -1;

        // ════════════════════════════════════════════════════════════════════
        // SETTINGS
        // ════════════════════════════════════════════════════════════════════

        [Display(GroupName = "Nadaraya-Watson", Name = "Lookback Window (h)")]
        public double H { get => _h; set { _h = Math.Max(3, value); RecalculateValues(); } }

        [Display(GroupName = "Nadaraya-Watson", Name = "Relative Weighting (r)")]
        public double R { get => _r; set { _r = Math.Max(0.25, value); RecalculateValues(); } }

        [Display(GroupName = "Nadaraya-Watson", Name = "Start Regression at Bar")]
        public int X0 { get => _x0; set { _x0 = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "Nadaraya-Watson", Name = "Lag")]
        public int Lag { get => _lag; set { _lag = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "ATR Bänder", Name = "ATR Period")]
        public double AtrPeriod { get => _atrPeriod; set { _atrPeriod = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "ATR Bänder", Name = "ATR Multiplier")]
        public double AtrMult { get => _atrMult; set { _atrMult = value; RecalculateValues(); } }

        [Display(GroupName = "EMA", Name = "EMA Fast Period")]
        public int EmaFast { get => _emaFast; set { _emaFast = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "EMA", Name = "EMA Slow Period")]
        public int EmaSlow { get => _emaSlow; set { _emaSlow = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "Anzeige", Name = "NW Mittellinie anzeigen")]
        public bool ShowMiddle { get => _showMiddle; set { _showMiddle = value; RecalculateValues(); } }

        [Display(GroupName = "Anzeige", Name = "EMA 9 anzeigen")]
        public bool ShowEMA9 { get => _showEMA9; set { _showEMA9 = value; RecalculateValues(); } }

        [Display(GroupName = "Anzeige", Name = "EMA 21 anzeigen")]
        public bool ShowEMA21 { get => _showEMA21; set { _showEMA21 = value; RecalculateValues(); } }

        [Display(GroupName = "Anzeige", Name = "ATR Bänder anzeigen")]
        public bool ShowBands { get => _showBands; set { _showBands = value; RecalculateValues(); } }

        [Display(GroupName = "CSV Signal", Name = "CSV schreiben (AutoTrader)")]
        public bool WriteCSV { get => _writeCSV; set { _writeCSV = value; RecalculateValues(); } }

        [Display(GroupName = "CSV Signal", Name = "CSV Dateipfad")]
        public string CsvPath { get => _csvPath; set { _csvPath = value; RecalculateValues(); } }

        [Display(GroupName = "Anzeige", Name = "Dreieck Größe (Pixel)")]
        public int TriangleSize { get => _triangleSize; set { _triangleSize = Math.Max(4, value); RecalculateValues(); } }

        [Display(GroupName = "Farben", Name = "Bullish Farbe")]
        public Color ColorBull { get => _colorBull; set { _colorBull = value; RecalculateValues(); } }

        [Display(GroupName = "Farben", Name = "Bearish Farbe")]
        public Color ColorBear { get => _colorBear; set { _colorBear = value; RecalculateValues(); } }

        [Display(GroupName = "Farben", Name = "EMA 9 Farbe")]
        public Color ColorEMA9 { get => _colorEMA9; set { _colorEMA9 = value; RecalculateValues(); } }

        [Display(GroupName = "Farben", Name = "EMA 21 Farbe")]
        public Color ColorEMA21 { get => _colorEMA21; set { _colorEMA21 = value; RecalculateValues(); } }

        [Display(GroupName = "Farben", Name = "Oberes Band Farbe")]
        public Color ColorBandUp { get => _colorBandUp; set { _colorBandUp = value; RecalculateValues(); } }

        [Display(GroupName = "Farben", Name = "Unteres Band Farbe")]
        public Color ColorBandDn { get => _colorBandDn; set { _colorBandDn = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════════════════════
        // KONSTRUKTOR
        // ════════════════════════════════════════════════════════════════════

        public EMA9_NW_Confluence() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);
        }

        // ════════════════════════════════════════════════════════════════════
        // BERECHNUNG
        // ════════════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                int size = CurrentBar + 1;
                _yhat1     = new double[size];
                _yhat2     = new double[size];
                _upperBand = new double[size];
                _lowerBand = new double[size];
                _ema9      = new double[size];
                _ema21     = new double[size];
                _atr       = new double[size];
                _lastBar   = -1;
                return;
            }

            if (_yhat1 is null) return;

            // ── Arrays dynamisch vergrößern wenn neue Bars dazukommen ─────────
            if (bar >= _yhat1.Length)
            {
                int newSize = bar + 200;
                Array.Resize(ref _yhat1,     newSize);
                Array.Resize(ref _yhat2,     newSize);
                Array.Resize(ref _upperBand, newSize);
                Array.Resize(ref _lowerBand, newSize);
                Array.Resize(ref _ema9,      newSize);
                Array.Resize(ref _ema21,     newSize);
                Array.Resize(ref _atr,       newSize);
            }

            double close = (double)GetCandle(bar).Close;
            double high  = (double)GetCandle(bar).High;
            double low   = (double)GetCandle(bar).Low;

            // ── ATR (Wilder RMA – identisch zu Pine Script ta.atr) ───────────
            double prevClose = bar > 0 ? (double)GetCandle(bar - 1).Close : close;
            double tr = Math.Max(high - low, Math.Max(
                            Math.Abs(high - prevClose),
                            Math.Abs(low  - prevClose)));
            int atrLen = (int)_atrPeriod;
            if (bar == 1)
            {
                _atr[bar] = tr;
            }
            else if (bar < atrLen)
            {
                // Aufbauphase: laufender Durchschnitt
                _atr[bar] = (_atr[bar - 1] * (bar - 1) + tr) / bar;
            }
            else if (bar == atrLen)
            {
                // Erste RMA-Periode: exakter SMA als Startwert
                double sum = 0;
                for (int k = 0; k < atrLen; k++)
                {
                    int ki = bar - k;
                    if (ki < 1) break;
                    double ph = (double)GetCandle(ki).High;
                    double pl = (double)GetCandle(ki).Low;
                    double pc = (double)GetCandle(ki - 1).Close;
                    sum += Math.Max(ph - pl, Math.Max(Math.Abs(ph - pc), Math.Abs(pl - pc)));
                }
                _atr[bar] = sum / atrLen;
            }
            else
            {
                // RMA: Wilder's Smoothing
                _atr[bar] = (_atr[bar - 1] * (atrLen - 1) + tr) / atrLen;
            }

            // ── EMA ──────────────────────────────────────────────────────────
            double k9  = 2.0 / (_emaFast + 1);
            double k21 = 2.0 / (_emaSlow + 1);
            if (bar == 1)
            {
                _ema9[bar]  = close;
                _ema21[bar] = close;
            }
            else
            {
                _ema9[bar]  = close * k9  + _ema9[bar  - 1] * (1 - k9);
                _ema21[bar] = close * k21 + _ema21[bar - 1] * (1 - k21);
            }

            // ── Nadaraya-Watson Kernel Regression ────────────────────────────
            // Identisch zu Pine Script: loop 0 to size+x0 wobei size=1
            // Ergibt immer: 0 to x0+1 Iterationen
            double cw1 = 0, ccw1 = 0;
            double cw2 = 0, ccw2 = 0;
            double hLag = Math.Max(_h - _lag, 1.0);

            for (int i = 0; i <= _x0 + 1; i++)
            {
                int idx = bar - i;
                if (idx < 0) break;
                double y = (double)GetCandle(idx).Close;

                // Rational Quadratic Kernel
                double w1 = Math.Pow(1.0 + (i * i) / (2.0 * _r * _h * _h), -_r);
                double w2 = Math.Pow(1.0 + (i * i) / (2.0 * _r * hLag * hLag), -_r);

                cw1  += y * w1;
                ccw1 += w1;
                cw2  += y * w2;
                ccw2 += w2;
            }

            _yhat1[bar] = ccw1 > 0 ? cw1 / ccw1 : close;
            _yhat2[bar] = ccw2 > 0 ? cw2 / ccw2 : close;

            // ── ATR Bänder ───────────────────────────────────────────────────
            _upperBand[bar] = _yhat1[bar] + _atrMult * _atr[bar];
            _lowerBand[bar] = _yhat1[bar] - _atrMult * _atr[bar];

            // ── Crossover Erkennung (nur auf letztem Bar) ────────────────────
            if (bar == CurrentBar && bar > 1 && _lastBar != bar)
            {
                _lastBar = bar;

                bool longSignal  = _ema9[bar] > _yhat1[bar] && _ema9[bar - 1] <= _yhat1[bar - 1];
                bool shortSignal = _ema9[bar] < _yhat1[bar] && _ema9[bar - 1] >= _yhat1[bar - 1];

                if (longSignal && _writeCSV)
                    WriteSignalCSV("EMA Cross Long", (decimal)close);

                if (shortSignal && _writeCSV)
                    WriteSignalCSV("EMA Cross Short", (decimal)close);
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // CSV SCHREIBEN
        // ════════════════════════════════════════════════════════════════════

        private void WriteSignalCSV(string label, decimal price)
        {
            try
            {
                string dir = Path.GetDirectoryName(_csvPath) ?? "";
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string content = $"{label},{(int)price}";
                File.WriteAllText(_csvPath, content);
            }
            catch { }
        }

        // ════════════════════════════════════════════════════════════════════
        // RENDERING
        // ════════════════════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || InstrumentInfo is null) return;
            if (_yhat1 is null || _ema9 is null || _upperBand is null || _lowerBand is null || _ema21 is null) return;

            var container = ChartInfo.PriceChartContainer;
            int width     = ChartInfo.ChartContainer.Region.Width;

            for (int bar = 1; bar <= CurrentBar; bar++)
            {
                if (bar >= _yhat1.Length) break;
                if (_yhat1[bar] == 0) continue;

                int x1 = container.GetXByBar(bar - 1, false);
                int x2 = container.GetXByBar(bar,     false);

                // ── NW Mittellinie ──────────────────────────────────────────
                if (_showMiddle && _yhat1[bar] > 0 && _yhat1[bar - 1] > 0)
                {
                    bool isBull = _yhat1[bar] >= _yhat1[bar - 1];
                    var  nwPen  = new RenderPen(isBull ? _colorBull : _colorBear, 2, System.Drawing.Drawing2D.DashStyle.Solid);
                    int  y1nw   = container.GetYByPrice((decimal)_yhat1[bar - 1], false);
                    int  y2nw   = container.GetYByPrice((decimal)_yhat1[bar],     false);
                    context.DrawLine(nwPen, x1, y1nw, x2, y2nw);
                }

                // ── ATR Bänder ──────────────────────────────────────────────
                if (_showBands && _upperBand[bar] > 0 && _upperBand[bar - 1] > 0)
                {
                    var upPen = new RenderPen(_colorBandUp, 1, System.Drawing.Drawing2D.DashStyle.Solid);
                    var dnPen = new RenderPen(_colorBandDn, 1, System.Drawing.Drawing2D.DashStyle.Solid);

                    int y1up = container.GetYByPrice((decimal)_upperBand[bar - 1], false);
                    int y2up = container.GetYByPrice((decimal)_upperBand[bar],     false);
                    int y1dn = container.GetYByPrice((decimal)_lowerBand[bar - 1], false);
                    int y2dn = container.GetYByPrice((decimal)_lowerBand[bar],     false);

                    context.DrawLine(upPen, x1, y1up, x2, y2up);
                    context.DrawLine(dnPen, x1, y1dn, x2, y2dn);
                }

                // ── EMA 9 ───────────────────────────────────────────────────
                if (_showEMA9 && _ema9[bar] > 0 && _ema9[bar - 1] > 0)
                {
                    var emaPen = new RenderPen(_colorEMA9, 1, System.Drawing.Drawing2D.DashStyle.Solid);
                    int y1e9   = container.GetYByPrice((decimal)_ema9[bar - 1], false);
                    int y2e9   = container.GetYByPrice((decimal)_ema9[bar],     false);
                    context.DrawLine(emaPen, x1, y1e9, x2, y2e9);
                }

                // ── EMA 21 ──────────────────────────────────────────────────
                if (_showEMA21 && _ema21[bar] > 0 && _ema21[bar - 1] > 0)
                {
                    var ema21Pen = new RenderPen(_colorEMA21, 1, System.Drawing.Drawing2D.DashStyle.Solid);
                    int y1e21   = container.GetYByPrice((decimal)_ema21[bar - 1], false);
                    int y2e21   = container.GetYByPrice((decimal)_ema21[bar],     false);
                    context.DrawLine(ema21Pen, x1, y1e21, x2, y2e21);
                }

            // ── Cloud Fill zwischen NW-Kurve und EMA 9 ─────────────────────
            if (_showMiddle && _showEMA9
                && bar < _ema9.Length
                && _ema9[bar] > 0 && _ema9[bar - 1] > 0
                && _yhat1[bar] > 0 && _yhat1[bar - 1] > 0)
            {
                int yNW1  = container.GetYByPrice((decimal)_yhat1[bar - 1], false);
                int yNW2  = container.GetYByPrice((decimal)_yhat1[bar],     false);
                int yE1   = container.GetYByPrice((decimal)_ema9[bar - 1],  false);
                int yE2   = container.GetYByPrice((decimal)_ema9[bar],      false);

                // Farbe: bullish wenn EMA9 über NW, bearish sonst
                bool bullish = _ema9[bar] > _yhat1[bar];
                Color fill   = bullish
                    ? Color.FromArgb(50, _colorBull.R, _colorBull.G, _colorBull.B)
                    : Color.FromArgb(50, _colorBear.R, _colorBear.G, _colorBear.B);

                Point[] poly = {
                    new Point(x1, yNW1),
                    new Point(x2, yNW2),
                    new Point(x2, yE2),
                    new Point(x1, yE1),
                };
                context.FillPolygon(fill, poly);
            }
                if (bar > 1 && bar < _ema9.Length && bar < _yhat1.Length)
                {
                    bool longSignal  = _ema9[bar] > _yhat1[bar] && _ema9[bar - 1] <= _yhat1[bar - 1];
                    bool shortSignal = _ema9[bar] < _yhat1[bar] && _ema9[bar - 1] >= _yhat1[bar - 1];

                    if (longSignal)
                    {
                        int   yMark = container.GetYByPrice((decimal)_lowerBand[bar], false) + _triangleSize;
                        Point[] triangle = {
                            new Point(x2,                 yMark),
                            new Point(x2 - _triangleSize, yMark + _triangleSize * 2),
                            new Point(x2 + _triangleSize, yMark + _triangleSize * 2)
                        };
                        context.FillPolygon(_colorBull, triangle);
                    }

                    if (shortSignal)
                    {
                        int   yMark = container.GetYByPrice((decimal)_upperBand[bar], false) - _triangleSize;
                        Point[] triangle = {
                            new Point(x2,                 yMark),
                            new Point(x2 - _triangleSize, yMark - _triangleSize * 2),
                            new Point(x2 + _triangleSize, yMark - _triangleSize * 2)
                        };
                        context.FillPolygon(_colorBear, triangle);
                    }
                }
            }

            // ── Signature ─────────────────────────────────────────────────────
            var region = ChartInfo.ChartContainer.Region;
            context.DrawString(
                "EMA9 x Nadaraya-Watson Confluence ported to ATAS by PAIMEI 2026  |  v1.5",
                new RenderFont("Arial", 9),
                Color.FromArgb(187, 255, 255),
                region.Left + 7,
                region.Bottom - 95);
        }
    }
}
