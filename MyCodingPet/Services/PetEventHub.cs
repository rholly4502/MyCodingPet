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
        ExceptionThrown,
        TestRunPassed,
        TestRunFailed,
        VcsCommitted,
        VcsPushed,
        VcsPushFailed,
        WarningMoodChanged,
    }

    public sealed class IdeActivityEventArgs : EventArgs
    {
        public IdeActivityEventArgs(
            IdeActivityKind kind,
            string detail,
            bool leveledUp = false,
            string secondaryDetail = "",
            int countA = 0,
            int countB = 0,
            bool flag = false)
        {
            Kind = kind;
            Detail = detail;
            LeveledUp = leveledUp;
            SecondaryDetail = secondaryDetail;
            CountA = countA;
            CountB = countB;
            Flag = flag;
        }

        public IdeActivityKind Kind { get; }
        public string Detail { get; }
        public bool LeveledUp { get; }
        public string SecondaryDetail { get; }
        public int CountA { get; }
        public int CountB { get; }
        public bool Flag { get; }
    }

    /// <summary>
    /// Typed in-process event bus connecting Visual Studio IDE, VCS (TFS/Git), Test, and Debugger events to the Pet UI.
    /// </summary>
    public static class PetEventHub
    {
        public static event EventHandler<IdeActivityEventArgs>? ActivityOccurred;

        public static void Publish(
            IdeActivityKind kind,
            string detail = "",
            bool leveledUp = false,
            string secondaryDetail = "",
            int countA = 0,
            int countB = 0,
            bool flag = false)
        {
            ActivityOccurred?.Invoke(
                null,
                new IdeActivityEventArgs(kind, detail, leveledUp, secondaryDetail, countA, countB, flag));
        }
    }
}
