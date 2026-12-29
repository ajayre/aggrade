using System.Drawing;

namespace AgGrade.Controls
{
    /// <summary>
    /// The set of colors used to draw the user interface in one theme.
    /// The dark values are shared with AgGrade Designer so the two applications look like one family
    /// </summary>
    public class UiPalette
    {
        /// <summary>Background behind pages and docks</summary>
        public Color Page { get; private set; }

        /// <summary>Background of docks, title bars and footers</summary>
        public Color Panel { get; private set; }

        /// <summary>Background of buttons on pages</summary>
        public Color Raised { get; private set; }

        /// <summary>Outlines and separators</summary>
        public Color Border { get; private set; }

        /// <summary>Background of controls that accept input</summary>
        public Color Input { get; private set; }

        /// <summary>Background of an input that contains an invalid value</summary>
        public Color InvalidInput { get; private set; }

        /// <summary>Main text and icon color</summary>
        public Color Text { get; private set; }

        /// <summary>Less important text</summary>
        public Color TextDim { get; private set; }

        /// <summary>Text of something that cannot be used now. Still has to be readable</summary>
        public Color TextDisabled { get; private set; }

        /// <summary>Highlighted part of icons</summary>
        public Color Accent { get; private set; }

        /// <summary>Group headings</summary>
        public Color Heading { get; private set; }

        /// <summary>Background of something that is switched on</summary>
        public Color OnFill { get; private set; }

        /// <summary>Outline of something that is switched on</summary>
        public Color OnBorder { get; private set; }

        /// <summary>Highlighted part of icons on something that is switched on</summary>
        public Color OnAccent { get; private set; }

        /// <summary>Background of a blade control in manual mode</summary>
        public Color ManualFill { get; private set; }

        /// <summary>Outline of a blade control in manual mode</summary>
        public Color ManualBorder { get; private set; }

        /// <summary>Background of odd rows in lists</summary>
        public Color RowOdd { get; private set; }

        /// <summary>Background of even rows in lists</summary>
        public Color RowEven { get; private set; }

        /// <summary>Text about the front pan</summary>
        public Color FrontText { get; private set; }

        /// <summary>Text about the rear pan</summary>
        public Color RearText { get; private set; }

        /// <summary>Sensor light that is OK</summary>
        public Color LedOk { get; private set; }

        /// <summary>Sensor light with a warning</summary>
        public Color LedWarning { get; private set; }

        /// <summary>Sensor light with an error</summary>
        public Color LedError { get; private set; }

        /// <summary>Sensor light for something that is not fitted</summary>
        public Color LedDisabled { get; private set; }

        /// <summary>Sensor light during the off phase of a flash</summary>
        public Color LedOff { get; private set; }

        /// <summary>Header of the front blade card. Same in both themes</summary>
        static public readonly Color FRONT_FILL = Color.FromArgb(0x41, 0x69, 0xE1);

        /// <summary>Header of the rear blade card. Same in both themes</summary>
        static public readonly Color REAR_FILL = Color.FromArgb(0x8A, 0x62, 0x00);

        /// <summary>Background for emergency stop and for stopping a recording. Same in both themes</summary>
        static public readonly Color STOP_FILL = Color.FromArgb(0xC4, 0x20, 0x1A);

        /// <summary>Text and icons on top of a strong fill color. Same in both themes</summary>
        static public readonly Color ON_FILL_TEXT = Color.White;

