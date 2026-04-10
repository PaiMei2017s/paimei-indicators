using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using ATAS.DataFeedsCore;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace PaiMeiIndicators
{
    [DisplayName("Isolated POC MTF")]
    [Description("Zeigt isolierte (naked/virgin) POCs aus M5/M15/M30/H1 als horizontale Rays. Autotrader optional. v1.7")]
    public class IsolatedPocMtf : Indicator
    {
        // ─── DATENSTRUKTUREN ─────────────────────────────────────────────────────

        private class PocLevel
        {
            public decimal Price    { get; set; }
            public int     BarIndex { get; set; }
            public string  TfLabel  { get; set; }
            public bool    IsActive { get; set; } = true;
        }

        private class TfPeriod
        {
            public DateTime                    Start     { get; set; }
            public int                         StartBar  { get; set; }
            public Dictionary<decimal,decimal> VolumeMap { get; set; } = new();
        }

        // ─── ① ZEITRAHMEN ────────────────────────────────────────────────────────

        [Display(Name = "M1 aktiv",  GroupName = "① Zeitrahmen", Order = 1,
                 Description = "Chart-TF muss kleiner als M1 sein (z.B. Tick/Renko)")]
        public bool M1Aktiv  { get => _m1Aktiv;  set { _m1Aktiv  = value; RecalculateValues(); } }
        private bool _m1Aktiv = false;

        [Display(Name = "M5 aktiv",  GroupName = "① Zeitrahmen", Order = 2)]
        public bool M5Aktiv  { get => _m5Aktiv;  set { _m5Aktiv  = value; RecalculateValues(); } }
        private bool _m5Aktiv = true;

        [Display(Name = "M15 aktiv", GroupName = "① Zeitrahmen", Order = 3)]
        public bool M15Aktiv { get => _m15Aktiv; set { _m15Aktiv = value; RecalculateValues(); } }
        private bool _m15Aktiv = true;

        [Display(Name = "M30 aktiv", GroupName = "① Zeitrahmen", Order = 4)]
        public bool M30Aktiv { get => _m30Aktiv; set { _m30Aktiv = value; RecalculateValues(); } }
        private bool _m30Aktiv = true;

        [Display(Name = "H1 aktiv",  GroupName = "① Zeitrahmen", Order = 5)]
        public bool H1Aktiv  { get => _h1Aktiv;  set { _h1Aktiv  = value; RecalculateValues(); } }
        private bool _h1Aktiv = true;

        // ─── ② FARBEN ────────────────────────────────────────────────────────────

        [Display(Name = "M1 Farbe",  GroupName = "② Farben", Order = 1)]
        public Color M1Farbe  { get; set; } = Color.DimGray;

        [Display(Name = "M5 Farbe",  GroupName = "② Farben", Order = 2)]
        public Color M5Farbe  { get; set; } = Color.Cyan;

        [Display(Name = "M15 Farbe", GroupName = "② Farben", Order = 3)]
        public Color M15Farbe { get; set; } = Color.DodgerBlue;

        [Display(Name = "M30 Farbe", GroupName = "② Farben", Order = 4)]
        public Color M30Farbe { get; set; } = Color.Orange;

        [Display(Name = "H1 Farbe",  GroupName = "② Farben", Order = 5)]
        public Color H1Farbe  { get; set; } = Color.Magenta;

        // ─── ③ SETUP ─────────────────────────────────────────────────────────────

        [Display(Name = "Tick-Größe", GroupName = "③ Setup", Order = 1)]
        public decimal TickGroesse { get; set; } = 0.25m;

        [Display(Name = "Touch-Toleranz (Ticks)", GroupName = "③ Setup", Order = 2,
                 Description = "Wie viele Ticks Abstand gilt noch als 'berührt' → POC wird deaktiviert")]
        [Range(0, 20)]
        public int TouchToleranzTicks { get => _touchTol; set { _touchTol = value; RecalculateValues(); } }
        private int _touchTol = 1;

        [Display(Name = "Linienbreite", GroupName = "③ Setup", Order = 3)]
        [Range(1, 5)]
        public int Linienbreite { get; set; } = 1;

        [Display(Name = "Gestrichelt", GroupName = "③ Setup", Order = 4)]
        public bool Gestrichelt { get; set; } = true;

        [Display(Name = "Label anzeigen", GroupName = "③ Setup", Order = 5)]
        public bool LabelAn { get; set; } = true;

        [Display(Name = "Label Schriftgröße", GroupName = "③ Setup", Order = 5)]
        [Range(6, 20)]
        public int LabelFontSize { get; set; } = 9;

        [Display(Name = "Label Abstand von rechts (px)", GroupName = "③ Setup", Order = 6,
                 Description = "Abstand des Labels von der rechten Kante / Preisachse in Pixeln")]
        [Range(0, 500)]
        public int LabelOffsetRechts { get; set; } = 80;

        [Display(Name = "Max. aktive Levels pro TF", GroupName = "③ Setup", Order = 7)]
        [Range(5, 100)]
        public int MaxLevelsProTf { get => _maxLevels; set { _maxLevels = value; RecalculateValues(); } }
        private int _maxLevels = 20;

        // ─── ④ AUTO-TRADING ──────────────────────────────────────────────────────

        [Display(Name = "Auto-Trading aktiv", GroupName = "④ Auto-Trading", Order = 1)]
        public bool AutoTradingEnabled { get; set; } = false;

        [Display(Name = "Long aktiv", GroupName = "④ Auto-Trading", Order = 2)]
        public bool LongAktiv { get; set; } = true;

        [Display(Name = "Short aktiv", GroupName = "④ Auto-Trading", Order = 3)]
        public bool ShortAktiv { get; set; } = true;

        [Display(Name = "Kontraktanzahl", GroupName = "④ Auto-Trading", Order = 4)]
        [Range(1, 100)]
        public int Contracts { get; set; } = 1;

        [Display(Name = "Entry-Toleranz (Ticks)", GroupName = "④ Auto-Trading", Order = 5)]
        [Range(1, 50)]
        public int EntryToleranzTicks { get; set; } = 3;

        [Display(Name = "SL (Ticks vom Entry)", GroupName = "④ Auto-Trading", Order = 6)]
        [Range(1, 9999)]
        public int SlTicks { get; set; } = 20;

        [Display(Name = "TP (Ticks vom Entry)", GroupName = "④ Auto-Trading", Order = 7)]
        [Range(1, 9999)]
        public int TpTicks { get; set; } = 40;

        // ─── ⑤ HUD ───────────────────────────────────────────────────────────────

        [Display(Name = "HUD anzeigen", GroupName = "⑤ HUD", Order = 1)]
        public bool HudAn { get; set; } = true;

        [Display(Name = "HUD Position", GroupName = "⑤ HUD", Order = 2)]
        public HudPos HudPosition { get; set; } = HudPos.UntenLinks;

        [Display(Name = "HUD Offset X (px)", GroupName = "⑤ HUD", Order = 3,
                 Description = "Feinpositionierung horizontal — negative Werte möglich")]
        [Range(-2000, 2000)]
        public int HudOffsetX { get; set; } = 10;

        [Display(Name = "HUD Offset Y (px)", GroupName = "⑤ HUD", Order = 4,
                 Description = "Feinpositionierung vertikal — negative Werte möglich")]
        [Range(-2000, 2000)]
        public int HudOffsetY { get; set; } = -10;

        [Display(Name = "HUD Schriftgröße", GroupName = "⑤ HUD", Order = 5)]
        [Range(8, 20)]
        public int HudFontSize { get; set; } = 11;

        [Display(Name = "HUD Hintergrund-Alpha", GroupName = "⑤ HUD", Order = 6,
                 Description = "Transparenz des schwarzen Hintergrunds (0=unsichtbar, 255=voll)")]
        [Range(0, 255)]
        public int HudBgAlpha { get; set; } = 200;

        public enum HudPos { ObenLinks = 0, ObenRechts = 1, UntenLinks = 2, UntenRechts = 3 }

        // ─── INTERNE FELDER ──────────────────────────────────────────────────────

        private readonly List<PocLevel> _levels = new();

        private readonly Dictionary<string, TfPeriod> _currentPeriod = new()
        {
            ["M1"] = null, ["M5"] = null, ["M15"] = null, ["M30"] = null, ["H1"] = null
        };

        private readonly Dictionary<string, int> _tfMinutes = new()
        {
            ["M1"] = 1, ["M5"] = 5, ["M15"] = 15, ["M30"] = 30, ["H1"] = 60
        };

        private int    _lastSignalBar = -1;
        private int    _winCount      = 0;
        private int    _lossCount     = 0;
        private bool   _warInPos      = false;
        private string _letzterFehler = "";
        private string _letzterTyp    = "";

        // ─── CONSTRUCTOR ─────────────────────────────────────────────────────────

        public IsolatedPocMtf() : base(true)
        {
            DenyToChangePanel = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DataSeries[0].IsHidden = true;
        }

        // ─── BERECHNUNG ──────────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            // Reset bei Neuberechnung
            if (bar == 0)
            {
                _levels.Clear();
                foreach (var key in new List<string>(_currentPeriod.Keys))
                    _currentPeriod[key] = null;
                _lastSignalBar = -1;
                _winCount = 0; _lossCount = 0;
                _warInPos = false; _letzterFehler = ""; _letzterTyp = "";
            }

            var candle = GetCandle(bar);
            if (candle == null) return;

            // ① MTF-Aggregation auf JEDEM Bar
            if (M1Aktiv)  AggregateCandle(bar, candle, "M1");
            if (M5Aktiv)  AggregateCandle(bar, candle, "M5");
            if (M15Aktiv) AggregateCandle(bar, candle, "M15");
            if (M30Aktiv) AggregateCandle(bar, candle, "M30");
            if (H1Aktiv)  AggregateCandle(bar, candle, "H1");

            // ② Touch-Check: berührte POCs sofort aus der Liste entfernen
            decimal tol = TouchToleranzTicks * TickGroesse;
            _levels.RemoveAll(poc =>
                poc.BarIndex < bar &&
                candle.Low  - tol <= poc.Price &&
                candle.High + tol >= poc.Price);

            // ③ Nur auf aktuellem Bar: Position-Tracking + Auto-Trading
            if (bar != CurrentBar - 1) return;

            TrackPosition();

            if (AutoTradingEnabled && bar != _lastSignalBar)
                CheckEntry(bar, candle);
        }

        // ─── AGGREGATION ─────────────────────────────────────────────────────────

        private void AggregateCandle(int bar, IndicatorCandle candle, string tf)
        {
            DateTime t           = candle.Time;
            int      minutes     = _tfMinutes[tf];
            DateTime periodStart = GetPeriodStart(t, minutes);

            var current = _currentPeriod[tf];

            if (current != null && periodStart > current.Start)
            {
                decimal poc = CalcPoc(current.VolumeMap);
                if (poc > 0) RegisterPoc(poc, current.StartBar, tf);
                _currentPeriod[tf] = null;
                current = null;
            }

            if (current == null)
            {
                current = new TfPeriod { Start = periodStart, StartBar = bar };
                _currentPeriod[tf] = current;
            }

            // Tick-weise Volumen-Aggregation (korrekte Methode)
            decimal tick = TickGroesse > 0 ? TickGroesse : 0.25m;
            for (decimal p = candle.Low; p <= candle.High + tick * 0.001m; p += tick)
            {
                var pvi = candle.GetPriceVolumeInfo(p);
                if (pvi == null) continue;
                decimal vol = pvi.Volume > 0 ? pvi.Volume : (pvi.Ask + pvi.Bid);
                if (vol <= 0) continue;

                if (!current.VolumeMap.ContainsKey(p))
                    current.VolumeMap[p] = 0m;
                current.VolumeMap[p] += vol;
            }
        }

        private static DateTime GetPeriodStart(DateTime t, int minutes)
        {
            int totalMin  = t.Hour * 60 + t.Minute;
            int periodMin = (totalMin / minutes) * minutes;
            return new DateTime(t.Year, t.Month, t.Day,
                                periodMin / 60, periodMin % 60, 0);
        }

        private static decimal CalcPoc(Dictionary<decimal, decimal> map)
        {
            decimal maxVol = 0m, poc = 0m;
            foreach (var kv in map)
                if (kv.Value > maxVol) { maxVol = kv.Value; poc = kv.Key; }
            return poc;
        }

        // ─── LEVEL REGISTRIERUNG ─────────────────────────────────────────────────

        private void RegisterPoc(decimal poc, int barIndex, string tf)
        {
            foreach (var ex in _levels)
                if (ex.TfLabel == tf && Math.Abs(ex.Price - poc) <= TickGroesse * 0.5m)
                    return;

            _levels.Add(new PocLevel { Price = poc, BarIndex = barIndex, TfLabel = tf, IsActive = true });
            TrimLevels(tf);
        }

        private void TrimLevels(string tf)
        {
            var list = new List<PocLevel>();
            foreach (var l in _levels)
                if (l.TfLabel == tf && l.IsActive) list.Add(l);
            while (list.Count > MaxLevelsProTf)
            { _levels.Remove(list[0]); list.RemoveAt(0); }
        }

        // ─── AUTO-TRADING ────────────────────────────────────────────────────────

        private void CheckEntry(int bar, IndicatorCandle candle)
        {
            if (TradingManager?.Position?.Volume != 0) return;
            decimal entryTol = EntryToleranzTicks * TickGroesse;
            decimal close    = candle.Close;

            foreach (var poc in _levels)
            {
                if (poc.BarIndex >= bar - 1) continue;
                if (Math.Abs(close - poc.Price) > entryTol) continue;

                if (LongAktiv && close < poc.Price)
                {
                    _lastSignalBar = bar; _letzterTyp = "LONG";
                    PlaceOrder(true, close - SlTicks * TickGroesse, close + TpTicks * TickGroesse);
                    break;
                }
                else if (ShortAktiv && close > poc.Price)
                {
                    _lastSignalBar = bar; _letzterTyp = "SHORT";
                    PlaceOrder(false, close + SlTicks * TickGroesse, close - TpTicks * TickGroesse);
                    break;
                }
            }
        }

        private async void PlaceOrder(bool isLong, decimal sl, decimal tp)
        {
            if (TradingManager == null) { _letzterFehler = "TradingMgr null"; return; }
            try
            {
                var order = new Order
                {
                    Portfolio      = TradingManager.Portfolio,
                    Security       = TradingManager.Security,
                    Type           = OrderTypes.Market,
                    Direction      = isLong ? OrderDirections.Buy : OrderDirections.Sell,
                    QuantityToFill = Contracts,
                    Comment        = isLong ? "ISO POC LONG" : "ISO POC SHORT"
                };
                _letzterFehler = "Sending...";
                await TradingManager.OpenOrderAsync(order, true, false, false);
                await System.Threading.Tasks.Task.Delay(1000);
                TradingManager.SetStopLoss(new PriceUnit(sl, PriceUnitTypes.Price));
                TradingManager.SetTakeProfit(new PriceUnit(tp, PriceUnitTypes.Price));
                _letzterFehler = $"{_letzterTyp} OK  SL:{sl:F2}  TP:{tp:F2}";
            }
            catch (Exception ex) { _letzterFehler = $"ERR: {ex.Message}"; }
        }

        // ─── POSITION TRACKING ───────────────────────────────────────────────────

        private void TrackPosition()
        {
            bool inPos = TradingManager?.Position?.Volume != 0;
            if (TradingManager != null && _warInPos && !inPos)
            {
                decimal pnl = TradingManager.Position?.RealizedPnL ?? 0m;
                if (pnl >= 0) _winCount++; else _lossCount++;
            }
            _warInPos = inPos;
        }

        // ─── RENDERING ───────────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo == null || CurrentBar <= 0) return;

            // ── PaiMei Dashboard Status (läuft immer) ────────────────────────────
            bool inPosD = TradingManager?.Position?.Volume != 0;
            string posStr = !inPosD ? "Flat"
                : (TradingManager?.Position?.Volume > 0 ? "LONG aktiv" : "SHORT aktiv");
            int cntM5=0, cntM15=0, cntM30=0, cntH1=0;
            foreach (var l in _levels)
            {
                if (l.TfLabel == "M5")  cntM5++;
                if (l.TfLabel == "M15") cntM15++;
                if (l.TfLabel == "M30") cntM30++;
                if (l.TfLabel == "H1")  cntH1++;
            }
            string infoD = $"M5:{cntM5} M15:{cntM15} M30:{cntM30} H1:{cntH1}";
            PaiMeiStatusWriter.Schreibe("isolatedpoc.txt",
                AutoTradingEnabled, posStr, _winCount, _lossCount, infoD, "");

            var region = ChartInfo.Region;

            // ── POC Levels zeichnen ──────────────────────────────────────────────
            foreach (var poc in _levels)
            {
                Color col    = GetColor(poc.TfLabel);
                int   y      = ChartInfo.GetYByPrice(poc.Price);
                int   xStart = ChartInfo.GetXByBar(poc.BarIndex);
                int   xEnd   = region.Width;
                if (xStart > xEnd) continue;

                var pen = Gestrichelt
                    ? new RenderPen(Color.FromArgb(200, col), Linienbreite, System.Drawing.Drawing2D.DashStyle.Dash)
                    : new RenderPen(Color.FromArgb(200, col), Linienbreite);
                context.DrawLine(pen, xStart, y, xEnd, y);

                if (LabelAn)
                {
                    var    fnt = new RenderFont("Arial", LabelFontSize);
                    string lbl = $"{poc.TfLabel} POC {poc.Price:F2}";
                    var    sz  = context.MeasureString(lbl, fnt);
                    int    lx  = xEnd - (int)sz.Width - LabelOffsetRechts;
                    int    ly  = y - (int)sz.Height - 1;
                    // Kleiner schwarzer Hintergrund hinter Label
                    context.FillRectangle(Color.FromArgb(160, 0, 0, 0),
                        new Rectangle(lx - 2, ly - 1, (int)sz.Width + 4, (int)sz.Height + 2));
                    context.DrawString(lbl, fnt, col, lx, ly);
                }
            }

            // ── HUD ─────────────────────────────────────────────────────────────
            if (!HudAn) return;

            int pad   = 10;
            int lineH = HudFontSize + 7;
            var fnt2  = new RenderFont("Arial", HudFontSize);

            // Alle anzuzeigenden Zeilen vorbereiten
            string[] tfs   = { "M1", "M5", "M15", "M30", "H1" };
            int      tot   = _winCount + _lossCount;
            double   q     = tot > 0 ? Math.Round(_winCount * 100.0 / tot, 1) : 0;
            string   at    = AutoTradingEnabled ? "Auto: AN" : "Auto: AUS";
            string   title = $"Isolated POC MTF  |  {at}";
            string   stats = $"W:{_winCount}  L:{_lossCount}  Q:{q}%";

            // Ankerposition bestimmen (grobe Schätzung der Höhe für UntenLinks/Rechts)
            int estH = (2 + tfs.Length + 1) * lineH;
            int hx, hy;
            switch (HudPosition)
            {
                case HudPos.ObenRechts:  hx = region.Width - 240; hy = 8; break;
                case HudPos.UntenLinks:  hx = 8; hy = region.Height - estH - 8; break;
                case HudPos.UntenRechts: hx = region.Width - 240; hy = region.Height - estH - 8; break;
                default:                 hx = 8; hy = 8; break;
            }
            hx += HudOffsetX;
            hy += HudOffsetY;

            // Hilfsmethode: Zeile mit schwarzem Hintergrund zeichnen
            void DrawHudLine(string text, RenderFont font, Color color, ref int y)
            {
                var sz = context.MeasureString(text, font);
                context.FillRectangle(Color.FromArgb(HudBgAlpha, 0, 0, 0),
                    new Rectangle(hx - 2, y - 1, (int)sz.Width + 6, (int)sz.Height + 2));
                context.DrawString(text, font, color, hx, y);
                y += lineH;
            }

            int cy = hy;

            // Titelzeile
            DrawHudLine(title, fnt2, AutoTradingEnabled ? Color.LimeGreen : Color.White, ref cy);

            // Stats
            DrawHudLine(stats, fnt2, Color.LightGray, ref cy);

            // TF-Zeilen
            foreach (var tf in tfs)
            {
                bool aktiv = IsTfAktiv(tf);
                int  cnt   = 0;
                foreach (var l in _levels)
                    if (l.TfLabel == tf) cnt++;

                Color  fc  = aktiv ? GetColor(tf) : Color.DimGray;
                string txt = aktiv ? $"{cnt} aktiv" : "—";
                DrawHudLine($"  {tf,-5}{txt}", fnt2, fc, ref cy);
            }

            // Fehlermeldung / letztes Signal
            if (!string.IsNullOrEmpty(_letzterFehler))
                DrawHudLine($">> {_letzterFehler}",
                    new RenderFont("Arial", HudFontSize - 1), Color.Yellow, ref cy);
        }

        // ─── HELPER ──────────────────────────────────────────────────────────────

        private bool IsTfAktiv(string tf) => tf switch
        {
            "M1"  => M1Aktiv,  "M5"  => M5Aktiv,  "M15" => M15Aktiv,
            "M30" => M30Aktiv, "H1"  => H1Aktiv,  _     => false
        };

        private Color GetColor(string tf) => tf switch
        {
            "M1"  => M1Farbe,  "M5"  => M5Farbe,  "M15" => M15Farbe,
            "M30" => M30Farbe, "H1"  => H1Farbe,  _     => Color.White
        };
    }
}
