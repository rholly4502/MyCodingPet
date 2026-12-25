using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Agents
{
    /// <summary>
    /// Host contract implemented by FloatingPetWindow so DesktopPetAgent stays decoupled
    /// from Win32 overlay window management.
    /// </summary>
    internal interface IDesktopPetHost
    {
        double OverlayWidth { get; }
        double OverlayHeight { get; }
        double FloorY { get; }
        double EdgeMarginPx { get; }
        int TargetMonitorIndex { get; }
        bool IsClickThrough { get; }
        bool IsLaserPointerActive { get; }

        void OpenDashboard();
        void ExitApp();
        void LaunchDesktopBall(double? startX = null);
        void ToggleLaserPointer();
        void DropDesktopSnack(DesktopSnackKind kind, double? startX = null);
        void SpawnSoapBubblesAt(double originX, double originY, int count);
        void SetTargetMonitor(int index);
        void SetClickThrough(bool enabled);
        bool TryCrossToAdjacentMonitor(int exitSide);
    }
}
