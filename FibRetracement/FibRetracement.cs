// ============================================================
//  Fibonacci Retracement — ATAS Indikator
//  Plottet Fib-Levels zwischen letztem Swing High und Swing Low
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

namespace ATAS.Indicators.Custom
{
    [DisplayName("Fibonacci Retracement")]
    [Description("Fibonacci Retracement Levels zwischen Swing High und Swing Low")]
    [Category("PaiMei")]
    public class FibRetracement : Indicator
    {
        // ════════════════════════════════════════════════════
        //  SETTINGS
        // ════════════════════════════════════════════════════

        private int  _swingLength  = 5;
        private bool _showLabels   = true;
        private bool _showPrices   = true;
        private float _labelSize   = 8f;
        private bool _extendRight  = true;

        [Display(Name = "Swing Length",              GroupName = "1. Einstellungen", Order = 1)] [Range(1,50)]
        public int SwingLength { get => _swingLength; set { _swingLength = value; RecalculateValues(); } }

        [Display(Name = "Labels anzeigen",           GroupName = "1. Einstellungen", Order = 2)]
        public bool ShowLabels { get => _showLabels; set { _showLabels = value; RedrawChart(); } }

        [Display(Name = "Preise anzeigen",           GroupName = "1. Einstellungen", Order = 3)]
        public bool ShowPrices { get => _showPrices; set { _showPrices = value; RedrawChart(); } }

        [Display(Name = "Schriftgröße",              GroupName = "1. Einstellungen", Order = 4)] [Range(6f,14f)]
        public float LabelSize { get => _labelSize; set { _labelSize = value; RedrawChart(); } }

