// ╔══════════════════════════════════════════════════════════════════════╗
// ║  TriForce Indicator — by Fabian Wind                                 ║
// ║  ATAS Version  |  .NET 10                                           ║
// ╚══════════════════════════════════════════════════════════════════════╝

using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;

[DisplayName("TriForce by Fabian Wind")]
[Description("Cloud + EMA + TriLock Signal | Modi: Heikin Ashi / Renko / Normal")]
[Category("Fabian Wind")]
public class TriForceIndicator : Indicator
{
    // ── DataSeries ───────────────────────────────────────────────────────────
    private readonly ValueDataSeries     _emaDs;
    private readonly ValueDataSeries     _cloudFastDs;
    private readonly ValueDataSeries     _cloudSlowDs;
    private readonly RangeDataSeries     _cloudBullDs;
    private readonly RangeDataSeries     _cloudBearDs;
    private readonly PaintbarsDataSeries _triLockPaint;

    // ── 3 HA-Candle Series (Long / Short / Neutral) ──────────────────────────
    private readonly CandleDataSeries _haLong;
    private readonly CandleDataSeries _haShort;
    private readonly CandleDataSeries _haNeutral;

    // ── HA + EMA State ───────────────────────────────────────────────────────
    private decimal _haOpenPrev;
    private decimal _haClosePrev;
    private decimal _prevFast;
    private decimal _prevSlow;
    private decimal _prevEma;
    // Bestätigte Werte (nur beim Barwechsel aktualisiert — verhindert intra-bar Akkumulation)
    private decimal _confirmedFast;
    private decimal _confirmedSlow;
    private decimal _confirmedEma;
    private decimal _confirmedHaC;   // vorheriger Bar's HA-Close für Gimelfarb
    private decimal _confirmedCvd;   // vorheriger Bar's CVD für Akkumulation

    // ── CVD State ────────────────────────────────────────────────────────────
    private decimal   _prevCvd;
    private decimal[] _cvdHistory = Array.Empty<decimal>();
    private int[]     _state      = Array.Empty<int>();
    private DateTime  _lastSeenBarTime = DateTime.MinValue; // Zeitstempel des letzten Bars

    // ── Backing Fields ───────────────────────────────────────────────────────
    private bool  _useHeikinAshi  = false;
    private bool  _useRenko        = false;
    private int   _cloudFastLen   = 12;
    private int   _cloudSlowLen   = 25;
    private bool  _showCloud      = true;
    private bool  _showEmaLines   = false;
    private Color _cloudUpColor   = Color.FromArgb(80, 0, 180, 0);
    private Color _cloudDownColor = Color.FromArgb(80, 180, 0, 0);
    private int   _emaLen         = 50;
    private bool  _showEma        = true;
    private int   _cvdMaLen       = 200;
    private bool  _triLockEnable  = true;
    private Color _longColor      = Color.FromArgb(255, 39, 174, 96);
    private Color _shortColor     = Color.FromArgb(255, 231, 76, 60);
    private Color _neutralColor   = Color.FromArgb(255, 120, 120, 120);

    // ── Pivot SL State ───────────────────────────────────────────────────────
    private decimal _slSupport    = 0;
    private decimal _slResistance = 0;
    private int     _slSupportBar    = 0;
    private int     _slResistanceBar = 0;
    private decimal _prevSlFast   = 0;
    private decimal _prevSlSlow   = 0;
    private TrendLine? _slSupportLine    = null;
    private TrendLine? _slResistanceLine = null;
    private TrendLine? _renkoEntryLong   = null;   // Renko Entry Long Linie
    private TrendLine? _renkoEntryShort  = null;   // Renko Entry Short Linie
    private decimal   _confirmedBlockSize = 0;    // Blockgröße des letzten abgeschlossenen Blocks
    private int       _lastEntryBar       = -1;   // Bar-Index der letzten Entry-Linien

