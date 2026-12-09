using System;

namespace MyCodingPet.Services
{
    public enum IdeActivityKind
    {
        DocumentSaved,
        BuildStarted,
        BuildSucceeded,
        BuildFailed,
        DebugBreakEntered,
        DebugRunEntered,
    }

    public sealed class IdeActivityEventArgs : EventArgs
    {
        public IdeActivityEventArgs(IdeActivityKind kind, string detail, bool leveledUp = false)
        {
            Kind = kind;
            Detail = detail;
            LeveledUp = leveledUp;
        }

        public IdeActivityKind Kind { get; }
        public string Detail { get; }
        public bool LeveledUp { get; }
    }

    /// <summary>
    /// Simple in-process event bus connecting Visual Studio DTE events to the Pet UI components.
    /// </summary>
    public static class PetEventHub
    {
        public static event EventHandler<IdeActivityEventArgs>? ActivityOccurred;

        public static void Publish(IdeActivityKind kind, string detail = "", bool leveledUp = false)
        {
            ActivityOccurred?.Invoke(null, new IdeActivityEventArgs(kind, detail, leveledUp));
        }
    }
}
