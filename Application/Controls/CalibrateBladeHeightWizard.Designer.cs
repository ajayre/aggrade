namespace AgGrade.Controls
{
    partial class CalibrateBladeHeightWizard
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            Pages = new ThemedTabControl();
            tabPage1 = new TabPage();
            Height1 = new TextBox();
            textBox2 = new TextBox();
            CaptureZeroBtn = new Button();
            textBox1 = new TextBox();
            pictureBox1 = new PictureBox();
            tabPage2 = new TabPage();
            Height2 = new TextBox();
            CaptureMinBtn = new Button();
            pictureBox2 = new PictureBox();
            textBox8 = new TextBox();
            PageTwoInstructions = new TextBox();
            tabPage3 = new TabPage();
            Height3 = new TextBox();
            pictureBox3 = new PictureBox();
            textBox5 = new TextBox();
            CaptureMaxBtn = new Button();
            textBox4 = new TextBox();
            tabPage5 = new TabPage();
            Height4 = new TextBox();
            MeasureStatus = new TextBox();
            MeasureBtn = new Button();
            MeasureInstructions = new TextBox();
            tabPage4 = new TabPage();
            ReturnBtn = new Button();
            ResultMsg = new TextBox();
            panel1 = new Panel();
            ErrorMessage = new Label();
            RefreshTimer = new System.Windows.Forms.Timer(components);
            Pages.SuspendLayout();
            tabPage1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
            tabPage2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).BeginInit();
            tabPage3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox3).BeginInit();
            tabPage5.SuspendLayout();
            tabPage4.SuspendLayout();
            panel1.SuspendLayout();
            SuspendLayout();
            // 
            // Pages
            // 
            Pages.Controls.Add(tabPage1);
            Pages.Controls.Add(tabPage2);
            Pages.Controls.Add(tabPage3);
            Pages.Controls.Add(tabPage5);
            Pages.Controls.Add(tabPage4);
            Pages.Dock = DockStyle.Fill;
            Pages.Location = new Point(0, 0);
            Pages.Name = "Pages";
            Pages.SelectedIndex = 0;
            Pages.Size = new Size(800, 462);
            Pages.TabIndex = 0;
            Pages.SelectedIndexChanged += Pages_SelectedIndexChanged;
            // 
            // tabPage1
            // 
            tabPage1.Controls.Add(Height1);
            tabPage1.Controls.Add(textBox2);
            tabPage1.Controls.Add(CaptureZeroBtn);
            tabPage1.Controls.Add(textBox1);
            tabPage1.Controls.Add(pictureBox1);
            tabPage1.Location = new Point(4, 24);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new Padding(3);
            tabPage1.Size = new Size(792, 434);
            tabPage1.TabIndex = 0;
            tabPage1.Text = "tabPage1";
            // 
            // Height1
            // 
            Height1.BackColor = SystemColors.Control;
            Height1.BorderStyle = BorderStyle.None;
            Height1.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
            Height1.Location = new Point(269, 153);
            Height1.Name = "Height1";
            Height1.ReadOnly = true;
            Height1.Size = new Size(83, 29);
            Height1.TabIndex = 27;
            Height1.TabStop = false;
            Height1.Text = "0 mm";
            // 
            // textBox2
            // 
            textBox2.BackColor = SystemColors.Control;
            textBox2.BorderStyle = BorderStyle.None;
            textBox2.Font = new Font("Segoe UI", 16F);
            textBox2.Location = new Point(6, 203);
            textBox2.Multiline = true;
            textBox2.Name = "textBox2";
            textBox2.ReadOnly = true;
            textBox2.Size = new Size(385, 35);
            textBox2.TabIndex = 13;
            textBox2.TabStop = false;
            textBox2.Text = "4. Tap on Next";
            // 
            // CaptureZeroBtn
            // 
            CaptureZeroBtn.Font = new Font("Segoe UI", 18F);
            CaptureZeroBtn.Image = Properties.Resources.height_48px;
            CaptureZeroBtn.ImageAlign = ContentAlignment.MiddleLeft;
            CaptureZeroBtn.Location = new Point(35, 137);
            CaptureZeroBtn.Name = "CaptureZeroBtn";
            CaptureZeroBtn.Size = new Size(228, 60);
            CaptureZeroBtn.TabIndex = 12;
            CaptureZeroBtn.Text = "Capture Height";
            CaptureZeroBtn.TextAlign = ContentAlignment.MiddleRight;
            CaptureZeroBtn.UseVisualStyleBackColor = true;
            CaptureZeroBtn.Click += CaptureZeroBtn_Click;
            // 
            // textBox1
            // 
            textBox1.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            textBox1.BackColor = SystemColors.Control;
            textBox1.BorderStyle = BorderStyle.None;
            textBox1.Font = new Font("Segoe UI", 16F);
            textBox1.Location = new Point(6, 6);
            textBox1.Multiline = true;
            textBox1.Name = "textBox1";
            textBox1.ReadOnly = true;
            textBox1.Size = new Size(457, 159);
            textBox1.TabIndex = 1;
            textBox1.TabStop = false;
            textBox1.Text = "1. Place the pan on a hard, level surface\r\n2. Move the joystick up or down until the blade is just touching the surface\r\n3. Tap on button below";
            // 
            // pictureBox1
            // 
            pictureBox1.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pictureBox1.Image = Properties.Resources.joystick_jog;
            pictureBox1.Location = new Point(668, 6);
            pictureBox1.Name = "pictureBox1";
            pictureBox1.Size = new Size(118, 204);
            pictureBox1.TabIndex = 0;
            pictureBox1.TabStop = false;
            // 
            // tabPage2
            // 
            tabPage2.Controls.Add(Height2);
            tabPage2.Controls.Add(CaptureMinBtn);
            tabPage2.Controls.Add(pictureBox2);
            tabPage2.Controls.Add(textBox8);
            tabPage2.Controls.Add(PageTwoInstructions);
            tabPage2.Location = new Point(4, 24);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new Padding(3);
            tabPage2.Size = new Size(792, 434);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "tabPage2";
            // 
            // Height2
            // 
            Height2.BackColor = SystemColors.Control;
            Height2.BorderStyle = BorderStyle.None;
            Height2.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
            Height2.Location = new Point(267, 97);
            Height2.Name = "Height2";
            Height2.ReadOnly = true;
            Height2.Size = new Size(83, 29);
            Height2.TabIndex = 27;
            Height2.TabStop = false;
            Height2.Text = "0 mm";
            // 
            // CaptureMinBtn
            // 
            CaptureMinBtn.Font = new Font("Segoe UI", 18F);
            CaptureMinBtn.Image = Properties.Resources.height_48px;
            CaptureMinBtn.ImageAlign = ContentAlignment.MiddleLeft;
            CaptureMinBtn.Location = new Point(33, 81);
            CaptureMinBtn.Name = "CaptureMinBtn";
            CaptureMinBtn.Size = new Size(228, 60);
            CaptureMinBtn.TabIndex = 22;
            CaptureMinBtn.Text = "Capture Height";
            CaptureMinBtn.TextAlign = ContentAlignment.MiddleRight;
            CaptureMinBtn.UseVisualStyleBackColor = true;
            CaptureMinBtn.Click += CaptureMinBtn_Click;
            // 
            // pictureBox2
            // 
            pictureBox2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pictureBox2.Image = Properties.Resources.joystick_down;
            pictureBox2.Location = new Point(672, 44);
            pictureBox2.Name = "pictureBox2";
            pictureBox2.Size = new Size(115, 160);
            pictureBox2.TabIndex = 21;
            pictureBox2.TabStop = false;
            // 
            // textBox8
            // 
            textBox8.BackColor = SystemColors.Control;
            textBox8.BorderStyle = BorderStyle.None;
            textBox8.Font = new Font("Segoe UI", 16F);
            textBox8.Location = new Point(6, 150);
            textBox8.Multiline = true;
            textBox8.Name = "textBox8";
            textBox8.ReadOnly = true;
            textBox8.Size = new Size(385, 35);
            textBox8.TabIndex = 20;
            textBox8.TabStop = false;
            textBox8.Text = "3. Tap on Next";
            // 
            // PageTwoInstructions
            // 
            PageTwoInstructions.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            PageTwoInstructions.BackColor = SystemColors.Control;
            PageTwoInstructions.BorderStyle = BorderStyle.None;
            PageTwoInstructions.Font = new Font("Segoe UI", 16F);
            PageTwoInstructions.Location = new Point(6, 9);
            PageTwoInstructions.Multiline = true;
            PageTwoInstructions.Name = "PageTwoInstructions";
            PageTwoInstructions.ReadOnly = true;
            PageTwoInstructions.Size = new Size(437, 68);
            PageTwoInstructions.TabIndex = 18;
            PageTwoInstructions.TabStop = false;
            PageTwoInstructions.Text = "1. Move joystick down as far as blade will go\r\n2. Tap on button below\r\n";
            // 
            // tabPage3
            // 
            tabPage3.BackColor = SystemColors.Control;
            tabPage3.Controls.Add(Height3);
            tabPage3.Controls.Add(pictureBox3);
            tabPage3.Controls.Add(textBox5);
            tabPage3.Controls.Add(CaptureMaxBtn);
            tabPage3.Controls.Add(textBox4);
            tabPage3.Location = new Point(4, 24);
            tabPage3.Name = "tabPage3";
            tabPage3.Padding = new Padding(3);
            tabPage3.Size = new Size(792, 434);
            tabPage3.TabIndex = 2;
            tabPage3.Text = "tabPage3";
            // 
            // Height3
            // 
            Height3.BackColor = SystemColors.Control;
            Height3.BorderStyle = BorderStyle.None;
            Height3.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
            Height3.Location = new Point(267, 97);
            Height3.Name = "Height3";
            Height3.ReadOnly = true;
            Height3.Size = new Size(83, 29);
            Height3.TabIndex = 26;
            Height3.TabStop = false;
            Height3.Text = "0 mm";
            // 
            // pictureBox3
            // 
            pictureBox3.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pictureBox3.Image = Properties.Resources.joystick_up;
            pictureBox3.Location = new Point(670, 10);
            pictureBox3.Name = "pictureBox3";
            pictureBox3.Size = new Size(114, 199);
            pictureBox3.TabIndex = 25;
            pictureBox3.TabStop = false;
            // 
            // textBox5
            // 
            textBox5.BackColor = SystemColors.Control;
            textBox5.BorderStyle = BorderStyle.None;
            textBox5.Font = new Font("Segoe UI", 16F);
            textBox5.Location = new Point(6, 150);
            textBox5.Multiline = true;
            textBox5.Name = "textBox5";
            textBox5.ReadOnly = true;
            textBox5.Size = new Size(385, 35);
            textBox5.TabIndex = 24;
            textBox5.TabStop = false;
            textBox5.Text = "3. Tap on Next";
            // 
            // CaptureMaxBtn
            // 
            CaptureMaxBtn.Font = new Font("Segoe UI", 18F);
            CaptureMaxBtn.Image = Properties.Resources.height_48px;
            CaptureMaxBtn.ImageAlign = ContentAlignment.MiddleLeft;
            CaptureMaxBtn.Location = new Point(33, 81);
            CaptureMaxBtn.Name = "CaptureMaxBtn";
            CaptureMaxBtn.Size = new Size(228, 60);
            CaptureMaxBtn.TabIndex = 23;
            CaptureMaxBtn.Text = "Capture Height";
            CaptureMaxBtn.TextAlign = ContentAlignment.MiddleRight;
            CaptureMaxBtn.UseVisualStyleBackColor = true;
            CaptureMaxBtn.Click += CaptureMaxBtn_Click;
            // 
            // textBox4
            // 
            textBox4.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            textBox4.BackColor = SystemColors.Control;
            textBox4.BorderStyle = BorderStyle.None;
            textBox4.Font = new Font("Segoe UI", 16F);
            textBox4.Location = new Point(6, 9);
            textBox4.Multiline = true;
            textBox4.Name = "textBox4";
            textBox4.ReadOnly = true;
            textBox4.Size = new Size(444, 70);
            textBox4.TabIndex = 19;
            textBox4.TabStop = false;
            textBox4.Text = "1. Move joystick up as far as blade will go\r\n2. Tap on button below\r\n";
            // 
            // tabPage5
            // 
            tabPage5.BackColor = SystemColors.Control;
            tabPage5.Controls.Add(Height4);
            tabPage5.Controls.Add(MeasureStatus);
            tabPage5.Controls.Add(MeasureBtn);
            tabPage5.Controls.Add(MeasureInstructions);
            tabPage5.Location = new Point(4, 24);
            tabPage5.Name = "tabPage5";
            tabPage5.Padding = new Padding(3);
            tabPage5.Size = new Size(792, 434);
            tabPage5.TabIndex = 4;
            tabPage5.Text = "tabPage5";
            // 
            // Height4
            // 
            Height4.BackColor = SystemColors.Control;
            Height4.BorderStyle = BorderStyle.None;
            Height4.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
            Height4.Location = new Point(267, 201);
            Height4.Name = "Height4";
            Height4.ReadOnly = true;
            Height4.Size = new Size(83, 29);
            Height4.TabIndex = 26;
            Height4.TabStop = false;
            Height4.Text = "0 mm";
            // 
            // MeasureStatus
            // 
            MeasureStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            MeasureStatus.BackColor = SystemColors.Control;
            MeasureStatus.BorderStyle = BorderStyle.None;
            MeasureStatus.Font = new Font("Segoe UI", 16F);
            MeasureStatus.Location = new Point(6, 255);
            MeasureStatus.Multiline = true;
            MeasureStatus.Name = "MeasureStatus";
            MeasureStatus.ReadOnly = true;
            MeasureStatus.Size = new Size(780, 100);
            MeasureStatus.TabIndex = 24;
            MeasureStatus.TabStop = false;
            MeasureStatus.Text = "";
            // 
            // MeasureBtn
            // 
            MeasureBtn.Font = new Font("Segoe UI", 18F);
            MeasureBtn.Image = Properties.Resources.height_48px;
            MeasureBtn.ImageAlign = ContentAlignment.MiddleLeft;
            MeasureBtn.Location = new Point(33, 185);
            MeasureBtn.Name = "MeasureBtn";
            MeasureBtn.Size = new Size(228, 60);
            MeasureBtn.TabIndex = 23;
            MeasureBtn.Text = "Start";
            MeasureBtn.UseVisualStyleBackColor = true;
            MeasureBtn.Click += MeasureBtn_Click;
            // 
            // MeasureInstructions
            // 
            MeasureInstructions.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            MeasureInstructions.BackColor = SystemColors.Control;
            MeasureInstructions.BorderStyle = BorderStyle.None;
            MeasureInstructions.Font = new Font("Segoe UI", 16F);
            MeasureInstructions.Location = new Point(6, 9);
            MeasureInstructions.Multiline = true;
            MeasureInstructions.Name = "MeasureInstructions";
            MeasureInstructions.ReadOnly = true;
            MeasureInstructions.Size = new Size(780, 170);
            MeasureInstructions.TabIndex = 19;
            MeasureInstructions.TabStop = false;
            MeasureInstructions.Text = "The blade will move up and down by itself for about a minute\r\n1. Park the tractor with the hydraulics on and the engine at working speed\r\n2. Keep everyone away from the scraper\r\n3. Tap on button below. Tap it again or move the joystick to stop\r\n4. Tap on Next when it is done";
            // 
            // tabPage4
            // 
            tabPage4.BackColor = SystemColors.Control;
            tabPage4.Controls.Add(ReturnBtn);
            tabPage4.Controls.Add(ResultMsg);
            tabPage4.Location = new Point(4, 24);
            tabPage4.Name = "tabPage4";
            tabPage4.Padding = new Padding(3);
            tabPage4.Size = new Size(792, 434);
            tabPage4.TabIndex = 3;
            tabPage4.Text = "tabPage4";
            // 
            // ReturnBtn
            // 
            ReturnBtn.Font = new Font("Segoe UI", 18F);
            ReturnBtn.Image = Properties.Resources.calibration_48px;
            ReturnBtn.ImageAlign = ContentAlignment.MiddleLeft;
            ReturnBtn.Location = new Point(6, 46);
            ReturnBtn.Name = "ReturnBtn";
            ReturnBtn.Size = new Size(339, 60);
            ReturnBtn.TabIndex = 21;
            ReturnBtn.Text = "Return To Calibration List";
            ReturnBtn.TextAlign = ContentAlignment.MiddleRight;
            ReturnBtn.UseVisualStyleBackColor = true;
            ReturnBtn.Click += ReturnBtn_Click;
            // 
            // ResultMsg
            // 
            ResultMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            ResultMsg.BackColor = SystemColors.Control;
            ResultMsg.BorderStyle = BorderStyle.None;
            ResultMsg.Font = new Font("Segoe UI", 16F);
            ResultMsg.Location = new Point(6, 6);
            ResultMsg.Multiline = true;
            ResultMsg.Name = "ResultMsg";
            ResultMsg.ReadOnly = true;
            ResultMsg.Size = new Size(780, 35);
            ResultMsg.TabIndex = 20;
            ResultMsg.TabStop = false;
            ResultMsg.Text = "Result message\r\n";
            // 
            // panel1
            // 
            panel1.BackColor = Color.FromArgb(224, 224, 224);
            panel1.Controls.Add(ErrorMessage);
            panel1.Dock = DockStyle.Bottom;
            panel1.Location = new Point(0, 462);
            panel1.Name = "panel1";
            panel1.Size = new Size(800, 44);
            panel1.TabIndex = 1;
            // 
            // ErrorMessage
            // 
            ErrorMessage.AutoSize = true;
            ErrorMessage.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            ErrorMessage.ForeColor = Color.Red;
            ErrorMessage.Location = new Point(10, 9);
            ErrorMessage.Name = "ErrorMessage";
            ErrorMessage.Size = new Size(139, 25);
            ErrorMessage.TabIndex = 0;
            ErrorMessage.Text = "Error Message";
            ErrorMessage.VisibleChanged += ErrorMessage_VisibleChanged;
            // 
            // RefreshTimer
            // 
            RefreshTimer.Interval = 250;
            RefreshTimer.Tick += RefreshTimer_Tick;
            // 
            // CalibrateBladeHeightWizard
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(Pages);
            Controls.Add(panel1);
            Name = "CalibrateBladeHeightWizard";
            Size = new Size(800, 506);
            Load += CalibrateBladeHeightWizard_Load;
            Pages.ResumeLayout(false);
            tabPage1.ResumeLayout(false);
            tabPage1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
            tabPage2.ResumeLayout(false);
            tabPage2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).EndInit();
            tabPage3.ResumeLayout(false);
            tabPage3.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox3).EndInit();
            tabPage5.ResumeLayout(false);
            tabPage5.PerformLayout();
            tabPage4.ResumeLayout(false);
            tabPage4.PerformLayout();
            panel1.ResumeLayout(false);
            panel1.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private TabControl Pages;
        private TabPage tabPage1;
        private TabPage tabPage2;
        private PictureBox pictureBox1;
        private TextBox textBox1;
        private TextBox textBox2;
        private Button CaptureZeroBtn;
        private TextBox PageTwoInstructions;
        private TextBox textBox8;
        private TabPage tabPage3;
        private Panel panel1;
        private Label ErrorMessage;
        private PictureBox pictureBox2;
        private Button CaptureMinBtn;
        private TabPage tabPage4;
        private TabPage tabPage5;
        private TextBox Height4;
        private TextBox MeasureStatus;
        private TextBox MeasureInstructions;
        private Button MeasureBtn;
        private Button ReturnBtn;
        private TextBox ResultMsg;
        private TextBox textBox4;
        private TextBox textBox5;
        private Button CaptureMaxBtn;
        private PictureBox pictureBox3;
        private TextBox Height3;
        private TextBox Height1;
        private TextBox Height2;
        private System.Windows.Forms.Timer RefreshTimer;
    }
}