    // ── Heikin Ashi ──────────────────────────────────────────────────────────
    [Display(Name = "Heikin Ashi Modus", GroupName = "🕯️ Heikin Ashi", Order = 1)]
    public bool UseHeikinAshi
    {
        get => _useHeikinAshi;
        set
        {
            _useHeikinAshi = value;
            // HA und Renko schließen sich aus
            if (value) _useRenko = false;
            _haLong.Visible    = value;
            _haShort.Visible   = value;
            _haNeutral.Visible = value;
            RecalculateValues();
        }
    }

    // ── Renko ────────────────────────────────────────────────────────────────
    [Display(Name = "Renko Modus", GroupName = "Renko", Order = 2)]
    public bool UseRenko
    {
        get => _useRenko;
        set
        {
            _useRenko = value;
            if (value)
            {
                // Renko und HA schliessen sich aus
                _useHeikinAshi     = false;
                _haLong.Visible    = false;
                _haShort.Visible   = false;
                _haNeutral.Visible = false;
            }
            RecalculateValues();
        }
    }

    // ── Cloud ────────────────────────────────────────────────────────────────
    [Display(Name = "Fast EMA", GroupName = "☁️ Cloud", Order = 10)]
    [Range(1, 999)]
    public int CloudFastLen
    {
        get => _cloudFastLen;
        set { _cloudFastLen = value; RecalculateValues(); }
    }

    [Display(Name = "Slow EMA", GroupName = "☁️ Cloud", Order = 11)]
    [Range(1, 999)]
    public int CloudSlowLen
    {
        get => _cloudSlowLen;
        set { _cloudSlowLen = value; RecalculateValues(); }
    }

    [Display(Name = "Show Cloud", GroupName = "☁️ Cloud", Order = 12)]
    public bool ShowCloud
    {
        get => _showCloud;
        set { _showCloud = value; RecalculateValues(); }
    }

    [Display(Name = "Show EMA Lines", GroupName = "☁️ Cloud", Order = 13)]
    public bool ShowEmaLines
    {
        get => _showEmaLines;
        set
        {
            _showEmaLines = value;
            _cloudFastDs.VisualType = value ? VisualMode.Line : VisualMode.Hide;
            _cloudSlowDs.VisualType = value ? VisualMode.Line : VisualMode.Hide;
        }
    }

    [Display(Name = "Bull Color", GroupName = "☁️ Cloud", Order = 14)]
    public Color CloudUpColor
    {
        get => _cloudUpColor;
        set { _cloudUpColor = value; _cloudBullDs.RangeColor = value; }
    }

    [Display(Name = "Bear Color", GroupName = "☁️ Cloud", Order = 15)]
    public Color CloudDownColor
    {
        get => _cloudDownColor;
        set { _cloudDownColor = value; _cloudBearDs.RangeColor = value; }
    }

    // ── EMA ──────────────────────────────────────────────────────────────────
    [Display(Name = "Length", GroupName = "📉 EMA", Order = 20)]
    [Range(1, 999)]
    public int EmaLen
    {
        get => _emaLen;
        set { _emaLen = value; RecalculateValues(); }
    }

    [Display(Name = "Show EMA", GroupName = "📉 EMA", Order = 21)]
    public bool ShowEma
    {
        get => _showEma;
        set { _showEma = value; _emaDs.VisualType = value ? VisualMode.Line : VisualMode.Hide; }
    }

    // ── TriLock ───────────────────────────────────────────────────────────────
    [Display(Name = "Enable TriLock", GroupName = "🔒 TriLock", Order = 30)]
    public bool TriLockEnable
    {
        get => _triLockEnable;
        set { _triLockEnable = value; RecalculateValues(); }
    }

    [Display(Name = "CVD MA Length", GroupName = "🔒 TriLock", Order = 31)]
    [Range(1, 999)]
    public int CvdMaLen
    {
        get => _cvdMaLen;
        set { _cvdMaLen = value; RecalculateValues(); }
    }

