using System;
using System.Drawing;
using System.Windows.Forms;

using AgGrade.Controls;
using AgGrade.Data;

using Timer = System.Windows.Forms.Timer;

namespace AgGrade
{
    /// <summary>
    /// The docks that float over the map and pages: blade cards, zoom, navigation and sensor lights.
    /// Also switches between the dark and light themes
    /// </summary>
    public partial class MainForm
    {
        /// <summary>How often to update the blade heights and loads</summary>
        private const int READOUT_PERIOD_MS = 250;

        /// <summary>Space between the two blade cards before scaling</summary>
        private const float CARD_GAP = 16F;

        /// <summary>Space between the two small blade cards next to pages before scaling</summary>
        private const float COMPACT_CARD_GAP = 8F;

        /// <summary>Space between pages and the docks around them before scaling</summary>
        private const float PAGE_GAP = 10F;

        /// <summary>Size of zoom buttons before scaling</summary>
        static private readonly SizeF ZOOM_BUTTON_SIZE = new SizeF(72F, 66F);

        /// <summary>Size of navigation buttons before scaling</summary>
        static private readonly SizeF NAVIGATION_BUTTON_SIZE = new SizeF(74F, 70F);

        private readonly BladeCard FrontBladeCard = new BladeCard(true);
        private readonly BladeCard RearBladeCard = new BladeCard(false);
        private readonly ButtonDock ZoomDock = new ButtonDock(ZOOM_BUTTON_SIZE, true);
        private readonly ButtonDock NavigationDock = new ButtonDock(NAVIGATION_BUTTON_SIZE, false);
        private readonly Controls.StatusBar StatusBar = new Controls.StatusBar();

        private readonly DockButton ZoomFitBtn = new DockButton(UiIcon.ZoomFit, "Fit");
        private readonly DockButton ZoomInBtn = new DockButton(UiIcon.ZoomIn, "Zoom in");
        private readonly DockButton ZoomOutBtn = new DockButton(UiIcon.ZoomOut, "Zoom out");

        private readonly DockButton MapBtn = new DockButton(UiIcon.Map, "Map");
        private readonly DockButton SurveyBtn = new DockButton(UiIcon.Survey, "Survey");
        private readonly DockButton OpenFieldBtn = new DockButton(UiIcon.Field, "Field");
        private readonly DockButton StatusBtn = new DockButton(UiIcon.Status, "Status");
        private readonly DockButton CalibrationBtn = new DockButton(UiIcon.Calibrate, "Calibrate");
        private readonly DockButton EditSettingsBtn = new DockButton(UiIcon.Settings, "Settings");
        private readonly DockButton EditEquipmentBtn = new DockButton(UiIcon.Equipment, "Equipment");
        private readonly DockButton ThemeBtn = new DockButton(UiIcon.Sun, "Light");

        private readonly Timer ReadoutTimer = new Timer();

        /// <summary>
        /// Creates the docks and connects their buttons
        /// </summary>
        private void BuildDocks
            (
            )
        {
            FrontBladeCard.OnModeTapped += FrontBladeCard_OnModeTapped;
            FrontBladeCard.OnLoadTapped += () => { ResetPanLoad(true); };
            RearBladeCard.OnModeTapped += RearBladeCard_OnModeTapped;
            RearBladeCard.OnLoadTapped += () => { ResetPanLoad(false); };

            ZoomFitBtn.Click += ZoomFitBtn_Click;
            ZoomInBtn.Click += ZoomInBtn_Click;
            ZoomOutBtn.Click += ZoomOutBtn_Click;
            ZoomDock.AddButton(ZoomFitBtn);
            ZoomDock.AddButton(ZoomInBtn);
            ZoomDock.AddButton(ZoomOutBtn);

            MapBtn.Click += MapBtn_Click;
            SurveyBtn.Click += SurveyBtn_Click;
            OpenFieldBtn.Click += OpenFieldBtn_Click;
            StatusBtn.Click += StatusBtn_Click;
            CalibrationBtn.Click += CalibrationBtn_Click;
            EditSettingsBtn.Click += EditSettingsBtn_Click;
            EditEquipmentBtn.Click += EditEquipmentBtn_Click;
            ThemeBtn.Click += ThemeBtn_Click;
            NavigationDock.AddButton(MapBtn);
            NavigationDock.AddButton(SurveyBtn, true);
            NavigationDock.AddButton(OpenFieldBtn);
            NavigationDock.AddButton(StatusBtn, true);
            NavigationDock.AddButton(CalibrationBtn);
            NavigationDock.AddButton(EditSettingsBtn);
            NavigationDock.AddButton(EditEquipmentBtn);
            NavigationDock.AddButton(ThemeBtn, true);

            StatusBar.OnArrangementChanged += LayoutDocks;

            FloatingDock[] Docks = { FrontBladeCard, RearBladeCard, ZoomDock, NavigationDock, StatusBar };
            foreach (FloatingDock Dock in Docks)
            {
                Controls.Add(Dock);
                Dock.BringToFront();
            }

            ReadoutTimer.Interval = READOUT_PERIOD_MS;
            ReadoutTimer.Tick += (sender, e) => { UpdateReadouts(); };
            ReadoutTimer.Start();
        }

