// ============================================================
//  WyckoffSignals — ATAS Indikator
//
//  Erkennt klassische Wyckoff-Muster:
//  • Spring         — falscher Ausbruch unter N-Bar-Tief → bullish
//  • Upthrust       — falscher Ausbruch über N-Bar-Hoch  → bearish
//  • Selling Climax — große rote Kerze + Volumen-Spike   → bullish
//  • Buying Climax  — große grüne Kerze + Volumen-Spike  → bearish
//  • Sign of Strength — echter Ausbruch über Hoch + Vol  → bullish
//  • Sign of Weakness — echter Ausbruch unter Tief + Vol → bearish
//
//  Version : 2.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;
using MediaColor = System.Windows.Media.Color;

namespace ATAS.Indicators.Custom
{
    [DisplayName("Wyckoff Signals")]
    [Description("Spring, Upthrust, Climax und Sign of Strength/Weakness nach Wyckoff")]
    [Category("PaiMei")]
    public class WyckoffSignals : Indicator
    {
        private static readonly HttpClient _http = new HttpClient
            { Timeout = TimeSpan.FromSeconds(5) };

        // ════════════════════════════════════════════════════
        //  SIGNAL-TYP ENUM
        // ════════════════════════════════════════════════════

        private enum SignalType
        {
            Spring, Upthrust,
            SellingClimax, BuyingClimax,
            SignOfStrength, SignOfWeakness
        }

        // ════════════════════════════════════════════════════
        //  1. SPRING
        // ════════════════════════════════════════════════════

        private bool  _showSpring      = true;
        private int   _springLookback  = 20;
        private int   _springMinTicks  = 1;
        private bool  _springVolume    = false;
        private Color _springColor     = Color.FromArgb(255,  50, 220, 100);

