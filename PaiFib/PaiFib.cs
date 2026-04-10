// ============================================================
//  PaiFib – ATAS Indikator
//  Fibonacci Retracement + Extension basierend auf Marktstruktur
//
//  Fib 1 (Inner):     HH → LL  (Retracement 0–100%)
//  Fib 2 (Extension): Projektion über HH und unter LL
//                     (gleiche Range als Basis: klassische Extensions)
//
//  HH = Higher High (Swing High > vorheriger Swing High)
//  LL = Lower Low   (Swing Low  < vorheriger Swing Low)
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
    [DisplayName("PaiFib")]
    [Description("Fibonacci Retracement + Extensions basierend auf HH/LL Marktstruktur")]
    [Category("PaiMei")]
    public class PaiFib : Indicator
    {
        // ════════════════════════════════════════════════════
        //  SETTINGS – Allgemein
        // ════════════════════════════════════════════════════

        private int   _swingLength   = 5;
        private bool  _showLabels    = true;
        private bool  _showPrices    = true;
        private float _labelSize     = 8f;
        private bool  _extendRight   = true;
        private int   _lineWidth     = 1;

        [Display(Name = "Swing Length",
                 Description = "Anzahl Bars links/rechts für Swing-Erkennung.",
                 GroupName = "1. Allgemein", Order = 1)]
        [Range(1, 50)]
        public int SwingLength
        { get => _swingLength; set { _swingLength = value; RecalculateValues(); } }

        [Display(Name = "Labels anzeigen",           GroupName = "1. Allgemein", Order = 2)]
        public bool ShowLabels   { get => _showLabels;  set { _showLabels  = value; RedrawChart(); } }

        [Display(Name = "Preise anzeigen",            GroupName = "1. Allgemein", Order = 3)]
        public bool ShowPrices   { get => _showPrices;  set { _showPrices  = value; RedrawChart(); } }

        [Display(Name = "Schriftgröße",               GroupName = "1. Allgemein", Order = 4)]
        [Range(6f, 16f)]
        public float LabelSize   { get => _labelSize;   set { _labelSize   = value; RedrawChart(); } }

        [Display(Name = "Nach rechts verlängern",     GroupName = "1. Allgemein", Order = 5)]
        public bool ExtendRight  { get => _extendRight; set { _extendRight = value; RedrawChart(); } }

        [Display(Name = "Liniendicke",                GroupName = "1. Allgemein", Order = 6)]
        [Range(1, 4)]
        public int LineWidth     { get => _lineWidth;   set { _lineWidth   = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  SETTINGS – Fib 1 (Inner: HH → LL)
        // ════════════════════════════════════════════════════

        private bool _showFib1        = true;
        private bool  _f1Show0    = true;  private Color _f1Col0    = Color.FromArgb(180, 160, 160, 160);
        private bool  _f1Show236  = true;  private Color _f1Col236  = Color.FromArgb(210,  80, 200,  80);
        private bool  _f1Show382  = true;  private Color _f1Col382  = Color.FromArgb(210, 220, 180,  40);
        private bool  _f1Show500  = true;  private Color _f1Col500  = Color.FromArgb(230, 220, 100, 255);
        private bool  _f1Show618  = true;  private Color _f1Col618  = Color.FromArgb(230, 255,  80,  80);
        private bool  _f1Show786  = false; private Color _f1Col786  = Color.FromArgb(180, 255, 140,   0);
        private bool  _f1Show1000 = true;  private Color _f1Col1000 = Color.FromArgb(180, 160, 160, 160);

        [Display(Name = "Fib 1 anzeigen",
                 Description = "Inneres Retracement HH → LL ein-/ausblenden.",
                 GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 1)]
        public bool ShowFib1 { get => _showFib1; set { _showFib1 = value; RedrawChart(); } }

        [Display(Name = "0%",     GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 2)]
        public bool F1Show0    { get => _f1Show0;    set { _f1Show0    = value; RedrawChart(); } }
        [Display(Name = "0% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 3)]
        public Color F1Col0    { get => _f1Col0;     set { _f1Col0     = value; RedrawChart(); } }

        [Display(Name = "23.6%",  GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 4)]
        public bool F1Show236  { get => _f1Show236;  set { _f1Show236  = value; RedrawChart(); } }
        [Display(Name = "23.6% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 5)]
        public Color F1Col236  { get => _f1Col236;   set { _f1Col236   = value; RedrawChart(); } }

        [Display(Name = "38.2%",  GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 6)]
        public bool F1Show382  { get => _f1Show382;  set { _f1Show382  = value; RedrawChart(); } }
        [Display(Name = "38.2% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 7)]
        public Color F1Col382  { get => _f1Col382;   set { _f1Col382   = value; RedrawChart(); } }

        [Display(Name = "50%",    GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 8)]
        public bool F1Show500  { get => _f1Show500;  set { _f1Show500  = value; RedrawChart(); } }
        [Display(Name = "50% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 9)]
        public Color F1Col500  { get => _f1Col500;   set { _f1Col500   = value; RedrawChart(); } }

        [Display(Name = "61.8%",  GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 10)]
        public bool F1Show618  { get => _f1Show618;  set { _f1Show618  = value; RedrawChart(); } }
        [Display(Name = "61.8% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 11)]
        public Color F1Col618  { get => _f1Col618;   set { _f1Col618   = value; RedrawChart(); } }

        [Display(Name = "78.6%",  GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 12)]
        public bool F1Show786  { get => _f1Show786;  set { _f1Show786  = value; RedrawChart(); } }
        [Display(Name = "78.6% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 13)]
        public Color F1Col786  { get => _f1Col786;   set { _f1Col786   = value; RedrawChart(); } }

        [Display(Name = "100%",   GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 14)]
        public bool F1Show1000 { get => _f1Show1000; set { _f1Show1000 = value; RedrawChart(); } }
        [Display(Name = "100% Farbe", GroupName = "2. Fib 1 – Inner (HH→LL)", Order = 15)]
        public Color F1Col1000 { get => _f1Col1000;  set { _f1Col1000  = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  SETTINGS – Fib 2 (Extensions über HH und unter LL)
        // ════════════════════════════════════════════════════

        private bool _showFib2        = true;
        // Extensions über HH (positiv = über dem HH)
        private bool  _f2ShowU1272 = true;  private Color _f2ColU1272 = Color.FromArgb(200,   0, 200, 255);
        private bool  _f2ShowU1618 = true;  private Color _f2ColU1618 = Color.FromArgb(230,   0, 160, 255);
        private bool  _f2ShowU2000 = false; private Color _f2ColU2000 = Color.FromArgb(180,   0, 120, 255);
        private bool  _f2ShowU2618 = false; private Color _f2ColU2618 = Color.FromArgb(160,   0,  80, 255);
        // Extensions unter LL (negativ = unter dem LL)
        private bool  _f2ShowD1272 = true;  private Color _f2ColD1272 = Color.FromArgb(200, 255, 120,   0);
        private bool  _f2ShowD1618 = true;  private Color _f2ColD1618 = Color.FromArgb(230, 255,  70,   0);
        private bool  _f2ShowD2000 = false; private Color _f2ColD2000 = Color.FromArgb(180, 255,  40,   0);
        private bool  _f2ShowD2618 = false; private Color _f2ColD2618 = Color.FromArgb(160, 200,   0,   0);

        [Display(Name = "Fib 2 anzeigen",
                 Description = "Extension-Ziele über HH und unter LL ein-/ausblenden.",
                 GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 1)]
        public bool ShowFib2 { get => _showFib2; set { _showFib2 = value; RedrawChart(); } }

        // ── über HH (cyan-Töne)
        [Display(Name = "127.2% (über HH)",  GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 2)]
        public bool F2ShowU1272 { get => _f2ShowU1272; set { _f2ShowU1272 = value; RedrawChart(); } }
        [Display(Name = "127.2% Farbe",      GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 3)]
        public Color F2ColU1272 { get => _f2ColU1272;  set { _f2ColU1272  = value; RedrawChart(); } }

        [Display(Name = "161.8% (über HH)",  GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 4)]
        public bool F2ShowU1618 { get => _f2ShowU1618; set { _f2ShowU1618 = value; RedrawChart(); } }
        [Display(Name = "161.8% Farbe",      GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 5)]
        public Color F2ColU1618 { get => _f2ColU1618;  set { _f2ColU1618  = value; RedrawChart(); } }

        [Display(Name = "200% (über HH)",    GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 6)]
        public bool F2ShowU2000 { get => _f2ShowU2000; set { _f2ShowU2000 = value; RedrawChart(); } }
        [Display(Name = "200% Farbe",        GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 7)]
        public Color F2ColU2000 { get => _f2ColU2000;  set { _f2ColU2000  = value; RedrawChart(); } }

        [Display(Name = "261.8% (über HH)",  GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 8)]
        public bool F2ShowU2618 { get => _f2ShowU2618; set { _f2ShowU2618 = value; RedrawChart(); } }
        [Display(Name = "261.8% Farbe",      GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 9)]
        public Color F2ColU2618 { get => _f2ColU2618;  set { _f2ColU2618  = value; RedrawChart(); } }

        // ── unter LL (orange-Töne)
        [Display(Name = "127.2% (unter LL)", GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 10)]
        public bool F2ShowD1272 { get => _f2ShowD1272; set { _f2ShowD1272 = value; RedrawChart(); } }
        [Display(Name = "127.2% Farbe",      GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 11)]
        public Color F2ColD1272 { get => _f2ColD1272;  set { _f2ColD1272  = value; RedrawChart(); } }

        [Display(Name = "161.8% (unter LL)", GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 12)]
        public bool F2ShowD1618 { get => _f2ShowD1618; set { _f2ShowD1618 = value; RedrawChart(); } }
        [Display(Name = "161.8% Farbe",      GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 13)]
        public Color F2ColD1618 { get => _f2ColD1618;  set { _f2ColD1618  = value; RedrawChart(); } }

        [Display(Name = "200% (unter LL)",   GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 14)]
        public bool F2ShowD2000 { get => _f2ShowD2000; set { _f2ShowD2000 = value; RedrawChart(); } }
        [Display(Name = "200% Farbe",        GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 15)]
        public Color F2ColD2000 { get => _f2ColD2000;  set { _f2ColD2000  = value; RedrawChart(); } }

        [Display(Name = "261.8% (unter LL)", GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 16)]
        public bool F2ShowD2618 { get => _f2ShowD2618; set { _f2ShowD2618 = value; RedrawChart(); } }
        [Display(Name = "261.8% Farbe",      GroupName = "3. Fib 2 – Extensions (über HH / unter LL)", Order = 17)]
        public Color F2ColD2618 { get => _f2ColD2618;  set { _f2ColD2618  = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  STATE – Swing-Tracking
        // ════════════════════════════════════════════════════

        // Alle erkannten Swings (für HH/LL-Detektion)
        private readonly List<(int bar, decimal price)> _swingHighs = new();
        private readonly List<(int bar, decimal price)> _swingLows  = new();

        // Aktuell verwendetes HH und LL
        private int     _hhBar  = -1;
        private decimal _hhPrice;
        private int     _llBar  = -1;
        private decimal _llPrice;

        // Anker-Bar für Fib-Darstellung (frühester der beiden Swings)
        private int _anchorBar = -1;

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public PaiFib() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);
            DataSeries[0] = new ValueDataSeries("_dummy") { IsHidden = true, ShowZeroValue = false };
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        //
        //  HH-Logik:
        //    Wenn neuer Swing High erkannt UND er ist höher
        //    als der letzte Swing High → neues HH.
        //
        //  LL-Logik:
        //    Wenn neuer Swing Low erkannt UND er ist tiefer
        //    als der letzte Swing Low → neues LL.
        //
        //  Die Fib wird dann zwischen dem LETZTEN HH und dem
        //  LETZTEN LL aufgespannt — unabhängig von der zeitlichen
        //  Reihenfolge (HH kann vor oder nach LL liegen).
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _swingHighs.Clear();
                _swingLows.Clear();
                _hhBar = _llBar = _anchorBar = -1;
                return;
            }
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
            if (isH)
            {
                // Ist es ein Higher High?
                if (_swingHighs.Count == 0 || ph > _swingHighs[_swingHighs.Count - 1].price)
                {
                    _hhBar   = pivotBar;
                    _hhPrice = ph;
                }
                _swingHighs.Add((pivotBar, ph));
            }

            // ── Swing Low ─────────────────────────────────────────────────
            decimal pl  = GetCandle(pivotBar).Low;
            bool    isL = true;
            for (int i = pivotBar - _swingLength; i <= pivotBar + _swingLength; i++)
            {
                if (i == pivotBar || i < 0 || i >= CurrentBar) continue;
                if (GetCandle(i).Low <= pl) { isL = false; break; }
            }
            if (isL)
            {
                // Ist es ein Lower Low?
                if (_swingLows.Count == 0 || pl < _swingLows[_swingLows.Count - 1].price)
                {
                    _llBar   = pivotBar;
                    _llPrice = pl;
                }
                _swingLows.Add((pivotBar, pl));
            }

            // Anker-Bar aktualisieren
            if (_hhBar >= 0 && _llBar >= 0)
                _anchorBar = Math.Min(_hhBar, _llBar);
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null) return;
            if (layout != DrawingLayouts.Historical) return;
            if (_hhBar < 0 || _llBar < 0) return;

            var region  = ChartInfo.Region;
            var font    = _showLabels ? new RenderFont("Arial", _labelSize) : null;

            int xStart  = ChartInfo.GetXByBar(_anchorBar);
            int xEnd    = _extendRight
                ? ChartInfo.GetXByBar(CurrentBar + 5)
                : region.Right;

            xStart = Math.Max(xStart, region.Left);
            xEnd   = Math.Min(xEnd,   region.Right);

            decimal high  = _hhPrice;
            decimal low   = _llPrice;
            decimal range = high - low;
            if (range <= 0) return;

            // ── Fib 1: Inner (HH = 0%, LL = 100%) ──────────────────────────
            if (_showFib1)
            {
                var innerLevels = new (bool show, double ratio, string lbl, Color col)[]
                {
                    (_f1Show0,    0.000, "0%",    _f1Col0),
                    (_f1Show236,  0.236, "23.6%", _f1Col236),
                    (_f1Show382,  0.382, "38.2%", _f1Col382),
                    (_f1Show500,  0.500, "50%",   _f1Col500),
                    (_f1Show618,  0.618, "61.8%", _f1Col618),
                    (_f1Show786,  0.786, "78.6%", _f1Col786),
                    (_f1Show1000, 1.000, "100%",  _f1Col1000),
                };

                foreach (var (show, ratio, lbl, col) in innerLevels)
                {
                    if (!show) continue;
                    // High = 0%, Low = 100% (klassisches Retracement von oben)
                    decimal price = high - (decimal)ratio * range;
                    DrawFibLine(context, font, col, price, lbl,
                        ratio == 0 || ratio == 1
                            ? System.Drawing.Drawing2D.DashStyle.Solid
                            : System.Drawing.Drawing2D.DashStyle.Dash,
                        xStart, xEnd, region, isRight: false);
                }
            }

            // ── Fib 2: Extensions über HH ─────────────────────────────────
            // Berechnung: HH + ratio_extension * range
            // 127.2% → HH + 0.272 * range
            // 161.8% → HH + 0.618 * range  etc.
            if (_showFib2)
            {
                var extUp = new (bool show, double factor, string lbl, Color col)[]
                {
                    (_f2ShowU1272, 0.272, "127.2%↑", _f2ColU1272),
                    (_f2ShowU1618, 0.618, "161.8%↑", _f2ColU1618),
                    (_f2ShowU2000, 1.000, "200%↑",   _f2ColU2000),
                    (_f2ShowU2618, 1.618, "261.8%↑", _f2ColU2618),
                };
                foreach (var (show, factor, lbl, col) in extUp)
                {
                    if (!show) continue;
                    decimal price = high + (decimal)factor * range;
                    DrawFibLine(context, font, col, price, lbl,
                        System.Drawing.Drawing2D.DashStyle.Dot,
                        xStart, xEnd, region, isRight: false);
                }

                // Extensions unter LL
                // 127.2% → LL - 0.272 * range
                var extDown = new (bool show, double factor, string lbl, Color col)[]
                {
                    (_f2ShowD1272, 0.272, "127.2%↓", _f2ColD1272),
                    (_f2ShowD1618, 0.618, "161.8%↓", _f2ColD1618),
                    (_f2ShowD2000, 1.000, "200%↓",   _f2ColD2000),
                    (_f2ShowD2618, 1.618, "261.8%↓", _f2ColD2618),
                };
                foreach (var (show, factor, lbl, col) in extDown)
                {
                    if (!show) continue;
                    decimal price = low - (decimal)factor * range;
                    DrawFibLine(context, font, col, price, lbl,
                        System.Drawing.Drawing2D.DashStyle.Dot,
                        xStart, xEnd, region, isRight: false);
                }
            }

            // ── HH / LL Marker ────────────────────────────────────────────
            int xHH = ChartInfo.GetXByBar(_hhBar);
            int xLL = ChartInfo.GetXByBar(_llBar);
            int yHH = ChartInfo.GetYByPrice(_hhPrice, false);
            int yLL = ChartInfo.GetYByPrice(_llPrice,  false);

            if (yHH >= region.Top && yHH <= region.Bottom)
            {
                context.FillEllipse(_f1Col0,    new Rectangle(xHH - 5, yHH - 5, 10, 10));
                if (font != null)
                    context.DrawString("HH", font,
                        Color.FromArgb(220, _f1Col0.R, _f1Col0.G, _f1Col0.B),
                        xHH + 7, yHH - (int)(_labelSize));
            }
            if (yLL >= region.Top && yLL <= region.Bottom)
            {
                context.FillEllipse(_f1Col1000, new Rectangle(xLL - 5, yLL - 5, 10, 10));
                if (font != null)
                    context.DrawString("LL", font,
                        Color.FromArgb(220, _f1Col1000.R, _f1Col1000.G, _f1Col1000.B),
                        xLL + 7, yLL + 2);
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  PaiFib  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  PaiFib  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        // ════════════════════════════════════════════════════
        //  Helper: Linie + Label zeichnen
        // ════════════════════════════════════════════════════

        private void DrawFibLine(
            RenderContext context,
            RenderFont? font,
            Color col,
            decimal price,
            string label,
            System.Drawing.Drawing2D.DashStyle dash,
            int xFrom, int xTo,
            System.Drawing.Rectangle region,
            bool isRight)
        {
            int y = ChartInfo!.GetYByPrice(price, false);
            if (y < region.Top || y > region.Bottom) return;

            var pen = new RenderPen(col, _lineWidth) { DashStyle = dash };
            context.DrawLine(pen, xFrom, y, xTo, y);

            if (font != null)
            {
                string txt = _showPrices
                    ? $"{label}  {Math.Round(price, 2):F2}"
                    : label;
                var sz  = context.MeasureString(txt, font);
                int lx  = xTo + 3;
                int ly  = y - (int)(sz.Height / 2);

                context.FillRectangle(
                    Color.FromArgb(140, 10, 10, 10),
                    new Rectangle(lx - 1, ly - 1, (int)sz.Width + 4, (int)sz.Height + 2));
                context.DrawString(txt, font,
                    Color.FromArgb(210, col.R, col.G, col.B), lx, ly);
            }
        }
    }
}
