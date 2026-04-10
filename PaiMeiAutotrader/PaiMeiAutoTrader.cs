// ═══════════════════════════════════════════════════════════════════════════
// ATAS AutoTrader Strategy – v1.1
// Liest tv_signal.csv via FileSystemWatcher
// Führt MNQ Limit Orders aus mit SL/TP
// © PaiMei – 2026
// ═══════════════════════════════════════════════════════════════════════════

namespace ATAS.Strategies.Chart
{
    using System;
    using System.ComponentModel;
    using System.ComponentModel.DataAnnotations;
    using System.IO;
    using System.Threading;
    using ATAS.Indicators;
    using ATAS.Strategies.Chart;
    using ATAS.DataFeedsCore;

    [DisplayName("PaiMei AutoTrader v1.1")]
    public class PaiMeiAutoTrader : ChartStrategy
    {
        // ── Parameter ────────────────────────────────────────────────────────
        private string _signalFilePath   = @"F:\documents\Atasindicator\tv_signal.csv";
        private int    _contracts        = 1;
        private int    _stopLossTicks    = 30;
        private int    _takeProfitTicks  = 30;
        private bool   _enabled          = true;

        // ── Intern ───────────────────────────────────────────────────────────
        private FileSystemWatcher? _watcher       = null;
        private volatile bool      _signalPending = false;
        private string             _lastSignal    = "";
        private string             _pendingSignal = "";

        private Order? _activeOrder = null;
        private Order? _slOrder     = null;
        private Order? _tpOrder     = null;

        // ════════════════════════════════════════════════════════════════════
        // SETTINGS
        // ════════════════════════════════════════════════════════════════════

        [Display(GroupName = "Signal", Name = "CSV Dateipfad")]
        public string SignalFilePath
        {
            get => _signalFilePath;
            set { _signalFilePath = value; SetupWatcher(); }
        }

        [Display(GroupName = "Trading", Name = "Kontrakte (MNQ)")]
        public int Contracts
        {
            get => _contracts;
            set => _contracts = Math.Max(1, value);
        }

        [Display(GroupName = "Trading", Name = "Stop Loss (Ticks)")]
        public int StopLossTicks
        {
            get => _stopLossTicks;
            set => _stopLossTicks = Math.Max(1, value);
        }

        [Display(GroupName = "Trading", Name = "Take Profit (Ticks)")]
        public int TakeProfitTicks
        {
            get => _takeProfitTicks;
            set => _takeProfitTicks = Math.Max(1, value);
        }

        [Display(GroupName = "Trading", Name = "AutoTrader aktiv")]
        public bool Enabled
        {
            get => _enabled;
            set => _enabled = value;
        }

        // ════════════════════════════════════════════════════════════════════
        // LIFECYCLE
        // ════════════════════════════════════════════════════════════════════

        protected override void OnStarted()
        {
            base.OnStarted();
            SetupWatcher();
        }

        protected override void OnStopping()
        {
            try
            {
                TryCancelOrder(_activeOrder);
                TryCancelOrder(_slOrder);
                TryCancelOrder(_tpOrder);
            }
            catch { }

            _watcher?.Dispose();
            base.OnStopping();
        }

        // ════════════════════════════════════════════════════════════════════
        // FILE WATCHER
        // ════════════════════════════════════════════════════════════════════

        private void SetupWatcher()
        {
            _watcher?.Dispose();

            if (string.IsNullOrWhiteSpace(_signalFilePath)) return;

            try
            {
                string dir  = Path.GetDirectoryName(_signalFilePath) ?? "";
                string file = Path.GetFileName(_signalFilePath);
                if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return;

                _watcher = new FileSystemWatcher(dir, file)
                {
                    NotifyFilter        = NotifyFilters.LastWrite | NotifyFilters.Size,
                    EnableRaisingEvents = true
                };
                _watcher.Changed += OnSignalFileChanged;
            }
            catch { }
        }

        private void OnSignalFileChanged(object sender, FileSystemEventArgs e)
        {
            try
            {
                Thread.Sleep(100);
                string content = ReadFileSafe(_signalFilePath);
                if (string.IsNullOrWhiteSpace(content)) return;
                if (content == _lastSignal) return;

                _pendingSignal = content;
                _signalPending = true;
            }
            catch { }
        }

