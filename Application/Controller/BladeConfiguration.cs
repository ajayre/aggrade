using System.Xml.Linq;

namespace AgGrade.Controller
{
    public class BladeConfiguration
    {
        public uint PWMGainUp;
        public uint PWMGainDown;
        public uint PWMMinUp;
        public uint PWMMinDown;
        public uint PWMMaxUp;
        public uint PWMMaxDown;
        public uint IntegralMultiplier;
        public uint Deadband;

        // how the blade responds, measured by the blade height calibration.
        // Delay is from sending a height until the blade moves, speed is how fast the height then changes.
        // Speed is with the minimum PWM, which is used for short moves. Full speed is with the maximum PWM
        public uint DelayUpMs;
        public uint DelayDownMs;
        public uint SpeedUpMmS;
        public uint SpeedDownMmS;
        public uint FullSpeedUpMmS;
        public uint FullSpeedDownMmS;

        public BladeConfiguration()
        {
            PWMGainUp = 5;
            PWMGainDown = 5;
            // smallest signal that moves the blade. The valve doesn't open below about 128
            PWMMinUp = 160;
            PWMMinDown = 160;
            PWMMaxUp = 255;
            PWMMaxDown = 255;
            IntegralMultiplier = 20;
            Deadband = 3;

            // until they are measured assume that lowering is fast and raising is slow,
            // then a cut starts a little late and ends a little early
            DelayUpMs = 300;
            DelayDownMs = 100;
            SpeedUpMmS = 30;
            SpeedDownMmS = 80;
            FullSpeedUpMmS = 30;
            FullSpeedDownMmS = 80;
        }

        /// <summary>
        /// Makes a copy of the configuration
        /// </summary>
        /// <returns>The copy</returns>
        public BladeConfiguration Clone
            (
            )
        {
            return (BladeConfiguration)MemberwiseClone();
        }

        /// <summary>
        /// Copies how the blade responds from another configuration
        /// </summary>
        /// <param name="Other">Configuration to copy from</param>
        public void CopyResponseFrom
            (
            BladeConfiguration Other
            )
        {
            DelayUpMs = Other.DelayUpMs;
            DelayDownMs = Other.DelayDownMs;
            SpeedUpMmS = Other.SpeedUpMmS;
            SpeedDownMmS = Other.SpeedDownMmS;
            FullSpeedUpMmS = Other.FullSpeedUpMmS;
            FullSpeedDownMmS = Other.FullSpeedDownMmS;
        }

        public XElement ToXml
            (
            )
        {
            return new XElement("BladeConfiguration",
                new XElement("PWMGainUp", PWMGainUp),
                new XElement("PWMGainDown", PWMGainDown),
                new XElement("PWMMinUp", PWMMinUp),
                new XElement("PWMMinDown", PWMMinDown),
                new XElement("PWMMaxUp", PWMMaxUp),
                new XElement("PWMMaxDown", PWMMaxDown),
                new XElement("IntegralMultiplier", IntegralMultiplier),
                new XElement("Deadband", Deadband),
                new XElement("DelayUpMs", DelayUpMs),
                new XElement("DelayDownMs", DelayDownMs),
                new XElement("SpeedUpMmS", SpeedUpMmS),
                new XElement("SpeedDownMmS", SpeedDownMmS),
                new XElement("FullSpeedUpMmS", FullSpeedUpMmS),
                new XElement("FullSpeedDownMmS", FullSpeedDownMmS)
            );
        }

        public void FromXml
            (
            XElement xml
            )
        {
            if (xml == null)
            {
                return;
            }

            // Parse PWMGainUp
            XElement? pwmGainUpElement = xml.Element("PWMGainUp");
            if (pwmGainUpElement != null && uint.TryParse(pwmGainUpElement.Value, out uint pwmGainUp))
            {
                PWMGainUp = pwmGainUp;
            }

            // Parse PWMGainDown
            XElement? pwmGainDownElement = xml.Element("PWMGainDown");
            if (pwmGainDownElement != null && uint.TryParse(pwmGainDownElement.Value, out uint pwmGainDown))
            {
                PWMGainDown = pwmGainDown;
            }

            // Parse PWMMinUp
            XElement? pwmMinUpElement = xml.Element("PWMMinUp");
            if (pwmMinUpElement != null && uint.TryParse(pwmMinUpElement.Value, out uint pwmMinUp))
            {
                PWMMinUp = pwmMinUp;
            }

            // Parse PWMMinDown
            XElement? pwmMinDownElement = xml.Element("PWMMinDown");
            if (pwmMinDownElement != null && uint.TryParse(pwmMinDownElement.Value, out uint pwmMinDown))
            {
                PWMMinDown = pwmMinDown;
            }

            // Parse PWMMaxUp
            XElement? pwmMaxUpElement = xml.Element("PWMMaxUp");
            if (pwmMaxUpElement != null && uint.TryParse(pwmMaxUpElement.Value, out uint pwmMaxUp))
            {
                PWMMaxUp = pwmMaxUp;
            }

            // Parse PWMMaxDown
            XElement? pwmMaxDownElement = xml.Element("PWMMaxDown");
            if (pwmMaxDownElement != null && uint.TryParse(pwmMaxDownElement.Value, out uint pwmMaxDown))
            {
                PWMMaxDown = pwmMaxDown;
            }

            // Parse IntegralMultiplier
            XElement? integralMultiplierElement = xml.Element("IntegralMultiplier");
            if (integralMultiplierElement != null && uint.TryParse(integralMultiplierElement.Value, out uint integralMultiplier))
            {
                IntegralMultiplier = integralMultiplier;
            }

            // Parse Deadband
            XElement? deadbandElement = xml.Element("Deadband");
            if (deadbandElement != null && uint.TryParse(deadbandElement.Value, out uint deadband))
            {
                Deadband = deadband;
            }

            // parse response of blade, speeds are divided by so can't be zero
            if (uint.TryParse(xml.Element("DelayUpMs")?.Value, out uint delayUp)) DelayUpMs = delayUp;
            if (uint.TryParse(xml.Element("DelayDownMs")?.Value, out uint delayDown)) DelayDownMs = delayDown;
            if (uint.TryParse(xml.Element("SpeedUpMmS")?.Value, out uint speedUp) && (speedUp > 0)) SpeedUpMmS = speedUp;
            if (uint.TryParse(xml.Element("SpeedDownMmS")?.Value, out uint speedDown) && (speedDown > 0)) SpeedDownMmS = speedDown;
            if (uint.TryParse(xml.Element("FullSpeedUpMmS")?.Value, out uint fullSpeedUp) && (fullSpeedUp > 0)) FullSpeedUpMmS = fullSpeedUp;
            if (uint.TryParse(xml.Element("FullSpeedDownMmS")?.Value, out uint fullSpeedDown) && (fullSpeedDown > 0)) FullSpeedDownMmS = fullSpeedDown;
        }
    }
}