        /// <summary>
        /// Scales and positions the docks, and the map or page, to suit the size of the window
        /// </summary>
        private void LayoutDocks
            (
            )
        {
            // nothing to do when the window is minimized
            if ((ClientSize.Width == 0) || (ClientSize.Height == 0)) return;

            float UiScale = FloatingDock.ScaleFor(ClientSize);
            int Margin = (int)(FloatingDock.EDGE_MARGIN * UiScale);

            FrontBladeCard.UiScale = UiScale;
            RearBladeCard.UiScale = UiScale;
            ZoomDock.UiScale = UiScale;
            NavigationDock.UiScale = UiScale;
            StatusBar.UiScale = UiScale;

            ZoomDock.Location = new Point(Margin, ClientSize.Height - ZoomDock.Height - Margin);
            StatusBar.Location = new Point(ClientSize.Width - StatusBar.Width - Margin, ClientSize.Height - StatusBar.Height - Margin);

            // centered unless that would cover the sensor lights
            int NavigationLeft = (ClientSize.Width - NavigationDock.Width) / 2;
            int NavigationLimit = StatusBar.Left - NavigationDock.Width - (int)(PAGE_GAP * UiScale);
            NavigationDock.Location = new Point(Math.Min(NavigationLeft, NavigationLimit), ClientSize.Height - NavigationDock.Height - Margin);

            // zooming is only possible on the map
            bool IsMapShown = (GetMap() != null);
            ZoomDock.Visible = IsMapShown;

            FrontBladeCard.IsCompact = !IsMapShown;
            RearBladeCard.IsCompact = !IsMapShown;

            if (IsMapShown)
            {
                FrontBladeCard.Location = new Point(Margin, Margin);
                RearBladeCard.Location = new Point(Margin, Margin + (int)((BladeCard.CARD_HEIGHT + CARD_GAP) * UiScale));

                ContentPanel.Bounds = ClientRectangle;
            }
            else
            {
                // the blade buttons have to stay reachable, so they move below the page
                FrontBladeCard.Location = new Point(Margin, NavigationDock.Top);
                RearBladeCard.Location = new Point(Margin + (int)((BladeCard.COMPACT_WIDTH + COMPACT_CARD_GAP) * UiScale), NavigationDock.Top);

                int PageBottom = NavigationDock.Top - (int)(PAGE_GAP * UiScale);
                ContentPanel.Bounds = new Rectangle(Margin, Margin, ClientSize.Width - (Margin * 2), PageBottom - Margin);
            }
        }

        /// <summary>
        /// Called when the window changes size
        /// </summary>
        /// <param name="e">Not used</param>
        protected override void OnResize
            (
            EventArgs e
            )
        {
            base.OnResize(e);

            // the first resize happens before the docks have been added
            if (NavigationDock.Parent != null) LayoutDocks();
        }

        /// <summary>
        /// Updates the docks to match the map or page that has just been opened
        /// </summary>
        /// <param name="ActiveBtn">Navigation button for the page</param>
        private void PageOpened
            (
            DockButton ActiveBtn
            )
        {
            DockButton[] PageButtons = { MapBtn, SurveyBtn, OpenFieldBtn, StatusBtn, CalibrationBtn, EditSettingsBtn, EditEquipmentBtn };
            foreach (DockButton PageBtn in PageButtons)
            {
                PageBtn.IsOn = (PageBtn == ActiveBtn);
            }

            LayoutDocks();
            UpdateReadouts();
        }

        /// <summary>
        /// Shows the current blade heights and loads. Only shown over a map of a field
        /// </summary>
        private void UpdateReadouts
            (
            )
        {
            bool ShowReadouts = (GetMap() != null) && (CurrentField != null);
            FrontBladeCard.ShowReadouts = ShowReadouts;
            RearBladeCard.ShowReadouts = ShowReadouts;

            if (ShowReadouts)
            {
                FrontBladeCard.SetReadouts(CurrentEquipmentStatus.FrontPan.BladeHeight, CurrentEquipmentStatus.FrontPan.LoadLCY);
                RearBladeCard.SetReadouts(CurrentEquipmentStatus.RearPan.BladeHeight, CurrentEquipmentStatus.RearPan.LoadLCY);
            }
        }

        /// <summary>
        /// Shows the state of a pan on its card
        /// </summary>
        /// <param name="Card">Card to change</param>
        /// <param name="State">State to show</param>
        private void ShowPanState
            (
            BladeCard Card,
            PanIndicatorStates State
            )
        {
            switch (State)
            {
                default:
                case PanIndicatorStates.None: Card.ShowState(null, string.Empty); break;
                case PanIndicatorStates.Cutting: Card.ShowState(UiIcon.Cut, "Cutting"); break;
                case PanIndicatorStates.Filling: Card.ShowState(UiIcon.Fill, "Filling"); break;
                case PanIndicatorStates.Transport: Card.ShowState(UiIcon.Transport, "Transport"); break;
            }
        }

        /// <summary>
        /// Shows the user interface in the theme from the application settings
        /// </summary>
        private void ApplyTheme
            (
            )
        {
            using RedrawPause Pause = new RedrawPause(ContentPanel);

            UiTheme.Select(CurrentAppSettings.Theme);

            // the button shows the theme that it switches to
            ThemeBtn.Icon = UiTheme.IsDark ? UiIcon.Sun : UiIcon.Moon;
            ThemeBtn.Text = UiTheme.IsDark ? "Light" : "Dark";

            BackColor = UiTheme.Palette.Page;
            UiTheme.Apply(this);
        }

        /// <summary>
        /// Called when user taps on the button to switch between the dark and light themes
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ThemeBtn_Click
            (
            object? sender,
            EventArgs e
            )
        {
            CurrentAppSettings.Theme = UiTheme.IsDark ? AppSettings.UiThemes.Light : AppSettings.UiThemes.Dark;
            CurrentAppSettings.Save();
            ApplyTheme();
        }
    }
}