    [Display(Name = "Long Color", GroupName = "🔒 TriLock", Order = 32)]
    public Color LongColor
    {
        get => _longColor;
        set
        {
            _longColor = value;
            _haLong.UpCandleColor   = value;
            _haLong.DownCandleColor = value;
            RecalculateValues();
        }
    }

    [Display(Name = "Short Color", GroupName = "🔒 TriLock", Order = 33)]
    public Color ShortColor
    {
        get => _shortColor;
        set
        {
            _shortColor = value;
            _haShort.UpCandleColor   = value;
            _haShort.DownCandleColor = value;
            RecalculateValues();
        }
    }

    [Display(Name = "Neutral Color", GroupName = "🔒 TriLock", Order = 34)]
    public Color NeutralColor
    {
        get => _neutralColor;
        set
        {
            _neutralColor = value;
            _haNeutral.UpCandleColor   = value;
            _haNeutral.DownCandleColor = value;
            RecalculateValues();
        }
    }

    // ── Renko Entry Linie ────────────────────────────────────────────────────
    private bool  _showRenkoEntry   = true;
    private Color _renkoEntryColor  = Color.FromArgb(255, 128, 0, 200);  // Lila
    private int   _renkoEntryBars   = 5;   // Länge der Linie in Bars

    private decimal _renkoBlockSizeOverride = 0m;

    [Display(Name = "Block Size Override (0 = auto)", GroupName = "Renko", Order = 3)]
    [Range(typeof(decimal), "0", "10000")]
    public decimal RenkoBlockSizeOverride
    {
        get => _renkoBlockSizeOverride;
        set { _renkoBlockSizeOverride = value; RecalculateValues(); }
    }

    [Display(Name = "Show Entry Line", GroupName = "Renko", Order = 4)]
    public bool ShowRenkoEntry
    {
        get => _showRenkoEntry;
        set { _showRenkoEntry = value; RecalculateValues(); }
    }

    [Display(Name = "Entry Line Color", GroupName = "Renko", Order = 5)]
    public Color RenkoEntryColor
    {
        get => _renkoEntryColor;
        set { _renkoEntryColor = value; RecalculateValues(); }
    }

    [Display(Name = "Entry Line Length (Bars)", GroupName = "Renko", Order = 6)]
    [Range(1, 50)]
    public int RenkoEntryBars
    {
        get => _renkoEntryBars;
        set { _renkoEntryBars = value; RecalculateValues(); }
    }

    // ── Pivot SL Einstellungen ───────────────────────────────────────────────
    private bool  _showPivotSl  = true;
    private int   _slFastLen    = 9;
    private int   _slSlowLen    = 21;
    private Color _slColor      = Color.FromArgb(255, 13, 71, 161);

    [Display(Name = "Show Pivot SL", GroupName = "📍 Pivot SL", Order = 40)]
    public bool ShowPivotSl
    {
        get => _showPivotSl;
        set { _showPivotSl = value; RecalculateValues(); }
    }

    [Display(Name = "Fast EMA", GroupName = "📍 Pivot SL", Order = 41)]
    [Range(1, 999)]
    public int SlFastLen
    {
        get => _slFastLen;
        set { _slFastLen = value; RecalculateValues(); }
    }

    [Display(Name = "Slow EMA", GroupName = "📍 Pivot SL", Order = 42)]
    [Range(1, 999)]
    public int SlSlowLen
    {
        get => _slSlowLen;
        set { _slSlowLen = value; RecalculateValues(); }
    }

    [Display(Name = "SL Line Color", GroupName = "📍 Pivot SL", Order = 43)]
    public Color SlColor
    {
        get => _slColor;
        set { _slColor = value; RecalculateValues(); }
    }

