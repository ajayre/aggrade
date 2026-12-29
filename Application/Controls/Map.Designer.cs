namespace AgGrade.Controls
{
    partial class Map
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
            MapCanvas = new PictureBox();
            ((System.ComponentModel.ISupportInitialize)MapCanvas).BeginInit();
            SuspendLayout();
            // 
            // MapCanvas
            // 
            MapCanvas.Dock = DockStyle.Fill;
            MapCanvas.Location = new Point(0, 0);
            MapCanvas.Name = "MapCanvas";
            MapCanvas.Size = new Size(1280, 800);
            MapCanvas.SizeMode = PictureBoxSizeMode.CenterImage;
            MapCanvas.TabIndex = 0;
            MapCanvas.TabStop = false;
            MapCanvas.SizeChanged += MapCanvas_SizeChanged;
            // 
            // Map
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.LightGray;
            Controls.Add(MapCanvas);
            Name = "Map";
            Size = new Size(1280, 800);
            Load += Map_Load;
            ((System.ComponentModel.ISupportInitialize)MapCanvas).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private PictureBox MapCanvas;
    }
}
