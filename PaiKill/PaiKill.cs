// ============================================================
//  PaiKill – ATAS Indikator
//  Intelligenter Killpips-Plotter mit HV-Pivot-Logik
//
//  Liest eine Killpips-Datendatei (gleiche Format wie
//  LineOverloadCL: "Label,Preis,Label,Preis,...")
//  und plottet alle Levels farblich nach Position
//  relativ zum HV-Level (oder anderem konfigurierbaren
//  Pivot-Label):
//
//    Über HV  → Farbe Oben  (Standard: Rot)
//    HV selbst → Pivot-Farbe (Standard: Gelb)
//    Unter HV → Farbe Unten (Standard: Grün)
//
//  Linienstil, Farben, Schriftgröße und Label-Platzierung
//  sind vollständig konfigurierbar.
//  FileSystemWatcher: Dateiänderungen werden sofort geladen.
//
//  Version : 1.1  (Auto Label-Abstand)
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

namespace ATAS.Indicators.Technical
{
    [DisplayName("PaiKill")]
    [Category("PaiMei")]
    [Description("© Copyright Created by PAIMEI 2026 | PaiKill v1.1 – Killpips Levels mit HV-Pivot-Farblogik")]
    public class PaiKill : Indicator
    {
        // ─────────────────────────────────────────────
        //  Interner Typen
        // ─────────────────────────────────────────────

        private class KillLevel
        {
            public string  Label;
            public decimal Price;
            public bool    IsPivot;   // true = das ist das HV-Level
        }

        // ─────────────────────────────────────────────
        //  State
        // ─────────────────────────────────────────────

        private List<KillLevel>  _levels      = new List<KillLevel>();
        private decimal          _pivotPrice  = 0m;
        private FileSystemWatcher? _watcher   = null;
        private volatile bool    _dirty       = false;
        private bool             _initialized = false;

        // ─────────────────────────────────────────────
        //  Parameter – Datei
        // ─────────────────────────────────────────────

        private string _filePath = @"C:\Temp\PaiMei\killpips.txt";

        [Display(Name = "Pfad zur Killpips-Datei",
                 Description = "Vollständiger Pfad zur Killpips-Datendatei.\n" +
                               "Format: Label,Preis,Label,Preis,...\n" +
                               "Beispiel: HV,21350,L1,21300,H1,21400",
                 GroupName = "1. Datei", Order = 1)]
        public string FilePath
        {
            get => _filePath;
            set { _filePath = value; SetupWatcher(); _dirty = true; RecalculateValues(); }
        }

        [Display(Name = "Datei neu laden (Toggle)",
                 Description = "Einmal umschalten um die Datei manuell neu zu laden.",
                 GroupName = "1. Datei", Order = 2)]
        public bool ReloadNow
        {
            get => false;
            set { if (value) { LoadFile(); RedrawChart(); } }
        }

        // ─────────────────────────────────────────────
        //  Parameter – Pivot
        // ─────────────────────────────────────────────

        private string _pivotLabel = "HV";

        [Display(Name = "Pivot-Label",
                 Description = "Label das als Pivot/Referenzpunkt dient.\n" +
                               "Alle Levels über diesem Preis → Farbe Oben.\n" +
                               "Alle Levels darunter → Farbe Unten.\n" +
                               "Standard: HV",
                 GroupName = "2. Pivot", Order = 1)]
        public string PivotLabel
        {
            get => _pivotLabel;
            set { _pivotLabel = value; _dirty = true; RecalculateValues(); }
        }

        // ─────────────────────────────────────────────
        //  Parameter – Farben
        // ─────────────────────────────────────────────

        private Color _colorAbove = Color.FromArgb(220, 255,  70,  70);   // Rot
        private Color _colorBelow = Color.FromArgb(220,  80, 220,  80);   // Grün
        private Color _colorPivot = Color.FromArgb(255, 255, 220,   0);   // Gelb
        private Color _colorLabel = Color.FromArgb(210, 220, 220, 220);   // Hellgrau für Preistext

        [Display(Name = "Farbe Über Pivot (Widerstand)",
                 GroupName = "3. Farben", Order = 1)]
        public Color ColorAbove { get => _colorAbove; set { _colorAbove = value; RedrawChart(); } }

        [Display(Name = "Farbe Unter Pivot (Support)",
                 GroupName = "3. Farben", Order = 2)]
        public Color ColorBelow { get => _colorBelow; set { _colorBelow = value; RedrawChart(); } }

