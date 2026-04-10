// PaiWickBBSell v1.0
// Muster: BC (Wyckoff) → Follow-Up (bullisch, unter BC-Hoch) → Wick berührt oberes BB → SELL
// © PaiMei 2026

using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using ATAS.Indicators;
using ATAS.Indicators.Technical;

namespace ATAS.Indicators.Technical
{
    [DisplayName("PaiWickBBSell v1.0")]
    [Category("PaiMei")]
    [Description("BC → Follow-Up → BB-Wick SELL Signal (PaiMei 2026)")]
    public class PaiWickBBSell : Indicator
    {
        // ─────────────────────────────────────────────────────────────────
        // STATE MACHINE
        // ─────────────────────────────────────────────────────────────────
        private enum PatternState { Idle, BCFound, FollowupFound }
        private PatternState _state       = PatternState.Idle;
        private int          _bcBar       = -1;
        private decimal      _bcHigh      = 0m;
        private int          _followupBar = -1;

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — BOLLINGER BAND
        // ─────────────────────────────────────────────────────────────────
        private int     _bbPeriod = 20;
        private decimal _bbMult   = 2.0m;

        [Display(Name = "BB Periode", GroupName = "Bollinger Band", Order = 1)]
        [Range(2, 200)]
        public int BBPeriod
        {
            get => _bbPeriod;
            set { _bbPeriod = Math.Clamp(value, 2, 200); RecalculateValues(); }
        }

        [Display(Name = "BB Multiplikator", GroupName = "Bollinger Band", Order = 2)]
        [Range(0.1, 5.0)]
        public decimal BBMultiplier
        {
            get => _bbMult;
            set { _bbMult = Math.Clamp(value, 0.1m, 5.0m); RecalculateValues(); }
        }

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — BC ERKENNUNG
        // POC-im-Wick Proxy: oberer Wick >= Body * WickBodyRatio
        // ─────────────────────────────────────────────────────────────────
        private int     _volAvgPeriod = 20;
        private decimal _volMult      = 1.5m;
        private decimal _wickRatio    = 0.3m;

        [Display(Name = "Volumen Ø Periode", GroupName = "BC Erkennung", Order = 10)]
        [Range(2, 100)]
        public int VolAvgPeriod
        {
            get => _volAvgPeriod;
            set { _volAvgPeriod = Math.Clamp(value, 2, 100); RecalculateValues(); }
        }

        [Display(Name = "Volumen Multiplikator", GroupName = "BC Erkennung", Order = 11)]
        [Range(0.1, 10.0)]
        public decimal VolMultiplier
        {
            get => _volMult;
            set { _volMult = Math.Clamp(value, 0.1m, 10.0m); RecalculateValues(); }
        }

        [Display(Name = "Wick/Body Ratio (POC-Proxy)", GroupName = "BC Erkennung", Order = 12)]
        [Range(0.0, 5.0)]
        public decimal WickBodyRatio
        {
            get => _wickRatio;
            set { _wickRatio = Math.Clamp(value, 0.0m, 5.0m); RecalculateValues(); }
        }

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — PATTERN FENSTER
        // ─────────────────────────────────────────────────────────────────
        private int _maxFollowUpBars = 3;
        private int _maxSignalBars   = 5;

        [Display(Name = "Max Follow-Up Fenster (Kerzen)", GroupName = "Pattern Fenster", Order = 20)]
        [Range(1, 10)]
        public int MaxFollowUpBars
        {
            get => _maxFollowUpBars;
            set { _maxFollowUpBars = Math.Clamp(value, 1, 10); RecalculateValues(); }
        }

        [Display(Name = "Max Signal Fenster (Kerzen)", GroupName = "Pattern Fenster", Order = 21)]
        [Range(1, 20)]
        public int MaxSignalBars
        {
            get => _maxSignalBars;
            set { _maxSignalBars = Math.Clamp(value, 1, 20); RecalculateValues(); }
        }

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — DARSTELLUNG
        // ─────────────────────────────────────────────────────────────────
        private Color _signalColor   = Colors.Red;
        private Color _bcColor       = Color.FromRgb(255, 165,   0);  // Orange
        private Color _followupColor = Color.FromRgb(255, 255,   0);  // Gelb
        private int   _arrowOffset   = 3;

        [Display(Name = "Signal Farbe (SELL Pfeil)", GroupName = "Darstellung", Order = 30)]
        public Color SignalColor
        {
            get => _signalColor;
            set { _signalColor = value; ((ValueDataSeries)DataSeries[0]).Color = value; }
        }

        [Display(Name = "BC Kerze Farbe", GroupName = "Darstellung", Order = 31)]
        public Color BCColor
        {
            get => _bcColor;
            set { _bcColor = value; }
        }

        [Display(Name = "Follow-Up Kerze Farbe", GroupName = "Darstellung", Order = 32)]
        public Color FollowUpColor
        {
            get => _followupColor;
            set { _followupColor = value; }
        }

        [Display(Name = "Pfeil Abstand (Punkte über Hoch)", GroupName = "Darstellung", Order = 33)]
        [Range(0, 50)]
        public int ArrowOffset
        {
            get => _arrowOffset;
            set { _arrowOffset = Math.Clamp(value, 0, 50); }
        }

