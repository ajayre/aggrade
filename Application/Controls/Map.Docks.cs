using System;
using System.Drawing;

using AgGrade.Data;

namespace AgGrade.Controls
{
    /// <summary>
    /// The docks that float over the map: the name and movement at the top, and the map options at the right
    /// </summary>
    public partial class Map
    {
        /// <summary>Height of the record button before scaling</summary>
        private const float RECORD_BUTTON_HEIGHT = 88F;

        /// <summary>Height of the button to add a benchmark before scaling</summary>
        private const float ADD_BENCHMARK_BUTTON_HEIGHT = 72F;

        /// <summary>Size of the text on the record button before scaling</summary>
        private const float RECORD_LABEL_PX = 16F;

        /// <summary>
        /// Height at the top and bottom of the screen that is covered by docks, before scaling.
        /// Not used when zooming to fit so the ends of the field are not hidden
        /// </summary>
        private const float FIT_RESERVED_HEIGHT = 180F;

        private readonly MapInfoDock InfoDock = new MapInfoDock();
        private readonly MapOptionsDock OptionsDock = new MapOptionsDock();

        private readonly DockButton CutFillMapBtn = new DockButton(UiIcon.CutFill, "Cut / Fill");
        private readonly DockButton ElevationMapBtn = new DockButton(UiIcon.Elevation, "Elevation");
        private readonly DockButton CompletionMapBtn = new DockButton(UiIcon.Completion, "Complete");
        private readonly DockButton SatelliteBtn = new DockButton(UiIcon.Satellite, "Satellite");
        private readonly DockButton ToggleHaulArrowsBtn = new DockButton(UiIcon.Haul, "Haul");
        private readonly DockButton BenchmarkBtn = new DockButton(UiIcon.Benchmark, "Benchmark");
        private readonly DockButton FlowBtn = new DockButton(UiIcon.Flow, "Flow");
        private readonly DockButton PondingBtn = new DockButton(UiIcon.Ponding, "Ponding");
        private readonly DockButton TractorStyleBtn = new DockButton(UiIcon.TractorStyle, "Tractor");
        private readonly DockButton ClearActivityBtn = new DockButton(UiIcon.Clear, "Clear");
        private readonly DockButton BoundaryLeftBtn = new DockButton(UiIcon.BoundaryLeft, "Left edge");
        private readonly DockButton BoundaryRightBtn = new DockButton(UiIcon.BoundaryRight, "Right edge");
        private readonly DockButton StartStopSurveyBtn = new DockButton(UiIcon.Record, "Record");
        private readonly DockButton AddBenchmarkBtn = new DockButton(UiIcon.AddBenchmark, "Add benchmark");
        private readonly DockButton ToggleSurveyCoverageBtn = new DockButton(UiIcon.Coverage, "Coverage");

        /// <summary>
        /// Creates the docks and connects their buttons
        /// </summary>
        private void BuildDocks
            (
            )
        {
            CutFillMapBtn.Click += CutFillMapBtn_Click;
            ElevationMapBtn.Click += ElevationMapBtn_Click;
            CompletionMapBtn.Click += CompletionMapBtn_Click;
            SatelliteBtn.Click += SatelliteBtn_Click;
            ToggleHaulArrowsBtn.Click += ToggleHaulArrowsBtn_Click;
            BenchmarkBtn.Click += BenchmarkBtn_Click;
            FlowBtn.Click += FlowBtn_Click;
            PondingBtn.Click += PondingBtn_Click;
            TractorStyleBtn.Click += TractorStyleBtn_Click;
            ClearActivityBtn.Click += ClearActivityBtn_Click;
            BoundaryLeftBtn.Click += BoundaryLeftBtn_Click;
            BoundaryRightBtn.Click += BoundaryRightBtn_Click;
            StartStopSurveyBtn.Click += StartStopSurveyBtn_Click;
            AddBenchmarkBtn.Click += AddBenchmarkBtn_Click;
            ToggleSurveyCoverageBtn.Click += ToggleSurveyCoverageBtn_Click;

            StartStopSurveyBtn.LabelPx = RECORD_LABEL_PX;

            InfoDock.OnArrangementChanged += LayoutDocks;
            Controls.Add(InfoDock);
            Controls.Add(OptionsDock);
            InfoDock.BringToFront();
            OptionsDock.BringToFront();
        }

