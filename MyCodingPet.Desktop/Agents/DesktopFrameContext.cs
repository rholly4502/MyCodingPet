using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Agents
{
    /// <summary>
    /// Zero-allocation per-frame context passed from FloatingPetWindow to each DesktopPetAgent.
    /// Keeps agent stepping clean and extensible across v4.0 phases.
    /// </summary>
    internal readonly struct DesktopFrameContext
    {
        public DesktopFrameContext(
            double now,
            double dt,
            double overlayWidth,
            double floorY,
            double taskbarFloorY,
            bool hasWindowPerch,
            DesktopRectDip windowRect,
            bool hasCursorPos,
            bool hasMouseGaze,
            double mouseX,
            double mouseY,
            bool altHeld,
            bool clickThroughEnabled,
            bool reducedMotion,
            bool ballActive,
            double ballCenterX,
            double ballCenterY,
            bool laserActive,
            double laserX,
            double laserY,
            bool snackActive,
            DesktopSnackKind snackKind,
            double snackCenterX,
            double snackCenterY,
            bool critterActive,
            double critterX,
            double critterY,
            bool isMusicPlaying,
            double typingIntensity,
            int flowLevel,
            AppContextCategory appCategory,
            ActiveWeatherVisual weatherVisual = ActiveWeatherVisual.None,
            double windDriftPxPerSec = 0.0)
        {
            Now = now;
            Dt = dt;
            OverlayWidth = overlayWidth;
            FloorY = floorY;
            TaskbarFloorY = taskbarFloorY;
            HasWindowPerch = hasWindowPerch;
            WindowRect = windowRect;
            HasCursorPos = hasCursorPos;
            HasMouseGaze = hasMouseGaze;
            MouseX = mouseX;
            MouseY = mouseY;
            AltHeld = altHeld;
            ClickThroughEnabled = clickThroughEnabled;
            ReducedMotion = reducedMotion;
            BallActive = ballActive;
            BallCenterX = ballCenterX;
            BallCenterY = ballCenterY;
            LaserActive = laserActive;
            LaserX = laserX;
            LaserY = laserY;
            SnackActive = snackActive;
            SnackKind = snackKind;
            SnackCenterX = snackCenterX;
            SnackCenterY = snackCenterY;
            CritterActive = critterActive;
            CritterX = critterX;
            CritterY = critterY;
            IsMusicPlaying = isMusicPlaying;
            TypingIntensity = typingIntensity;
            FlowLevel = flowLevel;
            AppCategory = appCategory;
            WeatherVisual = weatherVisual;
            WindDriftPxPerSec = windDriftPxPerSec;
        }

        public double Now { get; }
        public double Dt { get; }
        public double OverlayWidth { get; }
        public double FloorY { get; }
        public double TaskbarFloorY { get; }
        public bool HasWindowPerch { get; }
        public DesktopRectDip WindowRect { get; }
        public bool HasCursorPos { get; }
        public bool HasMouseGaze { get; }
        public double MouseX { get; }
        public double MouseY { get; }
        public bool AltHeld { get; }
        public bool ClickThroughEnabled { get; }
        public bool ReducedMotion { get; }
        public bool BallActive { get; }
        public double BallCenterX { get; }
        public double BallCenterY { get; }
        public bool LaserActive { get; }
        public double LaserX { get; }
        public double LaserY { get; }
        public bool SnackActive { get; }
        public DesktopSnackKind SnackKind { get; }
        public double SnackCenterX { get; }
        public double SnackCenterY { get; }
        public bool CritterActive { get; }
        public double CritterX { get; }
        public double CritterY { get; }
        public bool IsMusicPlaying { get; }
        public double TypingIntensity { get; }
        public int FlowLevel { get; }
        public AppContextCategory AppCategory { get; }
        public ActiveWeatherVisual WeatherVisual { get; }
        public double WindDriftPxPerSec { get; }
    }
}