        /// <summary>
        /// The dark theme
        /// </summary>
        static public readonly UiPalette DARK = new UiPalette
        {
            Page = Color.FromArgb(0x1A, 0x1D, 0x1A),
            Panel = Color.FromArgb(0x25, 0x28, 0x25),
            Raised = Color.FromArgb(0x2E, 0x33, 0x2E),
            Border = Color.FromArgb(0x4A, 0x52, 0x4A),
            Input = Color.FromArgb(0x12, 0x14, 0x12),
            InvalidInput = Color.FromArgb(0x6B, 0x1F, 0x1F),
            Text = Color.FromArgb(0xE8, 0xEC, 0xE8),
            TextDim = Color.FromArgb(0xAE, 0xB9, 0xAE),
            TextDisabled = Color.FromArgb(0x8E, 0x98, 0x8E),
            Accent = Color.FromArgb(0x5C, 0xD6, 0x2B),
            Heading = Color.FromArgb(0x00, 0xCD, 0x00),
            OnFill = Color.FromArgb(0x1A, 0x5C, 0x1A),
            OnBorder = Color.FromArgb(0x00, 0xCD, 0x00),
            OnAccent = Color.FromArgb(0x5C, 0xD6, 0x2B),
            ManualFill = Color.FromArgb(0x7A, 0x15, 0x12),
            ManualBorder = Color.FromArgb(0xFF, 0x5A, 0x4F),
            RowOdd = Color.FromArgb(0x2F, 0x35, 0x2F),
            RowEven = Color.FromArgb(0x27, 0x2C, 0x27),
            FrontText = Color.FromArgb(0x93, 0xA9, 0xFF),
            RearText = Color.FromArgb(0xF0, 0xBE, 0x3C),
            LedOk = Color.FromArgb(0x00, 0xCD, 0x00),
            LedWarning = Color.FromArgb(0xFF, 0x95, 0x00),
            LedError = Color.FromArgb(0xFF, 0x3B, 0x30),
            LedDisabled = Color.FromArgb(0x6B, 0x74, 0x6B),
            LedOff = Color.FromArgb(0x12, 0x14, 0x12)
        };

        /// <summary>
        /// The light theme. Uses strong contrast so it can be read in direct sunlight
        /// </summary>
        static public readonly UiPalette LIGHT = new UiPalette
        {
            Page = Color.FromArgb(0xEC, 0xF0, 0xEC),
            Panel = Color.FromArgb(0xFB, 0xFD, 0xFB),
            Raised = Color.FromArgb(0xFD, 0xFE, 0xFD),
            Border = Color.FromArgb(0x76, 0x82, 0x76),
            Input = Color.FromArgb(0xFE, 0xFF, 0xFE),
            InvalidInput = Color.FromArgb(0xFF, 0xC4, 0xC4),
            Text = Color.FromArgb(0x0C, 0x10, 0x0C),
            TextDim = Color.FromArgb(0x38, 0x43, 0x38),
            TextDisabled = Color.FromArgb(0x5E, 0x68, 0x5E),
            Accent = Color.FromArgb(0x0A, 0x7D, 0x0A),
            Heading = Color.FromArgb(0x06, 0x66, 0x06),
            OnFill = Color.FromArgb(0x0B, 0x6B, 0x0B),
            OnBorder = Color.FromArgb(0x06, 0x48, 0x06),
            OnAccent = Color.FromArgb(0xB4, 0xF5, 0x9A),
            ManualFill = Color.FromArgb(0xB3, 0x26, 0x1E),
            ManualBorder = Color.FromArgb(0x6E, 0x10, 0x0C),
            RowOdd = Color.FromArgb(0xDC, 0xE4, 0xDC),
            RowEven = Color.FromArgb(0xF7, 0xF9, 0xF7),
            FrontText = Color.FromArgb(0x1F, 0x43, 0xB8),
            RearText = Color.FromArgb(0x74, 0x52, 0x00),
            LedOk = Color.FromArgb(0x00, 0x96, 0x00),
            LedWarning = Color.FromArgb(0xE8, 0x7A, 0x00),
            LedError = Color.FromArgb(0xE0, 0x10, 0x08),
            LedDisabled = Color.FromArgb(0xA6, 0xAE, 0xA6),
            LedOff = Color.FromArgb(0xE2, 0xE8, 0xE2)
        };

        /// <summary>
        /// Palettes are fixed so only this class can create them
        /// </summary>
        private UiPalette
            (
            )
        {
        }
    }
}
