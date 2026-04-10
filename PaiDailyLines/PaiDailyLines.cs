// ============================================================
// PaiDailyLines.cs
// © Copyright Created by PAIMEI 2026 | Pai Daily Lines v2.1
// ============================================================
// v2.1: Aktiv-Toggle für alle Built-in Sessions +
//       Math.Clamp() in allen Stunden/Minuten-Settern
//       (verhindert Validierungsfehler im Settings-Panel)
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Linq;
using System.Windows.Media;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace ATAS.Indicators
{
    [DisplayName("Pai Daily Lines")]
    [Category("PaiMei")]
    [Description("Copyright Created by PAIMEI 2026 | Pai Daily Lines v2.1")]
    public class PaiDailyLines : Indicator
    {
        // GENERAL
        [Display(Name = "Days to Show",            GroupName = "General", Order = 1)] [Range(1, 30)]
        public int DaysToShow { get; set; } = 5;
        [Display(Name = "Label Font Size",         GroupName = "General", Order = 2)] [Range(6, 20)]
        public int LabelFontSize { get; set; } = 9;
        [Display(Name = "Line Width",              GroupName = "General", Order = 3)] [Range(1, 5)]
        public int LineWidth { get; set; } = 1;
        [Display(Name = "Label Right Offset (px)", GroupName = "General", Order = 4)] [Range(0, 500)]
        public int LabelRightOffset { get; set; } = 5;

        // RTH TIME CONFIG
        [Display(Name = "RTH Open Hour (CET)",   GroupName = "RTH Time Config", Order = 5)]  [Range(0, 23)]
        public int RthOpenHour    { get => _rthOpenHour;    set { _rthOpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _rthOpenHour = 14;
        [Display(Name = "RTH Open Minute",       GroupName = "RTH Time Config", Order = 6)]  [Range(0, 59)]
        public int RthOpenMinute  { get => _rthOpenMinute;  set { _rthOpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _rthOpenMinute = 30;
        [Display(Name = "RTH Close Hour (CET)",  GroupName = "RTH Time Config", Order = 7)]  [Range(0, 23)]
        public int RthCloseHour   { get => _rthCloseHour;   set { _rthCloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _rthCloseHour = 21;
        [Display(Name = "RTH Close Minute",      GroupName = "RTH Time Config", Order = 8)]  [Range(0, 59)]
        public int RthCloseMinute { get => _rthCloseMinute; set { _rthCloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _rthCloseMinute = 15;
        [Display(Name = "RTH OR End Hour (CET)", GroupName = "RTH Time Config", Order = 9)]  [Range(0, 23)]
        public int RthOrEndHour   { get => _rthOrEndHour;   set { _rthOrEndHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _rthOrEndHour = 15;
        [Display(Name = "RTH OR End Minute",     GroupName = "RTH Time Config", Order = 10)] [Range(0, 59)]
        public int RthOrEndMinute { get => _rthOrEndMinute; set { _rthOrEndMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _rthOrEndMinute = 0;

        // PRE-SESSION TIME CONFIG
        [Display(Name = "Open Hour",    GroupName = "Pre-Session Time Config", Order = 11)] [Range(0, 23)]
        public int PreOpenHour    { get => _preOpenHour;    set { _preOpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _preOpenHour = 7;
        [Display(Name = "Open Minute",  GroupName = "Pre-Session Time Config", Order = 12)] [Range(0, 59)]
        public int PreOpenMinute  { get => _preOpenMinute;  set { _preOpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _preOpenMinute = 30;
        [Display(Name = "Close Hour",   GroupName = "Pre-Session Time Config", Order = 13)] [Range(0, 23)]
        public int PreCloseHour   { get => _preCloseHour;   set { _preCloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _preCloseHour = 8;
        [Display(Name = "Close Minute", GroupName = "Pre-Session Time Config", Order = 14)] [Range(0, 59)]
        public int PreCloseMinute { get => _preCloseMinute; set { _preCloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _preCloseMinute = 0;

        // SESSION 08:00 TIME CONFIG
        [Display(Name = "Open Hour",    GroupName = "Session 08:00 Time Config", Order = 15)] [Range(0, 23)]
        public int S08OpenHour    { get => _s08OpenHour;    set { _s08OpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _s08OpenHour = 8;
        [Display(Name = "Open Minute",  GroupName = "Session 08:00 Time Config", Order = 16)] [Range(0, 59)]
        public int S08OpenMinute  { get => _s08OpenMinute;  set { _s08OpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _s08OpenMinute = 0;
        [Display(Name = "Close Hour",   GroupName = "Session 08:00 Time Config", Order = 17)] [Range(0, 23)]
        public int S08CloseHour   { get => _s08CloseHour;   set { _s08CloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _s08CloseHour = 9;
        [Display(Name = "Close Minute", GroupName = "Session 08:00 Time Config", Order = 18)] [Range(0, 59)]
        public int S08CloseMinute { get => _s08CloseMinute; set { _s08CloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _s08CloseMinute = 0;

        // FRANKFURT TIME CONFIG
        [Display(Name = "Open Hour",    GroupName = "Frankfurt Time Config", Order = 19)] [Range(0, 23)]
        public int MainOpenHour    { get => _mainOpenHour;    set { _mainOpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _mainOpenHour = 9;
        [Display(Name = "Open Minute",  GroupName = "Frankfurt Time Config", Order = 20)] [Range(0, 59)]
        public int MainOpenMinute  { get => _mainOpenMinute;  set { _mainOpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _mainOpenMinute = 0;
        [Display(Name = "Close Hour",   GroupName = "Frankfurt Time Config", Order = 21)] [Range(0, 23)]
        public int MainCloseHour   { get => _mainCloseHour;   set { _mainCloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _mainCloseHour = 15;
        [Display(Name = "Close Minute", GroupName = "Frankfurt Time Config", Order = 22)] [Range(0, 59)]
        public int MainCloseMinute { get => _mainCloseMinute; set { _mainCloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _mainCloseMinute = 29;

        // FRANKFURT OR TIME CONFIG
        [Display(Name = "Open Hour",    GroupName = "Frankfurt OR Time Config", Order = 23)] [Range(0, 23)]
        public int ForOpenHour    { get => _forOpenHour;    set { _forOpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _forOpenHour = 9;
        [Display(Name = "Open Minute",  GroupName = "Frankfurt OR Time Config", Order = 24)] [Range(0, 59)]
        public int ForOpenMinute  { get => _forOpenMinute;  set { _forOpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _forOpenMinute = 0;
        [Display(Name = "Close Hour",   GroupName = "Frankfurt OR Time Config", Order = 25)] [Range(0, 23)]
        public int ForCloseHour   { get => _forCloseHour;   set { _forCloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _forCloseHour = 10;
        [Display(Name = "Close Minute", GroupName = "Frankfurt OR Time Config", Order = 26)] [Range(0, 59)]
        public int ForCloseMinute { get => _forCloseMinute; set { _forCloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _forCloseMinute = 0;

        // CUSTOM SESSION 1 TIME CONFIG
        [Display(Name = "Open Hour",    GroupName = "Custom Session 1 Time Config", Order = 27)] [Range(0, 23)]
        public int Cst1OpenHour    { get => _cst1OpenHour;    set { _cst1OpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _cst1OpenHour = 2;
        [Display(Name = "Open Minute",  GroupName = "Custom Session 1 Time Config", Order = 28)] [Range(0, 59)]
        public int Cst1OpenMinute  { get => _cst1OpenMinute;  set { _cst1OpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _cst1OpenMinute = 0;
        [Display(Name = "Close Hour",   GroupName = "Custom Session 1 Time Config", Order = 29)] [Range(0, 23)]
        public int Cst1CloseHour   { get => _cst1CloseHour;   set { _cst1CloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _cst1CloseHour = 7;
        [Display(Name = "Close Minute", GroupName = "Custom Session 1 Time Config", Order = 30)] [Range(0, 59)]
        public int Cst1CloseMinute { get => _cst1CloseMinute; set { _cst1CloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _cst1CloseMinute = 30;

        // CUSTOM SESSION 2 TIME CONFIG
        [Display(Name = "Open Hour",    GroupName = "Custom Session 2 Time Config", Order = 31)] [Range(0, 23)]
        public int Cst2OpenHour    { get => _cst2OpenHour;    set { _cst2OpenHour    = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _cst2OpenHour = 22;
        [Display(Name = "Open Minute",  GroupName = "Custom Session 2 Time Config", Order = 32)] [Range(0, 59)]
        public int Cst2OpenMinute  { get => _cst2OpenMinute;  set { _cst2OpenMinute  = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _cst2OpenMinute = 15;
        [Display(Name = "Close Hour",   GroupName = "Custom Session 2 Time Config", Order = 33)] [Range(0, 23)]
        public int Cst2CloseHour   { get => _cst2CloseHour;   set { _cst2CloseHour   = Math.Clamp(value,0,23); RecalculateValues(); } }
        private int _cst2CloseHour = 2;
        [Display(Name = "Close Minute", GroupName = "Custom Session 2 Time Config", Order = 34)] [Range(0, 59)]
        public int Cst2CloseMinute { get => _cst2CloseMinute; set { _cst2CloseMinute = Math.Clamp(value,0,59); RecalculateValues(); } }
        private int _cst2CloseMinute = 0;

        // PRE-SESSION
        [Display(Name = "Aktiv",       GroupName = "Pre-Session", Order = 34)] public bool PreActive { get; set; } = true;
        [Display(Name = "Color",       GroupName = "Pre-Session", Order = 35)] public System.Windows.Media.Color PreColor { get; set; } = System.Windows.Media.Colors.DodgerBlue;
        [Display(Name = "Chart-Label", GroupName = "Pre-Session", Order = 36)] public string PreGroupLabel { get; set; } = "Frankfurt Pre";
        [Display(Name = "Show Open",   GroupName = "Pre-Session", Order = 37)] public bool ShowPreOpen { get; set; } = true;
        [Display(Name = "Show High",   GroupName = "Pre-Session", Order = 38)] public bool ShowPreHigh { get; set; } = true;
        [Display(Name = "Show Low",    GroupName = "Pre-Session", Order = 39)] public bool ShowPreLow  { get; set; } = true;

        // SESSION 08:00
        [Display(Name = "Aktiv",        GroupName = "Session 08:00", Order = 39)] public bool S08Active { get; set; } = true;
        [Display(Name = "Color",        GroupName = "Session 08:00", Order = 40)] public System.Windows.Media.Color S08Color { get; set; } = System.Windows.Media.Colors.Orange;
        [Display(Name = "Chart-Label",  GroupName = "Session 08:00", Order = 41)] public string S08GroupLabel { get; set; } = "Frankfurt";
        [Display(Name = "Show Open",    GroupName = "Session 08:00", Order = 42)] public bool ShowS08Open  { get; set; } = true;
        [Display(Name = "Show Close",   GroupName = "Session 08:00", Order = 43)] public bool ShowS08Close { get; set; } = true;
        [Display(Name = "Show High",    GroupName = "Session 08:00", Order = 44)] public bool ShowS08High  { get; set; } = true;
        [Display(Name = "Show Low",     GroupName = "Session 08:00", Order = 45)] public bool ShowS08Low   { get; set; } = true;

        // FRANKFURT
        [Display(Name = "Aktiv",        GroupName = "Frankfurt", Order = 49)] public bool MainActive { get; set; } = true;
        [Display(Name = "Color",        GroupName = "Frankfurt", Order = 50)] public System.Windows.Media.Color MainColor { get; set; } = System.Windows.Media.Colors.LimeGreen;
        [Display(Name = "Chart-Label",  GroupName = "Frankfurt", Order = 51)] public string MainGroupLabel { get; set; } = "Frankfurt";
        [Display(Name = "Show Open",    GroupName = "Frankfurt", Order = 52)] public bool ShowMainOpen  { get; set; } = true;
        [Display(Name = "Show Close",   GroupName = "Frankfurt", Order = 53)] public bool ShowMainClose { get; set; } = true;
        [Display(Name = "Show High",    GroupName = "Frankfurt", Order = 54)] public bool ShowMainHigh  { get; set; } = true;
        [Display(Name = "Show Low",     GroupName = "Frankfurt", Order = 55)] public bool ShowMainLow   { get; set; } = true;

        // FRANKFURT OPENING RANGE
        [Display(Name = "Aktiv",        GroupName = "Frankfurt Opening Range", Order = 59)] public bool ForActive { get; set; } = true;
        [Display(Name = "Color",        GroupName = "Frankfurt Opening Range", Order = 60)] public System.Windows.Media.Color ForColor { get; set; } = System.Windows.Media.Colors.Gold;
        [Display(Name = "Chart-Label",  GroupName = "Frankfurt Opening Range", Order = 61)] public string ForGroupLabel { get; set; } = "Frankfurt OR";
        [Display(Name = "Show High",    GroupName = "Frankfurt Opening Range", Order = 62)] public bool ShowForHigh { get; set; } = true;
        [Display(Name = "Show Low",     GroupName = "Frankfurt Opening Range", Order = 63)] public bool ShowForLow  { get; set; } = true;

        // RTH SESSION
        [Display(Name = "Aktiv",          GroupName = "RTH Session", Order = 69)] public bool RthActive { get; set; } = true;
        [Display(Name = "Color",          GroupName = "RTH Session", Order = 70)] public System.Windows.Media.Color RthColor { get; set; } = System.Windows.Media.Colors.DeepSkyBlue;
        [Display(Name = "Chart-Label",    GroupName = "RTH Session", Order = 71)] public string RthGroupLabel { get; set; } = "RTH";
        [Display(Name = "Show RTH Open",  GroupName = "RTH Session", Order = 72)] public bool ShowRthOpen  { get; set; } = true;
        [Display(Name = "Show RTH Close", GroupName = "RTH Session", Order = 73)] public bool ShowRthClose { get; set; } = true;
        [Display(Name = "Show RTH High",  GroupName = "RTH Session", Order = 74)] public bool ShowRthHigh  { get; set; } = true;
        [Display(Name = "Show RTH Low",   GroupName = "RTH Session", Order = 75)] public bool ShowRthLow   { get; set; } = true;

        // RTH OPENING RANGE
        [Display(Name = "Aktiv",        GroupName = "RTH Opening Range", Order = 79)] public bool RorActive { get; set; } = true;
        [Display(Name = "Color",        GroupName = "RTH Opening Range", Order = 80)] public System.Windows.Media.Color RorColor { get; set; } = System.Windows.Media.Colors.Orchid;
        [Display(Name = "Chart-Label",  GroupName = "RTH Opening Range", Order = 81)] public string RorGroupLabel { get; set; } = "RTH OR";
        [Display(Name = "Show OR High", GroupName = "RTH Opening Range", Order = 82)] public bool ShowRorHigh { get; set; } = true;
        [Display(Name = "Show OR Low",  GroupName = "RTH Opening Range", Order = 83)] public bool ShowRorLow  { get; set; } = true;

        // FRANKFURT PREVIOUS DAY
        [Display(Name = "Aktiv",         GroupName = "Frankfurt Previous Day", Order = 89)] public bool FpdActive { get; set; } = true;
        [Display(Name = "Color",         GroupName = "Frankfurt Previous Day", Order = 90)] public System.Windows.Media.Color FpdColor { get; set; } = System.Windows.Media.Colors.Tomato;
        [Display(Name = "Chart-Label",   GroupName = "Frankfurt Previous Day", Order = 91)] public string FpdGroupLabel { get; set; } = "Frankfurt PD";
        [Display(Name = "Show PD High",  GroupName = "Frankfurt Previous Day", Order = 92)] public bool ShowFpdHigh  { get; set; } = true;
        [Display(Name = "Show PD Low",   GroupName = "Frankfurt Previous Day", Order = 93)] public bool ShowFpdLow   { get; set; } = true;
        [Display(Name = "Show PD Open",  GroupName = "Frankfurt Previous Day", Order = 94)] public bool ShowFpdOpen  { get; set; } = true;
        [Display(Name = "Show PD Close", GroupName = "Frankfurt Previous Day", Order = 95)] public bool ShowFpdClose { get; set; } = true;

        // RTH PREVIOUS DAY
        [Display(Name = "Aktiv",         GroupName = "RTH Previous Day", Order = 99)]  public bool RpdActive { get; set; } = true;
        [Display(Name = "Color",         GroupName = "RTH Previous Day", Order = 100)] public System.Windows.Media.Color RpdColor { get; set; } = System.Windows.Media.Colors.MediumPurple;
        [Display(Name = "Chart-Label",   GroupName = "RTH Previous Day", Order = 101)] public string RpdGroupLabel { get; set; } = "RTH PD";
        [Display(Name = "Show PD High",  GroupName = "RTH Previous Day", Order = 102)] public bool ShowRpdHigh  { get; set; } = true;
        [Display(Name = "Show PD Low",   GroupName = "RTH Previous Day", Order = 103)] public bool ShowRpdLow   { get; set; } = true;
        [Display(Name = "Show PD Open",  GroupName = "RTH Previous Day", Order = 104)] public bool ShowRpdOpen  { get; set; } = true;
        [Display(Name = "Show PD Close", GroupName = "RTH Previous Day", Order = 105)] public bool ShowRpdClose { get; set; } = true;

        // CUSTOM SESSION 1
        [Display(Name = "Aktiv",        GroupName = "Custom Session 1", Order = 110)] public bool Cst1Active { get; set; } = false;
        [Display(Name = "Color",        GroupName = "Custom Session 1", Order = 111)] public System.Windows.Media.Color Cst1Color { get; set; } = System.Windows.Media.Colors.Cyan;
        [Display(Name = "Chart-Label",  GroupName = "Custom Session 1", Order = 112)] public string Cst1GroupLabel { get; set; } = "Session 1";
        [Display(Name = "Show Open",    GroupName = "Custom Session 1", Order = 113)] public bool ShowCst1Open  { get; set; } = true;
        [Display(Name = "Show Close",   GroupName = "Custom Session 1", Order = 114)] public bool ShowCst1Close { get; set; } = true;
        [Display(Name = "Show High",    GroupName = "Custom Session 1", Order = 115)] public bool ShowCst1High  { get; set; } = true;
        [Display(Name = "Show Low",     GroupName = "Custom Session 1", Order = 116)] public bool ShowCst1Low   { get; set; } = true;

        // CUSTOM SESSION 2
        [Display(Name = "Aktiv",        GroupName = "Custom Session 2", Order = 120)] public bool Cst2Active { get; set; } = false;
        [Display(Name = "Color",        GroupName = "Custom Session 2", Order = 121)] public System.Windows.Media.Color Cst2Color { get; set; } = System.Windows.Media.Colors.HotPink;
        [Display(Name = "Chart-Label",  GroupName = "Custom Session 2", Order = 122)] public string Cst2GroupLabel { get; set; } = "Session 2";
        [Display(Name = "Show Open",    GroupName = "Custom Session 2", Order = 123)] public bool ShowCst2Open  { get; set; } = true;
        [Display(Name = "Show Close",   GroupName = "Custom Session 2", Order = 124)] public bool ShowCst2Close { get; set; } = true;
        [Display(Name = "Show High",    GroupName = "Custom Session 2", Order = 125)] public bool ShowCst2High  { get; set; } = true;
        [Display(Name = "Show Low",     GroupName = "Custom Session 2", Order = 126)] public bool ShowCst2Low   { get; set; } = true;

        // DayLevel
        private class DayLevel
        {
            public DateTime Date; public int FirstBar = -1;
            public decimal PreOpen=decimal.MinValue,PreHigh=decimal.MinValue,PreLow=decimal.MaxValue;
            public int PreBar=-1,PreHighBar=-1,PreLowBar=-1;
            public decimal S08Open=decimal.MinValue,S08Close=decimal.MinValue,S08High=decimal.MinValue,S08Low=decimal.MaxValue;
            public int S08Start=-1,S08End=-1,S08HighBar=-1,S08LowBar=-1;
            public decimal MainOpen=decimal.MinValue,Main1529Close=decimal.MinValue,MainHigh=decimal.MinValue,MainLow=decimal.MaxValue;
            public int MainStart=-1,MainHighBar=-1,MainLowBar=-1;
            public decimal ForHigh=decimal.MinValue,ForLow=decimal.MaxValue;
            public int ForStart=-1,ForHighBar=-1,ForLowBar=-1;
            public decimal RthOpen=decimal.MinValue,RthCloseVal=decimal.MinValue,RthHigh=decimal.MinValue,RthLow=decimal.MaxValue;
            public int RthStart=-1,RthHighBar=-1,RthLowBar=-1;
            public decimal RorHigh=decimal.MinValue,RorLow=decimal.MaxValue;
            public int RorStart=-1,RorHighBar=-1,RorLowBar=-1;
            public decimal Cst1Open=decimal.MinValue,Cst1Close=decimal.MinValue,Cst1High=decimal.MinValue,Cst1Low=decimal.MaxValue;
            public int Cst1Start=-1,Cst1End=-1,Cst1HighBar=-1,Cst1LowBar=-1;
            public decimal Cst2Open=decimal.MinValue,Cst2Close=decimal.MinValue,Cst2High=decimal.MinValue,Cst2Low=decimal.MaxValue;
            public int Cst2Start=-1,Cst2End=-1,Cst2HighBar=-1,Cst2LowBar=-1;
        }

        private readonly Dictionary<DateTime,DayLevel> _map  = new();
        private readonly List<DayLevel>                _days = new();

        public PaiDailyLines() { EnableCustomDrawing=true; SubscribeToDrawingEvents(DrawingLayouts.Final); DenyToChangePanel=true; }

        // TIME TOTALS
        private int PreOpenTotal   => _preOpenHour*60+_preOpenMinute;
        private int PreCloseTotal  => _preCloseHour*60+_preCloseMinute;
        private int S08OpenTotal   => _s08OpenHour*60+_s08OpenMinute;
        private int S08CloseTotal  => _s08CloseHour*60+_s08CloseMinute;
        private int MainOpenTotal  => _mainOpenHour*60+_mainOpenMinute;
        private int MainCloseTotal => _mainCloseHour*60+_mainCloseMinute;
        private int ForOpenTotal   => _forOpenHour*60+_forOpenMinute;
        private int ForCloseTotal  => _forCloseHour*60+_forCloseMinute;
        private int RthOpenTotal   => _rthOpenHour*60+_rthOpenMinute;
        private int RthCloseTotal  => _rthCloseHour*60+_rthCloseMinute;
        private int RthOrEndTotal  => _rthOrEndHour*60+_rthOrEndMinute;
        private int Cst1OpenTotal  => _cst1OpenHour*60+_cst1OpenMinute;
        private int Cst1CloseTotal => _cst1CloseHour*60+_cst1CloseMinute;
        private int Cst2OpenTotal  => _cst2OpenHour*60+_cst2OpenMinute;
        private int Cst2CloseTotal => _cst2CloseHour*60+_cst2CloseMinute;

        // DYNAMIC LABELS
        private string PreOpenLabel  => $"{_preOpenHour:D2}{_preOpenMinute:D2} {PreGroupLabel} Open";
        private string PreHighLabel  => $"{_preOpenHour:D2}{_preOpenMinute:D2}-{_preCloseHour:D2}{_preCloseMinute:D2} {PreGroupLabel} High";
        private string PreLowLabel   => $"{_preOpenHour:D2}{_preOpenMinute:D2}-{_preCloseHour:D2}{_preCloseMinute:D2} {PreGroupLabel} Low";
        private string S08OpenLabel  => $"{_s08OpenHour:D2}{_s08OpenMinute:D2} {S08GroupLabel} Open";
        private string S08CloseLabel => $"{_s08CloseHour:D2}{_s08CloseMinute:D2} {S08GroupLabel} Close";
        private string S08HighLabel  => $"{_s08OpenHour:D2}{_s08OpenMinute:D2}-{_s08CloseHour:D2}{_s08CloseMinute:D2} {S08GroupLabel} High";
        private string S08LowLabel   => $"{_s08OpenHour:D2}{_s08OpenMinute:D2}-{_s08CloseHour:D2}{_s08CloseMinute:D2} {S08GroupLabel} Low";
        private string MainOpenLabel  => $"{_mainOpenHour:D2}{_mainOpenMinute:D2} {MainGroupLabel} Open";
        private string MainCloseLabel => $"{_mainCloseHour:D2}{_mainCloseMinute:D2} {MainGroupLabel} Close";
        private string MainHighLabel  => $"{_mainOpenHour:D2}{_mainOpenMinute:D2}-{_mainCloseHour:D2}{_mainCloseMinute:D2} {MainGroupLabel} High";
        private string MainLowLabel   => $"{_mainOpenHour:D2}{_mainOpenMinute:D2}-{_mainCloseHour:D2}{_mainCloseMinute:D2} {MainGroupLabel} Low";
        private string ForHighLabel  => $"{_forOpenHour:D2}{_forOpenMinute:D2}-{_forCloseHour:D2}{_forCloseMinute:D2} {ForGroupLabel} High";
        private string ForLowLabel   => $"{_forOpenHour:D2}{_forOpenMinute:D2}-{_forCloseHour:D2}{_forCloseMinute:D2} {ForGroupLabel} Low";
        private string RthOpenLabel  => $"{_rthOpenHour:D2}{_rthOpenMinute:D2} {RthGroupLabel} Open";
        private string RthCloseLabel => $"{_rthCloseHour:D2}{_rthCloseMinute:D2} {RthGroupLabel} Close";
        private string RthHighLabel  => $"{_rthOpenHour:D2}{_rthOpenMinute:D2}-{_rthCloseHour:D2}{_rthCloseMinute:D2} {RthGroupLabel} High";
        private string RthLowLabel   => $"{_rthOpenHour:D2}{_rthOpenMinute:D2}-{_rthCloseHour:D2}{_rthCloseMinute:D2} {RthGroupLabel} Low";
        private string RorHighLabel  => $"{_rthOpenHour:D2}{_rthOpenMinute:D2}-{_rthOrEndHour:D2}{_rthOrEndMinute:D2} {RorGroupLabel} High";
        private string RorLowLabel   => $"{_rthOpenHour:D2}{_rthOpenMinute:D2}-{_rthOrEndHour:D2}{_rthOrEndMinute:D2} {RorGroupLabel} Low";
        private string Cst1OpenLabel  => $"{_cst1OpenHour:D2}{_cst1OpenMinute:D2} {Cst1GroupLabel} Open";
        private string Cst1CloseLabel => $"{_cst1CloseHour:D2}{_cst1CloseMinute:D2} {Cst1GroupLabel} Close";
        private string Cst1HighLabel  => $"{_cst1OpenHour:D2}{_cst1OpenMinute:D2}-{_cst1CloseHour:D2}{_cst1CloseMinute:D2} {Cst1GroupLabel} High";
        private string Cst1LowLabel   => $"{_cst1OpenHour:D2}{_cst1OpenMinute:D2}-{_cst1CloseHour:D2}{_cst1CloseMinute:D2} {Cst1GroupLabel} Low";
        private string Cst2OpenLabel  => $"{_cst2OpenHour:D2}{_cst2OpenMinute:D2} {Cst2GroupLabel} Open";
        private string Cst2CloseLabel => $"{_cst2CloseHour:D2}{_cst2CloseMinute:D2} {Cst2GroupLabel} Close";
        private string Cst2HighLabel  => $"{_cst2OpenHour:D2}{_cst2OpenMinute:D2}-{_cst2CloseHour:D2}{_cst2CloseMinute:D2} {Cst2GroupLabel} High";
        private string Cst2LowLabel   => $"{_cst2OpenHour:D2}{_cst2OpenMinute:D2}-{_cst2CloseHour:D2}{_cst2CloseMinute:D2} {Cst2GroupLabel} Low";

        // TRADED HIGH/LOW
        private decimal GetTradedHigh(IndicatorCandle c) {
            decimal t=(InstrumentInfo!=null&&InstrumentInfo.TickSize>0)?(decimal)InstrumentInfo.TickSize:0.25m;
            for(decimal p=c.High;p>=c.Low;p-=t){var v=c.GetPriceVolumeInfo(p);if(v!=null&&(v.Volume>0||v.Ask>0||v.Bid>0))return p;}
            return c.High; }
        private decimal GetTradedLow(IndicatorCandle c) {
            decimal t=(InstrumentInfo!=null&&InstrumentInfo.TickSize>0)?(decimal)InstrumentInfo.TickSize:0.25m;
            for(decimal p=c.Low;p<=c.High;p+=t){var v=c.GetPriceVolumeInfo(p);if(v!=null&&(v.Volume>0||v.Ask>0||v.Bid>0))return p;}
            return c.Low; }

        // ON CALCULATE
        protected override void OnCalculate(int bar, decimal value) {
            if(bar==0){_map.Clear();_days.Clear();}
            var c=GetCandle(bar);
            var lt=DateTime.SpecifyKind(c.Time,DateTimeKind.Utc).ToLocalTime();
            var date=lt.Date; var tot=lt.Hour*60+lt.Minute;
            if(!_map.TryGetValue(date,out var d)){d=new DayLevel{Date=date,FirstBar=bar};_map[date]=d;_days.Add(d);}

            if(PreActive&&tot>=PreOpenTotal&&tot<=PreCloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.PreBar==-1){d.PreBar=bar;d.PreOpen=c.Open;d.PreHigh=tH;d.PreHighBar=bar;d.PreLow=tL;d.PreLowBar=bar;}
                else{if(tH>d.PreHigh){d.PreHigh=tH;d.PreHighBar=bar;}if(tL<d.PreLow){d.PreLow=tL;d.PreLowBar=bar;}}}

            if(S08Active&&tot>=S08OpenTotal&&tot<=S08CloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.S08Start==-1){d.S08Start=bar;d.S08Open=c.Open;d.S08High=tH;d.S08HighBar=bar;d.S08Low=tL;d.S08LowBar=bar;}
                else{if(tH>d.S08High){d.S08High=tH;d.S08HighBar=bar;}if(tL<d.S08Low){d.S08Low=tL;d.S08LowBar=bar;}}
                d.S08End=bar;d.S08Close=c.Close;}

            if(MainActive&&tot>=MainOpenTotal&&tot<=MainCloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.MainStart==-1){d.MainStart=bar;d.MainOpen=c.Open;d.MainHigh=tH;d.MainHighBar=bar;d.MainLow=tL;d.MainLowBar=bar;}
                else{if(tH>d.MainHigh){d.MainHigh=tH;d.MainHighBar=bar;}if(tL<d.MainLow){d.MainLow=tL;d.MainLowBar=bar;}}
                if(tot==MainCloseTotal)d.Main1529Close=c.Close;}

            if(ForActive&&tot>=ForOpenTotal&&tot<=ForCloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.ForStart==-1){d.ForStart=bar;d.ForHigh=tH;d.ForHighBar=bar;d.ForLow=tL;d.ForLowBar=bar;}
                else{if(tH>d.ForHigh){d.ForHigh=tH;d.ForHighBar=bar;}if(tL<d.ForLow){d.ForLow=tL;d.ForLowBar=bar;}}}

            if(RthActive&&tot>=RthOpenTotal&&tot<=RthCloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.RthStart==-1){d.RthStart=bar;d.RthOpen=c.Open;d.RthHigh=tH;d.RthHighBar=bar;d.RthLow=tL;d.RthLowBar=bar;}
                else{if(tH>d.RthHigh){d.RthHigh=tH;d.RthHighBar=bar;}if(tL<d.RthLow){d.RthLow=tL;d.RthLowBar=bar;}}
                if(tot==RthCloseTotal)d.RthCloseVal=c.Close;}

            if(RorActive&&tot>=RthOpenTotal&&tot<=RthOrEndTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.RorStart==-1){d.RorStart=bar;d.RorHigh=tH;d.RorHighBar=bar;d.RorLow=tL;d.RorLowBar=bar;}
                else{if(tH>d.RorHigh){d.RorHigh=tH;d.RorHighBar=bar;}if(tL<d.RorLow){d.RorLow=tL;d.RorLowBar=bar;}}}

            if(Cst1Active&&tot>=Cst1OpenTotal&&tot<=Cst1CloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.Cst1Start==-1){d.Cst1Start=bar;d.Cst1Open=c.Open;d.Cst1High=tH;d.Cst1HighBar=bar;d.Cst1Low=tL;d.Cst1LowBar=bar;}
                else{if(tH>d.Cst1High){d.Cst1High=tH;d.Cst1HighBar=bar;}if(tL<d.Cst1Low){d.Cst1Low=tL;d.Cst1LowBar=bar;}}
                d.Cst1End=bar;d.Cst1Close=c.Close;}

            if(Cst2Active&&tot>=Cst2OpenTotal&&tot<=Cst2CloseTotal){
                decimal tH=GetTradedHigh(c),tL=GetTradedLow(c);
                if(d.Cst2Start==-1){d.Cst2Start=bar;d.Cst2Open=c.Open;d.Cst2High=tH;d.Cst2HighBar=bar;d.Cst2Low=tL;d.Cst2LowBar=bar;}
                else{if(tH>d.Cst2High){d.Cst2High=tH;d.Cst2HighBar=bar;}if(tL<d.Cst2Low){d.Cst2Low=tL;d.Cst2LowBar=bar;}}
                d.Cst2End=bar;d.Cst2Close=c.Close;}
        }

        // ON RENDER
        protected override void OnRender(RenderContext context, DrawingLayouts layout) {
            if(_days.Count==0)return;
            var font=new RenderFont("Arial",LabelFontSize);
            var xR=ChartInfo!.Region.Right; var xL=ChartInfo!.Region.Left;
            var count=_days.Count; var skip=Math.Max(0,count-DaysToShow);
            var slice=_days.Skip(skip).ToList();
            for(int i=0;i<slice.Count;i++){
                var d=slice[i]; bool isLast=(i==slice.Count-1);
                int xEnd=xR; if(!isLast&&i+1<slice.Count&&slice[i+1].FirstBar>=0)xEnd=ChartInfo.GetXByBar(slice[i+1].FirstBar);

                if(PreActive&&d.PreBar>=0){int x0=ChartInfo.GetXByBar(d.PreBar);
                    int xH=d.PreHighBar>=0?ChartInfo.GetXByBar(d.PreHighBar):x0;
                    int xLo=d.PreLowBar>=0?ChartInfo.GetXByBar(d.PreLowBar):x0;
                    var pen=new RenderPen(ToDrawingColor(PreColor),LineWidth);
                    if(ShowPreOpen&&d.PreOpen!=decimal.MinValue)DrawRay(context,font,pen,PreColor,x0,xEnd,d.PreOpen,PreOpenLabel);
                    if(ShowPreHigh&&d.PreHigh!=decimal.MinValue)DrawRay(context,font,pen,PreColor,xH,xEnd,d.PreHigh,PreHighLabel);
                    if(ShowPreLow&&d.PreLow!=decimal.MaxValue)DrawRay(context,font,pen,PreColor,xLo,xEnd,d.PreLow,PreLowLabel);}

                if(S08Active&&d.S08Start>=0){int xS=ChartInfo.GetXByBar(d.S08Start);
                    int xE=d.S08End>=0?ChartInfo.GetXByBar(d.S08End):xEnd;
                    int xH=d.S08HighBar>=0?ChartInfo.GetXByBar(d.S08HighBar):xS;
                    int xLo=d.S08LowBar>=0?ChartInfo.GetXByBar(d.S08LowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(S08Color),LineWidth);
                    if(ShowS08Open&&d.S08Open!=decimal.MinValue)DrawRay(context,font,pen,S08Color,xS,xEnd,d.S08Open,S08OpenLabel);
                    if(ShowS08Close&&d.S08Close!=decimal.MinValue)DrawRay(context,font,pen,S08Color,xE,xEnd,d.S08Close,S08CloseLabel);
                    if(ShowS08High&&d.S08High!=decimal.MinValue)DrawRay(context,font,pen,S08Color,xH,xEnd,d.S08High,S08HighLabel);
                    if(ShowS08Low&&d.S08Low!=decimal.MaxValue)DrawRay(context,font,pen,S08Color,xLo,xEnd,d.S08Low,S08LowLabel);}

                if(MainActive&&d.MainStart>=0){int xS=ChartInfo.GetXByBar(d.MainStart);
                    int xH=d.MainHighBar>=0?ChartInfo.GetXByBar(d.MainHighBar):xS;
                    int xLo=d.MainLowBar>=0?ChartInfo.GetXByBar(d.MainLowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(MainColor),LineWidth);
                    if(ShowMainOpen&&d.MainOpen!=decimal.MinValue)DrawRay(context,font,pen,MainColor,xS,xEnd,d.MainOpen,MainOpenLabel);
                    if(ShowMainClose&&d.Main1529Close!=decimal.MinValue)DrawRay(context,font,pen,MainColor,xS,xEnd,d.Main1529Close,MainCloseLabel);
                    if(ShowMainHigh&&d.MainHigh!=decimal.MinValue)DrawRay(context,font,pen,MainColor,xH,xEnd,d.MainHigh,MainHighLabel);
                    if(ShowMainLow&&d.MainLow!=decimal.MaxValue)DrawRay(context,font,pen,MainColor,xLo,xEnd,d.MainLow,MainLowLabel);}

                if(ForActive&&d.ForStart>=0){int xS=ChartInfo.GetXByBar(d.ForStart);
                    int xH=d.ForHighBar>=0?ChartInfo.GetXByBar(d.ForHighBar):xS;
                    int xLo=d.ForLowBar>=0?ChartInfo.GetXByBar(d.ForLowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(ForColor),LineWidth);
                    if(ShowForHigh&&d.ForHigh!=decimal.MinValue)DrawRay(context,font,pen,ForColor,xH,xEnd,d.ForHigh,ForHighLabel);
                    if(ShowForLow&&d.ForLow!=decimal.MaxValue)DrawRay(context,font,pen,ForColor,xLo,xEnd,d.ForLow,ForLowLabel);}

                if(RthActive&&d.RthStart>=0){int xS=ChartInfo.GetXByBar(d.RthStart);
                    int xH=d.RthHighBar>=0?ChartInfo.GetXByBar(d.RthHighBar):xS;
                    int xLo=d.RthLowBar>=0?ChartInfo.GetXByBar(d.RthLowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(RthColor),LineWidth);
                    if(ShowRthOpen&&d.RthOpen!=decimal.MinValue)DrawRay(context,font,pen,RthColor,xS,xEnd,d.RthOpen,RthOpenLabel);
                    if(ShowRthClose&&d.RthCloseVal!=decimal.MinValue)DrawRay(context,font,pen,RthColor,xS,xEnd,d.RthCloseVal,RthCloseLabel);
                    if(ShowRthHigh&&d.RthHigh!=decimal.MinValue)DrawRay(context,font,pen,RthColor,xH,xEnd,d.RthHigh,RthHighLabel);
                    if(ShowRthLow&&d.RthLow!=decimal.MaxValue)DrawRay(context,font,pen,RthColor,xLo,xEnd,d.RthLow,RthLowLabel);}

                if(RorActive&&d.RorStart>=0){int xS=ChartInfo.GetXByBar(d.RorStart);
                    int xH=d.RorHighBar>=0?ChartInfo.GetXByBar(d.RorHighBar):xS;
                    int xLo=d.RorLowBar>=0?ChartInfo.GetXByBar(d.RorLowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(RorColor),LineWidth);
                    if(ShowRorHigh&&d.RorHigh!=decimal.MinValue)DrawRay(context,font,pen,RorColor,xH,xEnd,d.RorHigh,RorHighLabel);
                    if(ShowRorLow&&d.RorLow!=decimal.MaxValue)DrawRay(context,font,pen,RorColor,xLo,xEnd,d.RorLow,RorLowLabel);}

                int prevIdx=skip+i-1;
                if(prevIdx>=0&&prevIdx<_days.Count){
                    var pd=_days[prevIdx];
                    if(FpdActive){int xPd=d.MainStart>=0?ChartInfo.GetXByBar(d.MainStart):xL;
                        var penF=new RenderPen(ToDrawingColor(FpdColor),LineWidth);
                        if(ShowFpdOpen&&pd.MainOpen!=decimal.MinValue)DrawRay(context,font,penF,FpdColor,xPd,xEnd,pd.MainOpen,$"{FpdGroupLabel} Open");
                        if(ShowFpdClose&&pd.Main1529Close!=decimal.MinValue)DrawRay(context,font,penF,FpdColor,xPd,xEnd,pd.Main1529Close,$"{FpdGroupLabel} Close");
                        if(ShowFpdHigh&&pd.MainHigh!=decimal.MinValue)DrawRay(context,font,penF,FpdColor,xPd,xEnd,pd.MainHigh,$"{FpdGroupLabel} High");
                        if(ShowFpdLow&&pd.MainLow!=decimal.MaxValue)DrawRay(context,font,penF,FpdColor,xPd,xEnd,pd.MainLow,$"{FpdGroupLabel} Low");}
                    if(RpdActive){int xRd=d.RthStart>=0?ChartInfo.GetXByBar(d.RthStart):xL;
                        var penR=new RenderPen(ToDrawingColor(RpdColor),LineWidth);
                        if(ShowRpdOpen&&pd.RthOpen!=decimal.MinValue)DrawRay(context,font,penR,RpdColor,xRd,xEnd,pd.RthOpen,$"{RpdGroupLabel} Open");
                        if(ShowRpdClose&&pd.RthCloseVal!=decimal.MinValue)DrawRay(context,font,penR,RpdColor,xRd,xEnd,pd.RthCloseVal,$"{RpdGroupLabel} Close");
                        if(ShowRpdHigh&&pd.RthHigh!=decimal.MinValue)DrawRay(context,font,penR,RpdColor,xRd,xEnd,pd.RthHigh,$"{RpdGroupLabel} High");
                        if(ShowRpdLow&&pd.RthLow!=decimal.MaxValue)DrawRay(context,font,penR,RpdColor,xRd,xEnd,pd.RthLow,$"{RpdGroupLabel} Low");}}

                if(Cst1Active&&d.Cst1Start>=0){int xS=ChartInfo.GetXByBar(d.Cst1Start);
                    int xE=d.Cst1End>=0?ChartInfo.GetXByBar(d.Cst1End):xEnd;
                    int xH=d.Cst1HighBar>=0?ChartInfo.GetXByBar(d.Cst1HighBar):xS;
                    int xLo=d.Cst1LowBar>=0?ChartInfo.GetXByBar(d.Cst1LowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(Cst1Color),LineWidth);
                    if(ShowCst1Open&&d.Cst1Open!=decimal.MinValue)DrawRay(context,font,pen,Cst1Color,xS,xEnd,d.Cst1Open,Cst1OpenLabel);
                    if(ShowCst1Close&&d.Cst1Close!=decimal.MinValue)DrawRay(context,font,pen,Cst1Color,xE,xEnd,d.Cst1Close,Cst1CloseLabel);
                    if(ShowCst1High&&d.Cst1High!=decimal.MinValue)DrawRay(context,font,pen,Cst1Color,xH,xEnd,d.Cst1High,Cst1HighLabel);
                    if(ShowCst1Low&&d.Cst1Low!=decimal.MaxValue)DrawRay(context,font,pen,Cst1Color,xLo,xEnd,d.Cst1Low,Cst1LowLabel);}

                if(Cst2Active&&d.Cst2Start>=0){int xS=ChartInfo.GetXByBar(d.Cst2Start);
                    int xE=d.Cst2End>=0?ChartInfo.GetXByBar(d.Cst2End):xEnd;
                    int xH=d.Cst2HighBar>=0?ChartInfo.GetXByBar(d.Cst2HighBar):xS;
                    int xLo=d.Cst2LowBar>=0?ChartInfo.GetXByBar(d.Cst2LowBar):xS;
                    var pen=new RenderPen(ToDrawingColor(Cst2Color),LineWidth);
                    if(ShowCst2Open&&d.Cst2Open!=decimal.MinValue)DrawRay(context,font,pen,Cst2Color,xS,xEnd,d.Cst2Open,Cst2OpenLabel);
                    if(ShowCst2Close&&d.Cst2Close!=decimal.MinValue)DrawRay(context,font,pen,Cst2Color,xE,xEnd,d.Cst2Close,Cst2CloseLabel);
                    if(ShowCst2High&&d.Cst2High!=decimal.MinValue)DrawRay(context,font,pen,Cst2Color,xH,xEnd,d.Cst2High,Cst2HighLabel);
                    if(ShowCst2Low&&d.Cst2Low!=decimal.MaxValue)DrawRay(context,font,pen,Cst2Color,xLo,xEnd,d.Cst2Low,Cst2LowLabel);}
            }
        }

        private void DrawRay(RenderContext context,RenderFont font,RenderPen pen,System.Windows.Media.Color color,int xFrom,int xTo,decimal price,string label){
            var y=ChartInfo!.GetYByPrice(price,false);
            var xC=Math.Max(xFrom,ChartInfo!.Region.Left);
            context.DrawLine(pen,xC,y,xTo,y);
            var full=$"{label}  {price:F2}";
            var sz=context.MeasureString(full,font);
            var lx=xTo-(int)sz.Width-LabelRightOffset; var ly=y-(int)sz.Height-1;
            context.FillRectangle(System.Drawing.Color.FromArgb(170,10,10,10),new System.Drawing.Rectangle(lx-2,ly-1,(int)sz.Width+4,(int)sz.Height+2));
            context.DrawString(full,font,ToDrawingColor(color),lx,ly);}

        private static System.Drawing.Color ToDrawingColor(System.Windows.Media.Color c)=>System.Drawing.Color.FromArgb(c.A,c.R,c.G,c.B);
    }
}
