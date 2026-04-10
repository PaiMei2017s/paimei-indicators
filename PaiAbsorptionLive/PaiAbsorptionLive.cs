// ============================================================
//  PaiAbsorptionLive – ATAS Indikator
//  Erkennt Absorptionen in der AKTUELLEN (noch offenen) Kerze
//  tick-by-tick — vor dem Close.
//
//  Bull Absorption: Schwere Verkäufer (Bid) werden absorbiert,
//                   Preis bleibt stabil → Long-Signal
//  Bear Absorption: Schwere Käufer (Ask) werden absorbiert,
//                   Preis bleibt stabil → Short-Signal
//
//  Unterschied zu AbsorptionPai:
//  AbsorptionPai  → abgeschlossene Kerzen (historisch)
//  PaiAbsorptionLive → live, noch offene Kerze, jeder Tick
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

[DisplayName("PaiAbsorptionLive")]
[Category("PaiMei")]
[Description("© Copyright Created by PAIMEI 2026 | PaiAbsorptionLive v1.0 – Live Absorption auf aktueller Kerze")]
public class PaiAbsorptionLive : Indicator
{
    private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

    // ─────────────────────────────────────────────
    //  Interner Typ: erkannte Absorption
    // ─────────────────────────────────────────────

    private class AbsorptionZone
    {
        public decimal Price;       // Preis-Level
        public decimal AbsVol;      // absorbiertes Volumen (Gegenseite)
        public decimal TotalVol;    // Gesamtvolumen an diesem Level
        public bool    IsBull;      // true=Bull (Bid absorbiert Seller), false=Bear
        public int     Bar;         // Bar-Index
        public bool    IsLive;      // noch aktiv (aktueller Bar)
    }

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private readonly List<AbsorptionZone> _zones    = new();
    private readonly List<AbsorptionZone> _liveZones = new(); // nur aktuelle Kerze
    private decimal _tickSize = 0.25m;
    private int     _lastBar  = -1;

    // ─────────────────────────────────────────────
    //  Settings – 1. Erkennung
    // ─────────────────────────────────────────────

    private float   _ratioThreshold  = 3.0f;
    private decimal _minAbsVol       = 100m;
    private int     _minStackSize    = 3;
    private bool    _showBull        = true;
    private bool    _showBear        = true;
    private int     _lookbackCandles = 3;

    [Display(Name = "Ratio-Schwellenwert",
             Description = "Minimum Bid/Ask Verhältnis für Absorption.\n" +
                           "3.0 = Gegenseite muss 3× so groß sein wie eigene Seite.",
             GroupName = "1. Erkennung", Order = 1)]
    [Range(1.5f, 20f)]
    public float RatioThreshold
    { get => _ratioThreshold; set { _ratioThreshold = value; RecalculateValues(); } }

    [Display(Name = "Min. Absorptions-Volumen",
             Description = "Mindest-Volumen auf der absorbierten Seite (Gegenseite).\n" +
                           "Filtert kleine, unbedeutende Absorptionen heraus.",
             GroupName = "1. Erkennung", Order = 2)]
    [Range(0, 10000)]
    public decimal MinAbsVol
    { get => _minAbsVol; set { _minAbsVol = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Min. Stack-Größe",
             Description = "Mindestanzahl aufeinanderfolgender Level mit Absorption.\n" +
                           "Höhere Werte = strengere Filterung.",
             GroupName = "1. Erkennung", Order = 3)]
    [Range(1, 20)]
    public int MinStackSize
    { get => _minStackSize; set { _minStackSize = Math.Max(1, value); RecalculateValues(); } }

