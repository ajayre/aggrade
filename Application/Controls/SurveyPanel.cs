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
    public partial class SurveyPanel : UserControl, IThemed
    {
        /// <summary>Icon before it was recolored for the theme</summary>
        private Image? OriginalIcon = null;

        public event Action<object> OnClicked = null;

        public string SurveyNameText
        {
            get { return SurveyName.Text; }
            set { SurveyName.Text = value; }
        }

        public string LastModifiedText
        {
            get { return LastModified.Text; }
            set { LastModified.Text = value; }
        }

        private string? _FileName;
        public string? FileName
        {
            get { return _FileName; }
            set { _FileName = value; }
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
            SurveyName.BackColor = RowColor;
            LastModified.BackColor = RowColor;
            Icon.BackColor = RowColor;
            SurveyName.ForeColor = UiTheme.Palette.Text;
            LastModified.ForeColor = UiTheme.Palette.Text;
            Icon.BackgroundImage = UiTheme.TintIcon(OriginalIcon, RowColor);
        }

        public SurveyPanel()
        {
            InitializeComponent();

            SurveyNameText = "Survey Name";
            LastModifiedText = "";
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
    }
}