        /// <summary>
        /// Scales and positions the docks to suit the size of the map
        /// </summary>
        private void LayoutDocks
            (
            )
        {
            float UiScale = FloatingDock.ScaleFor(ClientSize);
            int Margin = (int)(FloatingDock.EDGE_MARGIN * UiScale);

            InfoDock.UiScale = UiScale;
            OptionsDock.UiScale = UiScale;

            InfoDock.Location = new Point((ClientSize.Width - InfoDock.Width) / 2, Margin);
            OptionsDock.Location = new Point(ClientSize.Width - OptionsDock.Width - Margin, Margin);
        }

        /// <summary>
        /// Called when the map changes size
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnSizeChanged
            (
            EventArgs e
            )
        {
            base.OnSizeChanged(e);
            LayoutDocks();
        }

        /// <summary>
        /// Gets the size of the area to use when zooming to fit
        /// </summary>
        /// <returns>Size in pixels</returns>
        private Size GetFitSize
            (
            )
        {
            int Reserved = (int)(FIT_RESERVED_HEIGHT * FloatingDock.ScaleFor(ClientSize));
            return new Size(MapCanvas.Width, Math.Max(1, MapCanvas.Height - Reserved));
        }

        /// <summary>
        /// Shows which map options are switched on
        /// </summary>
        private void UpdateOptionButtons
            (
            )
        {
            CutFillMapBtn.IsOn = (MapType == MapGenerator.MapTypes.CutFill);
            ElevationMapBtn.IsOn = (MapType == MapGenerator.MapTypes.Elevation);
            CompletionMapBtn.IsOn = (MapType == MapGenerator.MapTypes.Completion);
            SatelliteBtn.IsOn = ShowSatelliteBasemap;
            ToggleHaulArrowsBtn.IsOn = ShowHaulArrows;
            BenchmarkBtn.IsOn = ShowBenchmarks;
            FlowBtn.IsOn = ShowSurfaceFlow;
            PondingBtn.IsOn = ShowPonding;
            ToggleSurveyCoverageBtn.IsOn = ShowSurveyCoverage;

            // show the change right away
            Renderer.RequestFrame();
        }

        /// <summary>
        /// Shows the options for fields
        /// </summary>
        private void ShowFieldUI
            (
            )
        {
            OptionsDock.Clear();
            OptionsDock.AddGroup("MAP", CutFillMapBtn, ElevationMapBtn, CompletionMapBtn, SatelliteBtn);
            OptionsDock.AddGroup("SHOW", ToggleHaulArrowsBtn, BenchmarkBtn, FlowBtn, PondingBtn);
            OptionsDock.AddGroup("TOOLS", TractorStyleBtn, ClearActivityBtn);
            UpdateOptionButtons();
            LayoutDocks();
        }

        /// <summary>
        /// Shows the options for surveying
        /// </summary>
        private void ShowSurveyUI
            (
            )
        {
            OptionsDock.Clear();
            OptionsDock.AddGroup("SURVEY", BoundaryLeftBtn, BoundaryRightBtn);
            OptionsDock.AddWideButton(StartStopSurveyBtn, RECORD_BUTTON_HEIGHT);
            OptionsDock.AddWideButton(AddBenchmarkBtn, ADD_BENCHMARK_BUTTON_HEIGHT);
            OptionsDock.AddGroup("SHOW", ToggleSurveyCoverageBtn, SatelliteBtn);
            OptionsDock.AddGroup("TOOLS", TractorStyleBtn);
            UpdateOptionButtons();
            LayoutDocks();
        }

        /// <summary>
        /// Shows a basic set of options for when no field and no survey are loaded
        /// </summary>
        private void ShowBasicUI
            (
            )
        {
            OptionsDock.Clear();
            OptionsDock.AddGroup("SHOW", SatelliteBtn, TractorStyleBtn);
            UpdateOptionButtons();
            LayoutDocks();
        }

        /// <summary>
        /// Draws the map now instead of waiting for the next refresh, so a new map is never shown empty
        /// </summary>
        public void DrawNow
            (
            )
        {
            Renderer.DrawNow();
            MapCanvas.Invalidate();
        }

        /// <summary>
        /// Stops drawing the map. Must be called when the map is no longer shown
        /// </summary>
        public void Closing
            (
            )
        {
            RefreshTimer.Stop();
            MapCanvas.Renderer = null;
            Renderer.Dispose();
        }
    }
}
