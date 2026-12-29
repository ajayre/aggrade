namespace AgGrade.Controls
{
    /// <summary>
    /// Implemented by controls that pick their own colors instead of having them assigned by UiTheme
    /// </summary>
    public interface IThemed
    {
        /// <summary>
        /// Updates the colors of the control to match the current theme
        /// </summary>
        void ApplyTheme
            (
            );
    }
}