    // ── Konstruktor ──────────────────────────────────────────────────────────
    public TriForceIndicator() : base(true)
    {
        // Über den Originalkerzen zeichnen
        DrawAbovePrice = true;

        ((ValueDataSeries)DataSeries[0]).VisualType = VisualMode.Hide;

        _emaDs = new ValueDataSeries("EMA")
        {
            VisualType    = VisualMode.Line,
            Color         = Colors.RoyalBlue,
            Width         = 1,
            ShowZeroValue = false
        };

        _cloudFastDs = new ValueDataSeries("Cloud Fast EMA")
        {
            VisualType    = VisualMode.Hide,
            Color         = Colors.LimeGreen,
            Width         = 1,
            ShowZeroValue = false
        };

        _cloudSlowDs = new ValueDataSeries("Cloud Slow EMA")
        {
            VisualType    = VisualMode.Hide,
            Color         = Colors.OrangeRed,
            Width         = 1,
            ShowZeroValue = false
        };

        _cloudBullDs = new RangeDataSeries("Cloud Bull") { RangeColor = _cloudUpColor };
        _cloudBearDs = new RangeDataSeries("Cloud Bear") { RangeColor = _cloudDownColor };
        _triLockPaint = new PaintbarsDataSeries("TriLock Candle Color");

        // HA Long (grün) — nur bei Long-Signal
        _haLong = new CandleDataSeries("HA Long")
        {
            UpCandleColor   = _longColor,
            DownCandleColor = _longColor,
            Mode            = CandleVisualMode.Candles,
            DrawAbovePrice  = true,
            Visible         = false
        };

        // HA Short (rot) — nur bei Short-Signal
        _haShort = new CandleDataSeries("HA Short")
        {
            UpCandleColor   = _shortColor,
            DownCandleColor = _shortColor,
            Mode            = CandleVisualMode.Candles,
            DrawAbovePrice  = true,
            Visible         = false
        };

        // HA Neutral (grau) — kein Signal
        _haNeutral = new CandleDataSeries("HA Neutral")
        {
            UpCandleColor   = _neutralColor,
            DownCandleColor = _neutralColor,
            Mode            = CandleVisualMode.Candles,
            DrawAbovePrice  = true,
            Visible         = false
        };

        // TrendLines werden dynamisch pro Bar erstellt — keine Initialisierung nötig

        DataSeries.Add(_emaDs);
        DataSeries.Add(_cloudFastDs);
        DataSeries.Add(_cloudSlowDs);
        DataSeries.Add(_cloudBullDs);
        DataSeries.Add(_cloudBearDs);
        DataSeries.Add(_triLockPaint);
        DataSeries.Add(_haLong);
        DataSeries.Add(_haShort);
        DataSeries.Add(_haNeutral);
    }

    protected override void OnRecalculate()
    {
        // Alles zurücksetzen bei Neuberechnung
        _lastSeenBarTime = DateTime.MinValue;
        _prevFast = 0; _prevSlow = 0; _prevEma = 0;
        _confirmedBlockSize = _renkoBlockSizeOverride > 0 ? _renkoBlockSizeOverride : 0;
        _lastEntryBar = -1;
        _confirmedFast = 0; _confirmedSlow = 0; _confirmedEma = 0;
        _confirmedHaC = 0; _confirmedCvd = 0;
        _haOpenPrev = 0; _haClosePrev = 0;
        _prevCvd = 0;
        EnsureSize(CurrentBar);
    }

    private void EnsureSize(int bar)
    {
        if (_cvdHistory.Length > bar) return;
        int s = (bar + 1) * 2;
        Array.Resize(ref _cvdHistory, s);
        Array.Resize(ref _state, s);
    }

    // ── Leer-Kerze schreiben (unsichtbar) ────────────────────────────────────
    private static void ClearCandle(CandleDataSeries ds, int bar)
    {
        ds[bar].Open  = 0;
        ds[bar].High  = 0;
        ds[bar].Low   = 0;
        ds[bar].Close = 0;
    }

    // ── Kerze schreiben ───────────────────────────────────────────────────────
    private static void WriteCandle(CandleDataSeries ds, int bar,
        decimal o, decimal h, decimal l, decimal c)
    {
        ds[bar].Open  = o;
        ds[bar].High  = h;
        ds[bar].Low   = l;
        ds[bar].Close = c;
    }

