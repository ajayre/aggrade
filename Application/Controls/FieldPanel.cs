using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AgGrade.Controls
{
    public partial class FieldPanel : UserControl, IThemed
    {
        /// <summary>Icon before it was recolored for the theme</summary>
        private Image? OriginalIcon = null;

        /// <summary>Icon on the basemap button before it was recolored for the theme</summary>
        private readonly Image OriginalMapIcon = Properties.Resources.basemap_48px;

        public event Action<object> OnClicked = null;
        public event Action<object> OnDownloadBasemap = null;

        public string FieldNameText
        {
            get { return FieldName.Text; }
            set { FieldName.Text = value; }
        }

        public string LastModifiedText
        {
            get { return LastModified.Text; }
            set { LastModified.Text = value; }
        }

        public bool ShowIcon
        {
            get { return Icon.Visible; }
            set { Icon.Visible = value; }
        }

        public Image? DisplayIcon
        {
            get { return OriginalIcon; }
            set
            {
                OriginalIcon = value;
                ApplyTheme();
            }
        }

        public bool ShowMapButton
        {
            get { return MapIconBtn.Visible; }
            set { MapIconBtn.Visible = value;}
        }

        private string _Folder;
        public string Folder
        {
            get { return _Folder; }
            set { _Folder = value; }
        }

        private string? _DbFile;
        public string? DbFile
        {
            get { return _DbFile; }
            set { _DbFile = value; }
        }

        private bool _Odd;
        public bool Odd
        {
            get { return _Odd; }
            set
            {
                _Odd = value;
                ApplyTheme();
            }
        }

        /// <summary>
        /// Updates the row to match the current theme
        /// </summary>
        public void ApplyTheme
            (
            )
        {
            Color RowColor = Odd ? UiTheme.Palette.RowOdd : UiTheme.Palette.RowEven;
            FieldName.BackColor = RowColor;
            LastModified.BackColor = RowColor;
            Icon.BackColor = RowColor;
            MapIconBtn.BackColor = RowColor;
            FieldName.ForeColor = UiTheme.Palette.Text;
            LastModified.ForeColor = UiTheme.Palette.Text;
            Icon.BackgroundImage = UiTheme.TintIcon(OriginalIcon, RowColor);
            MapIconBtn.BackgroundImage = UiTheme.TintIcon(OriginalMapIcon, RowColor);
        }

        public FieldPanel()
        {
            InitializeComponent();

            FieldNameText = "Field Name";
            LastModifiedText = "Create New";

            DbFile = null;
        }

        /// <summary>
        /// Called when icon is tapped
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void Icon_Click(object sender, EventArgs e)
        {
            OnClicked?.Invoke(this);
        }

        /// <summary>
        /// Called when modified text is tapped
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void LastModified_Click(object sender, EventArgs e)
        {
            OnClicked?.Invoke(this);
        }

        /// <summary>
        /// Called when field name is tapped
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void FieldName_Click(object sender, EventArgs e)
        {
            OnClicked?.Invoke(this);
        }

        private void MapIconBtn_Paint(object sender, PaintEventArgs e)
        {

        }

        /// <summary>
        /// Called when user taps on the basemap button
        /// Downloads the basemap for offline use
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void MapIconBtn_Click(object sender, EventArgs e)
        {
            OnDownloadBasemap?.Invoke(this);
        }
    }
}
