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
    public partial class SectionTitle : UserControl, IThemed
    {
        public string TitleText
        {
            get { return Title.Text; }
            set { Title.Text = value; }
        }

        public SectionTitle()
        {
            InitializeComponent();

            TitleText = "Section Title";
        }

        /// <summary>
        /// Updates the title bar to match the current theme
        /// </summary>
        public void ApplyTheme
            (
            )
        {
            panel1.BackColor = UiTheme.Palette.Panel;
            Title.BackColor = UiTheme.Palette.Panel;
            Title.ForeColor = UiTheme.Palette.Text;
            panel2.BackColor = UiTheme.Palette.OnBorder;
        }
    }
}