        [Display(Name = "Farbe Pivot-Level (HV)",
                 GroupName = "3. Farben", Order = 3)]
        public Color ColorPivot { get => _colorPivot; set { _colorPivot = value; RedrawChart(); } }

        [Display(Name = "Preis-Text Farbe",
                 Description = "Farbe des Preis-Werts neben dem Label.",
                 GroupName = "3. Farben", Order = 4)]
        public Color ColorPrice { get => _colorLabel; set { _colorLabel = value; RedrawChart(); } }

        // ─────────────────────────────────────────────
        //  Parameter – Linien
        // ─────────────────────────────────────────────

        // Linienstil: 0=Solid 1=Dash 2=Dot 3=DashDot
        private int _lineStyleAbove = 1;   // Dash
        private int _lineStyleBelow = 1;   // Dash
        private int _lineStylePivot = 0;   // Solid
        private int _lineWidthAbove = 1;
        private int _lineWidthBelow = 1;
        private int _lineWidthPivot = 2;

        [Display(Name = "Linienstil Über Pivot (0=Solid 1=Dash 2=Dot 3=DashDot)",
                 GroupName = "4. Linien", Order = 1)]
        [Range(0, 3)]
        public int LineStyleAbove { get => _lineStyleAbove; set { _lineStyleAbove = Math.Clamp(value,0,3); RedrawChart(); } }

        [Display(Name = "Liniendicke Über Pivot",
                 GroupName = "4. Linien", Order = 2)]
        [Range(1, 5)]
        public int LineWidthAbove { get => _lineWidthAbove; set { _lineWidthAbove = value; RedrawChart(); } }

        [Display(Name = "Linienstil Unter Pivot (0=Solid 1=Dash 2=Dot 3=DashDot)",
                 GroupName = "4. Linien", Order = 3)]
        [Range(0, 3)]
        public int LineStyleBelow { get => _lineStyleBelow; set { _lineStyleBelow = Math.Clamp(value,0,3); RedrawChart(); } }

        [Display(Name = "Liniendicke Unter Pivot",
                 GroupName = "4. Linien", Order = 4)]
        [Range(1, 5)]
        public int LineWidthBelow { get => _lineWidthBelow; set { _lineWidthBelow = value; RedrawChart(); } }

        [Display(Name = "Linienstil Pivot (0=Solid 1=Dash 2=Dot 3=DashDot)",
                 GroupName = "4. Linien", Order = 5)]
        [Range(0, 3)]
        public int LineStylePivot { get => _lineStylePivot; set { _lineStylePivot = Math.Clamp(value,0,3); RedrawChart(); } }

        [Display(Name = "Liniendicke Pivot",
                 GroupName = "4. Linien", Order = 6)]
        [Range(1, 5)]
        public int LineWidthPivot { get => _lineWidthPivot; set { _lineWidthPivot = value; RedrawChart(); } }

        // ─────────────────────────────────────────────
        //  Parameter – Labels
        // ─────────────────────────────────────────────

        private bool  _showLabel       = true;
        private bool  _showPrice       = true;
        private float _fontSize        = 9f;
        private int   _labelOffsetX    = 8;   // px rechts vom Linienende
        private int   _labelGapY       = 2;   // px Abstand zwischen Label-Unterkante und Linie (auto)
        private bool  _labelBackground = true;

        [Display(Name = "Label anzeigen",       GroupName = "5. Labels", Order = 1)]
        public bool ShowLabel      { get => _showLabel;      set { _showLabel      = value; RedrawChart(); } }

        [Display(Name = "Preis anzeigen",       GroupName = "5. Labels", Order = 2)]
        public bool ShowPrice      { get => _showPrice;      set { _showPrice      = value; RedrawChart(); } }

        [Display(Name = "Schriftgröße",         GroupName = "5. Labels", Order = 3)]
        [Range(6f, 18f)]
        public float FontSize      { get => _fontSize;       set { _fontSize       = value; RedrawChart(); } }

        [Display(Name = "Label Offset X (px)",
                 Description = "Horizontaler Abstand des Labels vom rechten Chartrand.",
                 GroupName = "5. Labels", Order = 4)]
        [Range(0, 300)]
        public int LabelOffsetX    { get => _labelOffsetX;   set { _labelOffsetX   = Math.Max(0, value); } }