        [Display(Name = "Nach rechts verlängern",    GroupName = "1. Einstellungen", Order = 5)]
        public bool ExtendRight { get => _extendRight; set { _extendRight = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  FIB LEVELS — an/aus + Farbe
        // ════════════════════════════════════════════════════

        private bool  _show0    = true;  private Color _col0    = Color.FromArgb(180, 120, 120, 120);
        private bool  _show236  = true;  private Color _col236  = Color.FromArgb(200,  80, 200,  80);
        private bool  _show382  = true;  private Color _col382  = Color.FromArgb(200, 220, 180,  40);
        private bool  _show500  = true;  private Color _col500  = Color.FromArgb(220, 220, 100, 255);
        private bool  _show618  = true;  private Color _col618  = Color.FromArgb(220, 255,  80,  80);
        private bool  _show786  = false; private Color _col786  = Color.FromArgb(180, 255, 140,   0);
        private bool  _show1000 = true;  private Color _col1000 = Color.FromArgb(180, 120, 120, 120);
        private bool  _show1150 = false; private Color _col1150 = Color.FromArgb(200,   0, 200, 255);  // Cyan
        private bool  _show1230 = false; private Color _col1230 = Color.FromArgb(200, 255, 100, 180);  // Pink
        private bool  _showM150 = true;  private Color _colM150 = Color.FromArgb(200,   0, 200, 255);  // Cyan
        private bool  _showM230 = true;  private Color _colM230 = Color.FromArgb(200, 255, 100, 180);  // Pink

        [Display(Name = "0% anzeigen",   GroupName = "2. Fib Levels", Order = 1)]  public bool Show0   { get => _show0;   set { _show0   = value; RedrawChart(); } }
        [Display(Name = "0% Farbe",      GroupName = "2. Fib Levels", Order = 2)]  public Color Col0   { get => _col0;    set { _col0    = value; RedrawChart(); } }
        [Display(Name = "23.6% anzeigen",GroupName = "2. Fib Levels", Order = 3)]  public bool Show236 { get => _show236; set { _show236 = value; RedrawChart(); } }
        [Display(Name = "23.6% Farbe",   GroupName = "2. Fib Levels", Order = 4)]  public Color Col236 { get => _col236;  set { _col236  = value; RedrawChart(); } }
        [Display(Name = "38.2% anzeigen",GroupName = "2. Fib Levels", Order = 5)]  public bool Show382 { get => _show382; set { _show382 = value; RedrawChart(); } }
        [Display(Name = "38.2% Farbe",   GroupName = "2. Fib Levels", Order = 6)]  public Color Col382 { get => _col382;  set { _col382  = value; RedrawChart(); } }
        [Display(Name = "50% anzeigen",  GroupName = "2. Fib Levels", Order = 7)]  public bool Show500 { get => _show500; set { _show500 = value; RedrawChart(); } }
        [Display(Name = "50% Farbe",     GroupName = "2. Fib Levels", Order = 8)]  public Color Col500 { get => _col500;  set { _col500  = value; RedrawChart(); } }
        [Display(Name = "61.8% anzeigen",GroupName = "2. Fib Levels", Order = 9)]  public bool Show618 { get => _show618; set { _show618 = value; RedrawChart(); } }
        [Display(Name = "61.8% Farbe",   GroupName = "2. Fib Levels", Order = 10)] public Color Col618 { get => _col618;  set { _col618  = value; RedrawChart(); } }
        [Display(Name = "78.6% anzeigen",GroupName = "2. Fib Levels", Order = 11)] public bool Show786 { get => _show786; set { _show786 = value; RedrawChart(); } }
        [Display(Name = "78.6% Farbe",   GroupName = "2. Fib Levels", Order = 12)] public Color Col786 { get => _col786;  set { _col786  = value; RedrawChart(); } }
        [Display(Name = "100% anzeigen", GroupName = "2. Fib Levels", Order = 13)] public bool Show1000{ get => _show1000;set { _show1000 = value; RedrawChart(); } }
        [Display(Name = "100% Farbe",    GroupName = "2. Fib Levels", Order = 14)] public Color Col1000{ get => _col1000; set { _col1000  = value; RedrawChart(); } }
        [Display(Name = "115% anzeigen", GroupName = "2. Fib Levels", Order = 15)] public bool Show1150{ get => _show1150;set { _show1150 = value; RedrawChart(); } }
        [Display(Name = "115% Farbe",    GroupName = "2. Fib Levels", Order = 16)] public Color Col1150{ get => _col1150; set { _col1150  = value; RedrawChart(); } }
        [Display(Name = "123% anzeigen", GroupName = "2. Fib Levels", Order = 17)] public bool Show1230{ get => _show1230;set { _show1230 = value; RedrawChart(); } }
        [Display(Name = "123% Farbe",    GroupName = "2. Fib Levels", Order = 18)] public Color Col1230{ get => _col1230; set { _col1230  = value; RedrawChart(); } }
        [Display(Name = "-15% anzeigen", GroupName = "2. Fib Levels", Order = 19)] public bool ShowM150{ get => _showM150;set { _showM150 = value; RedrawChart(); } }
        [Display(Name = "-15% Farbe",    GroupName = "2. Fib Levels", Order = 20)] public Color ColM150{ get => _colM150; set { _colM150  = value; RedrawChart(); } }
        [Display(Name = "-23% anzeigen", GroupName = "2. Fib Levels", Order = 21)] public bool ShowM230{ get => _showM230;set { _showM230 = value; RedrawChart(); } }
        [Display(Name = "-23% Farbe",    GroupName = "2. Fib Levels", Order = 22)] public Color ColM230{ get => _colM230; set { _colM230  = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  STATE
        // ════════════════════════════════════════════════════

        private int     _swingHighBar = -1;
        private decimal _swingHigh;
        private int     _swingLowBar  = -1;
        private decimal _swingLow;

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public FibRetracement() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);

            DataSeries[0] = new ValueDataSeries("_dummy")
                { IsHidden = true, ShowZeroValue = false };
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0) { _swingHighBar = -1; _swingLowBar = -1; return; }
            if (bar < _swingLength * 2 + 1) return;

            int pivotBar = bar - _swingLength;

            // ── Swing High ────────────────────────────────────────────────
            decimal ph  = GetCandle(pivotBar).High;
            bool    isH = true;
            for (int i = pivotBar - _swingLength; i <= pivotBar + _swingLength; i++)
            {
                if (i == pivotBar || i < 0 || i >= CurrentBar) continue;
                if (GetCandle(i).High >= ph) { isH = false; break; }
            }
            if (isH) { _swingHighBar = pivotBar; _swingHigh = ph; }

            // ── Swing Low ─────────────────────────────────────────────────
            decimal pl  = GetCandle(pivotBar).Low;
            bool    isL = true;
            for (int i = pivotBar - _swingLength; i <= pivotBar + _swingLength; i++)
            {
                if (i == pivotBar || i < 0 || i >= CurrentBar) continue;
                if (GetCandle(i).Low <= pl) { isL = false; break; }
            }
            if (isL) { _swingLowBar = pivotBar; _swingLow = pl; }
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null) return;
            if (layout != DrawingLayouts.Historical) return;
            if (_swingHighBar < 0 || _swingLowBar < 0) return;

            var region = ChartInfo.Region;

            // Startbar = älterer der beiden Swings
            int   startBar = Math.Min(_swingHighBar, _swingLowBar);
            int   xStart   = ChartInfo.GetXByBar(startBar);
            int   xEnd     = _extendRight
                ? ChartInfo.GetXByBar(CurrentBar + 5)
                : region.Right;

            xStart = Math.Max(xStart, region.Left);
            xEnd   = Math.Min(xEnd, region.Right);

            decimal high  = _swingHigh;
            decimal low   = _swingLow;
            decimal range = high - low;

            if (range <= 0) return;

            var font = _showLabels ? new RenderFont("Arial", _labelSize) : null;

            // Fib-Levels definieren
            var levels = new (bool show, double ratio, string label, Color col)[]
            {
                (_showM230, -0.230, "-23%",  _colM230),
                (_showM150, -0.150, "-15%",  _colM150),
                (_show0,    0.000, "0%",     _col0),
                (_show236,  0.236, "23.6%",  _col236),
                (_show382,  0.382, "38.2%",  _col382),
                (_show500,  0.500, "50%",    _col500),
                (_show618,  0.618, "61.8%",  _col618),
                (_show786,  0.786, "78.6%",  _col786),
                (_show1000, 1.000, "100%",   _col1000),
                (_show1150, 1.150, "115%",   _col1150),
                (_show1230, 1.230, "123%",   _col1230),
            };

            foreach (var (show, ratio, label, col) in levels)
            {
                if (!show) continue;

                // Preis: High = 0%, Low = 100% (klassisches Retracement von oben)
                decimal price = high - (decimal)ratio * range;
                int     y     = ChartInfo.GetYByPrice(price, false);

                if (y < region.Top || y > region.Bottom) continue;

                // Linie
                var pen = new RenderPen(col, 1)
                {
                    DashStyle = ratio == 0 || ratio == 1
                        ? System.Drawing.Drawing2D.DashStyle.Solid
                        : System.Drawing.Drawing2D.DashStyle.Dash
                };
                context.DrawLine(pen, xStart, y, xEnd, y);

                // Label
                if (font != null)
                {
                    string txt = _showPrices
                        ? $"{label}  {Math.Round(price, 2):F2}"
                        : label;
                    var sz = context.MeasureString(txt, font);
                    context.DrawString(txt, font,
                        Color.FromArgb(210, col.R, col.G, col.B),
                        xEnd + 3, y - (int)(sz.Height / 2));
                }
            }

            // ── Swing-Punkte markieren ─────────────────────────────────────
            int xH = ChartInfo.GetXByBar(_swingHighBar);
            int xL = ChartInfo.GetXByBar(_swingLowBar);
            int yH = ChartInfo.GetYByPrice(_swingHigh, false);
            int yL = ChartInfo.GetYByPrice(_swingLow,  false);

            context.FillEllipse(_col0,    new Rectangle(xH - 5, yH - 5, 10, 10));
            context.FillEllipse(_col1000, new Rectangle(xL - 5, yL - 5, 10, 10));

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Fibonacci Retracement  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Fibonacci Retracement  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }
    }
}