        [Display(Name = "Spring anzeigen",         GroupName = "1. Spring (Bullish)",   Order = 1)]
        public bool ShowSpring { get => _showSpring; set { _showSpring = value; RecalculateValues(); } }
        [Display(Name = "Lookback (Bars)",         GroupName = "1. Spring (Bullish)",   Order = 2)] [Range(2,200)]
        public int SpringLookback { get => _springLookback; set { _springLookback = value; RecalculateValues(); } }
        [Display(Name = "Min. Ausbruch (Ticks)",   GroupName = "1. Spring (Bullish)",   Order = 3)] [Range(1,100)]
        public int SpringMinTicks { get => _springMinTicks; set { _springMinTicks = value; RecalculateValues(); } }
        [Display(Name = "Volumen-Bestätigung",     GroupName = "1. Spring (Bullish)",   Order = 4)]
        public bool SpringVolume { get => _springVolume; set { _springVolume = value; RecalculateValues(); } }
        [Display(Name = "Signal-Farbe",            GroupName = "1. Spring (Bullish)",   Order = 5)]
        public Color SpringColor { get => _springColor; set { _springColor = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  2. UPTHRUST
        // ════════════════════════════════════════════════════

        private bool  _showUpthrust     = true;
        private int   _upthrustLookback = 20;
        private int   _upthrustMinTicks = 1;
        private bool  _upthrustVolume   = false;
        private Color _upthrustColor    = Color.FromArgb(255, 220,  50,  80);

        [Display(Name = "Upthrust anzeigen",       GroupName = "2. Upthrust (Bearish)", Order = 1)]
        public bool ShowUpthrust { get => _showUpthrust; set { _showUpthrust = value; RecalculateValues(); } }
        [Display(Name = "Lookback (Bars)",         GroupName = "2. Upthrust (Bearish)", Order = 2)] [Range(2,200)]
        public int UpthrustLookback { get => _upthrustLookback; set { _upthrustLookback = value; RecalculateValues(); } }
        [Display(Name = "Min. Ausbruch (Ticks)",   GroupName = "2. Upthrust (Bearish)", Order = 3)] [Range(1,100)]
        public int UpthrustMinTicks { get => _upthrustMinTicks; set { _upthrustMinTicks = value; RecalculateValues(); } }
        [Display(Name = "Volumen-Bestätigung",     GroupName = "2. Upthrust (Bearish)", Order = 4)]
        public bool UpthrustVolume { get => _upthrustVolume; set { _upthrustVolume = value; RecalculateValues(); } }
        [Display(Name = "Signal-Farbe",            GroupName = "2. Upthrust (Bearish)", Order = 5)]
        public Color UpthrustColor { get => _upthrustColor; set { _upthrustColor = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  3. SELLING CLIMAX (SC) — bullish
        // ════════════════════════════════════════════════════

        private bool  _showSC        = false;
        private float _scSpreadMult  = 2.0f;   // Kerzenspanne > Ø × Mult
        private float _scVolMult     = 1.5f;   // Volumen > Ø × Mult
        private Color _scColor       = Color.FromArgb(255,   0, 200, 255);  // Cyan

        [Display(Name = "Selling Climax anzeigen", GroupName = "3. Selling Climax (SC/Bullish)", Order = 1)]
        public bool ShowSC { get => _showSC; set { _showSC = value; RecalculateValues(); } }
        [Display(Name = "Kerzenspanne × Faktor",   GroupName = "3. Selling Climax (SC/Bullish)", Order = 2)] [Range(1f,10f)]
        public float ScSpreadMult { get => _scSpreadMult; set { _scSpreadMult = value; RecalculateValues(); } }
        [Display(Name = "Volumen × Faktor",        GroupName = "3. Selling Climax (SC/Bullish)", Order = 3)] [Range(1f,10f)]
        public float ScVolMult { get => _scVolMult; set { _scVolMult = value; RecalculateValues(); } }
        [Display(Name = "Signal-Farbe",            GroupName = "3. Selling Climax (SC/Bullish)", Order = 4)]
        public Color ScColor { get => _scColor; set { _scColor = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  4. BUYING CLIMAX (BC) — bearish
        // ════════════════════════════════════════════════════

        private bool  _showBC        = false;
        private float _bcSpreadMult  = 2.0f;
        private float _bcVolMult     = 1.5f;
        private Color _bcColor       = Color.FromArgb(255, 255, 165,   0);  // Orange

        [Display(Name = "Buying Climax anzeigen",  GroupName = "4. Buying Climax (BC/Bearish)",  Order = 1)]
        public bool ShowBC { get => _showBC; set { _showBC = value; RecalculateValues(); } }
        [Display(Name = "Kerzenspanne × Faktor",   GroupName = "4. Buying Climax (BC/Bearish)",  Order = 2)] [Range(1f,10f)]
        public float BcSpreadMult { get => _bcSpreadMult; set { _bcSpreadMult = value; RecalculateValues(); } }
        [Display(Name = "Volumen × Faktor",        GroupName = "4. Buying Climax (BC/Bearish)",  Order = 3)] [Range(1f,10f)]
        public float BcVolMult { get => _bcVolMult; set { _bcVolMult = value; RecalculateValues(); } }
        [Display(Name = "Signal-Farbe",            GroupName = "4. Buying Climax (BC/Bearish)",  Order = 4)]
        public Color BcColor { get => _bcColor; set { _bcColor = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  5. SIGN OF STRENGTH (SOS) — bullish
        // ════════════════════════════════════════════════════

        private bool  _showSOS       = false;
        private int   _sosLookback   = 20;
        private float _sosVolMult    = 1.5f;
        private Color _sosColor      = Color.FromArgb(255, 255, 255,   0);  // Gelb

        [Display(Name = "Sign of Strength anzeigen", GroupName = "5. Sign of Strength (SOS)",   Order = 1)]
        public bool ShowSOS { get => _showSOS; set { _showSOS = value; RecalculateValues(); } }
        [Display(Name = "Lookback (Bars)",           GroupName = "5. Sign of Strength (SOS)",   Order = 2)] [Range(2,200)]
        public int SosLookback { get => _sosLookback; set { _sosLookback = value; RecalculateValues(); } }
        [Display(Name = "Volumen × Faktor",          GroupName = "5. Sign of Strength (SOS)",   Order = 3)] [Range(1f,10f)]
        public float SosVolMult { get => _sosVolMult; set { _sosVolMult = value; RecalculateValues(); } }
        [Display(Name = "Signal-Farbe",              GroupName = "5. Sign of Strength (SOS)",   Order = 4)]
        public Color SosColor { get => _sosColor; set { _sosColor = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  6. SIGN OF WEAKNESS (SOW) — bearish
        // ════════════════════════════════════════════════════

        private bool  _showSOW       = false;
        private int   _sowLookback   = 20;
        private float _sowVolMult    = 1.5f;
        private Color _sowColor      = Color.FromArgb(255, 255,  80, 255);  // Magenta

        [Display(Name = "Sign of Weakness anzeigen", GroupName = "6. Sign of Weakness (SOW)",   Order = 1)]
        public bool ShowSOW { get => _showSOW; set { _showSOW = value; RecalculateValues(); } }
        [Display(Name = "Lookback (Bars)",           GroupName = "6. Sign of Weakness (SOW)",   Order = 2)] [Range(2,200)]
        public int SowLookback { get => _sowLookback; set { _sowLookback = value; RecalculateValues(); } }
        [Display(Name = "Volumen × Faktor",          GroupName = "6. Sign of Weakness (SOW)",   Order = 3)] [Range(1f,10f)]
        public float SowVolMult { get => _sowVolMult; set { _sowVolMult = value; RecalculateValues(); } }
        [Display(Name = "Signal-Farbe",              GroupName = "6. Sign of Weakness (SOW)",   Order = 4)]
        public Color SowColor { get => _sowColor; set { _sowColor = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  VOLUMEN-FILTER (gemeinsam)
        // ════════════════════════════════════════════════════

        private int _volLookback = 20;

        [Display(Name = "Volumen Lookback (Bars)", GroupName = "7. Volumen-Filter", Order = 1)] [Range(5,100)]
        public int VolLookback { get => _volLookback; set { _volLookback = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  LABELS / KERZENFARBE / WEBHOOK
        // ════════════════════════════════════════════════════

        private bool  _showLabels  = true;
        private bool  _showText    = true;
        private float _labelSize   = 9f;
        private bool  _colorCandles = true;
        private bool  _useWebhook  = false;
        private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/wyckoffsignals";

        [Display(Name = "Labels anzeigen",         GroupName = "8. Labels",   Order = 1)]
        public bool ShowLabels { get => _showLabels; set { _showLabels = value; RedrawChart(); } }
        [Display(Name = "Text anzeigen",           GroupName = "8. Labels",   Order = 2)]
        public bool ShowText { get => _showText; set { _showText = value; RedrawChart(); } }
        [Display(Name = "Schriftgröße",            GroupName = "8. Labels",   Order = 3)] [Range(6f,16f)]
        public float LabelSize { get => _labelSize; set { _labelSize = value; RedrawChart(); } }

        [Display(Name = "Signal-Kerze einfärben",  GroupName = "9. Kerzenfarbe", Order = 1)]
        public bool ColorCandles { get => _colorCandles; set { _colorCandles = value; RecalculateValues(); } }

        [Display(Name = "Webhook aktiv?",          GroupName = "10. Webhook", Order = 1)]
        public bool UseWebhook { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }
        [Display(Name = "Webhook URL",             GroupName = "10. Webhook", Order = 2)]
        public string WebhookUrl { get => _webhookUrl; set { _webhookUrl = value; } }

        // ════════════════════════════════════════════════════
        //  DATA SERIES + INTERNER TYP
        // ════════════════════════════════════════════════════

        private readonly PaintbarsDataSeries _paintBars;

        private class WyckoffSignal
        {
            public int        Bar;
            public SignalType Type;
            public decimal    Price;     // Low bei bullish, High bei bearish
        }

        private readonly List<WyckoffSignal> _signals = new List<WyckoffSignal>();
        private int _lastWebhookBar = -1;

        // Verhindert Mehrfach-Signale auf demselben Bar (Tick-Aufrufe)
        private int _lastSpringBar   = -1;
        private int _lastUpthrustBar = -1;
        private int _lastScBar       = -1;
        private int _lastBcBar       = -1;
        private int _lastSosBar      = -1;
        private int _lastSowBar      = -1;

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public WyckoffSignals() : base(true)
        {
            DenyToChangePanel   = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);

            _paintBars = new PaintbarsDataSeries("PaintBars", "Wyckoff Candles")
                { IsHidden = true };

            DataSeries[0] = _paintBars;
        }

        // ════════════════════════════════════════════════════
        //  Hilfsmethoden
        // ════════════════════════════════════════════════════

        private static MediaColor ToWpf(Color c) =>
            MediaColor.FromArgb(c.A, c.R, c.G, c.B);

        private Color ColorForType(SignalType t)
        {
            switch (t)
            {
                case SignalType.Spring:        return _springColor;
                case SignalType.Upthrust:      return _upthrustColor;
                case SignalType.SellingClimax: return _scColor;
                case SignalType.BuyingClimax:  return _bcColor;
                case SignalType.SignOfStrength: return _sosColor;
                default:                       return _sowColor;
            }
        }

        private string LabelForType(SignalType t)
        {
            switch (t)
            {
                case SignalType.Spring:        return "Spring";
                case SignalType.Upthrust:      return "Upthrust";
                case SignalType.SellingClimax: return "SC";
                case SignalType.BuyingClimax:  return "BC";
                case SignalType.SignOfStrength: return "SOS";
                default:                       return "SOW";
            }
        }

        private bool IsBullish(SignalType t) =>
            t == SignalType.Spring || t == SignalType.SellingClimax || t == SignalType.SignOfStrength;

        private void AddSignal(int bar, SignalType type, decimal price, Color col)
        {
            _signals.Add(new WyckoffSignal { Bar = bar, Type = type, Price = price });
            if (_colorCandles)
                _paintBars[bar] = ToWpf(col);
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _signals.Clear();
                _lastSpringBar = -1; _lastUpthrustBar = -1;
                _lastScBar = -1;     _lastBcBar = -1;
                _lastSosBar = -1;    _lastSowBar = -1;
                return;
            }

            int maxLookback = Math.Max(_springLookback,
                              Math.Max(_upthrustLookback,
                              Math.Max(_sosLookback, _sowLookback)));
            if (bar < maxLookback + 1) return;

            var     candle = GetCandle(bar);
            decimal tick   = InstrumentInfo?.TickSize ?? 0.25m;

            // ── Durchschnitts-Volumen und -Spread ─────────────────────────
            decimal avgVol = 0m, avgSpread = 0m;
            for (int i = 1; i <= _volLookback && bar - i >= 0; i++)
            {
                var c = GetCandle(bar - i);
                avgVol    += c.Volume;
                avgSpread += c.High - c.Low;
            }
            avgVol    /= _volLookback;
            avgSpread /= _volLookback;

            decimal spread = candle.High - candle.Low;

            // ── N-Bar Hoch/Tief (gemeinsam berechnet) ─────────────────────
            int refBars = Math.Max(_springLookback,
                          Math.Max(_upthrustLookback,
                          Math.Max(_sosLookback, _sowLookback)));

            decimal refHigh = decimal.MinValue, refLow = decimal.MaxValue;
            for (int i = 1; i <= refBars && bar - i >= 0; i++)
            {
                var c = GetCandle(bar - i);
                if (c.High > refHigh) refHigh = c.High;
                if (c.Low  < refLow)  refLow  = c.Low;
            }

            // ── 1. SPRING ─────────────────────────────────────────────────
            if (_showSpring)
            {
                decimal rl = decimal.MaxValue;
                for (int i = 1; i <= _springLookback && bar-i>=0; i++)
                    if (GetCandle(bar-i).Low < rl) rl = GetCandle(bar-i).Low;

                bool volOk = !_springVolume || candle.Volume > avgVol;
                if (candle.Low < rl - tick * _springMinTicks
                    && candle.Close > rl && volOk
                    && _lastSpringBar != bar)
                {
                    _lastSpringBar = bar;
                    AddSignal(bar, SignalType.Spring, candle.Low, _springColor);
                    TryWebhook(bar, "spring", candle.Low, rl, candle.High, candle.Low, candle.Close);
                }
            }

            // ── 2. UPTHRUST ───────────────────────────────────────────────
            if (_showUpthrust)
            {
                decimal rh = decimal.MinValue;
                for (int i = 1; i <= _upthrustLookback && bar-i>=0; i++)
                    if (GetCandle(bar-i).High > rh) rh = GetCandle(bar-i).High;

                bool volOk = !_upthrustVolume || candle.Volume > avgVol;
                if (candle.High > rh + tick * _upthrustMinTicks
                    && candle.Close < rh && volOk
                    && _lastUpthrustBar != bar)
                {
                    _lastUpthrustBar = bar;
                    AddSignal(bar, SignalType.Upthrust, candle.High, _upthrustColor);
                    TryWebhook(bar, "upthrust", candle.High, rh, candle.High, candle.Low, candle.Close);
                }
            }

            // ── 3. SELLING CLIMAX (SC) — große rote Kerze + Vol-Spike ─────
            // Kerze bearish, Spread > Ø × Mult, Vol > Ø × Mult
            // Close im unteren Drittel (Erschöpfungs-Wick nach oben möglich)
            if (_showSC)
            {
                bool bigSpread  = spread > avgSpread * (decimal)_scSpreadMult;
                bool volSpike   = candle.Volume > avgVol * (decimal)_scVolMult;
                bool bearCandle = candle.Close < candle.Open;

                if (bigSpread && volSpike && bearCandle
                    && _lastScBar != bar)
                {
                    _lastScBar = bar;
                    AddSignal(bar, SignalType.SellingClimax, candle.Low, _scColor);
                    TryWebhook(bar, "selling_climax", candle.Low, 0, candle.High, candle.Low, candle.Close);
                }
            }

            // ── 4. BUYING CLIMAX (BC) — große grüne Kerze + Vol-Spike ─────
            if (_showBC)
            {
                bool bigSpread  = spread > avgSpread * (decimal)_bcSpreadMult;
                bool volSpike   = candle.Volume > avgVol * (decimal)_bcVolMult;
                bool bullCandle = candle.Close > candle.Open;

                if (bigSpread && volSpike && bullCandle
                    && _lastBcBar != bar)
                {
                    _lastBcBar = bar;
                    AddSignal(bar, SignalType.BuyingClimax, candle.High, _bcColor);
                    TryWebhook(bar, "buying_climax", candle.High, 0, candle.High, candle.Low, candle.Close);
                }
            }

            // ── 5. SIGN OF STRENGTH (SOS) ─────────────────────────────────
            // Echter Ausbruch über N-Bar-Hoch, Close über Hoch, Vol-Bestätigung
            if (_showSOS)
            {
                decimal rh = decimal.MinValue;
                for (int i = 1; i <= _sosLookback && bar-i>=0; i++)
                    if (GetCandle(bar-i).High > rh) rh = GetCandle(bar-i).High;

                bool realBreak = candle.Close > rh;        // schließt über Hoch
                bool volOk     = candle.Volume > avgVol * (decimal)_sosVolMult;
                bool bullBar   = candle.Close > candle.Open;

                if (realBreak && volOk && bullBar
                    && _lastSosBar != bar)
                {
                    _lastSosBar = bar;
                    AddSignal(bar, SignalType.SignOfStrength, candle.Low, _sosColor);
                    TryWebhook(bar, "sos", candle.High, rh, candle.High, candle.Low, candle.Close);
                }
            }

            // ── 6. SIGN OF WEAKNESS (SOW) ─────────────────────────────────
            // Echter Ausbruch unter N-Bar-Tief, Close unter Tief, Vol-Bestätigung
            if (_showSOW)
            {
                decimal rl = decimal.MaxValue;
                for (int i = 1; i <= _sowLookback && bar-i>=0; i++)
                    if (GetCandle(bar-i).Low < rl) rl = GetCandle(bar-i).Low;

                bool realBreak = candle.Close < rl;
                bool volOk     = candle.Volume > avgVol * (decimal)_sowVolMult;
                bool bearBar   = candle.Close < candle.Open;

                if (realBreak && volOk && bearBar
                    && _lastSowBar != bar)
                {
                    _lastSowBar = bar;
                    AddSignal(bar, SignalType.SignOfWeakness, candle.High, _sowColor);
                    TryWebhook(bar, "sow", candle.Low, rl, candle.High, candle.Low, candle.Close);
                }
            }
        }

        private void TryWebhook(int bar, string eventName, decimal signalPrice,
                                 decimal refLevel, decimal high, decimal low, decimal close)
        {
            if (!_useWebhook || bar != CurrentBar || bar == _lastWebhookBar) return;
            _lastWebhookBar = bar;
            _ = SendWebhookAsync(eventName, signalPrice, refLevel, high, low, close);
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || _signals.Count == 0) return;
            if (layout != DrawingLayouts.Historical) return;
            if (!_showLabels) return;

            var region = ChartInfo.Region;
            var font   = new RenderFont("Arial", _labelSize);

            foreach (var sig in _signals)
            {
                int x = ChartInfo.GetXByBar(sig.Bar);
                if (x < region.Left || x > region.Right) continue;

                var    candle  = GetCandle(sig.Bar);
                Color  col     = ColorForType(sig.Type);
                bool   bullish = IsBullish(sig.Type);
                string arrow   = bullish ? "▲" : "▼";
                string txt     = _showText ? LabelForType(sig.Type) : "";
                string label   = txt.Length > 0 ? $"{arrow} {txt}" : arrow;
                var    sz      = context.MeasureString(label, font);

                int y = bullish
                    ? ChartInfo.GetYByPrice(candle.Low,  false) + 4
                    : ChartInfo.GetYByPrice(candle.High, false) - (int)sz.Height - 4;

                context.DrawString(label, font, col, x - (int)(sz.Width / 2), y);
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig2 = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Wyckoff Signals  v2.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig2.Left + 7, sig2.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Wyckoff Signals  v2.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        // ════════════════════════════════════════════════════
        //  Webhook
        // ════════════════════════════════════════════════════

        private async Task SendWebhookAsync(
            string eventType, decimal signalPrice, decimal refLevel,
            decimal high, decimal low, decimal close)
        {
            try
            {
                var ic = System.Globalization.CultureInfo.InvariantCulture;
                string json = "{"
                    + $"\"indicator\":\"WyckoffSignals\",\"version\":\"2.0\","
                    + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                    + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                    + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                    + $"\"event\":\"{eventType}\","
                    + $"\"signalPrice\":{signalPrice.ToString("F2", ic)},"
                    + $"\"refLevel\":{refLevel.ToString("F2",   ic)},"
                    + $"\"high\":{high.ToString("F2",  ic)},"
                    + $"\"low\":{low.ToString("F2",   ic)},"
                    + $"\"close\":{close.ToString("F2", ic)}"
                    + "}";

                await _http.PostAsync(_webhookUrl,
                    new StringContent(json, Encoding.UTF8, "application/json"))
                    .ConfigureAwait(false);
            }
            catch { }
        }
    }
}