        private string ReadFileSafe(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs);
                return sr.ReadToEnd().Trim();
            }
            catch { return ""; }
        }

        // ════════════════════════════════════════════════════════════════════
        // MAIN LOGIC
        // ════════════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (!_enabled) return;
            if (!_signalPending) return;
            if (bar != CurrentBar - 1) return;

            _signalPending = false;
            string signal  = _pendingSignal;
            _lastSignal    = signal;

            try { ProcessSignal(signal); }
            catch { }
        }

        // ════════════════════════════════════════════════════════════════════
        // SIGNAL VERARBEITUNG
        // Format: "EMA Cross Long,19850" oder "EMA Cross Short,19820"
        // ════════════════════════════════════════════════════════════════════

        private void ProcessSignal(string signal)
        {
            if (CurrentPosition != 0) return;

            var parts = signal.Split(',');
            if (parts.Length < 2) return;

            string label    = parts[0].Trim();
            string priceStr = parts[1].Trim();

            // Preis parsen – sowohl Punkt als auch Komma als Dezimaltrennzeichen
            string priceNormalized = priceStr.Replace(',', '.');
            if (!decimal.TryParse(priceNormalized,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out decimal signalPrice)) return;

            bool isLong  = label.ToLower().Contains("long");
            bool isShort = label.ToLower().Contains("short");
            if (!isLong && !isShort) return;

            decimal entryPrice = ShrinkPrice(signalPrice);

            var order = new Order
            {
                Type      = OrderTypes.Limit,
                Direction = isLong ? OrderDirections.Buy : OrderDirections.Sell,
                Price     = entryPrice,
                QuantityToFill = _contracts,
                Security  = Security,
                Portfolio = Portfolio
            };

            OpenOrder(order);
            _activeOrder = order;
        }

        // ════════════════════════════════════════════════════════════════════
        // ORDER EVENTS
        // ════════════════════════════════════════════════════════════════════

        protected override void OnOrderChanged(Order order)
        {
            if (order == _activeOrder && order.Status() == OrderStatus.Filled)
            {
                PlaceSLTP(order);
                return;
            }

            if (order == _slOrder && order.Status() == OrderStatus.Filled)
            {
                TryCancelOrder(_tpOrder);
                ResetOrders();
                return;
            }

            if (order == _tpOrder && order.Status() == OrderStatus.Filled)
            {
                TryCancelOrder(_slOrder);
                ResetOrders();
                return;
            }
        }

        private void PlaceSLTP(Order filledOrder)
        {
            decimal tickSize = InstrumentInfo?.TickSize ?? 0.25m;
            decimal slOffset = _stopLossTicks  * tickSize;
            decimal tpOffset = _takeProfitTicks * tickSize;
            decimal entry    = filledOrder.Price;
            bool    isLong   = filledOrder.Direction == OrderDirections.Buy;

            var sl = new Order
            {
                Type           = OrderTypes.Stop,
                Direction      = isLong ? OrderDirections.Sell : OrderDirections.Buy,
                TriggerPrice   = ShrinkPrice(isLong ? entry - slOffset : entry + slOffset),
                QuantityToFill = _contracts,
                Security       = Security,
                Portfolio      = Portfolio
            };
            OpenOrder(sl);
            _slOrder = sl;

            var tp = new Order
            {
                Type      = OrderTypes.Limit,
                Direction = isLong ? OrderDirections.Sell : OrderDirections.Buy,
                Price     = ShrinkPrice(isLong ? entry + tpOffset : entry - tpOffset),
                QuantityToFill = _contracts,
                Security  = Security,
                Portfolio = Portfolio
            };
            OpenOrder(tp);
            _tpOrder = tp;
        }

        private void TryCancelOrder(Order? order)
        {
            try
            {
                if (order != null &&
                    order.Status() != OrderStatus.Filled &&
                    order.Status() != OrderStatus.Canceled)
                    CancelOrder(order);
            }
            catch { }
        }

        private void ResetOrders()
        {
            _activeOrder = null;
            _slOrder     = null;
            _tpOrder     = null;
        }
    }
}