    // ── Berechnung ───────────────────────────────────────────────────────────
    protected override void OnCalculate(int bar, decimal value)
    {
        EnsureSize(bar);

        var candle   = GetCandle(bar);
        decimal rO   = candle.Open;
        decimal rH   = candle.High;
        decimal rL   = candle.Low;
        decimal rC   = candle.Close;

        // ── Bar-Wechsel erkennen ──────────────────────────────────────────
        // Alle "confirmed" Werte werden NUR beim ersten Tick eines neuen Bars
        // gesetzt. Damit verwenden alle Ticks dieselbe stabile Basis → kein
        // intra-bar Compounding bei EMA, CVD oder HA.
        bool isNewBar = candle.Time != _lastSeenBarTime;
        _lastSeenBarTime = candle.Time;

        if (isNewBar || bar == 0)
        {
            // Vorherigen Bar's Endwerte einfrieren
            _confirmedHaC  = _haClosePrev;   // haC des letzten Ticks des vorigen Bars
            _confirmedFast = _prevFast;
            _confirmedSlow = _prevSlow;
            _confirmedEma  = _prevEma;
            _confirmedCvd  = _prevCvd;
        }

        // ── Heikin Ashi ───────────────────────────────────────────────────
        decimal haC = (rO + rH + rL + rC) / 4m;
        decimal haO = bar == 0
            ? (rO + rC) / 2m
            : isNewBar
                ? (_haOpenPrev + _confirmedHaC) / 2m  // nutzt eingefrorenen Vorbar-haC
                : _haOpenPrev;                          // gleicher Bar-Tick → haO konstant
        decimal haH = Math.Max(rH, Math.Max(haO, haC));
        decimal haL = Math.Min(rL, Math.Min(haO, haC));

        // haOpenPrev einmal pro Bar setzen, haClosePrev jeden Tick (für nächste Bar)
        if (isNewBar || bar == 0) _haOpenPrev = haO;
        _haClosePrev = haC;

        // Signal-Quelle
        decimal sC = _useHeikinAshi ? haC : rC;

        // ── EMA (basiert auf confirmed Vorbar-Werten) ─────────────────────
        decimal aF = 2m / (_cloudFastLen + 1);
        decimal aS = 2m / (_cloudSlowLen + 1);
        decimal aE = 2m / (_emaLen + 1);

        decimal fEma = bar == 0 ? sC : aF * sC + (1m - aF) * _confirmedFast;
        decimal sEma = bar == 0 ? sC : aS * sC + (1m - aS) * _confirmedSlow;
        decimal ema  = bar == 0 ? sC : aE * sC + (1m - aE) * _confirmedEma;

        // Für nächste Bar merken (letzter Tick = Bar-Close-EMA)
        _prevFast = fEma; _prevSlow = sEma; _prevEma = ema;

        _emaDs[bar]       = ema;
        _cloudFastDs[bar] = fEma;
        _cloudSlowDs[bar] = sEma;

        // ── Cloud ─────────────────────────────────────────────────────────
        if (_showCloud)
        {
            if (fEma >= sEma)
            {
                _cloudBullDs[bar].Upper = fEma; _cloudBullDs[bar].Lower = sEma;
                _cloudBearDs[bar].Upper = sEma; _cloudBearDs[bar].Lower = sEma;
            }
            else
            {
                _cloudBearDs[bar].Upper = sEma; _cloudBearDs[bar].Lower = fEma;
                _cloudBullDs[bar].Upper = fEma; _cloudBullDs[bar].Lower = fEma;
            }
        }
        else
        {
            _cloudBullDs[bar].Upper = sC; _cloudBullDs[bar].Lower = sC;
            _cloudBearDs[bar].Upper = sC; _cloudBearDs[bar].Lower = sC;
        }

        // ── CVD — Gimelfarb Bull/Bear Balance mit HA-Werten ─────────────────
        // Entspricht dem Pine Script Verhalten auf einem HA-Chart:
        // CVD wird aus HA-OHLC geschätzt, nicht aus echtem Bid/Ask-Delta.
        // haO/haC[1] für die Berechnung (haC[1] = vorheriger HA-Close)
        // prevHaC = vorheriger Bar's HA-Close (eingefroren, nicht der aktuelle Tick)
        decimal prevHaC = bar == 0 ? haO : _confirmedHaC;

        decimal bP =
            haC < haO
                ? (prevHaC < haO ? Math.Max(haH - prevHaC, haC - haL) : Math.Max(haH - haO, haC - haL))
                : haC > haO
                    ? (prevHaC > haO ? haH - haL : Math.Max(haO - prevHaC, haH - haL))
                    : haH - haC > haC - haL
                        ? (prevHaC < haO ? Math.Max(haH - prevHaC, haC - haL) : haH - haO)
                        : haH - haC < haC - haL
                            ? (prevHaC > haO ? haH - haL : Math.Max(haO - prevHaC, haH - haL))
                            : prevHaC > haO
                                ? Math.Max(haH - haO, haC - haL)
                                : prevHaC < haO
                                    ? Math.Max(haO - prevHaC, haH - haL)
                                    : haH - haL;

        decimal brP =
            haC < haO
                ? (prevHaC > haO ? Math.Max(prevHaC - haO, haH - haL) : haH - haL)
                : haC > haO
                    ? (prevHaC > haO ? Math.Max(prevHaC - haL, haH - haC) : Math.Max(haO - haL, haH - haC))
                    : haH - haC > haC - haL
                        ? (prevHaC > haO ? Math.Max(prevHaC - haO, haH - haL) : haH - haL)
                        : haH - haC < haC - haL
                            ? (prevHaC > haO ? Math.Max(prevHaC - haL, haH - haC) : haO - haL)
                            : prevHaC > haO
                                ? Math.Max(prevHaC - haO, haH - haL)
                                : prevHaC < haO
                                    ? Math.Max(haO - haL, haH - haC)
                                    : haH - haL;

        decimal totalP = bP + brP;
        decimal bullVol = totalP > 0 ? (bP / totalP) * candle.Volume : 0m;
        decimal bearVol = totalP > 0 ? (brP / totalP) * candle.Volume : 0m;
        decimal cvdDelta = bullVol - bearVol;
        // CVD: immer von bestätigtem Vorbar-CVD aus akkumulieren (kein intra-bar compounding)
        decimal cvd = bar == 0 ? cvdDelta : _confirmedCvd + cvdDelta;
        _prevCvd = cvd;  // für nächste Bar merken
        _cvdHistory[bar] = cvd;

        decimal cvdMa;
        if (bar < _cvdMaLen)
        {
            decimal s2 = 0; for (int i = 0; i <= bar; i++) s2 += _cvdHistory[i];
            cvdMa = s2 / (bar + 1);
        }
        else
        {
            decimal s2 = 0; for (int i = 0; i < _cvdMaLen; i++) s2 += _cvdHistory[bar - i];
            cvdMa = s2 / _cvdMaLen;
        }

        // ── TriLock State ─────────────────────────────────────────────────
        bool cBull = fEma > sEma;
        bool pUp   = sC > ema;
        bool dUp   = cvd > cvdMa;

        _state[bar] = _triLockEnable
            ? ( pUp  &&  cBull &&  dUp  ?  1
              : !pUp && !cBull && !dUp  ? -1 : 0)
            : 0;

        // TriLock State — strikt: nur färben wenn ALLE 3 Bedingungen erfüllt
        // Kein State carry-over — neutral bleibt neutral (grau)

        // ── Kerzenfärbung ─────────────────────────────────────────────────
        if (_useHeikinAshi)
        {
            // Immer alle drei Series leeren, dann die richtige befüllen
            ClearCandle(_haLong,    bar);
            ClearCandle(_haShort,   bar);
            ClearCandle(_haNeutral, bar);
            _triLockPaint[bar] = default;

            if (_state[bar] == 1)
                WriteCandle(_haLong,    bar, haO, haH, haL, haC);
            else if (_state[bar] == -1)
                WriteCandle(_haShort,   bar, haO, haH, haL, haC);
            else
                WriteCandle(_haNeutral, bar, haO, haH, haL, haC);
        }
        else if (_useRenko)
        {
            // Renko-Modus: nur gleichgerichtete Blöcke einfärben
            // Long-Signal + grüner Block → Long-Farbe
            // Short-Signal + roter Block → Short-Farbe
            // Alles andere → Originalfarbe
            ClearCandle(_haLong,    bar);
            ClearCandle(_haShort,   bar);
            ClearCandle(_haNeutral, bar);

            bool renkoGreen = rC >= rO;  // grüner/weißer Renko-Block
            bool renkoRed   = rC <  rO;  // roter Block

            if (_triLockEnable && _state[bar] == 1 && renkoGreen)
                // TriLock Long + grüner Block → Long-Farbe
                _triLockPaint[bar] = _longColor;
            else if (_triLockEnable && _state[bar] == -1 && renkoRed)
                // TriLock Short + roter Block → Short-Farbe
                _triLockPaint[bar] = _shortColor;
            else if (renkoGreen)
                // Kein TriLock-Signal, aber grüner Block → Weiß
                _triLockPaint[bar] = Color.FromArgb(255, 255, 255, 255);
            else
                // Roter Block ohne Signal → Schwarz
                _triLockPaint[bar] = Color.FromArgb(255, 30, 30, 30);
        }
        else
        {
            ClearCandle(_haLong,    bar);
            ClearCandle(_haShort,   bar);
            ClearCandle(_haNeutral, bar);

            if (_triLockEnable && _state[bar] == 1)
                _triLockPaint[bar] = _longColor;
            else if (_triLockEnable && _state[bar] == -1)
                _triLockPaint[bar] = _shortColor;
            else
                _triLockPaint[bar] = default;
        }

        // Bar-Zeit merken — beim nächsten Aufruf mit gleicher Zeit → Live-Tick
        _lastSeenBarTime = candle.Time;

        // ── Renko Entry Linien ────────────────────────────────────────────
        // Beim Abschluss jedes Blocks (isNewBar) Blockgröße aus dem
        // gerade abgeschlossenen Block speichern und Linien für den
        // aktuellen Block zeichnen.
        if (_useRenko && _showRenkoEntry)
        {
            // Blockgröße: Override > Auto-Detect aus vorherigem Block
            if (_renkoBlockSizeOverride > 0)
            {
                _confirmedBlockSize = _renkoBlockSizeOverride;
            }
            else if (isNewBar && bar > 0)
            {
                var prevCandle = GetCandle(bar - 1);
                decimal prevBlockSize = prevCandle.High - prevCandle.Low;
                if (prevBlockSize > 0)
                    _confirmedBlockSize = prevBlockSize;
            }

            // Linien neu zeichnen wenn: neuer Bar ODER noch nicht für diesen Bar gezeichnet
            if (bar != _lastEntryBar && _confirmedBlockSize > 0)
            {
                _lastEntryBar = bar;

                // Alte Linien entfernen
                if (_renkoEntryLong  != null) { TrendLines.Remove(_renkoEntryLong);  _renkoEntryLong  = null; }
                if (_renkoEntryShort != null) { TrendLines.Remove(_renkoEntryShort); _renkoEntryShort = null; }

                var drawColor = System.Drawing.Color.FromArgb(
                    (int)_renkoEntryColor.A,
                    (int)_renkoEntryColor.R,
                    (int)_renkoEntryColor.G,
                    (int)_renkoEntryColor.B);

                var penLong  = new System.Drawing.Pen(drawColor, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                var penShort = new System.Drawing.Pen(drawColor, 1f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };

                // Long-Linie:  Block-High + Blockgröße (wo nächster Up-Block startet)
                // Short-Linie: Block-Low  - Blockgröße (wo nächster Down-Block startet)
                decimal longLevel  = rH + _confirmedBlockSize;
                decimal shortLevel = rL - _confirmedBlockSize;

                _renkoEntryLong = new TrendLine(
                    bar, longLevel, bar + _renkoEntryBars, longLevel, penLong)
                { IsRay = false };

                _renkoEntryShort = new TrendLine(
                    bar, shortLevel, bar + _renkoEntryBars, shortLevel, penShort)
                { IsRay = false };

                TrendLines.Add(_renkoEntryLong);
                TrendLines.Add(_renkoEntryShort);
            }
        }
        else if (!_useRenko)
        {
            if (_renkoEntryLong  != null) { TrendLines.Remove(_renkoEntryLong);  _renkoEntryLong  = null; }
            if (_renkoEntryShort != null) { TrendLines.Remove(_renkoEntryShort); _renkoEntryShort = null; }
            _lastEntryBar = -1;
        }

        // ── Pivot SL ──────────────────────────────────────────────────────
        if (_showPivotSl)
        {
            decimal slFastEma = bar == 0 ? sC :
                (2m / (_slFastLen + 1)) * sC + (1m - 2m / (_slFastLen + 1)) * _prevSlFast;
            decimal slSlowEma = bar == 0 ? sC :
                (2m / (_slSlowLen + 1)) * sC + (1m - 2m / (_slSlowLen + 1)) * _prevSlSlow;

            bool crossUp   = slFastEma > slSlowEma && _prevSlFast <= _prevSlSlow && bar > 0;
            bool crossDown = slFastEma < slSlowEma && _prevSlFast >= _prevSlSlow && bar > 0;

            _prevSlFast = slFastEma;
            _prevSlSlow = slSlowEma;

            // Pivot Low suchen bei Crossover nach oben
            if (crossUp)
            {
                decimal lowest = decimal.MaxValue;
                int lowestBar  = bar;
                for (int i = 0; i <= Math.Min(bar, _slSlowLen); i++)
                {
                    decimal lo = GetCandle(bar - i).Low;
                    if (lo < lowest) { lowest = lo; lowestBar = bar - i; }
                }
                _slSupport    = lowest;
                _slSupportBar = lowestBar;
            }

            // Pivot High suchen bei Crossover nach unten
            if (crossDown)
            {
                decimal highest = decimal.MinValue;
                int highestBar  = bar;
                for (int i = 0; i <= Math.Min(bar, _slSlowLen); i++)
                {
                    decimal hi = GetCandle(bar - i).High;
                    if (hi > highest) { highest = hi; highestBar = bar - i; }
                }
                _slResistance    = highest;
                _slResistanceBar = highestBar;
            }

            // TrendLine neu zeichnen — alte entfernen, neue anlegen
            if (_slSupportLine != null)
            {
                TrendLines.Remove(_slSupportLine);
                _slSupportLine = null;
            }
            if (_slResistanceLine != null)
            {
                TrendLines.Remove(_slResistanceLine);
                _slResistanceLine = null;
            }

            // System.Drawing.Pen für TrendLine (WPF Color → Drawing Color konvertieren)
            var drawColor = System.Drawing.Color.FromArgb(
                (int)_slColor.A, (int)_slColor.R, (int)_slColor.G, (int)_slColor.B);
            var pen = new System.Drawing.Pen(drawColor, 1f);

            if (_triLockEnable && _state[bar] == 1 && _slSupport > 0)
            {
                _slSupportLine = new TrendLine(
                    _slSupportBar, _slSupport,
                    bar, _slSupport, pen)
                {
                    IsRay = false
                };
                TrendLines.Add(_slSupportLine);
            }
            else if (_triLockEnable && _state[bar] == -1 && _slResistance > 0)
            {
                _slResistanceLine = new TrendLine(
                    _slResistanceBar, _slResistance,
                    bar, _slResistance, pen)
                {
                    IsRay = false
                };
                TrendLines.Add(_slResistanceLine);
            }
        }
    }
}
