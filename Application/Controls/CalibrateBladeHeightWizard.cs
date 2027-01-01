using AgGrade.Controller;
using AgGrade.Data;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    internal partial class CalibrateBladeHeightWizard : WizardControl
    {
        private bool ZeroPositionValid = false;
        private bool MinPositionValid = false;
        private bool MaxPositionValid = false;

        // used to stop measuring the movement, null if it isn't being measured
        private CancellationTokenSource? Measuring = null;
        private bool IsMovementMeasured = false;

        public enum Blades
        {
            Front,
            Rear
        }

        public Blades Blade = Blades.Front;

        public Color PanColor = Color.Black;

        public CalibrateBladeHeightWizard
            (
            Blades Blade,
            Color PanColor
            )
        {
            this.Blade = Blade;
            this.PanColor = PanColor;

            InitializeComponent();
        }

        /// <summary>
        /// Called when the user changes the page
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Pages_SelectedIndexChanged(object sender, EventArgs e)
        {
            // leaving the page stops the blade
            Measuring?.Cancel();

            switch (Pages.SelectedIndex)
            {
                // completed first page, validate inputs
                case 1:
                    ValidateStatusAndSettings();
                    break;

                // finished, keep the results
                case 4:
                    if (CurrentEquipmentSettings != null)
                    {
                        CurrentEquipmentSettings.Save();
                        ResultMsg.Text = IsMovementMeasured ? "Heights and blade movement saved" : "Heights saved. Blade movement was not measured";
                        if (!ZeroPositionValid) ResultMsg.Text += ". Ground level was not captured";
                    }
                    else
                    {
                        ErrorMessage.Text = ResultMsg.Text = "Failed to store result";
                        ErrorMessage.Visible = true;
                    }
                    break;
            }
        }

        /// <summary>
        /// Called when user taps to capture zero position
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CaptureZeroBtn_Click(object sender, EventArgs e)
        {
            if (Controller != null)
            {
                ZeroPositionValid = true;

                if (Blade == Blades.Front)
                {
                    Controller.FrontBladeAtZero();
                }
                else
                {
                    Controller.RearBladeAtZero();
                }

                CaptureZeroBtn.BackColor = Color.FromArgb(0x36, 0x7C, 0x2B);
                CaptureZeroBtn.ForeColor = Color.White;
            }
        }

        private void CalibrateBladeHeightWizard_Load(object sender, EventArgs e)
        {
            RefreshTimer.Start();
        }

        private void ErrorMessage_VisibleChanged(object sender, EventArgs e)
        {
        }

        private void ValidateStatusAndSettings
            (
            )
        {
            ErrorMessage.Visible = false;
            bool CanExecute = true;

            if (CurrentEquipmentStatus == null)
            {
                CanExecute = false;
                ErrorMessage.Text = ResultMsg.Text = "No equipment status found";
                ErrorMessage.Visible = true;
            }
            else if (CurrentEquipmentSettings == null)
            {
                CanExecute = false;
                ErrorMessage.Text = ResultMsg.Text = "No equipment settings found";
                ErrorMessage.Visible = true;
            }
            else
            {
                ResultMsg.Text = "Not run";
            }

            CaptureZeroBtn.Enabled = CanExecute;
            CaptureMaxBtn.Enabled = CanExecute;
            CaptureMinBtn.Enabled = CanExecute;
            MeasureBtn.Enabled = CanExecute;
        }

        /// <summary>
        /// Called when wizard is being shown
        /// </summary>
        public override void Activated
            (
            )
        {
            ValidateStatusAndSettings();

            Height1.ForeColor = UiTheme.MapText(PanColor);
            Height2.ForeColor = UiTheme.MapText(PanColor);
            Height3.ForeColor = UiTheme.MapText(PanColor);
            Height4.ForeColor = UiTheme.MapText(PanColor);
        }

        /// <summary>
        /// Called when wizard stops being shown
        /// </summary>
        public override void Deactivated()
        {
            Measuring?.Cancel();
            RefreshTimer.Stop();
        }

        /// <summary>
        /// Called when user taps on the button to return to the calibration menu
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ReturnBtn_Click(object sender, EventArgs e)
        {
            Exit();
        }

        /// <summary>
        /// Called when user taps on the button to set the minimum height 
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CaptureMinBtn_Click(object sender, EventArgs e)
        {
            if ((CurrentEquipmentStatus != null) && (CurrentEquipmentSettings != null))
            {
                if (Blade == Blades.Front)
                {
                    CurrentEquipmentSettings.FrontPan.MinHeightMm = CurrentEquipmentStatus.FrontPan.BladeHeight;
                }
                else
                {
                    CurrentEquipmentSettings.RearPan.MinHeightMm = CurrentEquipmentStatus.RearPan.BladeHeight;
                }

                CaptureMinBtn.BackColor = Color.FromArgb(0x36, 0x7C, 0x2B);
                CaptureMinBtn.ForeColor = Color.White;
            }
        }

        /// <summary>
        /// Called when user taps on the button to set the maximum height
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void CaptureMaxBtn_Click(object sender, EventArgs e)
        {
            if ((CurrentEquipmentStatus != null) && (CurrentEquipmentSettings != null))
            {
                if (Blade == Blades.Front)
                {
                    CurrentEquipmentSettings.FrontPan.MaxHeightMm = (uint)CurrentEquipmentStatus.FrontPan.BladeHeight;
                }
                else
                {
                    CurrentEquipmentSettings.RearPan.MaxHeightMm = (uint)CurrentEquipmentStatus.RearPan.BladeHeight;
                }

                CaptureMaxBtn.BackColor = Color.FromArgb(0x36, 0x7C, 0x2B);
                CaptureMaxBtn.ForeColor = Color.White;
            }
        }

        /// <summary>
        /// Called when user taps on the button to start or stop measuring the movement of the blade
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void MeasureBtn_Click(object sender, EventArgs e)
        {
            if (Measuring != null)
            {
                Measuring.Cancel();
                return;
            }

            if ((CurrentEquipmentStatus == null) || (CurrentEquipmentSettings == null) || (Controller == null) || (BladeCtrl == null)) return;

            bool IsFront = Blade == Blades.Front;
            EquipmentSettings Settings = CurrentEquipmentSettings;
            BladeCalibrator Calibrator = new BladeCalibrator(BladeCtrl, Controller, CurrentEquipmentStatus, Settings, IsFront);
            Calibrator.OnProgress += ShowMeasureProgress;

            Measuring = new CancellationTokenSource();
            CancellationToken Cancel = Measuring.Token;
            MeasureBtn.Text = "Stop";

            try
            {
                BladeConfiguration Result = await Task.Run(() => Calibrator.Run(Cancel));

                if (IsFront) Settings.FrontBlade = Result; else Settings.RearBlade = Result;
                Settings.Save();
                BladeCtrl.SetEquipmentSettings(Settings);

                IsMovementMeasured = true;
                MeasureBtn.BackColor = Color.FromArgb(0x36, 0x7C, 0x2B);
                MeasureBtn.ForeColor = Color.White;
                MeasureStatus.Text = $"Done\r\n" +
                    $"Down: signal {Result.PWMMinDown}, starts after {Result.DelayDownMs / 1000.0:0.00} s, {Result.SpeedDownMmS} to {Result.FullSpeedDownMmS} mm/s\r\n" +
                    $"Up: signal {Result.PWMMinUp}, starts after {Result.DelayUpMs / 1000.0:0.00} s, {Result.SpeedUpMmS} to {Result.FullSpeedUpMmS} mm/s";
            }
            catch (OperationCanceledException)
            {
                MeasureStatus.Text = "Stopped. Nothing was changed";
            }
            catch (Exception Ex)
            {
                MeasureStatus.Text = Ex.Message;
            }
            finally
            {
                Calibrator.OnProgress -= ShowMeasureProgress;
                Measuring.Dispose();
                Measuring = null;
                MeasureBtn.Text = "Start";
            }
        }

        /// <summary>
        /// Shows what the calibration is doing
        /// </summary>
        /// <param name="Text">Text to show</param>
        private void ShowMeasureProgress
            (
            string Text
            )
        {
            if (!IsHandleCreated || IsDisposed) return;

            BeginInvoke(() => { if (Measuring != null) MeasureStatus.Text = Text; });
        }

        /// <summary>
        /// Called periodically to update the height displays
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void RefreshTimer_Tick(object sender, EventArgs e)
        {
            if (CurrentEquipmentStatus != null)
            {
                if (Blade == Blades.Front)
                {
                    Height1.Text = Height2.Text = Height3.Text = Height4.Text = CurrentEquipmentStatus.FrontPan.BladeHeight.ToString() + " mm";
                }
                else
                {
                    Height1.Text = Height2.Text = Height3.Text = Height4.Text = CurrentEquipmentStatus.RearPan.BladeHeight.ToString() + " mm";
                }
            }
        }
    }
}