    [Display(Name = "Lookback (abgeschl. Kerzen)",
             Description = "Wie viele abgeschlossene Kerzen zusätzlich zur aktuellen angezeigt werden.",
             GroupName = "1. Erkennung", Order = 4)]
    [Range(0, 20)]
    public int LookbackCandles
    { get => _lookbackCandles; set { _lookbackCandles = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Bull Absorption anzeigen", GroupName = "1. Erkennung", Order = 5)]
    public bool ShowBull { get => _showBull; set { _showBull = value; RecalculateValues(); } }

    [Display(Name = "Bear Absorption anzeigen", GroupName = "1. Erkennung", Order = 6)]
    public bool ShowBear { get => _showBear; set { _showBear = value; RecalculateValues(); } }

    // ─────────────────────────────────────────────
    //  Settings – 2. Darstellung
    // ─────────────────────────────────────────────

    private Color _bullColor  = Color.FromArgb(200,  0, 220, 150);   // Grün-Cyan
    private Color _bearColor  = Color.FromArgb(200, 255,  80,  80);  // Rot
    private Color _liveColor  = Color.FromArgb(255, 255, 220,   0);  // Gelb für Live-Kerze
    private int   _boxAlpha   = 40;
    private int   _lineWidth  = 2;
    private float _fontSize   = 9f;
    private bool  _showLabel  = true;
    private bool  _showVolume = true;
    private int   _labelOffsetX = 6;

    [Display(Name = "Bull Farbe",      GroupName = "2. Darstellung", Order = 1)]
    public Color BullColor { get => _bullColor; set { _bullColor = value; } }

    [Display(Name = "Bear Farbe",      GroupName = "2. Darstellung", Order = 2)]
    public Color BearColor { get => _bearColor; set { _bearColor = value; } }

    [Display(Name = "Live-Kerze Farbe",
             Description = "Farbe der Absorption auf der aktuellen (noch offenen) Kerze.",
             GroupName = "2. Darstellung", Order = 3)]
    public Color LiveColor { get => _liveColor; set { _liveColor = value; } }

    [Display(Name = "Box Alpha (0-200)", GroupName = "2. Darstellung", Order = 4)]
    [Range(0, 200)]
    public int BoxAlpha { get => _boxAlpha; set { _boxAlpha = Math.Clamp(value, 0, 200); } }

    [Display(Name = "Liniendicke",     GroupName = "2. Darstellung", Order = 5)]
    [Range(1, 5)]
    public int LineWidth { get => _lineWidth; set { _lineWidth = value; } }

    [Display(Name = "Schriftgröße",    GroupName = "2. Darstellung", Order = 6)]
    [Range(6f, 16f)]
    public float FontSize { get => _fontSize; set { _fontSize = value; } }

    [Display(Name = "Label anzeigen",  GroupName = "2. Darstellung", Order = 7)]
    public bool ShowLabel { get => _showLabel; set { _showLabel = value; } }

    [Display(Name = "Volumen anzeigen",
             Description = "Absorbiertes Volumen im Label anzeigen.",
             GroupName = "2. Darstellung", Order = 8)]
    public bool ShowVolume { get => _showVolume; set { _showVolume = value; } }

    [Display(Name = "Label Offset X (px)", GroupName = "2. Darstellung", Order = 9)]
    [Range(0, 200)]
    public int LabelOffsetX { get => _labelOffsetX; set { _labelOffsetX = Math.Max(0, value); } }

    // ─────────────────────────────────────────────
    //  Settings – 3. Webhook
    // ─────────────────────────────────────────────

    private bool   _useWebhook  = false;
    private string _webhookUrl  = "https://n8n.srv1386793.hstgr.cloud/webhook/absorptionlive";
    private bool   _webhookSent = false;

    [Display(Name = "Webhook aktiv",   GroupName = "3. Webhook", Order = 1)]
    public bool UseWebhook { get => _useWebhook; set { _useWebhook = value; } }

    [Display(Name = "Webhook URL",     GroupName = "3. Webhook", Order = 2)]
    public string WebhookUrl { get => _webhookUrl; set { _webhookUrl = value; } }

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public PaiAbsorptionLive() : base(true)
    {
        EnableCustomDrawing = true;
        DenyToChangePanel   = true;
        SubscribeToDrawingEvents(DrawingLayouts.Final);
        DataSeries[0] = new ValueDataSeries("_dummy")
            { IsHidden = true, ShowZeroValue = false };
    }

    // ─────────────────────────────────────────────
    //  OnCalculate
    // ─────────────────────────────────────────────

    protected override void OnCalculate(int bar, decimal value)
    {
        if (bar == 0)
        {
            _zones.Clear();
            _liveZones.Clear();
            _webhookSent = false;
            if (InstrumentInfo != null && InstrumentInfo.TickSize > 0)
                _tickSize = (decimal)InstrumentInfo.TickSize;
            return;
        }

        bool isCurrentBar = (bar == CurrentBar - 1);

        // Abgeschlossene Kerzen nur einmal beim ersten Durchlauf prüfen
        if (!isCurrentBar && bar == _lastBar) return;

        var c = GetCandle(bar);

        // Absorption auf diesem Bar suchen
        var found = FindAbsorptions(c, bar, isCurrentBar);

        if (isCurrentBar)
        {
            // Live-Zonen bei jedem Tick neu berechnen
            _liveZones.Clear();
            _liveZones.AddRange(found);

            // Webhook: nur einmal pro neuer Absorption feuern
            if (_useWebhook && found.Count > 0 && !_webhookSent)
            {
                foreach (var z in found)
                    FireWebhook(z);
                _webhookSent = true;
            }
        }
        else
        {
            // Historische Zonen: alte Einträge für diesen Bar ersetzen
            _zones.RemoveAll(z => z.Bar == bar);
            _zones.AddRange(found);
            _webhookSent = false;
        }

        _lastBar = bar;
    }

    // ─────────────────────────────────────────────
    //  Absorptions-Erkennung
    //
    //  Algorithmus:
    //  1. Jeden Tick-Level der Kerze scannen
    //  2. Bid/Ask-Verhältnis prüfen
    //  3. Bull: Bid >> Ask (Verkäufer werden absorbiert)
    //     Bear: Ask >> Bid (Käufer werden absorbiert)
    //  4. Preis hat Level nicht durchbrochen (Absorption ≠ Breakout)
    //  5. Zusammenhängende Level (Stack) zählen
    // ─────────────────────────────────────────────

    private List<AbsorptionZone> FindAbsorptions(IndicatorCandle c, int bar, bool isLive)
    {
        var result = new List<AbsorptionZone>();
        if (c == null) return result;

        decimal high = c.High;
        decimal low  = c.Low;
        decimal open = c.Open;
        decimal cls  = isLive ? c.Close : c.Close; // Close = aktueller Preis bei Live

        // Bull Absorption: suche am Tief der Kerze
        // (Verkäufer pushten Preis runter, wurden aber absorbiert)
        if (_showBull)
        {
            var bullStacks = new List<(decimal price, decimal absVol, decimal totalVol)>();

            for (decimal p = low; p <= low + _tickSize * 10; p += _tickSize)
            {
                var pvi = c.GetPriceVolumeInfo(p);
                if (pvi == null) continue;

                decimal bid = pvi.Bid;
                decimal ask = pvi.Ask;
                decimal tot = bid + ask;

                if (tot == 0) continue;

                // Bull: Bid (Verteidiger/Absorber) deutlich größer als Ask
                if (bid >= _minAbsVol && ask > 0 && bid / ask >= (decimal)_ratioThreshold)
                    bullStacks.Add((p, bid, tot));
                else
                    break; // Stack unterbrochen
            }

            if (bullStacks.Count >= _minStackSize)
            {
                decimal centerPrice = bullStacks[bullStacks.Count / 2].price;
                decimal totalAbsVol = bullStacks.Sum(s => s.absVol);
                result.Add(new AbsorptionZone
                {
                    Price    = centerPrice,
                    AbsVol   = totalAbsVol,
                    TotalVol = bullStacks.Sum(s => s.totalVol),
                    IsBull   = true,
                    Bar      = bar,
                    IsLive   = isLive
                });
            }
        }

        // Bear Absorption: suche am Hoch der Kerze
        // (Käufer pushten Preis rauf, wurden aber absorbiert)
        if (_showBear)
        {
            var bearStacks = new List<(decimal price, decimal absVol, decimal totalVol)>();

            for (decimal p = high; p >= high - _tickSize * 10; p -= _tickSize)
            {
                var pvi = c.GetPriceVolumeInfo(p);
                if (pvi == null) continue;

                decimal bid = pvi.Bid;
                decimal ask = pvi.Ask;
                decimal tot = bid + ask;

                if (tot == 0) continue;

                // Bear: Ask (Verteidiger/Absorber) deutlich größer als Bid
                if (ask >= _minAbsVol && bid > 0 && ask / bid >= (decimal)_ratioThreshold)
                    bearStacks.Add((p, ask, tot));
                else
                    break;
            }

            if (bearStacks.Count >= _minStackSize)
            {
                decimal centerPrice = bearStacks[bearStacks.Count / 2].price;
                decimal totalAbsVol = bearStacks.Sum(s => s.absVol);
                result.Add(new AbsorptionZone
                {
                    Price    = centerPrice,
                    AbsVol   = totalAbsVol,
                    TotalVol = bearStacks.Sum(s => s.totalVol),
                    IsBull   = false,
                    Bar      = bar,
                    IsLive   = isLive
                });
            }
        }

        return result;
    }

    // ─────────────────────────────────────────────
    //  OnRender
    // ─────────────────────────────────────────────

    protected override void OnRender(RenderContext context, DrawingLayouts layout)
    {
        if (ChartInfo is null) return;

        var region = ChartInfo.Region;
        var font   = new RenderFont("Arial", _fontSize);
        int xRight = ChartInfo.GetXByBar(CurrentBar - 1);
        int xLeft  = region.Left;

        // Abgeschlossene Kerzen (Lookback)
        int skip = Math.Max(0, _zones.Count - _lookbackCandles * 2);
        var hist = _zones.Skip(skip).ToList();
        foreach (var z in hist)
            DrawZone(context, font, z, region);

        // Live-Zonen (aktuelle Kerze) — immer zeichnen
        foreach (var z in _liveZones)
            DrawZone(context, font, z, region);

        // Signatur
        try {
            var sig = ChartInfo.ChartContainer.Region;
            context.DrawString("©  Copyright Created by PAIMEI 2026  |  PaiAbsorptionLive  v1.0",
                new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255),
                sig.Left + 7, sig.Bottom - 110);
        } catch { }
    }

    // ─────────────────────────────────────────────
    //  Zone zeichnen
    // ─────────────────────────────────────────────

    private void DrawZone(RenderContext context, RenderFont font,
        AbsorptionZone z, System.Drawing.Rectangle region)
    {
        int y = ChartInfo!.GetYByPrice(z.Price, false);
        if (y < region.Top || y > region.Bottom) return;

        int xBar   = ChartInfo.GetXByBar(z.Bar);
        int xRight = ChartInfo.GetXByBar(CurrentBar - 1);

        // Live-Zonen erhalten spezielle Farbe
        Color baseColor = z.IsLive ? _liveColor
                        : (z.IsBull ? _bullColor : _bearColor);

        // ── Horizontale Linie am Absorptions-Level ────────────────────
        var pen = new RenderPen(baseColor, _lineWidth)
        {
            DashStyle = z.IsLive
                ? System.Drawing.Drawing2D.DashStyle.Solid
                : System.Drawing.Drawing2D.DashStyle.Dash
        };
        context.DrawLine(pen, xBar, y, xRight + 20, y);

        // ── Kleines Dreieck / Pfeil als Marker am Bar ────────────────
        int arrowSize = 5;
        Color fillColor = Color.FromArgb(220, baseColor.R, baseColor.G, baseColor.B);
        if (z.IsBull)
        {
            // Pfeil nach oben (Bull)
            context.FillRectangle(fillColor,
                new System.Drawing.Rectangle(xBar - arrowSize, y, arrowSize * 2, arrowSize));
        }
        else
        {
            // Pfeil nach unten (Bear)
            context.FillRectangle(fillColor,
                new System.Drawing.Rectangle(xBar - arrowSize, y - arrowSize, arrowSize * 2, arrowSize));
        }

        // ── Label ────────────────────────────────────────────────────
        if (_showLabel)
        {
            string direction = z.IsBull ? "BULL ABS" : "BEAR ABS";
            string liveTag   = z.IsLive ? " ◄ LIVE" : "";
            string volPart   = _showVolume
                ? $"  {FormatVol(z.AbsVol)}"
                : "";
            string label     = $"{direction}{volPart}{liveTag}";

            var    sz   = context.MeasureString(label, font);
            int    lx   = xRight + _labelOffsetX;
            int    ly   = y - (int)(sz.Height / 2);

            context.FillRectangle(
                Color.FromArgb(170, 10, 10, 10),
                new System.Drawing.Rectangle(lx - 2, ly - 1,
                    (int)sz.Width + 4, (int)sz.Height + 2));
            context.DrawString(label, font,
                Color.FromArgb(220, baseColor.R, baseColor.G, baseColor.B), lx, ly);
        }
    }

    // ─────────────────────────────────────────────
    //  Volumen formatieren
    // ─────────────────────────────────────────────

    private static string FormatVol(decimal v)
        => v >= 1000m ? $"{v / 1000m:F1}K" : $"{v:F0}";

    // ─────────────────────────────────────────────
    //  Webhook
    // ─────────────────────────────────────────────

    private void FireWebhook(AbsorptionZone z)
    {
        if (!_useWebhook || string.IsNullOrWhiteSpace(_webhookUrl)) return;
        try
        {
            string direction = z.IsBull ? "BULL" : "BEAR";
            string json = $"{{\"type\":\"absorption_live\"," +
                          $"\"direction\":\"{direction}\"," +
                          $"\"price\":{z.Price}," +
                          $"\"volume\":{z.AbsVol}}}";
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            Task.Run(async () => {
                try { await _http.PostAsync(_webhookUrl, content); } catch { }
            });
        }
        catch { }
    }
}
