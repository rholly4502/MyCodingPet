using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.Win32;
using MyCodingPet.Commands;
using MyCodingPet.Options;
using MyCodingPet.Services;
using MyCodingPet.ToolWindows;
using Task = System.Threading.Tasks.Task;

namespace MyCodingPet
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [Guid(PackageGuidString)]
    [ProvideMenuResource("Menus.ctmenu", 3)]
    [ProvideToolWindow(typeof(PetToolWindow), Style = VsDockStyle.Tabbed, Window = ToolWindowGuids80.SolutionExplorer)]
    [ProvideOptionPage(typeof(PetOptionsPage), "My Coding Pet", "General", 0, 0, true)]
    [ProvideAutoLoad(UIContextGuids80.NoSolution, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(UIContextGuids80.SolutionExists, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class MyCodingPetPackage : AsyncPackage
    {
        public const string PackageGuidString = "7E4A1C2B-8D3F-4E91-A6C0-5B2F1D8E3A90";

        // Keep strong references so DTE COM event sinks are not garbage-collected.
        private DTE2? _dte;
        private Events? _dteEvents;
        private DocumentEvents? _documentEvents;
        private BuildEvents? _buildEvents;
        private DebuggerEvents? _debuggerEvents;
        private OutputWindowEvents? _outputWindowEvents;
        private SolutionEvents? _solutionEvents;
        private VcsAndOutputMonitor? _vcsMonitor;
        private IVsStatusbar? _statusBar;
        private string _lastStatusBarText = string.Empty;
        private bool _systemEventsHooked;
        private bool _storeFocusHooked;
        private bool _currentBuildSucceeded = true;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);

            PetStateService.ExternalErrorLogger = message =>
            {
                try
                {
                    ActivityLog.LogWarning("MyCodingPet", message);
                }
                catch
                {
                    // Ignore ActivityLog failures outside VS host.
                }
            };

            PetStore.AttachJoinableTaskFactory(JoinableTaskFactory, DisposalToken);
            PetStore.Initialize();
            await ShowPetWindowCommand.InitializeAsync(this);
            _statusBar = await GetServiceAsync(typeof(SVsStatusbar)) as IVsStatusbar;
            HookFocusAndSystemEvents();
            HookIdeEvents();
        }

        private void HookFocusAndSystemEvents()
        {
            if (!_storeFocusHooked)
            {
                PetStore.FocusStateChanged += OnFocusStateChanged;
                PetStore.Changed += OnStoreChangedForStatusBar;
                _storeFocusHooked = true;
            }

            if (!_systemEventsHooked)
            {
                try
                {
                    SystemEvents.SessionSwitch += OnSystemSessionSwitch;
                    SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
                    _systemEventsHooked = true;
                }
                catch
                {
                    // Non-fatal if OS session events cannot be registered.
                }
            }
        }

        private void OnSystemSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect ||
                e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                RequestAutoPauseForLock();
            }
        }

        private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
            {
                RequestAutoPauseForLock();
            }
        }

        private void RequestAutoPauseForLock()
        {
            JoinableTaskFactory.RunAsync(async () =>
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                if (!DisposalToken.IsCancellationRequested &&
                    PetStore.State.Enabled &&
                    PetStore.State.AutoPauseOnLock &&
                    PetStore.FocusPhase == FocusPhase.Focusing)
                {
                    PetStore.PauseFocus(dueToSystemLock: true);
                }
            }).Task.FileAndForget("MyCodingPet/FocusAutoPause");
        }

        private void OnFocusStateChanged(object sender, FocusEventArgs e)
        {
            UpdateStatusBar(e.Snapshot);
        }

        private void OnStoreChangedForStatusBar(object sender, EventArgs e)
        {
            UpdateStatusBar(PetStore.FocusSnapshot);
        }

        private static bool IsOurStatusBarText(string? text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text!.StartsWith("🍅 ", StringComparison.Ordinal) ||
                   text.StartsWith("⏸ ", StringComparison.Ordinal) ||
                   text.StartsWith("✨ ", StringComparison.Ordinal) ||
                   text.StartsWith("☕ ", StringComparison.Ordinal);
        }

        private void UpdateStatusBar(FocusSessionSnapshot snap)
        {
            if (_statusBar == null || !ThreadHelper.CheckAccess()) return;

            try
            {
#pragma warning disable VSTHRD010
                _statusBar.IsFrozen(out var frozen);
                if (frozen != 0)
                {
                    return;
                }

                _statusBar.GetText(out var current);
                var canTouch = string.IsNullOrWhiteSpace(current) ||
                               string.Equals(current, "Ready", StringComparison.OrdinalIgnoreCase) ||
                               IsOurStatusBarText(current);
                if (!canTouch)
                {
                    return;
                }

                if (!PetStore.State.Enabled || !PetStore.State.ShowFocusInStatusBar || !snap.IsActive)
                {
                    if (IsOurStatusBarText(current))
                    {
                        _statusBar.SetText(string.Empty);
                    }
                    _lastStatusBarText = string.Empty;
                    return;
                }

                var desired = string.IsNullOrEmpty(snap.Intention)
                    ? snap.OverlayBadgeText
                    : $"{snap.OverlayBadgeText} · {snap.Intention}";

                if (!string.Equals(desired, _lastStatusBarText, StringComparison.Ordinal) || !IsOurStatusBarText(current))
                {
                    _statusBar.SetText(desired);
                    _lastStatusBarText = desired;
                }
#pragma warning restore VSTHRD010
            }
            catch
            {
                // Non-fatal: never disrupt IDE status bar.
            }
        }

        private void HookIdeEvents()
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (GetService(typeof(DTE)) is DTE2 dte)
                {
                    _dte = dte;
                    _dteEvents = dte.Events;
                    _documentEvents = _dteEvents.DocumentEvents;
                    _buildEvents = _dteEvents.BuildEvents;
                    _debuggerEvents = _dteEvents.DebuggerEvents;
                    _outputWindowEvents = _dteEvents.OutputWindowEvents;
                    _solutionEvents = _dteEvents.SolutionEvents;
                    _vcsMonitor = new VcsAndOutputMonitor(JoinableTaskFactory, DisposalToken);

                    _documentEvents.DocumentSaved += OnDocumentSaved;
                    _buildEvents.OnBuildBegin += OnBuildBegin;
                    _buildEvents.OnBuildProjConfigDone += OnBuildProjConfigDone;
                    _buildEvents.OnBuildDone += OnBuildDone;
                    _debuggerEvents.OnEnterBreakMode += OnEnterBreakMode;
                    _debuggerEvents.OnEnterRunMode += OnEnterRunMode;
                    _debuggerEvents.OnEnterDesignMode += OnEnterDesignMode;
                    _debuggerEvents.OnExceptionThrown += OnExceptionThrown;
                    _debuggerEvents.OnExceptionNotHandled += OnExceptionNotHandled;
                    _outputWindowEvents.PaneUpdated += OnOutputPaneUpdated;
                    _solutionEvents.Opened += OnSolutionOpened;
                    _solutionEvents.AfterClosing += OnSolutionAfterClosing;

                    if (dte.Solution != null && !string.IsNullOrWhiteSpace(dte.Solution.FullName))
                    {
                        _vcsMonitor.AttachToSolution(dte.Solution.FullName);
                    }
                }
            }
            catch
            {
                // Non-fatal: the pet still works interactively even if DTE events fail to attach.
            }
        }

        private void OnSolutionOpened()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _vcsMonitor?.AttachToSolution(_dte?.Solution?.FullName);
        }

        private void OnSolutionAfterClosing()
        {
            _vcsMonitor?.DetachGitWatcher();
        }

        private void OnOutputPaneUpdated(OutputWindowPane pane)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _vcsMonitor?.OnOutputPaneUpdated(pane);
        }

        private void OnDocumentSaved(Document document)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!PetStore.State.Enabled) return;
            var fullPath = document != null ? (document.FullName ?? document.Name) : "file";
            var name = document != null ? Path.GetFileName(document.Name) : "file";
            var up = PetStore.ApplyActivity(IdeActivityKind.DocumentSaved, fullPath ?? "file");
            PetEventHub.Publish(IdeActivityKind.DocumentSaved, name ?? "file", up);
        }

        private void OnBuildBegin(vsBuildScope scope, vsBuildAction action)
        {
            if (!PetStore.State.Enabled) return;
            var isClean = action == vsBuildAction.vsBuildActionClean;
            PetStore.XpGuard.NotifyBuildStarted(isClean);
            if (isClean) return;

            _currentBuildSucceeded = true;
            PetEventHub.Publish(IdeActivityKind.BuildStarted);
        }

        private void OnBuildProjConfigDone(string project, string projectConfig, string platform, string solutionConfig, bool success)
        {
            if (!PetStore.State.Enabled) return;
            if (!success)
            {
                _currentBuildSucceeded = false;
            }
        }

        private void OnBuildDone(vsBuildScope scope, vsBuildAction action)
        {
            if (!PetStore.State.Enabled) return;
            if (action == vsBuildAction.vsBuildActionClean) return;

            var kind = _currentBuildSucceeded
                ? IdeActivityKind.BuildSucceeded
                : IdeActivityKind.BuildFailed;
            var up = PetStore.ApplyActivity(kind);
            PetEventHub.Publish(kind, string.Empty, up);
        }

        private void OnEnterBreakMode(dbgEventReason reason, ref dbgExecutionAction executionAction)
        {
            if (!PetStore.State.Enabled) return;
            PetEventHub.Publish(IdeActivityKind.DebugBreakEntered);
        }

        private void OnEnterRunMode(dbgEventReason reason)
        {
            if (!PetStore.State.Enabled) return;
            PetEventHub.Publish(IdeActivityKind.DebugRunEntered);
        }

        private void OnEnterDesignMode(dbgEventReason reason)
        {
            if (!PetStore.State.Enabled) return;
            PetEventHub.Publish(IdeActivityKind.DebugRunEntered);
        }

        private void OnExceptionThrown(string exceptionType, string name, int code, string description, ref dbgExceptionAction exceptionAction)
        {
            if (!PetStore.State.Enabled) return;
            var hint = IdeOutputParser.ClassifyException(exceptionType, description);
            PetEventHub.Publish(IdeActivityKind.ExceptionThrown, hint, secondaryDetail: exceptionType ?? string.Empty);
        }

        private void OnExceptionNotHandled(string exceptionType, string name, int code, string description, ref dbgExceptionAction exceptionAction)
        {
            if (!PetStore.State.Enabled) return;
            var hint = IdeOutputParser.ClassifyException(exceptionType, description);
            PetEventHub.Publish(IdeActivityKind.ExceptionThrown, hint, secondaryDetail: exceptionType ?? string.Empty, flag: true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                PetStore.Shutdown();
                _vcsMonitor?.Dispose();
                if (_storeFocusHooked)
                {
                    PetStore.FocusStateChanged -= OnFocusStateChanged;
                    PetStore.Changed -= OnStoreChangedForStatusBar;
                    _storeFocusHooked = false;
                }
                if (_systemEventsHooked)
                {
                    try
                    {
                        SystemEvents.SessionSwitch -= OnSystemSessionSwitch;
                        SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
                    }
                    catch
                    {
                        // Ignore teardown errors.
                    }
                    _systemEventsHooked = false;
                }
                try
                {
                    if (ThreadHelper.CheckAccess())
                    {
#pragma warning disable VSTHRD010
                        if (_documentEvents != null)
                        {
                            _documentEvents.DocumentSaved -= OnDocumentSaved;
                        }
                        if (_buildEvents != null)
                        {
                            _buildEvents.OnBuildBegin -= OnBuildBegin;
                            _buildEvents.OnBuildProjConfigDone -= OnBuildProjConfigDone;
                            _buildEvents.OnBuildDone -= OnBuildDone;
                        }
                        if (_debuggerEvents != null)
                        {
                            _debuggerEvents.OnEnterBreakMode -= OnEnterBreakMode;
                            _debuggerEvents.OnEnterRunMode -= OnEnterRunMode;
                            _debuggerEvents.OnEnterDesignMode -= OnEnterDesignMode;
                            _debuggerEvents.OnExceptionThrown -= OnExceptionThrown;
                            _debuggerEvents.OnExceptionNotHandled -= OnExceptionNotHandled;
                        }
                        if (_outputWindowEvents != null)
                        {
                            _outputWindowEvents.PaneUpdated -= OnOutputPaneUpdated;
                        }
                        if (_solutionEvents != null)
                        {
                            _solutionEvents.Opened -= OnSolutionOpened;
                            _solutionEvents.AfterClosing -= OnSolutionAfterClosing;
                        }
#pragma warning restore VSTHRD010
                    }
                }
                catch
                {
                    // Ignore COM RCW teardown errors on Visual Studio shutdown.
                }
            }

            base.Dispose(disposing);
        }
    }
}
