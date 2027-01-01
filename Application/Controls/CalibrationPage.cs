using AgGrade.Controller;
using AgGrade.Data;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    public partial class CalibrationPage : UserControl
    {
        /// <summary>Space around the list of options in pixels. Small so that all options fit without scrolling</summary>
        private const int OPTIONS_MARGIN = 9;

        /// <summary>Space between groups of options in pixels</summary>
        private const int OPTIONS_SPACING = 8;

        private Panel? OptionsTable = null;
        private Wizard? Wizard = null;

        public EquipmentSettings CurrentEquipmentSettings;
        public EquipmentStatus CurrentEquipmentStatus;
        public Field? CurrentField;
        public OGController Controller;
        public BladeController BladeCtrl;

        public Color FrontPanColor = Color.Black;
        public Color RearPanColor = Color.Black;

        public event Action OnEnableBladeLimits = null;
        public event Action OnDisableBladeLimits = null;

        public CalibrationPage()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Hides the list of calibration options
        /// </summary>
        private void HideOptions
            (
            )
        {
            if (OptionsTable != null)
            {
                if (Content.Controls.Contains(OptionsTable)) Content.Controls.Remove(OptionsTable);
                OptionsTable = null;
            }
        }

        /// <summary>
        /// Shows the list of calibration options
        /// </summary>
        private void ShowOptions
            (
            )
        {
            OptionsTable = new Panel();
            OptionsTable.Width = Content.Width - (OPTIONS_MARGIN * 2);
            OptionsTable.Height = Content.Height - (OPTIONS_MARGIN * 2);
            OptionsTable.Left = OPTIONS_MARGIN;
            OptionsTable.Top = OPTIONS_MARGIN;
            OptionsTable.AutoScroll = true;
            OptionsTable.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            OptionsTable.Visible = true;
            OptionsTable.Parent = Content;
            Content.Controls.Add(OptionsTable);

            OptionsTable.Controls.Clear();

            // Add in reverse order so first sorted item appears at top (DockStyle.Top stacks first-added at bottom)
            bool odd = false;

            AddButton("Calibrate Tractor Antenna Location", Properties.Resources.tractor_48px, odd, CalibrateTractorAntenna);
            odd = !odd;

            AddButton("Calibrate Tractor IMU", Properties.Resources.imu_48px, odd, CalibrateIMU, IMUs.Tractor);
            odd = !odd;

            if (CurrentEquipmentSettings.RearPan.Equipped)
            {
                // create spacer
                var spacerpanel = new Panel();
                spacerpanel.Height = OPTIONS_SPACING;
                spacerpanel.Dock = DockStyle.Top;
                OptionsTable.Controls.Add(spacerpanel);

                AddButton("Calibrate Rear Bucket Angle", Properties.Resources.lever_48px, odd, CalibrateRearBucketAngle);
                odd = !odd;
                AddButton("Calibrate Rear Blade Height", Properties.Resources.blade_48px, odd, CalibrateRearBladeHeight);
                odd = !odd;
                AddButton("Calibrate Rear IMU", Properties.Resources.imu_48px, odd, CalibrateIMU, IMUs.Rear);
                odd = !odd;
            }
            if (CurrentEquipmentSettings.FrontPan.Equipped)
            {
                // create spacer
                var spacerpanel = new Panel();
                spacerpanel.Height = OPTIONS_SPACING;
                spacerpanel.Dock = DockStyle.Top;
                OptionsTable.Controls.Add(spacerpanel);

                AddButton("Calibrate Front Bucket Angle", Properties.Resources.lever_48px, odd, CalibrateFrontBucketAngle);
                odd = !odd;
                //AddButton("Calibrate Front Apron Angle", Properties.Resources.lever_48px, odd, CalibrateFrontApronAngle);
                //odd = !odd;
                AddButton("Calibrate Front Blade Height", Properties.Resources.blade_48px, odd, CalibrateFrontBladeHeight);
                odd = !odd;
                AddButton("Calibrate Front IMU", Properties.Resources.imu_48px, odd, CalibrateIMU, IMUs.Front);
                odd = !odd;
            }
            if ((CurrentField != null) && (CurrentField.Benchmarks.Count > 0))
            {
                // create spacer
                var spacerpanel = new Panel();
                spacerpanel.Height = OPTIONS_SPACING;
                spacerpanel.Dock = DockStyle.Top;
                OptionsTable.Controls.Add(spacerpanel);

                AddButton("Calibrate Field Location", Properties.Resources.field_48px, odd, CalibrateFieldLocation);
                odd = !odd;
            }
        }

        /// <summary>
        /// Hides the wizard
        /// </summary>
        private void HideWizard
            (
            )
        {
            if (Wizard != null)
            {
                if (Content.Controls.Contains(Wizard)) { Content.Controls.Remove(Wizard); }
                Wizard.ExitWizard -= Wizard_ExitWizard;
                Wizard = null;
            }
        }

        /// <summary>
        /// Called when the page is being closed
        /// </summary>
        public void Closing
            (
            )
        {
            // if we are currently showing a wizard then tell the wizard we are done
            if ((Wizard != null) && Content.Controls.Contains(Wizard))
            {
                Wizard.Closing();
            }
        }

        /// <summary>
        /// Shows the wizard
        /// </summary>
        private void ShowWizard
            (
            )
        {
            Wizard = new Wizard();
            Wizard.Parent = Content;
            Wizard.Dock = DockStyle.Fill;
            Wizard.CurrentEquipmentStatus = CurrentEquipmentStatus;
            Wizard.CurrentEquipmentSettings = CurrentEquipmentSettings;
            Wizard.Controller = Controller;
            Wizard.BladeCtrl = BladeCtrl;
            Wizard.ExitWizard += Wizard_ExitWizard;
            Content.Controls.Add(Wizard);
        }

        /// <summary>
        /// Called when the wizard requests to exit
        /// </summary>
        /// <param name="obj"></param>
        private void Wizard_ExitWizard(object obj)
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideWizard();
            ShowOptions();

            OnEnableBladeLimits?.Invoke();
        }

        /// <summary>
        /// Called when user taps on the button to calibrate the field location
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateFieldLocation
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Field Location";
            Wizard!.Content = new CalibrateFieldWizard(CurrentField);
            OnEnableBladeLimits?.Invoke();
        }

        /// <summary>
        /// Called when user taps on the button to calibrate the tractor antenna
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateTractorAntenna
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Tractor Antenna Location";
            Wizard!.Content = new CalibrateTractorAntennaWizard();
            OnEnableBladeLimits?.Invoke();
        }

        /// <summary>
        /// Calibrates an IMU
        /// </summary>
        private void CalibrateIMU
            (
            object Sender
            )
        {
            IMUs IMU = (IMUs)(Sender as ButtonPanel)!.Tag!;

            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();

            System.Drawing.Color TextColor = System.Drawing.Color.Black;

            switch (IMU)
            {
                case IMUs.Tractor:
                    Wizard!.Name = "Tractor IMU";
                    TextColor = System.Drawing.Color.Black;
                    break;

                case IMUs.Front:
                    Wizard!.Name = "Front Pan IMU";
                    TextColor = FrontPanColor;
                    break;

                case IMUs.Rear:
                    Wizard!.Name = "Rear Pan IMU";
                    TextColor = RearPanColor;
                    break;
            }

            Wizard!.Content = new CalibrateIMUWizard(IMU, TextColor);
            OnEnableBladeLimits?.Invoke();
        }

        /// <summary>
        /// Called when the user taps on the button to calibrate the front blade height
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateFrontBladeHeight
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Front Blade Height";
            Wizard!.Content = new CalibrateBladeHeightWizard(CalibrateBladeHeightWizard.Blades.Front, FrontPanColor);
            OnDisableBladeLimits?.Invoke();
        }

        /// <summary>
        /// Called when the user taps on the button to calibrate the rear blade height
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateRearBladeHeight
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Rear Blade Height";
            Wizard!.Content = new CalibrateBladeHeightWizard(CalibrateBladeHeightWizard.Blades.Rear, RearPanColor);
            OnDisableBladeLimits?.Invoke();
        }

        /// <summary>
        /// Called when the user taps on the buttom to calibrate the front bucket angle
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateFrontBucketAngle
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Front Bucket Angle";
            Wizard!.Content = new CalibrateBucketAngleWizard(CalibrateBucketAngleWizard.Blades.Front, FrontPanColor);
        }

        /// <summary>
        /// Called when the user taps on the buttom to calibrate the rear bucket angle
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateRearBucketAngle
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Rear Bucket Angle";
            Wizard!.Content = new CalibrateBucketAngleWizard(CalibrateBucketAngleWizard.Blades.Rear, RearPanColor);
        }

        /// <summary>
        /// Called when the user taps on the button to calibrate the front apron angle
        /// </summary>
        /// <param name="Sender"></param>
        private void CalibrateFrontApronAngle
            (
            object Sender
            )
        {
            using RedrawPause Pause = new RedrawPause(Content);

            HideOptions();
            ShowWizard();
            Wizard!.Name = "Front Apron Angle";
            Wizard!.Content = new CalibrateApronAngleWizard(CalibrateApronAngleWizard.Blades.Front, FrontPanColor);
        }

        /// <summary>
        /// Adds a new button
        /// </summary>
        /// <param name="Text">Text to display on button</param>
        /// <param name="Icon">Icon to show</param>
        /// <param name="Odd">true to use secondary color</param>
        /// <param name="OnClicked">Handler when button is clicked/tapped</param>
        /// <param name="Parameter">Optional parameter to pass to handler</param>
        private void AddButton
            (
            string Text,
            Image? Icon,
            bool Odd,
            Action<object> OnClicked,
            object? Parameter = null
            )
        {
            var panel = new ButtonPanel();
            panel.OnClicked += OnClicked;
            panel.Odd = Odd;
            panel.CaptionText = Text;
            panel.DisplayIcon = Icon;
            panel.Dock = DockStyle.Top;
            panel.Tag = Parameter;
            OptionsTable?.Controls.Add(panel);
        }

        private void CalibrationPage_Load(object sender, EventArgs e)
        {
            ShowOptions();
        }
    }
}