        [Display(Name = "Label Abstand zur Linie (px)",
                 Description = "Abstand zwischen Linie und Label-Unterkante. Wird automatisch mit der Schriftgröße skaliert. 0 = Label sitzt direkt auf der Linie.",
                 GroupName = "5. Labels", Order = 5)]
        [Range(0, 20)]
        public int LabelGapY       { get => _labelGapY;      set { _labelGapY      = Math.Max(0, value); RedrawChart(); } }

        [Display(Name = "Label-Hintergrund",
                 Description = "Schwarzer Hintergrund hinter dem Label für bessere Lesbarkeit.",
                 GroupName = "5. Labels", Order = 6)]
        public bool LabelBackground { get => _labelBackground; set { _labelBackground = value; RedrawChart(); } }

        // ─────────────────────────────────────────────
        //  Konstruktor
        // ─────────────────────────────────────────────

        public PaiKill() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);
        }

        // ─────────────────────────────────────────────
        //  FileSystemWatcher Setup
        // ─────────────────────────────────────────────

        private void SetupWatcher()
        {
            try
            {
                _watcher?.Dispose();
                _watcher = null;
                if (string.IsNullOrWhiteSpace(_filePath)) return;
                string? dir  = Path.GetDirectoryName(_filePath);
                string? file = Path.GetFileName(_filePath);
                if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file) || !Directory.Exists(dir)) return;
                _watcher = new FileSystemWatcher(dir, file)
                {
                    NotifyFilter        = NotifyFilters.LastWrite | NotifyFilters.Size,
                    EnableRaisingEvents = true
                };
                _watcher.Changed += (_, __) => { _dirty = true; RecalculateValues(); };
                _watcher.Created += (_, __) => { _dirty = true; RecalculateValues(); };
            }
            catch { }
        }

        // ─────────────────────────────────────────────
        //  Datei laden & parsen
        //
        //  Format: Label,Preis,Label,Preis,...
        //  Trennzeichen: Komma oder Semikolon
        //  Leerzeichen werden ignoriert
        //  Dezimaltrennzeichen: Punkt oder Komma (auto)
        // ─────────────────────────────────────────────

        private void LoadFile()
        {
            _levels.Clear();
            _pivotPrice = 0m;

            try
            {
                if (string.IsNullOrWhiteSpace(_filePath) || !File.Exists(_filePath)) return;

                using var fs     = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(fs, System.Text.Encoding.UTF8, true);
                string raw       = reader.ReadToEnd().Trim();

                if (string.IsNullOrEmpty(raw)) return;

                // Normalisieren: Semikolon → Komma, Leerzeichen entfernen
                raw = raw.Replace(";", ",").Replace(" ", "");

                string[] tokens = raw.Split(',');

                string label = string.Empty;
                for (int i = 0; i < tokens.Length; i++)
                {
                    string tok = tokens[i].Trim();
                    if (string.IsNullOrEmpty(tok)) continue;

                    if (i % 2 == 0)
                    {
                        label = tok;
                    }
                    else
                    {
                        // Preis parsen — Punkt als Dezimaltrennzeichen
                        if (decimal.TryParse(tok,
                            System.Globalization.NumberStyles.Any,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out decimal price))
                        {
                            bool isPivot = label.Equals(_pivotLabel,
                                StringComparison.OrdinalIgnoreCase);

                            _levels.Add(new KillLevel
                            {
                                Label    = label,
                                Price    = price,
                                IsPivot  = isPivot
                            });

                            if (isPivot) _pivotPrice = price;
                        }
                        label = string.Empty;
                    }
                }

                // Levels nach Preis sortieren (höchster zuerst)
                _levels = _levels.OrderByDescending(l => l.Price).ToList();
            }
            catch { }
        }

        // ─────────────────────────────────────────────
        //  OnCalculate
        // ─────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _initialized = false;
                _levels.Clear();
            }

            if (!_initialized || _dirty)
            {
                _dirty       = false;
                _initialized = true;
                SetupWatcher();
                LoadFile();
            }
        }

        // ─────────────────────────────────────────────
        //  Hilfsmethoden
        // ─────────────────────────────────────────────

        private DashStyle GetDashStyle(int style) => style switch
        {
            1 => DashStyle.Dash,
            2 => DashStyle.Dot,
            3 => DashStyle.DashDot,
            _ => DashStyle.Solid
        };

        private Color GetLevelColor(KillLevel lvl)
        {
            if (lvl.IsPivot)                        return _colorPivot;
            if (_pivotPrice == 0m)                  return _colorBelow;   // kein Pivot → alles grün
            if (lvl.Price > _pivotPrice)            return _colorAbove;
            return _colorBelow;
        }

        private int GetLineWidth(KillLevel lvl)
            => lvl.IsPivot ? _lineWidthPivot
             : (lvl.Price > _pivotPrice ? _lineWidthAbove : _lineWidthBelow);

        private DashStyle GetLevelDash(KillLevel lvl)
            => lvl.IsPivot ? GetDashStyle(_lineStylePivot)
             : (lvl.Price > _pivotPrice ? GetDashStyle(_lineStyleAbove) : GetDashStyle(_lineStyleBelow));

        // ─────────────────────────────────────────────
        //  OnRender
        // ─────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || _levels.Count == 0) return;

            var region = ChartInfo.Region;
            var font   = new RenderFont("Arial", _fontSize);

            // X-Koordinate: aktueller Bar (rechtes Ende der Linie)
            int xRight = ChartInfo.GetXByBar(CurrentBar);
            int xLeft  = region.Left;

            foreach (var lvl in _levels)
            {
                int y = ChartInfo.GetYByPrice(lvl.Price, false);
                if (y < region.Top || y > region.Bottom) continue;

                Color     col  = GetLevelColor(lvl);
                int       lw   = GetLineWidth(lvl);
                DashStyle dash = GetLevelDash(lvl);

                // ── Linie ────────────────────────────────────────────────────
                var pen = new RenderPen(col, lw) { DashStyle = dash };
                context.DrawLine(pen, xLeft, y, xRight, y);

                // ── Label + Preis ─────────────────────────────────────────────
                if (_showLabel || _showPrice)
                {
                    string labelPart = _showLabel ? lvl.Label : "";
                    string pricePart = _showPrice
                        ? lvl.Price.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
                        : "";

                    string text = (_showLabel && _showPrice)
                        ? $"{labelPart}  {pricePart}"
                        : (labelPart + pricePart);

                    if (string.IsNullOrEmpty(text)) continue;

                    var  sz  = context.MeasureString(text, font);
                    int  lx  = xRight + _labelOffsetX;
                    // Automatisch: Label-Unterkante = Linie - LabelGapY
                    // Damit bleibt der Abstand bei jeder Schriftgröße konstant
                    int  ly  = y - (int)sz.Height - _labelGapY;

                    // Clamp damit Label nicht aus dem Chart ragt
                    ly = Math.Max(region.Top, Math.Min(ly, region.Bottom - (int)sz.Height));

                    if (_labelBackground)
                    {
                        context.FillRectangle(
                            Color.FromArgb(170, 10, 10, 10),
                            new Rectangle(lx - 2, ly - 1, (int)sz.Width + 4, (int)sz.Height + 2));
                    }

                    // Label in Linienfarbe, Preis in konfigurierter Preisfarbe
                    if (_showLabel && _showPrice)
                    {
                        // Label in Linienfarbe
                        var szLabel = context.MeasureString(labelPart + "  ", font);
                        context.DrawString(labelPart + "  ", font,
                            Color.FromArgb(210, col.R, col.G, col.B), lx, ly);
                        // Preis in Preisfarbe
                        context.DrawString(pricePart, font, _colorLabel,
                            lx + (int)szLabel.Width, ly);
                    }
                    else
                    {
                        context.DrawString(text, font,
                            Color.FromArgb(210, col.R, col.G, col.B), lx, ly);
                    }

                    // Pivot-Level: zusätzlicher Pfeil-Marker links an der Linie
                    if (lvl.IsPivot)
                    {
                        string marker = "◄ HV";
                        var mSz = context.MeasureString(marker, font);
                        int mx  = xLeft + 4;
                        int my  = y - (int)mSz.Height - 2;
                        context.FillRectangle(
                            Color.FromArgb(170, 10, 10, 10),
                            new Rectangle(mx - 2, my - 1, (int)mSz.Width + 4, (int)mSz.Height + 2));
                        context.DrawString(marker, font,
                            Color.FromArgb(255, _colorPivot.R, _colorPivot.G, _colorPivot.B), mx, my);
                    }
                }
            }

            // ── Signatur ──────────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  PaiKill  v1.1",
                    new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  PaiKill  v1.1",
                    new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        // ─────────────────────────────────────────────
        //  Dispose
        // ─────────────────────────────────────────────

        public override void Dispose()
        {
            _watcher?.Dispose();
            base.Dispose();
        }
    }
}