        // ─────────────────────────────────────────────────────────────────
        // DATA SERIES
        // ─────────────────────────────────────────────────────────────────
        private readonly ValueDataSeries     _sellArrow;
        private readonly PaintbarsDataSeries _paintBars;

        // ─────────────────────────────────────────────────────────────────
        // CONSTRUCTOR
        // ─────────────────────────────────────────────────────────────────
        public PaiWickBBSell() : base(true)
        {
            _sellArrow = new ValueDataSeries("SELL Signal")
            {
                VisualType    = VisualMode.DownArrow,
                Color         = _signalColor,
                Width         = 3,
                ShowZeroValue = false
            };

            _paintBars = new PaintbarsDataSeries("PaintBars");

            DataSeries[0] = _sellArrow;
            DataSeries.Add(_paintBars);
        }

        // ─────────────────────────────────────────────────────────────────
        // BOLLINGER BAND — manuelle Berechnung (SMA + StdDev)
        // ─────────────────────────────────────────────────────────────────
        private decimal CalcUpperBB(int bar)
        {
            if (bar < _bbPeriod - 1) return 0m;

            decimal sum = 0m;
            for (int i = 0; i < _bbPeriod; i++)
                sum += GetCandle(bar - i).Close;
            decimal sma = sum / _bbPeriod;

            decimal varSum = 0m;
            for (int i = 0; i < _bbPeriod; i++)
            {
                decimal diff = GetCandle(bar - i).Close - sma;
                varSum += diff * diff;
            }
            decimal stdDev = (decimal)Math.Sqrt((double)(varSum / _bbPeriod));

            return sma + _bbMult * stdDev;
        }

        // ─────────────────────────────────────────────────────────────────
        // CALCULATION
        // ─────────────────────────────────────────────────────────────────
        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _state       = PatternState.Idle;
                _bcBar       = -1;
                _bcHigh      = 0m;
                _followupBar = -1;
            }

            _sellArrow[bar] = 0m;
            _paintBars[bar] = Colors.Transparent;

            int warmup = Math.Max(_bbPeriod, _volAvgPeriod) + 1;
            if (bar < warmup) return;

            var     candle  = GetCandle(bar);
            decimal upperBB = CalcUpperBB(bar);

            if (upperBB <= 0m) return;

            // ── Volumen-Durchschnitt ──
            decimal volSum = 0m;
            int     count  = 0;
            for (int i = 1; i <= _volAvgPeriod && (bar - i) >= 0; i++)
            {
                volSum += GetCandle(bar - i).Volume;
                count++;
            }
            decimal volAvg = count > 0 ? volSum / count : 0m;

            // ── Kerzen-Metriken ──
            decimal bodyHigh  = Math.Max(candle.Open, candle.Close);
            decimal body      = bodyHigh - Math.Min(candle.Open, candle.Close);
            decimal upperWick = candle.High - bodyHigh;
            bool    isBullish = candle.Close >= candle.Open;

            // ── TIMEOUT ──
            if (_state == PatternState.BCFound    && bar > _bcBar       + _maxFollowUpBars) _state = PatternState.Idle;
            if (_state == PatternState.FollowupFound && bar > _followupBar + _maxSignalBars)   _state = PatternState.Idle;

            // ═══════════════════════════════════════════════════════════
            // STATE MACHINE
            // ═══════════════════════════════════════════════════════════
            switch (_state)
            {
                case PatternState.Idle:
                {
                    bool volOk = volAvg > 0m && candle.Volume >= volAvg * _volMult;
                    bool wickOk = body > 0m && upperWick >= body * _wickRatio;
                    if (isBullish && volOk && wickOk)
                    {
                        _state          = PatternState.BCFound;
                        _bcBar          = bar;
                        _bcHigh         = candle.High;
                        _paintBars[bar] = _bcColor;
                    }
                    break;
                }

                case PatternState.BCFound:
                {
                    if (bar > _bcBar)
                    {
                        if (candle.High >= _bcHigh)          // BC-Hoch übertroffen → ungültig
                        { _state = PatternState.Idle; break; }

                        if (isBullish && candle.High < _bcHigh)
                        {
                            _state          = PatternState.FollowupFound;
                            _followupBar    = bar;
                            _paintBars[bar] = _followupColor;
                        }
                    }
                    break;
                }

                case PatternState.FollowupFound:
                {
                    if (bar > _followupBar)
                    {
                        decimal candleBodyHigh = Math.Max(candle.Open, candle.Close);
                        bool wickTouchesUBB    = candle.High     >= upperBB;
                        bool bodyBelowUBB      = candleBodyHigh  <  upperBB;

                        if (wickTouchesUBB && bodyBelowUBB)
                        {
                            // ✅ SELL SIGNAL
                            _sellArrow[bar] = candle.High + (decimal)_arrowOffset;
                            _paintBars[bar] = _signalColor;
                            _state          = PatternState.Idle;
                        }
                        else if (candleBodyHigh >= upperBB)
                        {
                            // ❌ Kerzenkörper kreuzt BB → Trade invalide
                            _state = PatternState.Idle;
                        }
                    }
                    break;
                }
            }
        }
    }
}
